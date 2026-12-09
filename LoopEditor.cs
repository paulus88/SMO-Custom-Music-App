using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;
using NAudio.Wave;

// Loop points chosen by the user, in seconds of the decoded input.
public class LoopRegion {
    public double Start,End;
    public LoopRegion(double start,double end){Start=start;End=end;}
    public static string Time(double seconds){
        if(seconds<0)seconds=0;int minutes=(int)(seconds/60);double rest=seconds-minutes*60;
        return minutes+":"+rest.ToString("00.000",System.Globalization.CultureInfo.InvariantCulture);
    }
    public string Describe(){return Time(Start)+" – "+Time(End);}
}

public static partial class HutlandAudio {
    public static int TargetRate(string soundData,string track){
        byte[] original=File.ReadAllBytes(Path.Combine(soundData,"stream",track));
        return I32(original,StreamInfo(original)+4);
    }
    // Cuts the song at the loop end and moves the loop start forward to the next stream block,
    // like Nintendo's own tools do: the samples skipped at the start are appended after the end,
    // so the music the player hears is unchanged and the game can jump straight to a block.
    public static short[][] ApplyLoopRegion(short[][] channels,LoopRegion region,int rate,int blockSamples,out int loopStart){
        int length=channels[0].Length;
        int end=(int)Math.Round(region.End*rate),start=(int)Math.Round(region.Start*rate);
        if(end>length)end=length;
        if(start<0)start=0;
        if(blockSamples<=0)throw new InvalidDataException("Ungültige Blockgröße im Original.");
        if(end-start<rate)throw new InvalidDataException(UiLanguage.T("Der Loop muss mindestens eine Sekunde lang sein.","The loop must be at least one second long."));
        int aligned=(start+blockSamples-1)/blockSamples*blockSamples,shift=aligned-start,loopLength=end-start;
        var result=new short[channels.Length][];
        for(int c=0;c<channels.Length;c++){
            result[c]=new short[end+shift];
            Array.Copy(channels[c],0,result[c],0,end);
            for(int i=0;i<shift;i++)result[c][end+i]=channels[c][start+i%loopLength];
        }
        loopStart=aligned;
        return result;
    }
}

// Plays the decoded song and jumps from the loop end back to the loop start, as the game does.
public class LoopPlayer:ISampleProvider {
    readonly short[][] channels;readonly WaveFormat format;
    volatile int position;public volatile int LoopStart,LoopEnd;public bool StopAtEnd;
    public LoopPlayer(short[][] channels,int rate){this.channels=channels;format=WaveFormat.CreateIeeeFloatWaveFormat(rate,2);LoopEnd=channels[0].Length;}
    public WaveFormat WaveFormat{get{return format;}}
    public int Position{get{return position;}set{position=Math.Max(0,Math.Min(channels[0].Length-1,value));}}
    public int Read(float[] buffer,int offset,int count){
        int frames=count/2,p=position,length=channels[0].Length;
        for(int i=0;i<frames;i++){
            int end=LoopEnd,start=LoopStart;
            if(p>=end&&end>start)p=start;
            if(p>=length){if(StopAtEnd){position=p;return i*2;}buffer[offset+2*i]=0;buffer[offset+2*i+1]=0;continue;}
            buffer[offset+2*i]=channels[0][p]/32768f;buffer[offset+2*i+1]=channels[1][p]/32768f;p++;
        }
        position=p;return frames*2;
    }
}

