using System;
using System.IO;
using System.Collections.Generic;
using NAudio.Wave;
using VGAudio.Formats.Pcm16;
using VGAudio.Containers.NintendoWare;

// Everything the user can set for one song besides the target track.
public class MusicOptions {
    public LoopRegion Loop;            // null = default behaviour of the target
    public bool MatchLoudness;         // adjust the song to the loudness of the original track
    public double GainDb;              // extra fine adjustment on top
    public bool ChangesVolume{get{return MatchLoudness||Math.Abs(GainDb)>0.01;}}
    public MusicOptions Clone(){return new MusicOptions {Loop=Loop,MatchLoudness=MatchLoudness,GainDb=GainDb};}
}

// Integrated loudness after ITU-R BS.1770 / EBU R128 (K-weighting, 400 ms blocks, absolute and relative gate).
public static class Loudness {
    public const double Silent=-70;
    static readonly Dictionary<string,double> originals=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
    public static double Measure(short[][] channels,int rate){
        int count=Math.Min(2,channels.Length),length=channels[0].Length,step=Math.Max(1,rate/10);
        int segments=length/step;if(segments<4)return Silent;
        var energy=new double[segments];
        for(int c=0;c<count;c++){
            // Stage 1: high shelf, stage 2: high pass (coefficients for any sample rate).
            double f0=1681.974450955533,g=3.999843853973347,q=0.7071752369554196,k=Math.Tan(Math.PI*f0/rate);
            double vh=Math.Pow(10,g/20),vb=Math.Pow(vh,0.4996667741545416),a0=1+k/q+k*k;
            double b0=(vh+vb*k/q+k*k)/a0,b1=2*(k*k-vh)/a0,b2=(vh-vb*k/q+k*k)/a0,a1=2*(k*k-1)/a0,a2=(1-k/q+k*k)/a0;
            double f1=38.13547087602444,q1=0.5003270373238773,k1=Math.Tan(Math.PI*f1/rate),d=1+k1/q1+k1*k1;
            double c1=2*(k1*k1-1)/d,c2=(1-k1/q1+k1*k1)/d;
            double x1=0,x2=0,y1=0,y2=0,u1=0,u2=0,w1=0,w2=0;short[] s=channels[c];
            for(int seg=0;seg<segments;seg++){
                double sum=0;int end=(seg+1)*step;
                for(int i=seg*step;i<end;i++){
                    double x=s[i]/32768.0;
                    double y=b0*x+b1*x1+b2*x2-a1*y1-a2*y2;x2=x1;x1=x;y2=y1;y1=y;
                    double w=y-2*u1+u2-c1*w1-c2*w2;u2=u1;u1=y;w2=w1;w1=w;
                    sum+=w*w;
                }
                energy[seg]+=sum/step;
            }
        }
        // 400 ms blocks with 75 % overlap = 4 consecutive 100 ms segments.
        var blocks=new List<double>();
        for(int b=0;b+4<=segments;b++){double z=(energy[b]+energy[b+1]+energy[b+2]+energy[b+3])/4;if(-0.691+10*Math.Log10(z+1e-12)>Silent)blocks.Add(z);}
        if(blocks.Count==0)return Silent;
        double mean=0;foreach(double z in blocks)mean+=z;mean/=blocks.Count;
        double gate=-0.691+10*Math.Log10(mean)-10,sumGated=0;int n=0;
        foreach(double z in blocks)if(-0.691+10*Math.Log10(z)>gate){sumGated+=z;n++;}
        return n==0?Silent:-0.691+10*Math.Log10(sumGated/n);
    }
    public static double Original(string streamPath){
        lock(originals){double cached;if(originals.TryGetValue(streamPath,out cached))return cached;}
        var format=HutlandAudio.DecodeOriginal(streamPath);
        double value=Measure(format.Channels,format.SampleRate);
        lock(originals)originals[streamPath]=value;
        return value;
    }
    // Gain in dB that the song gets with these options, limited to a sensible range.
    public static double GainFor(MusicOptions options,double original,double song){
        double gain=options.GainDb;
        if(options.MatchLoudness&&original>Silent&&song>Silent)gain+=original-song;
        return Math.Max(-30,Math.Min(18,gain));
    }
    // Applies the gain with a soft limiter above -1.4 dBFS so louder settings never clip hard.
    public static short[][] Apply(short[][] channels,double gainDb){
        double factor=Math.Pow(10,gainDb/20),t=0.85;var result=new short[channels.Length][];
        for(int c=0;c<channels.Length;c++){
            short[] s=channels[c],r=new short[s.Length];
            for(int i=0;i<s.Length;i++){
                double x=s[i]/32768.0*factor,a=Math.Abs(x);
                if(a>t)x=Math.Sign(x)*(t+(1-t)*Math.Tanh((a-t)/(1-t)));
                r[i]=(short)Math.Max(-32768,Math.Min(32767,Math.Round(x*32767)));
            }
            result[c]=r;
        }
        return result;
    }
    public static string Format(double lufs){return lufs<=Silent?"–":lufs.ToString("0.0")+" LUFS";}
}

