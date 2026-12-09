using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO.Compression;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using VGAudio.Formats;
using VGAudio.Formats.Pcm16;
using VGAudio.Containers.NintendoWare;
using VGAudio.Utilities;

// Nintendo templates remain in the user's own SoundData.
public static partial class HutlandAudio {
    public const string Track = "RsBgmHat.fs.48.dspadpcm.bfstm";
    static int U16(byte[] b,int p) { Check(b,p,2); return BitConverter.ToUInt16(b,p); }
    static int I32(byte[] b,int p) { Check(b,p,4); return BitConverter.ToInt32(b,p); }
    static void Put(byte[] b,int p,int n) { Check(b,p,4); Buffer.BlockCopy(BitConverter.GetBytes(n),0,b,p,4); }
    static void Check(byte[] b,int p,int n) { if(p<0||n<0||p>b.Length-n) throw new InvalidDataException("Ungueltiger Audio-Dateiaufbau."); }
    static byte[] Cut(byte[] b,int p,int n) { Check(b,p,n); var c=new byte[n]; Buffer.BlockCopy(b,p,c,0,n); return c; }
    static void Magic(byte[] b,string s) { if(b.Length<4||Encoding.ASCII.GetString(b,0,4)!=s) throw new InvalidDataException("Erwartet: "+s); }
    static int[] Block(byte[] b,int type) {
        if(U16(b,4)!=0xfeff) throw new InvalidDataException("Nur Switch Little Endian wird unterstuetzt.");
        for(int i=0;i<U16(b,16);i++) { int p=20+12*i; if(U16(b,p)==type) {int o=I32(b,p+4),n=I32(b,p+8); Check(b,o,n); return new[]{o,n,p};} }
        throw new InvalidDataException("Audio-Block fehlt: "+type.ToString("X"));
    }
    static int StreamInfo(byte[] b) { int p=Block(b,0x4000)[0]; return p+8+I32(b,p+12); }
    static int[] DspPositions(byte[] b) {
        int p=Block(b,0x4000)[0], table=p+8+I32(b,p+28);
        int count=I32(b,table); if(count<1||count>10||(count>1&&(count&1)!=0)) throw new InvalidDataException("Dieser Kanalaufbau wird noch nicht unterstuetzt.");
        var result=new int[count];
        for(int i=0;i<count;i++){ int channel=table+I32(b,table+8+8*i); result[i]=channel+I32(b,channel+4); Check(b,result[i],46); }
        return result;
    }
    public static short[][] Decode(string input) {
        return Decode(input,48000);
    }
    public static short[][] Decode(string input,int targetRate) {
        if(targetRate!=22000&&targetRate!=32000&&targetRate!=48000)throw new InvalidDataException("Nur 22000, 32000 oder 48000 Hz werden unterstuetzt.");
        if(Path.GetExtension(input).Equals(".mp3",StringComparison.OrdinalIgnoreCase)) {
            if(IsMp4Container(input)){
                try{using(var reader=new MediaFoundationReader(input))return DecodeSamples(reader.ToSampleProvider(),targetRate);}
                catch(Exception ex){throw new InvalidDataException("Die Datei „"+Path.GetFileName(input)+"“ heißt .mp3, enthält aber MP4/AAC. Der Windows-Mediendecoder konnte den Ton nicht lesen: "+ex.Message,ex);}
            }
            try {using(var reader=new AudioFileReader(input))return DecodeSamples(reader,targetRate);}
            catch(Exception ex){
                if(ex.Message.IndexOf("sample rate",StringComparison.OrdinalIgnoreCase)>=0){
                    try{return DecodeVariableRateMp3(input,targetRate);}
                    catch(Exception splitError){throw new InvalidDataException("Die MP3 „"+Path.GetFileName(input)+"“ wechselt intern die Abtastrate. Die automatische Abschnittskonvertierung ist fehlgeschlagen: "+splitError.Message,splitError);}
                }
                try {using(var reader=new MediaFoundationReader(input))return DecodeSamples(reader.ToSampleProvider(),targetRate);}
                catch(Exception windowsError){throw new InvalidDataException("Die MP3 „"+Path.GetFileName(input)+"“ konnte weder mit dem eingebauten noch mit dem Windows-Decoder gelesen werden: "+windowsError.Message,ex);}
            }
        }
        using(var reader=new AudioFileReader(input))return DecodeSamples(reader,targetRate);
    }
    static bool IsMp4Container(string input){
        using(var stream=File.OpenRead(input)){
            byte[] header=new byte[12];if(stream.Read(header,0,header.Length)<header.Length)return false;
            return header[4]=='f'&&header[5]=='t'&&header[6]=='y'&&header[7]=='p';
        }
    }
    static short[][] DecodeVariableRateMp3(string input,int targetRate) {
        try{return DecodeVariableRateMp3Segments(input,targetRate);}
        catch(Exception segmentError){
            try{return DecodeVariableRateMp3Frames(input,targetRate);}
            catch(Exception frameError){throw new InvalidDataException("Abschnittsdecoder: "+segmentError.Message+"; Frame-Decoder: "+frameError.Message,frameError);}
        }
    }
    static short[][] DecodeVariableRateMp3Segments(string input,int targetRate) {
        var parts=new List<short[][]>();int currentRate=0,frames=0;
        using(var source=File.OpenRead(input)){
            byte[] tag=new byte[10];if(source.Read(tag,0,10)==10&&tag[0]=='I'&&tag[1]=='D'&&tag[2]=='3')source.Position=10+((tag[6]&127)<<21)+((tag[7]&127)<<14)+((tag[8]&127)<<7)+(tag[9]&127);else source.Position=0;
            MemoryStream segment=new MemoryStream();
            Action finish=()=>{if(segment.Length==0)return;segment.Position=0;using(var reader=new Mp3FileReader(segment))parts.Add(DecodeSamples(reader.ToSampleProvider(),targetRate,false));segment=new MemoryStream();};
            try{while(source.Position<source.Length){Mp3Frame frame=Mp3Frame.LoadFromStream(source);if(frame==null)break;if(currentRate!=0&&frame.SampleRate!=currentRate)finish();currentRate=frame.SampleRate;segment.Write(frame.RawData,0,frame.RawData.Length);frames++;if(frames>200000)throw new InvalidDataException("Zu viele MP3-Frames.");}}
            catch(EndOfStreamException){}finally{finish();segment.Dispose();}
        }
        if(parts.Count<2)throw new InvalidDataException("Der Abtastratenwechsel konnte nicht in getrennte MP3-Abschnitte zerlegt werden.");
        long total=parts.Sum(p=>(long)p[0].Length);if(total<targetRate*2||total>(long)targetRate*60*20)throw new InvalidDataException("Die zusammengesetzte Musik muss zwischen 2 Sekunden und 20 Minuten lang sein.");
        var result=new[]{new short[(int)total],new short[(int)total]};int at=0;foreach(var part in parts){for(int c=0;c<2;c++)Array.Copy(part[c],0,result[c],at,part[c].Length);at+=part[0].Length;}return result;
    }
    // Some web encoders insert a malformed or very short MP3 section at a rate
    // boundary. Mp3FileReader then tries to seek using invalid duration data.
    // Decode the actual frames directly as a fallback, without trusting that data.
    static short[][] DecodeVariableRateMp3Frames(string input,int targetRate) {
        var groups=new List<List<Mp3Frame>>();int rate=0,channels=0,frameCount=0;
        using(var source=File.OpenRead(input)){
            byte[] tag=new byte[10];if(source.Read(tag,0,10)==10&&tag[0]=='I'&&tag[1]=='D'&&tag[2]=='3')source.Position=10+((tag[6]&127)<<21)+((tag[7]&127)<<14)+((tag[8]&127)<<7)+(tag[9]&127);else source.Position=0;
            try{while(source.Position<source.Length){
                Mp3Frame frame=Mp3Frame.LoadFromStream(source);if(frame==null)break;
                int frameChannels=frame.ChannelMode==ChannelMode.Mono?1:2;
                if(frame.SampleRate<8000||frame.SampleRate>192000||frame.BitRate<=0||frame.RawData==null||frame.RawData.Length<4)continue;
                if(groups.Count==0||frame.SampleRate!=rate||frameChannels!=channels){groups.Add(new List<Mp3Frame>());rate=frame.SampleRate;channels=frameChannels;}
                groups[groups.Count-1].Add(frame);frameCount++;if(frameCount>200000)throw new InvalidDataException("Zu viele MP3-Frames.");
            }}catch(EndOfStreamException){}
        }
        var parts=new List<short[][]>();int skipped=0,decodedFrames=0;
        foreach(var group in groups){
            if(group.Count==0)continue;
            Mp3Frame first=group[0];int groupChannels=first.ChannelMode==ChannelMode.Mono?1:2;
            var mp3Format=new Mp3WaveFormat(first.SampleRate,groupChannels,first.FrameLength,first.BitRate);
            using(IMp3FrameDecompressor decoder=new AcmMp3FrameDecompressor(mp3Format))
            using(var pcm=new MemoryStream()){
                byte[] buffer=new byte[32768];
                foreach(var frame in group){
                    try{int n=decoder.DecompressFrame(frame,buffer,0);if(n>0){pcm.Write(buffer,0,n);decodedFrames++;}else skipped++;}
                    catch(Exception){skipped++;try{decoder.Reset();}catch(Exception){}}
                }
                if(pcm.Length==0)continue;
                pcm.Position=0;
                using(var raw=new RawSourceWaveStream(pcm,decoder.OutputFormat))parts.Add(DecodeSamples(raw.ToSampleProvider(),targetRate,false));
            }
        }
        if(parts.Count==0||decodedFrames==0)throw new InvalidDataException("Kein MP3-Frame konnte dekodiert werden.");
        if(skipped>Math.Max(20,decodedFrames/20))throw new InvalidDataException("Zu viele beschädigte MP3-Frames ("+skipped+").");
        long total=parts.Sum(p=>(long)p[0].Length);if(total<targetRate*2||total>(long)targetRate*60*20)throw new InvalidDataException("Die zusammengesetzte Musik muss zwischen 2 Sekunden und 20 Minuten lang sein.");
        var result=new[]{new short[(int)total],new short[(int)total]};int at=0;
        foreach(var part in parts){for(int c=0;c<2;c++)Array.Copy(part[c],0,result[c],at,part[c].Length);at+=part[0].Length;}
        return result;
    }
    static short[][] DecodeSamples(ISampleProvider samples,int targetRate) {return DecodeSamples(samples,targetRate,true);}
    static short[][] DecodeSamples(ISampleProvider samples,int targetRate,bool validateLength) {
        if(samples.WaveFormat.Channels<1||samples.WaveFormat.Channels>2) throw new InvalidDataException("Bitte eine Mono- oder Stereo-Datei verwenden.");
        if(samples.WaveFormat.Channels==1) samples=new MonoToStereoSampleProvider(samples);
        if(samples.WaveFormat.SampleRate!=targetRate) samples=new WdlResamplingSampleProvider(samples,targetRate);
        using(var mem=new MemoryStream()) using(var w=new BinaryWriter(mem)) {
            float[] buffer=new float[16384]; int n;
            while((n=samples.Read(buffer,0,buffer.Length))>0) {
                for(int i=0;i<n;i++) w.Write((short)Math.Max(-32768,Math.Min(32767,Math.Round(buffer[i]*32768.0))));
                if(mem.Length>(long)targetRate*4*60*20) throw new InvalidDataException("Bitte Musik unter 20 Minuten verwenden.");
            }
            byte[] data=mem.ToArray(); int length=data.Length/4;
            if(validateLength&&length<targetRate*2) throw new InvalidDataException("Die Musik muss mindestens zwei Sekunden lang sein.");
            var channels=new[]{new short[length],new short[length]};
            for(int i=0;i<length;i++){channels[0][i]=BitConverter.ToInt16(data,i*4);channels[1][i]=BitConverter.ToInt16(data,i*4+2);}
            return channels;
        }
    }
    // Preserve the retail Switch INFO layout/version, replacing stream values and DSP contexts.
    static byte[] RetailStream(byte[] original,byte[] encoded) {
        Magic(original,"FSTM"); int os=StreamInfo(original), es=StreamInfo(encoded);
        int channels=original[os+2];
        if(I32(original,8)!=0x60100 || original[os]!=2 || channels<1 || channels>2 || encoded[es+2]!=channels || original[os+3]!=0)
            throw new InvalidDataException("Ziel benoetigt Mono-/Stereo-DSP-ADPCM, Version 6.1, ohne Regionen.");
        var infoBlock=Block(original,0x4000); byte[] info=Cut(original,infoBlock[0],infoBlock[1]);
        Buffer.BlockCopy(encoded,es,info,os-infoBlock[0],0x4c);
        int[] oc=DspPositions(original), ec=DspPositions(encoded);
        for(int i=0;i<channels;i++) Buffer.BlockCopy(encoded,ec[i],info,oc[i]-infoBlock[0],46);
        // The retail stream/prefetch identity word is retained consistently in both files.
        var seek=Block(encoded,0x4001); var data=Block(encoded,0x4002);
        byte[] output=new byte[64+info.Length+seek[1]+data[1]];
        Buffer.BlockCopy(original,0,output,0,64); Put(output,12,output.Length);
        Put(output,24,64);Put(output,28,info.Length);
        Put(output,36,64+info.Length);Put(output,40,seek[1]);
        Put(output,48,64+info.Length+seek[1]);Put(output,52,data[1]);
        Buffer.BlockCopy(info,0,output,64,info.Length);
        Buffer.BlockCopy(encoded,seek[0],output,64+info.Length,seek[1]);
        Buffer.BlockCopy(encoded,data[0],output,64+info.Length+seek[1],data[1]);
        return output;
    }
    static byte[] RetailPcm(byte[] original,byte[] encoded) {
        Magic(original,"FSTM");int os=StreamInfo(original),es=StreamInfo(encoded);
        if(I32(original,8)!=0x60100||U16(original,16)!=2||original[os]!=1||original[os+2]!=2||original[os+3]!=0||encoded[es]!=1||encoded[es+2]!=2)
            throw new InvalidDataException("Unbekanntes PCM16-Stereo-Format.");
        int[] oi=Block(original,0x4000),ei=Block(encoded,0x4000),data=Block(encoded,0x4002);
        byte[] info=Cut(original,oi[0],oi[1]);Buffer.BlockCopy(encoded,es,info,os-oi[0],0x38);
        Put(info,os-oi[0]+0x44,I32(encoded,es+8));Put(info,os-oi[0]+0x48,I32(encoded,es+12));
        byte[] output=new byte[64+info.Length+data[1]];Buffer.BlockCopy(original,0,output,0,64);Put(output,12,output.Length);
        Put(output,24,64);Put(output,28,info.Length);Put(output,36,64+info.Length);Put(output,40,data[1]);
        Buffer.BlockCopy(info,0,output,64,info.Length);Buffer.BlockCopy(encoded,data[0],output,64+info.Length,data[1]);return output;
    }
    static byte[] Prefetch(byte[] originalPrefetch,byte[] newStream) {
        byte[] result=(byte[])originalPrefetch.Clone();
        int[] pi=Block(result,0x4000),si=Block(newStream,0x4000),pd=Block(result,0x4004),sd=Block(newStream,0x4002);
        if(pi[1]!=si[1] || I32(result,pd[0]+8)!=1 || I32(result,pd[0]+12)!=0)
            throw new InvalidDataException("Unbekanntes Prefetch-Layout.");
        int n=I32(result,pd[0]+16),dst=pd[0]+12+I32(result,pd[0]+28);
        int ss=StreamInfo(newStream),src=sd[0]+8+I32(newStream,ss+0x34);
        int channelCount=newStream[ss+2];
        if(channelCount<1||channelCount>10||(channelCount>1&&(channelCount&1)!=0)||n!=40960*channelCount || I32(newStream,ss+0x14)!=8192 || sd[1]-32<n)
            throw new InvalidDataException("Musik zu kurz oder unpassendes Prefetch-Format.");
        Buffer.BlockCopy(newStream,si[0],result,pi[0],pi[1]);
        Put(result,StreamInfo(result)+0x34,dst);
        Buffer.BlockCopy(newStream,src,result,dst,n);
        return result;
    }
    static byte[] PatchArchive(byte[] archive,byte[] originalStream,byte[] newStream) {
        Magic(archive,"SARC");
        if(U16(archive,6)!=0xfeff||U16(archive,26)!=1) throw new InvalidDataException("Unbekanntes ARAS-Archiv.");
        int start=I32(archive,12)+I32(archive,40),size=I32(archive,44)-I32(archive,40);
        byte[] group=Cut(archive,start,size);Magic(group,"FGRP");
        int info=Block(group,0x7800)[0],data=Block(group,0x7801)[0],match=-1,matchLength=0;
        int os=StreamInfo(originalStream);var origInfo=Block(originalStream,0x4000);
        for(int i=0;i<I32(group,info+8);i++) {
            int entry=info+8+I32(group,info+16+8*i), off=I32(group,entry+8),len=I32(group,entry+12);
            if(off<0||len<64)continue;
            int pos=data+8+off;byte[] sub=Cut(group,pos,len);
            if(Encoding.ASCII.GetString(sub,0,4)!="FSTP")continue;
            int ps=StreamInfo(sub); var subi=Block(sub,0x4000);
            if(subi[1]!=origInfo[1])continue;
            bool same=true;
            for(int j=0;j<origInfo[1];j++) {
                int absolute=origInfo[0]+j;
                if(absolute>=os+0x34&&absolute<os+0x38)continue;
                if(originalStream[absolute]!=sub[subi[0]+j]) {same=false;break;}
            }
            if(!same)continue;
            if(match>=0)throw new InvalidDataException("Mehrere passende Prefetch-Dateien gefunden.");
            match=pos;matchLength=len;
        }
        if(match<0)throw new InvalidDataException("Kein passender Prefetch im Standardarchiv gefunden.");
        var updated=Prefetch(Cut(group,match,matchLength),newStream);
        var result=(byte[])archive.Clone();Buffer.BlockCopy(updated,0,result,start+match,updated.Length);
        return result;
    }
    public static string Build(string input,string soundData,string outputRoot,bool loop,Action<string> report) {
        return Build(input,soundData,outputRoot,loop,report,Track);
    }
    public static string Compatibility(string path,byte[] archive) {
        return Compatibility(path,archive,true,0);
    }
    public static string Compatibility(string path,byte[] archive,bool needsPrefetch) {
        return Compatibility(path,archive,needsPrefetch,0);
    }
    public static string Compatibility(string path,byte[] archive,bool needsPrefetch,int trackNo) {
        try {
            byte[] original=File.ReadAllBytes(path);
            int si=StreamInfo(original);
            int rate=I32(original,si+4);if(rate!=22000&&rate!=32000&&rate!=48000)return UiLanguage.T("Ziel hat weder 22000, 32000 noch 48000 Hz","Target is not 22000, 32000, or 48000 Hz");
            int channels=original[si+2];
            if(trackNo==-2){if(channels<4||(channels&1)!=0)return UiLanguage.T("Die Mehrstamm-Spuren fehlen","The layered stems are missing");}
            else if(trackNo<0||(channels==1?trackNo!=0:trackNo*2+1>=channels))return channels==1?UiLanguage.T("Die ausgewählte Monospur fehlt","The selected mono track is missing"):UiLanguage.T("Das ausgewählte Kanalpaar fehlt","The selected channel pair is missing");
            if(original[si]==1)RetailPcm(original,original);
            else if(channels>2){CheckLayered(original);CheckLayeredRoute(Path.Combine(Directory.GetParent(Path.GetDirectoryName(path)).FullName,"BgmData.bfsar"),Path.GetFileName(path));}
            else RetailStream(original,original);
            if(needsPrefetch){
                try{PatchArchive(archive,original,original);}
                catch(InvalidDataException){
                    string soundData=Directory.GetParent(Path.GetDirectoryName(path)).FullName;
                    var route=RouteForFile(soundData,Path.GetFileName(path));
                    PatchBfsarPrefetch(File.ReadAllBytes(Path.Combine(soundData,"BgmData.bfsar")),route.PrefetchId,original,original);
                }
            }
            return null;
        } catch(Exception ex) { return ex.Message; }
    }
    public static string Build(string input,string soundData,string outputRoot,bool loop,Action<string> report,string track) {
        return Build(input,soundData,outputRoot,loop,report,track,0,true);
    }
    public static string Build(string input,string soundData,string outputRoot,bool loop,Action<string> report,string track,int trackNo) {
        return Build(input,soundData,outputRoot,loop,report,track,trackNo,true,ModOutputTarget.Emulator,null);
    }
    public static string Build(string input,string soundData,string outputRoot,bool loop,Action<string> report,string track,int trackNo,ModOutputTarget outputTarget) {
        return Build(input,soundData,outputRoot,loop,report,track,trackNo,outputTarget,null);
    }
    public static string Build(string input,string soundData,string outputRoot,bool loop,Action<string> report,string track,int trackNo,ModOutputTarget outputTarget,MusicOptions options) {
        if(outputTarget==ModOutputTarget.ShareablePatch){
            string temporary=Path.Combine(Path.GetTempPath(),"OM-Patch-"+Guid.NewGuid().ToString("N"));
            try{string mod=Build(input,soundData,temporary,loop,report,track,trackNo,false,ModOutputTarget.Emulator,options);return PatchPackage.Create(mod,soundData,outputRoot);}
            finally{if(Directory.Exists(temporary))Directory.Delete(temporary,true);}
        }
        return Build(input,soundData,outputRoot,loop,report,track,trackNo,true,outputTarget,options);
    }
    static GameRoute RouteForFile(string soundData,string track){
        var matches=GameMusicData.Routes(soundData).Values.Where(r=>Path.GetFileName(r.File)==track).ToArray();
        if(matches.Length==0)throw new InvalidDataException("Ziel ist in BgmData.bfsar nicht zugeordnet.");
        var first=matches[0];
        bool equivalent=matches.All(r=>r.PrefetchId==first.PrefetchId&&r.Channels==first.Channels&&r.Tracks.Length==first.Tracks.Length&&
            r.Tracks.Select((t,i)=>t.SequenceEqual(first.Tracks[i])).All(same=>same));
        if(!equivalent)throw new InvalidDataException("Ziel ist in BgmData.bfsar widersprüchlich mehrfach zugeordnet.");
        return first;
    }
    static bool HasRhythmInfo(string soundData,string track){
        string archive=Path.Combine(soundData,"BgmRhythmInfo.szs");
        return File.Exists(archive)&&GameMusicData.Routes(soundData).Values.Where(r=>Path.GetFileName(r.File)==track).Any(r=>GameMusicData.HasArchiveMember(archive,r.Name+".byml"));
    }
    static string Build(string input,string soundData,string outputRoot,bool loop,Action<string> report,string track,int trackNo,bool createZip) {
        return Build(input,soundData,outputRoot,loop,report,track,trackNo,createZip,ModOutputTarget.Emulator,null);
    }
    static string Build(string input,string soundData,string outputRoot,bool loop,Action<string> report,string track,int trackNo,bool createZip,ModOutputTarget outputTarget,MusicOptions options) {
        LoopRegion region=options==null?null:options.Loop;
        if(string.IsNullOrEmpty(track)||Path.GetFileName(track)!=track||!track.EndsWith(".bfstm",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Ungueltige Musik-Auswahl.");
        string streamPath=Path.Combine(soundData,"stream",track),archivePath=Path.Combine(soundData,"BgmResourceStdPrefetch.aras");
        if(!File.Exists(streamPath)||!File.Exists(archivePath))throw new FileNotFoundException("Musikdatei oder BgmResourceStdPrefetch.aras fehlt.");
        byte[] sourceArchive=File.ReadAllBytes(archivePath);
        var matchingRoute=RouteForFile(soundData,track);
        bool needsPrefetch=matchingRoute.PrefetchId>=0;
        string reason=Compatibility(streamPath,sourceArchive,needsPrefetch,trackNo);
        if(reason!=null)throw new InvalidDataException("Dieses Ziel wird noch nicht unterstuetzt: "+reason);
        byte[] original=File.ReadAllBytes(streamPath);int targetRate=I32(original,StreamInfo(original)+4);
        report(UiLanguage.T("MP3/WAV wird mit ","Reading MP3/WAV at ")+targetRate+UiLanguage.T(" Hz eingelesen ..."," Hz ...")); var channels=Decode(input,targetRate);
        int inputSamples=channels[0].Length,targetCodec=original[StreamInfo(original)];int targetChannels=original[StreamInfo(original)+2];bool mono=targetChannels==1,layered=targetChannels>2,replaceAll=trackNo==-2,rhythm=HasRhythmInfo(soundData,track);
        int loopStart=0,streamInfo=StreamInfo(original);
        if(layered){CheckLayered(original);CheckLayeredRoute(Path.Combine(soundData,"BgmData.bfsar"),track);}
        string volumeReport;channels=ApplyVolume(channels,targetRate,streamPath,options,out volumeReport);
        if(volumeReport!=null)report(volumeReport);
        bool customLoop=!layered&&loop&&region!=null;
        if(layered||(rhythm&&!customLoop)){channels=FitFall(channels,I32(original,streamInfo+12));loop=original[streamInfo+1]!=0;loopStart=I32(original,streamInfo+8);}
        if(layered)report(replaceAll?UiLanguage.T("Mehrstamm-Musik: Hauptspur wird ersetzt; vier Originalstämme werden stummgeschaltet ...","Layered music: replacing the main track and muting four original stems ..."):UiLanguage.T("Mehrspur-Musik: Spielspur ","Layered music: replacing game track ")+trackNo+UiLanguage.T(" wird ersetzt; alle anderen bleiben erhalten ...","; all other tracks are preserved ..."));
        else if(rhythm&&!customLoop)report(UiLanguage.T("Rhythmusdaten erkannt: Originallänge und Originalschleife bleiben erhalten ...","Rhythm data detected: preserving original duration and loop ..."));
        else if(trackNo!=0)throw new InvalidDataException("Eine Stereodatei besitzt keine weitere Spielspur.");
        string loopReport=null;
        if(customLoop){
            int blockSamples=I32(original,streamInfo+24);
            channels=ApplyLoopRegion(channels,region,targetRate,blockSamples,out loopStart);
            loopReport=UiLanguage.T("Eigener Loop: ","Custom loop: ")+region.Describe()+UiLanguage.T(" (im Stream ab Sample "," (stream loop start sample ")+loopStart+UiLanguage.T(", blockausgerichtet)",", block aligned)");
            report(loopReport+" ...");
        }
        report(UiLanguage.T("Musik wird ins Odyssey-Format umgewandelt ...","Converting music to the Odyssey format ..."));
        short[][] encodedChannels=channels;
        if(mono){
            var one=new short[channels[0].Length];
            for(int i=0;i<one.Length;i++)one[i]=(short)(((int)channels[0][i]+channels[1][i])/2);
            encodedChannels=new[]{one};
        }
        var format=new Pcm16FormatBuilder(encodedChannels,targetRate).WithLoop(loop,loopStart,encodedChannels[0].Length).WithTracks(AudioTrack.GetDefaultTrackList(encodedChannels.Length)).Build();
        var config=new BxstmConfiguration { Endianness=Endianness.LittleEndian,Version=targetCodec==1?new NwVersion(0,3):new NwVersion(0,4),LoopPointAlignment=1,Codec=targetCodec==1?NwCodec.Pcm16Bit:NwCodec.GcAdpcm };
        byte[] encoded=new BCFstmWriter(NwTarget.Cafe).GetFile(format,config);
        byte[] stream;
        if(targetCodec==1)stream=RetailPcm(original,encoded);
        else if(layered&&replaceAll){
            stream=SpliceFall(original,encoded,0);
            var silence=new[]{new short[channels[0].Length],new short[channels[0].Length]};
            var silenceFormat=new Pcm16FormatBuilder(silence,targetRate).WithLoop(loop,loopStart,silence[0].Length).WithTracks(AudioTrack.GetDefaultTrackList(2)).Build();
            byte[] silentEncoded=new BCFstmWriter(NwTarget.Cafe).GetFile(silenceFormat,config);
            for(int t=1;t<targetChannels/2;t++)stream=SpliceFall(stream,silentEncoded,t);
        }else if(layered)stream=SpliceFall(original,encoded,trackNo);
        else stream=RetailStream(original,encoded);
        byte[] archive=null,bfsar=null;
        if(needsPrefetch){
            report(UiLanguage.T("Musik-Prefetch wird angepasst ...","Updating music prefetch ..."));
            try{archive=PatchArchive(sourceArchive,original,stream);}
            catch(InvalidDataException){bfsar=PatchBfsarPrefetch(File.ReadAllBytes(Path.Combine(soundData,"BgmData.bfsar")),matchingRoute.PrefetchId,original,stream);report("Prefetch liegt eingebettet in BgmData.bfsar ...");}
        }else report("Dieses Spielziel verwendet laut BgmData.bfsar kein Prefetch ...");
        report(UiLanguage.T("Audio wird zur Kontrolle wieder dekodiert ...","Decoding audio again for verification ..."));
        var decoded=new BCFstmReader().Read(stream).GetFormat<Pcm16Format>();
        if(decoded.ChannelCount!=targetChannels||decoded.SampleRate!=targetRate||decoded.SampleCount!=encodedChannels[0].Length)
            throw new InvalidDataException("Audio-Kontrolle fehlgeschlagen.");
        if(layered&&!replaceAll){
            var preserved=new BCFstmReader().Read(original).GetFormat<Pcm16Format>();
            for(int c=0;c<targetChannels;c++)if((c<trackNo*2||c>trackNo*2+1)&&!decoded.Channels[c].SequenceEqual(preserved.Channels[c]))
                throw new InvalidDataException("Mehrspur-Kontrolle fehlgeschlagen: Eine andere Spielspur wurde verändert.");
        }
        if(layered&&replaceAll)for(int c=2;c<targetChannels;c++)if(decoded.Channels[c].Any(sample=>sample!=0))throw new InvalidDataException("Mehrstamm-Kontrolle fehlgeschlagen: Eine stummzuschaltende Spur enthält noch Audio.");
        double signal=0,error=0;
        for(int c=0;c<encodedChannels.Length;c++)for(int i=0;i<encodedChannels[c].Length;i++) {double x=encodedChannels[c][i],e=x-decoded.Channels[layered?(replaceAll?c:trackNo*2+c):c][i];signal+=x*x;error+=e*e;}
        double snr=error==0?100:10*Math.Log10(Math.Max(signal,1)/error);
        if(signal>0 && snr<15)throw new InvalidDataException("Die Audioqualitaet der Konvertierung ist unerwartet niedrig.");
        bool forSwitch=outputTarget==ModOutputTarget.NintendoSwitch;
        string destination=Path.Combine(outputRoot,(forSwitch?"Odyssey-Music-Switch-":"Odyssey-Music-")+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
        string romfs=forSwitch?Path.Combine(destination,"atmosphere","contents","0100000000010000","romfs","SoundData"):Path.Combine(destination,"Odyssey-Music","romfs","SoundData");
        Directory.CreateDirectory(Path.Combine(romfs,"stream"));
        File.WriteAllBytes(Path.Combine(romfs,"stream",track),stream);
        if(archive!=null)File.WriteAllBytes(Path.Combine(romfs,"BgmResourceStdPrefetch.aras"),archive);
        if(bfsar!=null){if(archive!=null)throw new InvalidDataException("Mehrere Prefetch-Ausgaben sind nicht erlaubt.");File.WriteAllBytes(Path.Combine(romfs,"BgmData.bfsar"),bfsar);}
        File.WriteAllText(Path.Combine(destination,UiLanguage.T("PRUEFBERICHT.txt","VERIFICATION.txt")),UiLanguage.T(
            "Odyssey Music\r\nZiel: "+track+"\r\nMP3/WAV wirklich dekodiert und als "+(targetCodec==1?"PCM16":"DSP-ADPCM")+" wieder dekodiert.\r\n",
            "Odyssey Music\r\nTarget: "+track+"\r\nMP3/WAV was decoded and verified after encoding as "+(targetCodec==1?"PCM16":"DSP-ADPCM")+".\r\n")+
            "Samples: "+decoded.SampleCount+UiLanguage.T("\r\nSekunden: ","\r\nSeconds: ")+(decoded.SampleCount/(double)targetRate).ToString("F3")+
            UiLanguage.T("\r\nKanaele: ","\r\nChannels: ")+decoded.ChannelCount+"\r\nSample rate: "+targetRate+"\r\nSNR: "+snr.ToString("F2")+" dB\r\n"+
            (layered||(rhythm&&!customLoop)?(replaceAll?UiLanguage.T("Mehrstamm: Hauptspur (Kanaele 0/1) ersetzt; alle vier weiteren Stereo-Staemme stummgeschaltet. ","Layered: main track (channels 0/1) replaced; all four additional stereo stems muted. "):layered?UiLanguage.T("Mehrspur: Spielspur ","Layered: game track ")+trackNo+UiLanguage.T(" (Kanaele "," (channels ")+(trackNo*2)+"/"+(trackNo*2+1)+UiLanguage.T(") ersetzt; alle anderen Kanaele unveraendert. ",") replaced; all other channels unchanged. "):UiLanguage.T("Rhythmus-Titel: ","Rhythm track: "))+UiLanguage.T("Originallaenge sowie Loop-/Regionendaten bleiben erhalten.\r\nEingabedauer: ","Original duration and loop/region data are preserved.\r\nInput duration: ")+(inputSamples/(double)targetRate).ToString("F3")+" s; "+(inputSamples>channels[0].Length?UiLanguage.T("auf Originallaenge gekuerzt","shortened to original duration"):inputSamples<channels[0].Length?UiLanguage.T("bis Originallaenge wiederholt","repeated to original duration"):UiLanguage.T("Laenge unveraendert","duration unchanged"))+UiLanguage.T(".\r\nOriginal-Loopstart: ",".\r\nOriginal loop start: ")+(loopStart/(double)targetRate).ToString("F3")+" s.\r\n":"")+
            (bfsar!=null?UiLanguage.T("Prefetch: eingebetteter Eintrag in BgmData.bfsar eindeutig zugeordnet und ersetzt.\r\n","Prefetch: embedded BgmData.bfsar entry was mapped unambiguously and replaced.\r\n"):needsPrefetch?UiLanguage.T("Prefetch: Original-INFO eindeutig zugeordnet; erster Audiobereich ersetzt.\r\n","Prefetch: original INFO mapped unambiguously; first audio area replaced.\r\n"):UiLanguage.T("Prefetch: laut BgmData.bfsar fuer dieses Ziel nicht vorhanden; kein Archiv ausgegeben.\r\n","Prefetch: not present for this target according to BgmData.bfsar; no archive was written.\r\n"))+
            (loopReport!=null?loopReport+"\r\n":"")+(volumeReport!=null?volumeReport+"\r\n":"")+
            UiLanguage.T("Nicht im Spiel getestet.\r\n","Not tested in the game.\r\n"),Encoding.UTF8);
        File.WriteAllText(Path.Combine(destination,"INSTALLATION.txt"),forSwitch?UiLanguage.T(
            "Konsole vollständig ausschalten. Den enthaltenen Ordner atmosphere auf die Wurzel der SD-Karte kopieren und Ordner zusammenführen.\r\nDie Mod liegt danach unter atmosphere/contents/0100000000010000/romfs/SoundData.\r\nAndere Musik-Mods für Super Mario Odyssey deaktivieren. Danach die Konsole über Atmosphère starten.\r\nZum Entfernen nur die von dieser Mod hinzugefügten Dateien beziehungsweise den Titelordner nach vorheriger Sicherung löschen.\r\n",
            "Fully power off the console. Copy the included atmosphere folder to the root of the SD card and merge the folders.\r\nThe mod will then be located at atmosphere/contents/0100000000010000/romfs/SoundData.\r\nDisable other music mods for Super Mario Odyssey, then start the console through Atmosphère.\r\nTo remove it, delete only the files added by this mod or the title folder after making a backup.\r\n"):UiLanguage.T(
            "Spiel beenden. Rechtsklick auf Super Mario Odyssey im Emulator > Mod-Verzeichnis oeffnen.\r\nDen Ordner Odyssey-Music (enthaelt romfs) dort hinein kopieren und aktivieren.\r\nAndere Mods fuer dasselbe Stueck oder BgmResourceStdPrefetch.aras deaktivieren.\r\nBei Problemen diese Mod deaktivieren. Originaldump bleibt unveraendert.\r\n",
            "Close the game. Right-click Super Mario Odyssey in the emulator > open the mod directory.\r\nCopy the included Odyssey-Music folder (it contains romfs) there and enable it.\r\nDisable other mods for the same track or BgmResourceStdPrefetch.aras.\r\nIf you encounter problems, disable this mod. Your original dump remains unchanged.\r\n"),Encoding.UTF8);
        if(createZip)ZipFile.CreateFromDirectory(destination,destination+".zip");
        return destination;
    }
}

public class LegacyHutlandWindow : Form {
    TextBox music=new TextBox(),dump=new TextBox(); Button build=new Button(); Label status=new Label();
    CheckBox loop=new CheckBox(); string result;
    public LegacyHutlandWindow() {
        Text="Hutland-Musik – MP3 direkt einbauen"; ClientSize=new Size(710,385);Font=new Font("Segoe UI",10);StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
        Label title=new Label {Text="Deine Musik im Hutland",Font=new Font("Segoe UI",20,FontStyle.Bold),Location=new Point(22,20),Size=new Size(660,45)};Controls.Add(title);
        Label intro=new Label {Text="Kein brstm_converter und kein FFmpeg erforderlich.",Location=new Point(24,73),Size=new Size(660,26)};Controls.Add(intro);
        AddField("1. Deine MP3- oder WAV-Datei",music,110,false);
        AddField("2. SoundData-Ordner aus deinem Odyssey-Dump",dump,180,true);
        string candidate=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Codex","SoundData");
        if(Directory.Exists(candidate))dump.Text=candidate;
        loop.Text="Musik wiederholen";loop.Checked=true;loop.Location=new Point(24,256);loop.Size=new Size(250,25);Controls.Add(loop);
        build.Text="Hutland-Mod erstellen";build.Location=new Point(24,304);build.Size=new Size(215,45);build.Click+=BuildClick;Controls.Add(build);
        status.Location=new Point(253,300);status.Size=new Size(430,65);status.Text="Bereit. Die fertige Mod muss noch im Spiel getestet werden.";Controls.Add(status);
    }
    void AddField(string text,TextBox box,int y,bool folder) {
        Controls.Add(new Label {Text=text,Location=new Point(24,y),Size=new Size(650,24)});
        box.Location=new Point(24,y+26);box.Size=new Size(550,28);Controls.Add(box);
        Button browse=new Button {Text="Waehlen ...",Location=new Point(585,y+24),Size=new Size(100,30)};Controls.Add(browse);
        browse.Click+=(sender,e)=>{
            if(folder){using(var d=new FolderBrowserDialog()){d.Description="SoundData-Ordner waehlen";if(d.ShowDialog(this)==DialogResult.OK)box.Text=d.SelectedPath;}}
            else {using(var d=new OpenFileDialog()){d.Filter="Musik (MP3, WAV)|*.mp3;*.wav";if(d.ShowDialog(this)==DialogResult.OK)box.Text=d.FileName;}}
        };
        box.AllowDrop=true;box.DragEnter+=(sender,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
        box.DragDrop+=(sender,e)=>{var paths=(string[])e.Data.GetData(DataFormats.FileDrop);if(paths.Length==1)box.Text=paths[0];};
    }
    async void BuildClick(object sender,EventArgs e) {
        if(!File.Exists(music.Text)){MessageBox.Show(this,"Bitte deine MP3 oder WAV auswaehlen.");return;}
        string input=music.Text,root=dump.Text;bool repeat=loop.Checked;build.Enabled=false;
        try {
            result=await Task.Run(()=>HutlandAudio.Build(input,root,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"My Mods"),repeat,
                s=>BeginInvoke((Action)(()=>status.Text=s))));
            status.Text="Fertig. Audio und Prefetch erstellt; bitte im Spiel testen.";
            MessageBox.Show(this,"Die Mod wurde erstellt. Kopiere den enthaltenen Ordner Hutland-Musik in das Mod-Verzeichnis des Emulators.","Fertig");
            System.Diagnostics.Process.Start("explorer.exe",'"'+result+'"');
        } catch(Exception ex){status.Text="Erstellen fehlgeschlagen.";MessageBox.Show(this,ex.Message,"Fehler");}
        finally {build.Enabled=true;}
    }
}
public static class Program {
    [STAThread] public static int Main(string[] args) {
        try {
            if(args.Length==4&&args[0]=="--pack-patch") {Console.WriteLine(PatchPackage.Create(args[1],args[2],args[3]));return 0;}
            if(args.Length==5&&args[0]=="--apply-patch") {Console.WriteLine(PatchPackage.Apply(args[1],args[2],args[3],args[4]=="switch"?ModOutputTarget.NintendoSwitch:ModOutputTarget.Emulator));return 0;}
            if(args.Length>=7&&args.Length<=9&&args[0]=="--build-loop") {
                var inv=System.Globalization.CultureInfo.InvariantCulture;
                var options=new MusicOptions {Loop=args[5]=="-"?null:new LoopRegion(double.Parse(args[5],inv),double.Parse(args[6],inv)),MatchLoudness=args.Length>=8&&args[7]=="match",GainDb=args.Length==9?double.Parse(args[8],inv):0};
                Console.WriteLine(HutlandAudio.Build(args[1],args[2],args[3],true,s=>Console.WriteLine(s),args[4],0,ModOutputTarget.Emulator,options));return 0;
            }
            if(args.Length>=5&&args.Length<=6&&args[0]=="--build-patch") {Console.WriteLine(HutlandAudio.Build(args[1],args[2],args[3],true,s=>Console.WriteLine(s),args[4],args.Length==6?int.Parse(args[5]):0,ModOutputTarget.ShareablePatch));return 0;}
            if(args.Length>=4&&args.Length<=6&&args[0]=="--build") {
                string r=HutlandAudio.Build(args[1],args[2],args[3],true,s=>Console.WriteLine(s),args.Length>=5?args[4]:HutlandAudio.Track,args.Length==6?int.Parse(args[5]):0);
                Console.WriteLine(r);return 0;
            }
            if(args.Length>=5&&args[0]=="--batch") {
                var catalog=MusicCatalog.Scan(args[1]).Where(t=>t.Reason==null).OrderBy(t=>t.Number).ToList();var inputs=args.Skip(4).ToList();var rng=new Random(12345);
                var items=BatchMusic.Assign(inputs,catalog.Where(t=>!t.Hidden).ToList(),args[3]=="random",rng);
                items=BatchMusic.AddHidden(items,inputs,catalog.Where(t=>t.Hidden).ToList(),args[3]=="random",rng);
                HutlandAudio.BuildBatch(items,args[1],args[2],true,s=>Console.WriteLine(s));return 0;
            }
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==3&&args[0]=="--preview") {
                using(var form=new MusicWindow(args[1],true))form.TestAndRender(args[2]);return 0;
            }
            if(args.Length==7&&args[0]=="--preview-loop") {
                var inv=System.Globalization.CultureInfo.InvariantCulture;int rate=HutlandAudio.TargetRate(args[2],args[3]);
                using(var editor=new LoopEditor(HutlandAudio.Decode(args[1],rate),rate,Path.GetFileName(args[1]),new LoopRegion(double.Parse(args[5],inv),double.Parse(args[6],inv))))editor.RenderPreview(args[4]);return 0;
            }
            if(args.Length==3&&args[0]=="--preview-batch") {
                var available=MusicCatalog.Scan(GameMusicData.NormalizeRoot(args[1])).Where(t=>t.Reason==null);
                using(var form=new BatchWindow(GameMusicData.NormalizeRoot(args[1]),available))form.TestAndRender(args[2]);return 0;
            }
            if(args.Length==3&&args[0]=="--catalog") {
                File.WriteAllLines(args[2],MusicCatalog.Scan(args[1]).Select(t=>t.Name+"\t"+t.File+"\t"+(t.Reason??"OK")),Encoding.UTF8);return 0;
            }
            string root=MusicWindow.ChooseFolder(null);
            if(root==null)return 0;
            using(var form=new MusicWindow(root))Application.Run(form);return 0;
        }catch(Exception ex){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Fehler.txt"),ex.ToString());return 1;}
    }
}