public class WaveView:Control {
    public enum Mode{Overview,Start,Seam}
    public Mode ViewMode;public short[][] Samples;public int Rate=48000;
    public Func<int> GetStart,GetEnd,GetPlayhead;public Action<int> SetStart,SetEnd,SetPlayhead;
    public double ZoomSeconds=1.5;
    float[] peaksMin,peaksMax;const int PeakCount=4096;
    int dragging;// 0 none, 1 start, 2 end, 3 playhead
    int frozenCenter=-1;
    public static readonly Color StartColor=Color.FromArgb(46,140,87),EndColor=Color.FromArgb(196,64,64),WaveColor=Color.FromArgb(90,90,84),LoopColor=Color.FromArgb(36,108,168);
    public WaveView(){DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);BackColor=Color.White;Cursor=Cursors.Hand;}
    public void Load(short[][] samples,int rate){
        Samples=samples;Rate=rate;int n=samples[0].Length;peaksMin=new float[PeakCount];peaksMax=new float[PeakCount];
        for(int b=0;b<PeakCount;b++){
            int a=(int)((long)n*b/PeakCount),z=(int)((long)n*(b+1)/PeakCount);float lo=0,hi=0;
            int step=Math.Max(1,(z-a)/2000);
            for(int i=a;i<z;i+=step){float v=(samples[0][i]+samples[1][i])/65536f;if(v<lo)lo=v;if(v>hi)hi=v;}
            peaksMin[b]=lo;peaksMax[b]=hi;
        }
        Invalidate();
    }
    int Length{get{return Samples==null?1:Samples[0].Length;}}
    int Window{get{return Math.Max(64,(int)(ZoomSeconds*Rate));}}
    int Center{get{
        if(frozenCenter>=0)return frozenCenter;
        return ViewMode==Mode.Start?GetStart():GetEnd();
    }}
    // Sample shown at pixel x in zoom views (view position, not the real sample for the seam).
    int ViewSample(float x){return Center-Window/2+(int)((double)x/Math.Max(1,Width)*Window);}
    float ViewX(int sample){return (float)((double)(sample-(Center-Window/2))/Window*Width);}
    int OverviewSample(float x){return (int)Math.Max(0,Math.Min(Length-1,(double)x/Math.Max(1,Width)*Length));}
    float OverviewX(int sample){return (float)((double)sample/Length*Width);}
    float Mono(int i){if(i<0||i>=Length)return 0;return (Samples[0][i]+Samples[1][i])/65536f;}
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;float mid=Height/2f,amp=Height/2f-6;
        using(var border=new Pen(Color.FromArgb(215,213,203)))g.DrawRectangle(border,0,0,Width-1,Height-1);
        if(Samples==null)return;
        int start=GetStart(),end=GetEnd(),play=GetPlayhead();
        if(ViewMode==Mode.Overview){
            using(var shade=new SolidBrush(Color.FromArgb(28,LoopColor)))g.FillRectangle(shade,OverviewX(start),0,OverviewX(end)-OverviewX(start),Height);
            for(int x=0;x<Width;x++){
                int a=(int)((long)x*PeakCount/Width),z=Math.Max(a+1,(int)((long)(x+1)*PeakCount/Width));float lo=0,hi=0;
                for(int b=a;b<z&&b<PeakCount;b++){if(peaksMin[b]<lo)lo=peaksMin[b];if(peaksMax[b]>hi)hi=peaksMax[b];}
                int sample=(int)((long)x*Length/Width);bool inLoop=sample>=start&&sample<end;
                using(var pen=new Pen(inLoop?LoopColor:WaveColor))g.DrawLine(pen,x,mid-hi*amp,x,mid-lo*amp+1);
            }
            Marker(g,OverviewX(start),StartColor,UiLanguage.T("Start","Start"));
            Marker(g,OverviewX(end),EndColor,UiLanguage.T("Ende","End"));
            using(var pen=new Pen(MusicStyle.Gold,2))g.DrawLine(pen,OverviewX(play),0,OverviewX(play),Height);
            return;
        }
        int center=Center,window=Window,first=center-window/2;
        bool seam=ViewMode==Mode.Seam;
        // Seam view: left of the loop end the song as heard before the jump, right of it the loop start that follows.
        for(int x=0;x<Width;x++){
            int a=first+(int)((long)x*window/Width),z=Math.Max(a+1,first+(int)((long)(x+1)*window/Width));
            float lo=1,hi=-1;Color color=WaveColor;
            for(int i=a;i<z;i++){
                int real=i;
                if(seam&&i>=end){real=start+(i-end);color=StartColor;}
                else if(seam){color=EndColor;}
                else color=i>=start?LoopColor:WaveColor;
                float v=Mono(real);if(v<lo)lo=v;if(v>hi)hi=v;
            }
            if(hi<lo){lo=0;hi=0;}
            using(var pen=new Pen(color))g.DrawLine(pen,x,mid-hi*amp,x,mid-lo*amp+1);
        }
        using(var axis=new Pen(Color.FromArgb(225,223,214)))g.DrawLine(axis,0,mid,Width,mid);
        float mx=ViewX(seam?end:start);
        Marker(g,mx,seam?EndColor:StartColor,seam?UiLanguage.T("Ende → Start","End → Start"):UiLanguage.T("Start","Start"));
        int shownPlay=play;
        if(seam&&play>=start&&play<start+window/2)shownPlay=end+(play-start);
        float px=ViewX(shownPlay);if(px>=0&&px<=Width)using(var pen=new Pen(MusicStyle.Gold,2))g.DrawLine(pen,px,0,px,Height);
        using(var font=new Font("Segoe UI",8))TextRenderer.DrawText(g,"±"+(ZoomSeconds/2).ToString("0.###")+" s · "+UiLanguage.T("Mausrad = Zoom","wheel = zoom"),font,new Point(6,Height-18),MusicStyle.Muted);
    }
    static void Marker(Graphics g,float x,Color color,string label){
        using(var pen=new Pen(color,2))g.DrawLine(pen,x,0,x,g.VisibleClipBounds.Height);
        using(var brush=new SolidBrush(color))g.FillPolygon(brush,new[]{new PointF(x-6,0),new PointF(x+6,0),new PointF(x,9)});
        using(var font=new Font("Segoe UI",8,FontStyle.Bold))TextRenderer.DrawText(g,label,font,new Point((int)x+5,9),color);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);Focus();if(Samples==null||e.Button!=MouseButtons.Left)return;
        if(ViewMode==Mode.Overview){
            float sx=OverviewX(GetStart()),ex=OverviewX(GetEnd());
            if(Math.Abs(e.X-sx)<=8&&Math.Abs(e.X-sx)<=Math.Abs(e.X-ex))dragging=1;
            else if(Math.Abs(e.X-ex)<=8)dragging=2;
            else {dragging=3;SetPlayhead(OverviewSample(e.X));}
        }else{
            frozenCenter=Center;dragging=ViewMode==Mode.Start?1:2;DragTo(e.X);
        }
        Capture=true;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);if(Samples==null)return;
        if(dragging==0){
            if(ViewMode==Mode.Overview){float sx=OverviewX(GetStart()),ex=OverviewX(GetEnd());Cursor=Math.Abs(e.X-sx)<=8||Math.Abs(e.X-ex)<=8?Cursors.SizeWE:Cursors.Hand;}
            else Cursor=Cursors.SizeWE;
            return;
        }
        DragTo(e.X);
    }
    void DragTo(int x){
        if(ViewMode==Mode.Overview){
            int s=OverviewSample(x);
            if(dragging==1)SetStart(s);else if(dragging==2)SetEnd(s);else if(dragging==3)SetPlayhead(s);
        }else{
            int s=ViewSample(x);
            if(dragging==1)SetStart(s);else SetEnd(s);
        }
    }
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=0;frozenCenter=-1;Capture=false;Invalidate();}
    protected override void OnMouseWheel(MouseEventArgs e){
        base.OnMouseWheel(e);if(ViewMode==Mode.Overview)return;
        ZoomSeconds=Math.Max(0.02,Math.Min(8,ZoomSeconds*(e.Delta>0?0.7:1/0.7)));Invalidate();
    }
}