public static partial class HutlandAudio {
    public static Pcm16Format DecodeOriginal(string streamPath){
        return new BCFstmReader().Read(File.ReadAllBytes(streamPath)).GetFormat<Pcm16Format>();
    }
    // First stereo pair (or the mono channel twice) for listening.
    public static short[][] Stereo(Pcm16Format format){
        return format.ChannelCount>=2?new[]{format.Channels[0],format.Channels[1]}:new[]{format.Channels[0],format.Channels[0]};
    }
    // Volume step shared by the single and the batch build. Returns a line for the report, or null.
    static short[][] ApplyVolume(short[][] channels,int rate,string streamPath,MusicOptions options,out string volumeReport){
        volumeReport=null;
        if(options==null||!options.ChangesVolume)return channels;
        double original=options.MatchLoudness?Loudness.Original(streamPath):Loudness.Silent;
        double song=options.MatchLoudness?Loudness.Measure(channels,rate):Loudness.Silent;
        double gain=Loudness.GainFor(options,original,song);
        volumeReport=(options.MatchLoudness?UiLanguage.T("Lautheit Original: ","Original loudness: ")+Loudness.Format(original)+UiLanguage.T(", dein Song: ",", your song: ")+Loudness.Format(song)+". ":"")+
            UiLanguage.T("Lautstärke angepasst um ","Volume changed by ")+gain.ToString("+0.0;-0.0;0.0")+" dB"+(Math.Abs(options.GainDb)>0.01?UiLanguage.T(" (davon Feinregler "," (fine adjustment ")+options.GainDb.ToString("+0.0;-0.0")+" dB)":"")+".";
        return Math.Abs(gain)<0.01?channels:Loudness.Apply(channels,gain);
    }
}

// One shared player for every preview in the app: starting a new preview stops the previous one.
public static class PreviewPlayer {
    static WaveOutEvent output;static LoopPlayer current;
    public static event Action StateChanged;
    public static string Tag{get;private set;}
    public static bool Playing{get{return output!=null&&output.PlaybackState==PlaybackState.Playing;}}
    public static void Play(short[][] stereo,int rate,int loopStart,int loopEnd,string tag){
        Stop();
        current=new LoopPlayer(stereo,rate);
        if(loopEnd>loopStart){current.LoopStart=loopStart;current.LoopEnd=loopEnd;}else{current.LoopStart=stereo[0].Length;current.LoopEnd=stereo[0].Length;current.StopAtEnd=true;}
        output=new WaveOutEvent {DesiredLatency=150};output.Init(current);
        output.PlaybackStopped+=(s,e)=>{var handler=StateChanged;if(handler!=null)handler();};
        Tag=tag;output.Play();
        var changed=StateChanged;if(changed!=null)changed();
    }
    public static void Stop(){
        if(output!=null){var o=output;output=null;o.Stop();o.Dispose();}
        current=null;Tag=null;
        var changed=StateChanged;if(changed!=null)changed();
    }
}
