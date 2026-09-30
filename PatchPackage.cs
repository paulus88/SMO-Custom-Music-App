using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

// A shareable package contains only changed byte ranges. The recipient supplies
// the exact original files; no complete game file is put in this ZIP.
public static class PatchPackage {
    const int Magic=0x314D504F; // OPM1
    static string[] Files(string soundData){return Directory.GetFiles(soundData,"*",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();}
    static string Relative(string root,string file){return file.Substring(root.TrimEnd(Path.DirectorySeparatorChar).Length+1).Replace('\\','/');}
    static bool Valid(string name){
        if(name=="BgmData.bfsar"||name=="BgmResourceStdPrefetch.aras")return true;
        return name.StartsWith("stream/",StringComparison.Ordinal)&&name.EndsWith(".bfstm",StringComparison.OrdinalIgnoreCase)&&name.Substring(7).IndexOf('/')<0&&name.IndexOf("..",StringComparison.Ordinal)<0;
    }
    static byte[] Hash(byte[] data){using(var sha=SHA256.Create())return sha.ComputeHash(data);}
    static bool Same(byte[] a,byte[] b){return a.SequenceEqual(b);}
    public static string Create(string modFolder,string sourceRoot,string outputRoot){
        string source=GameMusicData.NormalizeRoot(sourceRoot);
        string made=Path.Combine(modFolder,"Odyssey-Music","romfs","SoundData");
        if(!Directory.Exists(made))throw new InvalidDataException("No emulator mod SoundData folder found.");
        Directory.CreateDirectory(outputRoot);
        string destination=Path.Combine(outputRoot,"Odyssey-Music-Patch-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
        Directory.CreateDirectory(destination);
        try{
            string zipPath=Path.Combine(destination,"SHARE-THIS-PATCH.zip");
            using(var zip=ZipFile.Open(zipPath,ZipArchiveMode.Create)){
                var files=Files(made);
                if(files.Length==0||files.Length>256)throw new InvalidDataException("Invalid number of mod files.");
                foreach(string file in files){
                    string name=Relative(made,file);
                    if(!Valid(name))throw new InvalidDataException("Unexpected mod file: "+name);
                    string originalPath=Path.Combine(source,name.Replace('/',Path.DirectorySeparatorChar));
                    if(!File.Exists(originalPath))throw new FileNotFoundException("Original file missing",originalPath);
                    byte[] original=File.ReadAllBytes(originalPath),changed=File.ReadAllBytes(file);
                    var entry=zip.CreateEntry("changes/"+name+".delta",CompressionLevel.Optimal);
                    using(var writer=new BinaryWriter(entry.Open(),Encoding.UTF8)){
                        writer.Write(Magic);writer.Write(name);writer.Write(original.Length);writer.Write(Hash(original));writer.Write(changed.Length);writer.Write(Hash(changed));
                        int count=0;
                        for(int i=0;i<changed.Length;){if(i<original.Length&&original[i]==changed[i]){i++;continue;}count++;do{i++;}while(i<changed.Length&&(i>=original.Length||original[i]!=changed[i]));}
                        writer.Write(count);
                        for(int i=0;i<changed.Length;){
                            if(i<original.Length&&original[i]==changed[i]){i++;continue;}
                            int start=i;do{i++;}while(i<changed.Length&&(i>=original.Length||original[i]!=changed[i]));
                            writer.Write(start);writer.Write(i-start);writer.Write(changed,start,i-start);
                        }
                    }
                }
                var info=zip.CreateEntry("README.txt");
                using(var writer=new StreamWriter(info.Open(),new UTF8Encoding(false))){writer.Write("Odyssey Music shareable patch. This is NOT an installable mod. Open it with Odyssey Music > Apply patch and select your own unmodified RomFS dump. The original files must match their recorded SHA-256 hashes. The resulting playable mod includes game data and must NOT be redistributed. Patch mode reduces copied original content but does not guarantee copyright or legal safety. Use only music you have permission to distribute.\r\n");}
            }
            return destination;
        }catch{Directory.Delete(destination,true);throw;}
    }
    public static string Apply(string patchZip,string sourceRoot,string outputRoot,ModOutputTarget target){
        if(target==ModOutputTarget.ShareablePatch)throw new InvalidDataException("Choose emulator or Nintendo Switch for the playable result.");
        string source=GameMusicData.NormalizeRoot(sourceRoot);
        Directory.CreateDirectory(outputRoot);
        string destination=Path.Combine(outputRoot,(target==ModOutputTarget.NintendoSwitch?"Odyssey-Music-Switch-From-Patch-":"Odyssey-Music-From-Patch-")+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
        string made=target==ModOutputTarget.NintendoSwitch?Path.Combine(destination,"atmosphere","contents","0100000000010000","romfs","SoundData"):Path.Combine(destination,"Odyssey-Music","romfs","SoundData");
        try{
            using(var zip=ZipFile.OpenRead(patchZip)){
                var entries=zip.Entries.Where(x=>x.FullName.StartsWith("changes/",StringComparison.Ordinal)).ToArray();
                if(entries.Length==0||entries.Length>256)throw new InvalidDataException("Invalid patch file count.");
                var seen=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var entry in entries){
                    if(entry.Length>512L*1024*1024)throw new InvalidDataException("Patch entry is too large.");
                    using(var reader=new BinaryReader(entry.Open(),Encoding.UTF8)){
                        if(reader.ReadInt32()!=Magic)throw new InvalidDataException("Unknown patch format.");
                        string name=reader.ReadString();
                        if(!Valid(name)||entry.FullName!="changes/"+name+".delta"||!seen.Add(name))throw new InvalidDataException("Invalid or duplicate patch path.");
                        int oldLength=reader.ReadInt32();byte[] oldHash=reader.ReadBytes(32);
                        int newLength=reader.ReadInt32();byte[] newHash=reader.ReadBytes(32);
                        if(oldLength<0||newLength<0||newLength>512*1024*1024||oldHash.Length!=32||newHash.Length!=32)throw new InvalidDataException("Invalid patch lengths.");
                        string originalPath=Path.Combine(source,name.Replace('/',Path.DirectorySeparatorChar));
                        byte[] original=File.ReadAllBytes(originalPath);
                        if(original.Length!=oldLength||!Same(Hash(original),oldHash))throw new InvalidDataException("Original file does not match this patch: "+name);
                        byte[] result=new byte[newLength];Array.Copy(original,result,Math.Min(oldLength,newLength));
                        int count=reader.ReadInt32(),previous=0;
                        if(count<0||count>newLength+1)throw new InvalidDataException("Invalid change count.");
                        for(int i=0;i<count;i++){
                            int offset=reader.ReadInt32(),length=reader.ReadInt32();
                            if(length<=0||offset<previous||offset<0||offset>newLength||length>newLength-offset||offset>oldLength)throw new InvalidDataException("Invalid change range.");
                            if(offset>Math.Max(previous,oldLength))throw new InvalidDataException("Missing appended bytes.");
                            byte[] changed=reader.ReadBytes(length);
                            if(changed.Length!=length)throw new EndOfStreamException();
                            for(int j=0;j<length&&offset+j<oldLength;j++)if(changed[j]==original[offset+j])throw new InvalidDataException("Patch contains unchanged original bytes.");
                            Array.Copy(changed,0,result,offset,length);previous=offset+length;
                        }
                        if(newLength>oldLength&&previous!=newLength)throw new InvalidDataException("Incomplete appended data.");
                        if(!Same(Hash(result),newHash))throw new InvalidDataException("Patch integrity check failed: "+name);
                        string resultPath=Path.Combine(made,name.Replace('/',Path.DirectorySeparatorChar));Directory.CreateDirectory(Path.GetDirectoryName(resultPath));File.WriteAllBytes(resultPath,result);
                    }
                }
            }
            File.WriteAllText(Path.Combine(destination,"INSTALLATION.txt"),target==ModOutputTarget.NintendoSwitch?"Copy the atmosphere folder to the SD card root. Do not redistribute this reconstructed mod.\r\n":"Copy the Odyssey-Music folder to your emulator's game mod directory. Do not redistribute this reconstructed mod.\r\n",Encoding.UTF8);
            ZipFile.CreateFromDirectory(destination,destination+".zip");
            return destination;
        }catch{if(Directory.Exists(destination))Directory.Delete(destination,true);throw;}
    }
}
