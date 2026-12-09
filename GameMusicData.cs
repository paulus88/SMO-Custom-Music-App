using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// Read-only readers for the user's own Yaz0/SARC/MSBT music-name resource.
public static class GameMusicData {
    static void Check(byte[] b,int p,int n) {if(p<0||n<0||p>b.Length-n)throw new InvalidDataException("Beschädigte Musikliste.");}
    static int U16(byte[] b,int p){Check(b,p,2);return BitConverter.ToUInt16(b,p);}
    static int U32(byte[] b,int p){Check(b,p,4);int n=BitConverter.ToInt32(b,p);if(n<0)throw new InvalidDataException("Ungültiger Datenoffset.");return n;}
    static uint UInt32(byte[] b,int p){Check(b,p,4);return BitConverter.ToUInt32(b,p);}
    static byte[] Slice(byte[] b,int p,int n){Check(b,p,n);byte[] r=new byte[n];Buffer.BlockCopy(b,p,r,0,n);return r;}
    static string Tag(byte[] b,int p,int n){Check(b,p,n);return Encoding.ASCII.GetString(b,p,n);}
    static byte[] Unpack(byte[] b) {
        if(Tag(b,0,4)!="Yaz0")return b;
        Check(b,0,16);long size=((long)b[4]<<24)|((long)b[5]<<16)|((long)b[6]<<8)|b[7];
        if(size>64*1024*1024)throw new InvalidDataException("Nachrichtenarchiv zu groß.");
        byte[] r=new byte[(int)size];int p=16,q=0;
        while(q<r.Length){Check(b,p,1);int flags=b[p++];
            for(int bit=7;bit>=0&&q<r.Length;bit--){
                if((flags&(1<<bit))!=0){Check(b,p,1);r[q++]=b[p++];}
                else {Check(b,p,2);int a=b[p++],c=b[p++],dist=((a&15)<<8|c)+1,n=a>>4;
                    if(n==0){Check(b,p,1);n=b[p++]+18;}else n+=2;
                    if(dist>q||n>r.Length-q)throw new InvalidDataException("Beschädigtes Yaz0-Archiv.");
                    for(int i=0;i<n;i++){r[q]=r[q-dist];q++;}
                }
            }
        }return r;
    }
    static byte[] Member(byte[] source,string wanted) {
        byte[] b=Unpack(source);
        if(Tag(b,0,4)!="SARC"||U16(b,6)!=0xfeff)throw new InvalidDataException("Unbekanntes Nachrichtenarchiv.");
        int sf=U16(b,4),count=U16(b,sf+6),strings=sf+12+16*count+8,data=U32(b,12);
        for(int i=0;i<count;i++){
            int p=sf+12+16*i,n=strings+(U32(b,p+4)&0xffffff)*4;Check(b,n,1);
            int end=Array.IndexOf(b,(byte)0,n);if(end<0)throw new InvalidDataException("Dateiname ohne Ende.");
            if(Encoding.UTF8.GetString(b,n,end-n)==wanted){int a=U32(b,p+8),z=U32(b,p+12);return Slice(b,data+a,z-a);}
        }throw new InvalidDataException("CollectBgmList.msbt fehlt im Nachrichtenarchiv.");
    }
    public static bool HasArchiveMember(string archivePath,string wanted) {
        try {Member(File.ReadAllBytes(archivePath),wanted);return true;}
        catch(InvalidDataException ex) {if(ex.Message=="CollectBgmList.msbt fehlt im Nachrichtenarchiv.")return false;throw;}
    }
    public static string NormalizeRoot(string path) {
        if(Directory.Exists(Path.Combine(path,"SoundData")))return Path.Combine(path,"SoundData");
        if(Directory.Exists(Path.Combine(path,"romfs","SoundData")))return Path.Combine(path,"romfs","SoundData");
        return path;
    }
    public static string Messages(string root) {return Messages(root,UiLanguage.English);}
    public static string Messages(string root,bool english) {
        return Path.Combine(Directory.GetParent(Path.GetFullPath(root)).FullName,"LocalizedData",english?"USen":"EUde","MessageData","SystemMessage.szs");
    }
    public static List<MusicTrack> Names(string root) {return Names(root,UiLanguage.English);}
    public static List<MusicTrack> Names(string root,bool english) {
        byte[] b=Member(File.ReadAllBytes(Messages(root,english)),"CollectBgmList.msbt");
        if(Tag(b,0,8)!="MsgStdBn"||U16(b,8)!=0xfeff||b[12]!=1)throw new InvalidDataException("Unbekanntes Musiktextformat.");
        int lbl=-1,txt=-1,txtEnd=-1;
        for(int p=32;p+16<=b.Length;){int n=U32(b,p+4);Check(b,p+16,n);string tag=Tag(b,p,4);
            if(tag=="LBL1")lbl=p+16;if(tag=="TXT2"){txt=p+16;txtEnd=txt+n;}
            p=(p+16+n+15)&~15;
        }
        if(lbl<0||txt<0)throw new InvalidDataException("Musiknamen fehlen.");
        var labels=new Dictionary<int,string>();int groups=U32(b,lbl);Check(b,lbl+4,checked(groups*8));
        for(int i=0;i<groups;i++){int n=U32(b,lbl+4+i*8),q=lbl+U32(b,lbl+8+i*8);
            for(int j=0;j<n;j++){Check(b,q,1);int size=b[q++];Check(b,q,size);string label=Encoding.UTF8.GetString(b,q,size);q+=size;labels.Add(U32(b,q),label);q+=4;}
        }
        int count=U32(b,txt);if(count<1||count>1000)throw new InvalidDataException("Ungültige Musiklistenlänge.");Check(b,txt+4,count*4);
        var result=new List<MusicTrack>();
        for(int i=0;i<count;i++){
            int a=txt+U32(b,txt+4+i*4),z=i+1<count?txt+U32(b,txt+8+i*4):txtEnd;Check(b,a,z-a);
            int end=a;while(end+1<z&&U16(b,end)!=0)end+=2;
            string key;if(!labels.TryGetValue(i,out key))throw new InvalidDataException("Musikkennung fehlt.");
            string name=Encoding.Unicode.GetString(b,a,end-a);
            if(name.Any(c=>char.IsControl(c)))throw new InvalidDataException("Unbekannte Steuerzeichen im Musiknamen.");
            result.Add(new MusicTrack {Number=i+1,Key=key,Name=name});
        }return result;
    }
    public static Dictionary<string,GameRoute> Routes(string root) {
        byte[] b=File.ReadAllBytes(Path.Combine(root,"BgmData.bfsar"));
        if(Tag(b,0,4)!="FSAR"||U16(b,4)!=0xfeff)throw new InvalidDataException("Unbekanntes BgmData.bfsar-Format.");
        int strg=-1,info=-1;
        int sections=U16(b,16);Check(b,20,checked(sections*12));
        for(int i=0;i<sections;i++){int p=20+i*12,kind=U16(b,p),at=U32(b,p+4),size=U32(b,p+8);Check(b,at,size);if(kind==0x2000)strg=at;if(kind==0x2001)info=at;}
        if(strg<0||info<0)throw new InvalidDataException("BFSAR-Text- oder Infoblock fehlt.");
        int strings=strg+8+U32(b,strg+12),sounds=info+8+U32(b,info+12),files=info+8+U32(b,info+60);
        int stringCount=U32(b,strings),soundCount=U32(b,sounds),fileCount=U32(b,files);
        Check(b,strings+4,checked(stringCount*12));Check(b,sounds+4,checked(soundCount*8));Check(b,files+4,checked(fileCount*8));
        var names=new string[stringCount];
        for(int i=0;i<stringCount;i++){int e=strings+4+i*12,p=strings+U32(b,e+4),n=U32(b,e+8);Check(b,p,n);if(n<1||b[p+n-1]!=0)throw new InvalidDataException("BFSAR-Text ohne Ende.");names[i]=Encoding.UTF8.GetString(b,p,n-1);}
        var result=new Dictionary<string,GameRoute>(StringComparer.Ordinal);
        for(int i=0;i<soundCount;i++){
            int p=sounds+U32(b,sounds+8+i*8);Check(b,p,28);
            if(U16(b,p+12)!=0x2201||(UInt32(b,p+20)&1)==0)continue;
            int nameIndex=U32(b,p+24);if(nameIndex>=names.Length)throw new InvalidDataException("BFSAR-Namensindex ungueltig.");
            int fid=U32(b,p);if(fid>=fileCount)throw new InvalidDataException("BFSAR-Dateiindex ungueltig.");
            int f=files+U32(b,files+8+fid*8);Check(b,f,8);if(U16(b,f)!=0x220d)continue;
            int fp=f+U32(b,f+4);Check(b,fp,1);int end=Array.IndexOf(b,(byte)0,fp);if(end<0)throw new InvalidDataException("BFSAR-Dateiname ohne Ende.");
            string file=Encoding.UTF8.GetString(b,fp,end-fp).Replace('/','\\');
            if(!file.StartsWith("stream\\",StringComparison.Ordinal)||file.Contains("..")||Path.GetFileName(file)!=file.Substring(7))continue;
            int si=p+U32(b,p+16);Check(b,si,36);int table=si+U32(b,si+8),trackCount=U32(b,table);Check(b,table+4,checked(trackCount*8));
            var trackChannels=new List<int[]>();
            for(int j=0;j<trackCount;j++){int t=table+U32(b,table+8+j*8);Check(b,t,12);int ct=t+U32(b,t+8),n=U32(b,ct);Check(b,ct+4,n);var channels=new int[n];for(int k=0;k<n;k++)channels[k]=b[ct+4+k];trackChannels.Add(channels);}
            Check(b,si+32,4);var route=new GameRoute {Name=names[nameIndex],File=file,Channels=U16(b,si+2),PrefetchId=BitConverter.ToInt32(b,si+32),Tracks=trackChannels.ToArray()};
            if(result.ContainsKey(route.Name))throw new InvalidDataException("Doppelte BFSAR-Musikkennung: "+route.Name);result.Add(route.Name,route);
        }return result;
    }
}
public class GameRoute {public string Name,File;public int Channels,PrefetchId;public int[][] Tracks;}
public class MusicTrack {public int Number,TrackNo; public string Key,File,Name,Reason,Notice; public bool Hidden,Layered; public override string ToString(){return Number.ToString("00")+"  "+Name;} }
public static class MusicCatalog {
    static readonly Dictionary<string,string> ExtraNames=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
        {"RsBgmBeforeGK","Vor dem finalen Bowser-Kampf"},
        {"RsBgmBossHaikai_A","Broodal-Boss: zusätzliche Phase"},
        {"RsBgmCityCafe01Radio","New Donk City: Café (Radio)"},
        {"RsBgmCityScenario03JpRadio","NDC-Festival japanisch (Radio)"},
        {"RsBgmDemoKoopaAppear_Ingame0598","Zwischensequenz: Bowser erscheint"},
        {"RsBgmDemoKoopaLv2Start","Zwischensequenz: Bowser-Kampf beginnt"},
        {"RsBgmDemoMeetCapFirstA","Zwischensequenz: Erste Begegnung mit Cappy"},
        {"RsBgmDesertTown","Brutzelebene: Siedlung (Umgebung)"},
        {"RsBgmE3Title","Titelmusik (E3-Version 1)"},
        {"RsBgmE3Title2","Titelmusik (E3-Version 2)"},
        {"RsBgmEndRockJpRadio","Jump Up, Super Star! japanisch (Radio)"},
        {"RsBgmJgBossHaikaiAppear","Jingle: Broodal-Boss erscheint"},
        {"RsBgmJgTitle","Jingle: Titel"},
        {"RsBgmRaceHurry","Rennen: Endspurt"},
        {"RsBgmRaceResult","Rennen: Ergebnis"},
        {"RsBgmRaidWorld","Dunkle Seite: Prüfungsgebiet"},
        {"RsBgmSea01BallSlope","Blubberstrand: Kugelstrecke"},
        {"RsBgmSea01beach","Blubberstrand: Strandradio"},
        {"RsBgmSeSkyGKZone","Wolkenland: Bowser-Zone"},
        {"RsBgmShop01","Shop-Musik 1"}, {"RsBgmShop01Radio_tmp","Shop-Musik 1 (Radio, Alternative)"},
        {"RsBgmShop01Radio","Shop-Musik 1 (Radio)"}, {"RsBgmShop02","Shop-Musik 2"},
        {"RsBgmShop02Radio","Shop-Musik 2 (Radio)"}, {"RsBgmShop03","Shop-Musik 3"},
        {"RsBgmShop03Radio","Shop-Musik 3 (Radio)"}, {"RsBgmShop04","Shop-Musik 4"},
        {"RsBgmShop04Radio","Shop-Musik 4 (Radio)"}, {"RsBgmSnow","Schlottertal: Außenbereich"},
        {"RsBgmSnowTownJingle","Schlottertal: Stadt-Jingle"}, {"RsBgmStaffRoll","Abspann"},
        {"StmRsBgmBossDragon","Boss: Drache (Mehrspur)"},
        {"StmRsBgmCityScenario02","New Donk City: Szenario 2 (Mehrspur)"},
        {"StmRsBgmCityScenario03","NDC-Festival (Mehrspur)"},
        {"StmRsBgmCityScenario03Special","NDC-Festival 8-Bit (Mehrspur)"},
        {"StmRsBgmCitySession","New Donk City: Band (Mehrspur)"},
        {"StmRsBgmDesertMainParade","Brutzelebene: Parade (Mehrspur)"},
        {"StmRsBgmMoonParade","Mondland: Parade (Mehrspur)"},
        {"StmRsBgmSea01","Blubberstrand: Hauptthema (Mehrspur)"}
    };
    static readonly Dictionary<string,string> ExtraNamesEn=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
        {"RsBgmBeforeGK","Before the final Bowser battle"},{"RsBgmBossHaikai_A","Broodal boss: additional phase"},{"RsBgmCityCafe01Radio","New Donk City: Café (Radio)"},{"RsBgmCityScenario03JpRadio","NDC Festival Japanese (Radio)"},
        {"RsBgmDemoKoopaAppear_Ingame0598","Cutscene: Bowser appears"},{"RsBgmDemoKoopaLv2Start","Cutscene: Bowser battle begins"},{"RsBgmDemoMeetCapFirstA","Cutscene: First meeting with Cappy"},{"RsBgmDesertTown","Sand Kingdom: Town ambience"},
        {"RsBgmE3Title","Title music (E3 version 1)"},{"RsBgmE3Title2","Title music (E3 version 2)"},{"RsBgmEndRockJpRadio","Jump Up, Super Star! Japanese (Radio)"},{"RsBgmJgBossHaikaiAppear","Jingle: Broodal boss appears"},{"RsBgmJgTitle","Jingle: Title"},
        {"RsBgmRaceHurry","Race: Final stretch"},{"RsBgmRaceResult","Race: Result"},{"RsBgmRaidWorld","Dark Side: Trial area"},{"RsBgmSea01BallSlope","Seaside Kingdom: Ball course"},{"RsBgmSea01beach","Seaside Kingdom: Beach radio"},{"RsBgmSeSkyGKZone","Cloud Kingdom: Bowser zone"},
        {"RsBgmShop01","Shop music 1"},{"RsBgmShop01Radio_tmp","Shop music 1 (Radio, alternate)"},{"RsBgmShop01Radio","Shop music 1 (Radio)"},{"RsBgmShop02","Shop music 2"},{"RsBgmShop02Radio","Shop music 2 (Radio)"},{"RsBgmShop03","Shop music 3"},{"RsBgmShop03Radio","Shop music 3 (Radio)"},{"RsBgmShop04","Shop music 4"},{"RsBgmShop04Radio","Shop music 4 (Radio)"},
        {"RsBgmSnow","Snow Kingdom: Outdoors"},{"RsBgmSnowTownJingle","Snow Kingdom: Town jingle"},{"RsBgmStaffRoll","Staff roll"},{"StmRsBgmBossDragon","Boss: Dragon (layered)"},{"StmRsBgmCityScenario02","New Donk City: Scenario 2 (layered)"},{"StmRsBgmCityScenario03","NDC Festival (layered)"},{"StmRsBgmCityScenario03Special","NDC Festival 8-Bit (layered)"},{"StmRsBgmCitySession","New Donk City: Band (layered)"},{"StmRsBgmDesertMainParade","Sand Kingdom: Parade (layered)"},{"StmRsBgmMoonParade","Moon Kingdom: Parade (layered)"},{"StmRsBgmSea01","Seaside Kingdom: Main theme (layered)"}
    };
    static string BaseName(string file) {
        int dot=file.IndexOf('.');return dot<0?file:file.Substring(0,dot);
    }
    static string FriendlyExtra(string file,bool english) {
        string id=BaseName(file),name;
        if((english?ExtraNamesEn:ExtraNames).TryGetValue(id,out name))return (english?"Randomizer extra: ":"Randomizer-Zusatz: ")+name;
        var snow=Regex.Match(id,"^RsBgmSnowEnv(\\d+)$");
        if(snow.Success)return (english?"Randomizer extra: Snow Kingdom ambience ":"Randomizer-Zusatz: Schlottertal-Umgebung ")+int.Parse(snow.Groups[1].Value);
        var desert=Regex.Match(id,"^StmDesertWorld_(\\d+)$");
        if(desert.Success)return (english?"Randomizer extra: Sand Kingdom music segment ":"Randomizer-Zusatz: Brutzelebene-Musiksegment ")+int.Parse(desert.Groups[1].Value);
        string readable=Regex.Replace(id,"^(Stm)?RsBgm|^Stm","");
        readable=Regex.Replace(readable,"([a-z0-9])([A-Z])","$1 $2").Replace('_',' ');
        return (english?"Randomizer extra: ":"Randomizer-Zusatz: ")+readable;
    }
    static int VariantTrack(string suffix) {
        // Verified against BgmDataBase.szs/BgmSituationInfoList.byml from the selected RomFS.
        if(suffix=="In2DArea"||suffix=="CollectBgmGiantWanderBoss8Bit")return 1;
        if(suffix=="InWater"||suffix=="TankZone")return 2;
        if(suffix=="BossForestBattle3rd"||suffix=="BossGolemBattle3rd")return 3;
        if(suffix=="CollectBgmGiantWanderBoss")return 0;
        if(suffix=="CollectBgmWorldMap"||suffix=="MuteOffPaulineVocal")return -2; // replace every coupled stereo stem
        return -1;
    }
    public static List<MusicTrack> Scan(string root) {return Scan(root,UiLanguage.English);}
    public static List<MusicTrack> Scan(string root,bool english) {
        var rows=GameMusicData.Names(root,english);rows.Add(new MusicTrack {Number=rows.Count+1,Key="StmRsBgmTitle",Name=english?"Title Screen (additional)":"Startbildschirm (zusätzlich)"});string stream=Path.Combine(root,"stream");
        byte[] archive=File.ReadAllBytes(Path.Combine(root,"BgmResourceStdPrefetch.aras"));
        var routes=GameMusicData.Routes(root);
        foreach(var row in rows){
            string id=row.Key.Split('@')[0];
            GameRoute route;
            if(routes.TryGetValue(id,out route))row.File=Path.GetFileName(route.File);
            int marker=row.Key.IndexOf('@');
            if(marker>=0){row.TrackNo=VariantTrack(row.Key.Substring(marker+1));if(row.TrackNo==-1){row.Reason=english?"This linked game situation cannot be replaced safely yet.":"Diese gekoppelte Spielsituation kann noch nicht sicher ersetzt werden.";continue;}}
            if(route==null||!File.Exists(Path.Combine(root,route.File))){row.Reason=english?"No unambiguous BFSAR mapping to an existing audio file.":"Keine eindeutige BFSAR-Zuordnung zu einer vorhandenen Audiodatei.";continue;}
            if(route.Tracks==null||(row.TrackNo==-2?!route.Tracks.Select((t,i)=>t.Length==2&&t[0]==i*2&&t[1]==i*2+1).All(ok=>ok):row.TrackNo>=route.Tracks.Length||route.Tracks[row.TrackNo].Length!=2)){row.Reason=english?"The detected track layout is missing from the BFSAR mapping.":"Die ermittelte Spuraufteilung fehlt in der BFSAR-Zuordnung.";continue;}
            string target=Path.Combine(root,route.File);
            row.Reason=HutlandAudio.Compatibility(target,archive,route.PrefetchId>=0,row.TrackNo);
            if(row.Reason==null&&route.Channels>2){row.Notice=HutlandAudio.LayeredNotice(target,row.TrackNo);row.Layered=true;}
            else if(row.Reason==null&&GameMusicData.HasArchiveMember(Path.Combine(root,"BgmRhythmInfo.szs"),id+".byml"))row.Notice=HutlandAudio.RhythmNotice(target);
        }
        // The in-game music list covers only part of Odyssey's BFSAR streams.
        // The randomizer can select additional stream-backed BGM entries. Add one
        // safe target per previously uncovered file, while leaving silence/dummy
        // assets untouched. Multi-channel targets replace every stem so any BGM
        // situation routed to that file hears the custom song.
        var covered=new HashSet<string>(rows.Where(r=>r.Reason==null&&!string.IsNullOrEmpty(r.File)).Select(r=>r.File),StringComparer.OrdinalIgnoreCase);
        var skipped=new HashSet<string>(new[]{"DummyBlank.dspadpcm.bfstm","Silent_4s.dspadpcm.bfstm"},StringComparer.OrdinalIgnoreCase);
        foreach(var group in routes.Values.GroupBy(r=>Path.GetFileName(r.File),StringComparer.OrdinalIgnoreCase).OrderBy(g=>g.Key,StringComparer.OrdinalIgnoreCase)){
            string file=group.Key;if(covered.Contains(file)||skipped.Contains(file)||!File.Exists(Path.Combine(stream,file)))continue;
            var route=group.First();bool equivalent=group.All(r=>r.PrefetchId==route.PrefetchId&&r.Channels==route.Channels&&r.Tracks.Length==route.Tracks.Length&&r.Tracks.Select((t,i)=>t.SequenceEqual(route.Tracks[i])).All(same=>same));
            var extra=new MusicTrack {Number=rows.Count+1,Key=route.Name,File=file,Name=FriendlyExtra(file,english),TrackNo=route.Channels>2?-2:0,Hidden=true};
            if(!equivalent)extra.Reason=english?"The file has conflicting BFSAR mappings.":"Die Datei besitzt widersprüchliche BFSAR-Zuordnungen.";
            else if(route.Tracks==null||route.Tracks.Length<1)extra.Reason=english?"The BFSAR mapping does not contain a game track.":"Die BFSAR-Zuordnung enthält keine Spielspur.";
            else extra.Reason=HutlandAudio.Compatibility(Path.Combine(stream,file),archive,route.PrefetchId>=0,extra.TrackNo);
            if(extra.Reason==null){
                if(route.Channels>2){extra.Notice=HutlandAudio.LayeredNotice(Path.Combine(stream,file),-2);extra.Layered=true;}
                else if(GameMusicData.HasArchiveMember(Path.Combine(root,"BgmRhythmInfo.szs"),route.Name+".byml"))extra.Notice=HutlandAudio.RhythmNotice(Path.Combine(stream,file));
                covered.Add(file);
            }
            rows.Add(extra);
        }
        return rows;
    }
}