public class LoopEditor:Form {
    readonly short[][] samples;readonly int rate;
    int loopStart,loopEnd;bool updating;
    readonly WaveView overview=new WaveView(),startView=new WaveView(),seamView=new WaveView();
    readonly NumericUpDown startBox=new NumericUpDown(),endBox=new NumericUpDown();
    readonly Button play=MusicStyle.Button("",true),seam=MusicStyle.Button(""),stop=MusicStyle.Button(""),whole=MusicStyle.Button(""),ok=MusicStyle.Button("",true),cancel=MusicStyle.Button(""),remove=MusicStyle.Button("");
    readonly Label info=new Label(),hint=new Label();
    readonly LoopPlayer player;WaveOutEvent output;readonly Timer timer=new Timer {Interval=40};
    public LoopRegion Result;

    public LoopEditor(short[][] channels,int rate,string name,LoopRegion current){
        samples=channels;this.rate=rate;player=new LoopPlayer(channels,rate);
        int length=channels[0].Length;
        loopStart=current==null?0:Clamp((int)Math.Round(current.Start*rate),0,length-rate);
        loopEnd=current==null?length:Clamp((int)Math.Round(current.End*rate),loopStart+rate,length);
        Text=UiLanguage.T("Loop-Editor – ","Loop editor – ")+name;ClientSize=new Size(1040,640);MinimumSize=new Size(1010,560);StartPosition=FormStartPosition.CenterParent;
        Font=new Font("Segoe UI",10);BackColor=MusicStyle.Paper;ForeColor=MusicStyle.Ink;KeyPreview=true;
        var page=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(20,14,20,14),ColumnCount=2,RowCount=6};
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute,48));page.RowStyles.Add(new RowStyle(SizeType.Percent,45));page.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
        page.RowStyles.Add(new RowStyle(SizeType.Percent,55));page.RowStyles.Add(new RowStyle(SizeType.Absolute,48));page.RowStyles.Add(new RowStyle(SizeType.Absolute,52));Controls.Add(page);
        info.Dock=DockStyle.Fill;info.TextAlign=ContentAlignment.MiddleLeft;info.Font=new Font("Segoe UI",9);info.ForeColor=MusicStyle.Muted;page.Controls.Add(info,0,0);page.SetColumnSpan(info,2);
        foreach(var view in new[]{overview,startView,seamView}){
            view.Dock=DockStyle.Fill;view.Margin=new Padding(0,0,0,6);view.Load(channels,rate);
            view.GetStart=()=>loopStart;view.GetEnd=()=>loopEnd;view.GetPlayhead=()=>player.Position;
            view.SetStart=s=>ChangeStart(s);view.SetEnd=s=>ChangeEnd(s);view.SetPlayhead=s=>{player.Position=s;RefreshViews();};
        }
        overview.ViewMode=WaveView.Mode.Overview;startView.ViewMode=WaveView.Mode.Start;seamView.ViewMode=WaveView.Mode.Seam;
        page.Controls.Add(overview,0,1);page.SetColumnSpan(overview,2);
        var startCaption=new Label {Text=UiLanguage.T("LOOP-START  ·  hier springt das Spiel nach dem Ende hin","LOOP START  ·  where the game jumps back to"),Dock=DockStyle.Fill,ForeColor=WaveView.StartColor,Font=new Font("Segoe UI",8,FontStyle.Bold),TextAlign=ContentAlignment.BottomLeft};
        var seamCaption=new Label {Text=UiLanguage.T("NAHTSTELLE  ·  rot = Ende, grün = was danach vom Start kommt","SEAM  ·  red = end, green = what follows from the start"),Dock=DockStyle.Fill,ForeColor=WaveView.EndColor,Font=new Font("Segoe UI",8,FontStyle.Bold),TextAlign=ContentAlignment.BottomLeft};
        page.Controls.Add(startCaption,0,2);page.Controls.Add(seamCaption,1,2);
        startView.Margin=new Padding(0,0,8,6);seamView.Margin=new Padding(8,0,0,6);
        page.Controls.Add(startView,0,3);page.Controls.Add(seamView,1,3);
        var times=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};
        Field(times,UiLanguage.T("Start (s):","Start (s):"),startBox);Field(times,UiLanguage.T("Ende (s):","End (s):"),endBox);
        hint.AutoSize=true;hint.Margin=new Padding(14,12,0,0);hint.ForeColor=MusicStyle.Muted;hint.Font=new Font("Segoe UI",9);
        hint.Text=UiLanguage.T("Ziehen = Marker setzen · Klick in die Übersicht = Abspielposition · Leertaste = Play/Stopp","Drag = move marker · click overview = play position · Space = play/stop");
        times.Controls.Add(hint);page.Controls.Add(times,0,4);page.SetColumnSpan(times,2);
        var buttons=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};
        play.Text=UiLanguage.T("▶  Abspielen","▶  Play");seam.Text=UiLanguage.T("⟲  Übergang anhören","⟲  Hear the seam");stop.Text=UiLanguage.T("■  Stopp","■  Stop");whole.Text=UiLanguage.T("Ganzer Song","Whole song");remove.Text=UiLanguage.T("Kein eigener Loop","No custom loop");
        ok.Text=UiLanguage.T("Übernehmen","Apply");cancel.Text=UiLanguage.T("Abbrechen","Cancel");
        foreach(var b in new[]{play,seam,stop,whole,remove}){b.Width=b==seam?180:b==remove?150:b==stop?100:115;b.Margin=new Padding(0,6,8,0);buttons.Controls.Add(b);}
        var spacer=new Panel {Width=10,Height=1};buttons.Controls.Add(spacer);
        ok.Width=125;cancel.Width=110;ok.Margin=new Padding(0,6,10,0);cancel.Margin=new Padding(0,6,0,0);buttons.Controls.Add(ok);buttons.Controls.Add(cancel);
        page.Controls.Add(buttons,0,5);page.SetColumnSpan(buttons,2);
        buttons.SizeChanged+=(s,e)=>spacer.Width=Math.Max(4,buttons.ClientSize.Width-(115+180+100+115+150+5*8)-(125+110+10)-8);
        double total=length/(double)rate;
        foreach(var box in new[]{startBox,endBox}){box.DecimalPlaces=3;box.Increment=0.01m;box.Minimum=0;box.Maximum=(decimal)Math.Round(total,3);box.Width=100;}
        startBox.ValueChanged+=(s,e)=>{if(!updating)ChangeStart((int)Math.Round((double)startBox.Value*rate));};
        endBox.ValueChanged+=(s,e)=>{if(!updating)ChangeEnd((int)Math.Round((double)endBox.Value*rate));};
        play.Click+=(s,e)=>Play(player.Position>=loopEnd?loopStart:player.Position);
        seam.Click+=(s,e)=>Play(Math.Max(loopStart,loopEnd-3*rate));
        stop.Click+=(s,e)=>Stop();
        whole.Click+=(s,e)=>{loopStart=0;loopEnd=samples[0].Length;Sync();};
        ok.Click+=(s,e)=>{Result=new LoopRegion(loopStart/(double)rate,loopEnd/(double)rate);DialogResult=DialogResult.OK;};
        cancel.Click+=(s,e)=>{DialogResult=DialogResult.Cancel;};
        remove.Click+=(s,e)=>{Result=null;DialogResult=DialogResult.OK;};
        CancelButton=cancel;
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Space&&!(ActiveControl is NumericUpDown)){if(output!=null&&output.PlaybackState==PlaybackState.Playing)Stop();else Play(player.Position>=loopEnd?loopStart:player.Position);e.Handled=true;e.SuppressKeyPress=true;}};
        timer.Tick+=(s,e)=>RefreshViews();
        FormClosed+=(s,e)=>{Stop();timer.Dispose();};
        Sync();
    }
    static int Clamp(int v,int lo,int hi){return v<lo?lo:v>hi?hi:v;}
    static void Field(FlowLayoutPanel panel,string text,NumericUpDown box){
        panel.Controls.Add(new Label {Text=text,AutoSize=true,Margin=new Padding(0,12,6,0)});
        box.Margin=new Padding(0,8,18,0);panel.Controls.Add(box);
    }
    void ChangeStart(int s){loopStart=Clamp(s,0,loopEnd-rate);Sync();}
    void ChangeEnd(int s){loopEnd=Clamp(s,loopStart+rate,samples[0].Length);Sync();}
    void Sync(){
        player.LoopStart=loopStart;player.LoopEnd=loopEnd;
        updating=true;startBox.Value=Math.Min(startBox.Maximum,(decimal)Math.Round(loopStart/(double)rate,3));endBox.Value=Math.Min(endBox.Maximum,(decimal)Math.Round(loopEnd/(double)rate,3));updating=false;
        double total=samples[0].Length/(double)rate,loop=(loopEnd-loopStart)/(double)rate;
        info.Text=UiLanguage.T("Song: ","Song: ")+LoopRegion.Time(total)+"   ·   "+rate+" Hz   ·   "+UiLanguage.T("Loop: ","Loop: ")+LoopRegion.Time(loopStart/(double)rate)+" → "+LoopRegion.Time(loopEnd/(double)rate)+"  ("+LoopRegion.Time(loop)+")"+
            (loopEnd<samples[0].Length?UiLanguage.T("   ·   alles nach dem Ende wird abgeschnitten","   ·   everything after the end is cut"):"");
        RefreshViews();
    }
    // Used by the --preview-loop self test: renders the editor to a PNG without user input.
    public void RenderPreview(string path){
        ShowInTaskbar=false;Show();PerformLayout();Application.DoEvents();
        player.Position=Math.Max(loopStart,loopEnd-rate);RefreshViews();Application.DoEvents();
        using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));bitmap.Save(path,System.Drawing.Imaging.ImageFormat.Png);}
        Hide();
    }
    void RefreshViews(){overview.Invalidate();startView.Invalidate();seamView.Invalidate();}
    void Play(int from){
        try{
            if(output==null){output=new WaveOutEvent {DesiredLatency=120};output.Init(player);}
            player.Position=from;output.Play();timer.Start();
        }catch(Exception ex){MessageBox.Show(this,UiLanguage.T("Wiedergabe nicht möglich: ","Playback failed: ")+ex.Message);}
    }
    void Stop(){timer.Stop();if(output!=null){output.Stop();output.Dispose();output=null;}RefreshViews();}
}
