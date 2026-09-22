using System;
using System.IO;
using System.Text;

public static partial class HutlandAudio {
    public const string FallTrack="StmRsBgmFall.bfstm";
    // Four-channel family: BFSAR track 0 is channels 0/1; track 1 is channels 2/3.
    static void CheckLayered(byte[] b) {
        Magic(b,"FSTM");int s=StreamInfo(b);
        int channelCount=b[s+2];
        int sectionCount=U16(b,16),regionCount=b[s+3];
        if(I32(b,8)!=0x60100||(U16(b,6)!=64&&U16(b,6)!=96)||(sectionCount!=3&&sectionCount!=4)||b[s]!=2||b[s+1]>1||channelCount<4||channelCount>10||(channelCount&1)!=0||regionCount>32||I32(b,s+4)!=48000)
            throw new InvalidDataException("Unbekanntes Mehrspur-Format. Erwartet werden zwei bis fünf Stereo-Spuren in DSP-ADPCM.");
        if((regionCount==0)!=(sectionCount==3)||(regionCount==0?U16(b,6)!=64:U16(b,6)!=96))throw new InvalidDataException("Mehrspur-Regionstabelle und Dateiblöcke passen nicht zusammen.");
        int samples=I32(b,s+12),loop=I32(b,s+8),blocks=I32(b,s+16),last=I32(b,s+36);
        if(samples<96000||samples>48000*60*20||loop<0||loop>=samples||blocks<2||I32(b,s+20)!=8192||I32(b,s+24)!=14336||I32(b,s+40)!=4||I32(b,s+44)!=14336||last<1||last>8192)
            throw new InvalidDataException("Nicht unterstuetztes Vierkanal-Blocklayout.");
        if((long)(blocks-1)*14336+I32(b,s+32)!=samples)throw new InvalidDataException("Vierkanal-Samplezahl ungueltig.");
        if(DspPositions(b).Length!=channelCount)throw new InvalidDataException("Kanalbeschreibungen stimmen nicht.");
        int[] data=Block(b,0x4002),seek=Block(b,0x4001);
        int start=data[0]+8+I32(b,s+52);Check(b,start,checked((blocks-1)*8192*channelCount+last*channelCount));Check(b,seek[0]+8,checked(blocks*channelCount*4));
    }
    // The archive is read, not changed. Confirm track 0 -> channels 0/1 and track 1 -> 2/3.
    // Structure reference: https://nintendo-formats.com/libs/nw/bfsar.html
    static void CheckLayeredRoute(string path,string track) {
        byte[] b=File.ReadAllBytes(path);Magic(b,"FSAR");int strg=Block(b,0x2000)[0],info=Block(b,0x2001)[0];
        int strings=strg+8+I32(b,strg+12),sounds=info+8+I32(b,info+12),files=info+8+I32(b,info+60);int matches=0;
        Check(b,strings+4,checked(I32(b,strings)*12));Check(b,sounds+4,checked(I32(b,sounds)*8));
        for(int i=0;i<I32(b,sounds);i++){
            int p=sounds+I32(b,sounds+8+i*8);
            if(U16(b,p+12)!=0x2201||(I32(b,p+20)&1)==0)continue;
            int index=I32(b,p+24);if(index<0||index>=I32(b,strings))throw new InvalidDataException("BFSAR-Namensindex ungueltig.");
            int entry=strings+4+index*12,sp=strings+I32(b,entry+4),length=I32(b,entry+8);Check(b,sp,length);
            string name=Encoding.UTF8.GetString(b,sp,length-1);
            int fid=I32(b,p);if(fid<0||fid>=I32(b,files))throw new InvalidDataException("Fossilfaelle-Dateiindex ungueltig.");
            int f=files+I32(b,files+8+fid*8);if(U16(b,f)!=0x220d)throw new InvalidDataException("Externe Fossilfaelle-Datei erwartet.");
            int fp=f+I32(b,f+4);Check(b,fp,1);int end=Array.IndexOf(b,(byte)0,fp);if(end<fp)throw new InvalidDataException("BFSAR-Dateiname ungueltig.");
            string mapped=Encoding.UTF8.GetString(b,fp,end-fp);if(mapped!="stream/"+track)continue;matches++;
            int si=p+I32(b,p+16),table=si+I32(b,si+8);
            int channels=U16(b,si+2),trackCount=I32(b,table);
            if(channels<4||channels>10||(channels&1)!=0||trackCount!=channels/2||U16(b,si)!=(1<<trackCount)-1)throw new InvalidDataException("Mehrspur-Aufteilung unbekannt.");
            for(int j=0;j<trackCount;j++){
                int t=table+I32(b,table+8+j*8),ct=t+I32(b,t+8);
                if(I32(b,ct)!=2||b[ct+4]!=j*2||b[ct+5]!=j*2+1)throw new InvalidDataException("Abweichende Mehrspur-Kanalzuordnung.");
            }
        }
        if(matches!=1)throw new InvalidDataException("Vierkanal-Ressource nicht eindeutig im BFSAR gefunden.");
    }
    public static string LayeredNotice(string path) {return LayeredNotice(path,0);}
    public static string LayeredNotice(string path,int trackNo) {
        byte[] b=File.ReadAllBytes(path);CheckLayered(b);int s=StreamInfo(b);
        string loop=b[s+1]!=0?UiLanguage.T(" Originalschleife ab "," Original loop from ")+(I32(b,s+8)/48000.0).ToString("F2")+" s.":UiLanguage.T(" Das Original verwendet Regionensprünge statt einer normalen Schleife."," The original uses region jumps instead of a normal loop.");
        return UiLanguage.T("Originaldauer ","Original duration ")+(I32(b,s+12)/48000.0).ToString("F2")+UiLanguage.T(" s: längere MP3 gekürzt, kürzere wiederholt."," s: longer MP3 files are shortened and shorter ones are repeated.")+loop+(trackNo==-2?UiLanguage.T(" Die Hauptspur wird ersetzt; die vier gleichzeitig laufenden Originalstämme werden stummgeschaltet."," The main track is replaced; the four simultaneously playing original stems are muted."):UiLanguage.T(" Nur Spielspur "," Only game track ")+trackNo+UiLanguage.T(" wird ersetzt; alle anderen bleiben unverändert."," is replaced; all others remain unchanged."));
    }
    public static string RhythmNotice(string path) {
        byte[] b=File.ReadAllBytes(path);int s=StreamInfo(b);
        string loop=b[s+1]!=0?UiLanguage.T(" Originalschleife ab "," Original loop from ")+(I32(b,s+8)/(double)I32(b,s+4)).ToString("F2")+" s.":UiLanguage.T(" Das Original besitzt keine Schleife."," The original has no loop.");
        return UiLanguage.T("Rhythmus-abhängiger Titel: Originaldauer ","Rhythm-dependent track: original duration ")+(I32(b,s+12)/(double)I32(b,s+4)).ToString("F2")+UiLanguage.T(" s. Längere MP3 werden gekürzt, kürzere wiederholt."," s. Longer MP3 files are shortened and shorter ones are repeated.")+loop;
    }
    static short[][] FitFall(short[][] input,int length) {
        var result=new[]{new short[length],new short[length]};
        for(int c=0;c<2;c++)for(int p=0;p<length;){int n=Math.Min(input[c].Length,length-p);Array.Copy(input[c],0,result[c],p,n);p+=n;}
        return result;
    }
    static byte[] SpliceFall(byte[] original,byte[] encoded,int trackNo) {
        CheckLayered(original);int os=StreamInfo(original),es=StreamInfo(encoded),channelCount=original[os+2];
        int firstChannel=trackNo*2;if(trackNo<0||firstChannel+1>=channelCount)throw new InvalidDataException("Die ausgewählte Spielspur fehlt in der Mehrkanaldatei.");
        if(encoded[es]!=2||encoded[es+1]!=original[os+1]||encoded[es+2]!=2)throw new InvalidDataException("Fossilfaelle-Kodierung unpassend.");
        foreach(int offset in new[]{4,8,12,16,20,24,28,32,36,40,44})
            if(I32(original,os+offset)!=I32(encoded,es+offset))throw new InvalidDataException("Kodierte Block-/Schleifenwerte weichen vom Original ab: "+offset);
        byte[] result=(byte[])original.Clone();int[] oc=DspPositions(original),ec=DspPositions(encoded);
        for(int c=0;c<2;c++)Buffer.BlockCopy(encoded,ec[c],result,oc[firstChannel+c],46);
        int od=Block(original,0x4002)[0]+8+I32(original,os+52),ed=Block(encoded,0x4002)[0]+8+I32(encoded,es+52);
        int ok=Block(original,0x4001)[0]+8,ek=Block(encoded,0x4001)[0]+8,blocks=I32(original,os+16);
        for(int block=0;block<blocks;block++){
            int size=block==blocks-1?I32(original,os+36):8192;
            for(int c=0;c<2;c++){
                int src=ed+block*2*8192+c*size,dst=od+block*channelCount*8192+(firstChannel+c)*size;Check(encoded,src,size);Check(result,dst,size);
                Buffer.BlockCopy(encoded,src,result,dst,size);
                Buffer.BlockCopy(encoded,ek+block*8+c*4,result,ok+block*channelCount*4+(firstChannel+c)*4,4);
            }
        }
        // All other tracks plus global loop/region metadata remain original.
        return result;
    }
    static byte[] PatchBfsarPrefetch(byte[] bfsar,int fileId,byte[] originalStream,byte[] newStream) {
        Magic(bfsar,"FSAR");int info=Block(bfsar,0x2001)[0],fileBlock=Block(bfsar,0x2002)[0];
        int files=info+8+I32(bfsar,info+60),count=I32(bfsar,files);
        if(fileId<0||fileId>=count)throw new InvalidDataException("Eingebetteter Prefetch-Dateiindex ungueltig.");
        int entry=files+I32(bfsar,files+8+fileId*8);Check(bfsar,entry,8);
        if(U16(bfsar,entry)!=0x220c)throw new InvalidDataException("Prefetch ist weder im Standardarchiv noch intern gespeichert.");
        int inside=entry+I32(bfsar,entry+4);Check(bfsar,inside,12);
        if(U16(bfsar,inside)!=0x1f00)throw new InvalidDataException("Unbekannte interne Prefetch-Referenz.");
        int size=I32(bfsar,inside+8),position=fileBlock+8+I32(bfsar,inside+4);byte[] prefetch=Cut(bfsar,position,size);Magic(prefetch,"FSTP");
        int[] oi=Block(originalStream,0x4000),pi=Block(prefetch,0x4000);int os=StreamInfo(originalStream);
        if(oi[1]!=pi[1])throw new InvalidDataException("Eingebettete Prefetch-INFO-Groesse passt nicht.");
        for(int i=0;i<oi[1];i++){
            int absolute=oi[0]+i;if(absolute>=os+0x34&&absolute<os+0x38)continue;
            if(originalStream[absolute]!=prefetch[pi[0]+i])throw new InvalidDataException("Eingebetteter Prefetch passt nicht zur Zielmusik.");
        }
        byte[] updated=Prefetch(prefetch,newStream);if(updated.Length!=size)throw new InvalidDataException("Eingebetteter Prefetch darf seine Groesse nicht aendern.");
        byte[] result=(byte[])bfsar.Clone();Buffer.BlockCopy(updated,0,result,position,size);return result;
    }
}
