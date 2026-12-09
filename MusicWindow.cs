using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

public static class UiLanguage {
    static bool english=true;
    static string Settings {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Language.txt");}}
    static UiLanguage(){
        try{if(File.Exists(Settings))english=File.ReadAllText(Settings).Trim().Equals("en",StringComparison.OrdinalIgnoreCase);}
        catch{english=true;}
    }
    public static bool English {get{return english;}}
    public static string T(string german,string englishText){return english?englishText:german;}
    public static void Set(bool value,bool save=true){
        english=value;
        if(save)try{File.WriteAllText(Settings,english?"en":"de");}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public static void Toggle(){Set(!english);}
}

public enum ModOutputTarget { Emulator, NintendoSwitch, ShareablePatch }

public static class MusicStyle {
    public static readonly Color Paper=Color.FromArgb(246,245,239),Gold=Color.FromArgb(169,145,0),Ink=Color.FromArgb(57,57,54),Muted=Color.FromArgb(121,121,114),
        Line=Color.FromArgb(224,221,209),Soft=Color.FromArgb(240,238,229),Rhythm=Color.FromArgb(198,111,57),Layered=Color.FromArgb(52,106,152);
    public static Button Button(string text,bool primary=false) {
        return new PillButton {Text=text,Primary=primary,BackColor=primary?Gold:Color.White,ForeColor=primary?Color.White:Ink,Font=new Font("Segoe UI",10,FontStyle.Bold),Height=38};
    }
    public static GraphicsPath Round(RectangleF r,float radius){
        var path=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
        if(d<1){path.AddRectangle(r);return path;}
        path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);path.CloseFigure();
        return path;
    }
    public static Color Shade(Color c,double amount){
        Func<int,int> f=v=>(int)Math.Max(0,Math.Min(255,amount<0?v*(1+amount):v+(255-v)*amount));
        return Color.FromArgb(c.A,f(c.R),f(c.G),f(c.B));
    }
    // Small rounded label such as "RHYTHM" in the track list.
    public static int Badge(Graphics g,string text,Color color,int right,int centerY){
        using(var font=new Font("Segoe UI",7.5f,FontStyle.Bold)){
            Size size=TextRenderer.MeasureText(g,text,font,Size.Empty,TextFormatFlags.NoPadding);
            var r=new Rectangle(right-size.Width-14,centerY-10,size.Width+14,20);
            var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Round(r,10))using(var fill=new SolidBrush(Color.FromArgb(28,color)))g.FillPath(fill,path);
            g.SmoothingMode=old;
            TextRenderer.DrawText(g,text,font,r,color,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            return r.Width;
        }
    }
}

// Rounded button with hover and pressed states.
public class PillButton:Button {
    public bool Primary;bool hover,down;
    public PillButton(){
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
    }
    protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hover=false;down=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){down=true;Invalidate();}base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnEnabledChanged(EventArgs e){Invalidate();base.OnEnabledChanged(e);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        g.Clear(Parent!=null?Parent.BackColor:MusicStyle.Paper);
        Color fill=Enabled?BackColor:Color.FromArgb(233,231,222);
        if(Enabled&&down)fill=MusicStyle.Shade(fill,-0.14);else if(Enabled&&hover)fill=Primary?MusicStyle.Shade(fill,0.12):MusicStyle.Soft;
        var r=new RectangleF(0.5f,0.5f,Width-1.5f,Height-1.5f);
        using(var path=MusicStyle.Round(r,Math.Min(11,Height/2f))){
            using(var brush=new SolidBrush(fill))g.FillPath(brush,path);
            if(!Primary&&Enabled)using(var pen=new Pen(hover?MusicStyle.Gold:MusicStyle.Line))g.DrawPath(pen,path);
        }
        TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?ForeColor:Color.FromArgb(165,163,154),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
        if(Focused&&ShowFocusCues)using(var pen=new Pen(Color.FromArgb(120,MusicStyle.Gold)){DashStyle=DashStyle.Dot})using(var path=MusicStyle.Round(new RectangleF(3,3,Width-7,Height-7),8))g.DrawPath(pen,path);
    }
}

// White rounded card on the paper background; turns gold while a file is dragged over it.
public class CardPanel:Panel {
    bool highlight;
    public bool Highlight{get{return highlight;}set{if(highlight!=value){highlight=value;Invalidate();}}}
    public CardPanel(){DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw,true);BackColor=MusicStyle.Paper;Padding=new Padding(20,12,20,10);}
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var shadow=MusicStyle.Round(new RectangleF(1,3,Width-3,Height-4),16))using(var b=new SolidBrush(Color.FromArgb(14,0,0,0)))g.FillPath(b,shadow);
        using(var path=MusicStyle.Round(new RectangleF(0.5f,0.5f,Width-2,Height-4),16)){
            g.FillPath(Brushes.White,path);
            using(var pen=new Pen(highlight?MusicStyle.Gold:MusicStyle.Line,highlight?2:1))g.DrawPath(pen,path);
        }
    }
}

public class RecordView:Control {
    public MusicTrack Track;public float Angle;public bool Spinning;
    public RecordView(){DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw,true);BackColor=MusicStyle.Paper;}
    public static Color Accent(MusicTrack track){
        int n=track==null?1:track.Number;
        if(n>=2&&n<=4)return Color.FromArgb(60,141,115);
        if(n<=10&&n>=5)return Color.FromArgb(198,111,57);
        if(n>=11&&n<=13)return Color.FromArgb(63,119,74);
        if(n>=14&&n<=17)return Color.FromArgb(49,145,166);
        if(n>=21&&n<=28)return Color.FromArgb(52,106,152);
        if(n>=29&&n<=33)return Color.FromArgb(72,150,168);
        if(n>=34&&n<=36)return Color.FromArgb(189,81,81);
        if(n>=37&&n<=39)return Color.FromArgb(112,78,151);
        if(n>=40&&n<=48)return Color.FromArgb(94,90,152);
        return Color.FromArgb(122,69,203);
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        float size=Math.Min(Width-28,Height-28);if(size<40)return;
        float x=(Width-size)/2,y=(Height-size)/2;
        Color accent=Accent(Track);int n=Track==null?1:Track.Number;
        // The sleeve slides a little further out while the record plays.
        float slide=Spinning?size*.06f:0;
        var save=g.Save();g.TranslateTransform(x+size*.20f+slide,y+size*.03f);g.RotateTransform(7);
        using(var shadow=new SolidBrush(Color.FromArgb(30,0,0,0)))g.FillRectangle(shadow,5,6,size*.70f,size*.61f);
        g.FillRectangle(Brushes.White,0,0,size*.70f,size*.61f);
        using(var cover=new LinearGradientBrush(new RectangleF(7,7,size*.70f-14,size*.61f-14),accent,Color.FromArgb(27,32,49),100))g.FillRectangle(cover,7,7,size*.70f-14,size*.61f-14);
        using(var moon=new SolidBrush(Color.FromArgb(235,232,195)))g.FillEllipse(moon,size*.40f,size*.08f,size*.18f,size*.18f);
        using(var landscape=new SolidBrush(Color.FromArgb(35,38,48))){g.FillPolygon(landscape,new[]{new PointF(7,size*.50f),new PointF(size*.15f,size*.32f),new PointF(size*.27f,size*.45f),new PointF(size*.48f,size*.30f),new PointF(size*.70f-7,size*.48f),new PointF(size*.70f-7,size*.61f-7),new PointF(7,size*.61f-7)});}
        using(var font=new Font("Segoe UI",Math.Max(7,size*.026f),FontStyle.Bold))g.DrawString("ODYSSEY / MUSIC",font,Brushes.White,14,15);
        g.Restore(save);
        float d=size*.86f,dx=x-slide*.4f,dy=y+size*.15f,cx=dx+d/2,cy=dy+d/2;
        using(var shadow=new SolidBrush(Color.FromArgb(25,0,0,0)))g.FillEllipse(shadow,dx+5,dy+7,d,d);
        g.FillEllipse(Brushes.Black,dx,dy,d,d);
        using(var groove=new Pen(Color.FromArgb(34,34,37),1))for(float i=8;i<d*.31f;i+=4)g.DrawEllipse(groove,dx+i,dy+i,d-2*i,d-2*i);
        save=g.Save();g.TranslateTransform(cx,cy);g.RotateTransform(Angle);g.TranslateTransform(-cx,-cy);
        using(var gleam=new Pen(Color.FromArgb(50,115,115,120),2))g.DrawArc(gleam,dx+10,dy+10,d-20,d-20,210,58);
        using(var gleam=new Pen(Color.FromArgb(30,115,115,120),2))g.DrawArc(gleam,dx+22,dy+22,d-44,d-44,30,40);
        float label=d*.40f,lx=dx+(d-label)/2,ly=dy+(d-label)/2;
        using(var brush=new SolidBrush(accent))g.FillEllipse(brush,lx,ly,label,label);
        using(var font=new Font("Segoe UI",Math.Max(11,d*.041f),FontStyle.Bold))
        using(var format=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            g.DrawString(UiLanguage.T("MUSIK","MUSIC"),font,Brushes.White,new RectangleF(lx,ly+label*.17f,label,label*.27f),format);
            g.DrawString(n.ToString("00"),font,Brushes.White,new RectangleF(lx,ly+label*.56f,label,label*.27f),format);
        }
        g.Restore(save);
        using(var center=new SolidBrush(MusicStyle.Paper))g.FillEllipse(center,cx-4,cy-4,8,8);
    }
}

public class MusicWindow:Form {
    readonly TextBox music=new TextBox(),search=new TextBox();
    readonly ListBox tracks=new ListBox();
    readonly Label status=new Label(),folderLabel=new Label(),details=new Label(),selectionTitle=new Label(),count=new Label(),pageTitle=new Label(),searchCaption=new Label(),musicCaption=new Label(),outputCaption=new Label(),gainLabel=new Label(),nowPlaying=new Label();
    readonly Button build=MusicStyle.Button("Mod erstellen",true),change=MusicStyle.Button("Ordner ändern"),browse=MusicStyle.Button("MP3 wählen …"),batch=MusicStyle.Button("Stapelmodus …"),applyPatch=MusicStyle.Button("Patch anwenden …");
    readonly Button language=MusicStyle.Button("Deutsch ▼");readonly ContextMenuStrip languageMenu=new ContextMenuStrip();readonly ToolStripMenuItem germanLanguage=new ToolStripMenuItem(),englishLanguage=new ToolStripMenuItem();
    readonly Button playOriginal=MusicStyle.Button("▶  Original"),playSong=MusicStyle.Button("▶  Dein Song"),stopPlay=MusicStyle.Button("■");
    readonly ComboBox outputTarget=new ComboBox();
    readonly CheckBox loop=new CheckBox(),matchLoudness=new CheckBox {Checked=true};readonly TrackBar gain=new TrackBar();readonly RecordView record=new RecordView();readonly CardPanel card=new CardPanel();
    readonly Button loopEdit=MusicStyle.Button("Loop …");LoopRegion loopRegion;
    readonly Timer spin=new Timer {Interval=33};
    List<MusicTrack> catalog=new List<MusicTrack>();string root;bool busy,loadingPreview;readonly bool preview;
    // Decoded audio is kept for the last song and the last original, so repeated listening starts at once.
    string cachedSongKey;short[][] cachedSong;string cachedOriginalPath;VGAudio.Formats.Pcm16.Pcm16Format cachedOriginal;
    static string Settings {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SoundData-Path.txt");}}
    public static string ChooseFolder(IWin32Window owner) {
        string previous=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        try{if(File.Exists(Settings))previous=File.ReadAllText(Settings).Trim();}catch(IOException){}catch(UnauthorizedAccessException){}
        using(var dialog=new FolderBrowserDialog {Description=UiLanguage.T("RomFS oder dessen SoundData-Ordner wählen. Für die Originalnamen wird auch LocalizedData aus dem vollständigen Dump benötigt.","Select the RomFS or its SoundData folder. LocalizedData from the complete dump is also needed for the original names."),ShowNewFolderButton=false}){
            if(Directory.Exists(previous))dialog.SelectedPath=previous;
            while(dialog.ShowDialog(owner)==DialogResult.OK){string path=GameMusicData.NormalizeRoot(dialog.SelectedPath);
                if(!Directory.Exists(Path.Combine(path,"stream"))||!File.Exists(Path.Combine(path,"BgmResourceStdPrefetch.aras"))||!File.Exists(GameMusicData.Messages(path))){MessageBox.Show(owner,UiLanguage.T("Bitte den vollständigen RomFS-Dump wählen: SoundData und LocalizedData müssen vorhanden sein. Ein einzeln kopierter SoundData-Ordner reicht für die Originalnamen nicht aus.","Please select the complete RomFS dump: SoundData and LocalizedData must be present. A separately copied SoundData folder is not enough for the original names."));continue;}
                try{File.WriteAllText(Settings,path);}catch(Exception ex){MessageBox.Show(owner,UiLanguage.T("Pfad konnte nicht gespeichert werden; die App funktioniert trotzdem.\n","The path could not be saved; the app will still work.\n")+ex.Message);}return path;
            }
        }return null;
    }
    public MusicWindow(string soundData):this(soundData,false){}
    public MusicWindow(string soundData,bool renderOnly) {
        root=GameMusicData.NormalizeRoot(soundData);preview=renderOnly;
        Text="Odyssey Music • Music List";ClientSize=new Size(1140,850);MinimumSize=new Size(1040,800);StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Segoe UI",10);BackColor=MusicStyle.Paper;ForeColor=MusicStyle.Ink;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.Dpi;
        var page=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(26,16,26,14),ColumnCount=1,RowCount=3};
        page.RowStyles.Add(new RowStyle(SizeType.Absolute,86));page.RowStyles.Add(new RowStyle(SizeType.Percent,100));page.RowStyles.Add(new RowStyle(SizeType.Absolute,232));Controls.Add(page);
        // Header
        var header=new Panel {Dock=DockStyle.Fill};page.Controls.Add(header,0,0);
        pageTitle.ForeColor=MusicStyle.Gold;pageTitle.Font=new Font("Segoe UI",26);pageTitle.Dock=DockStyle.Top;pageTitle.Height=51;pageTitle.TextAlign=ContentAlignment.MiddleCenter;header.Controls.Add(pageTitle);
        var dots=new Label {Text="○   ○   ○   ●",ForeColor=MusicStyle.Gold,Dock=DockStyle.Bottom,Height=29,TextAlign=ContentAlignment.MiddleCenter};header.Controls.Add(dots);
        count.Text="… TITEL";count.TextAlign=ContentAlignment.MiddleRight;count.Font=new Font("Segoe UI",12,FontStyle.Bold);count.ForeColor=MusicStyle.Gold;pageTitle.Controls.Add(count);
        pageTitle.SizeChanged+=(s,e)=>count.SetBounds(Math.Max(0,pageTitle.ClientSize.Width-180),8,175,36);
        language.SetBounds(0,8,118,36);language.Anchor=AnchorStyles.Top|AnchorStyles.Left;pageTitle.Controls.Add(language);language.BringToFront();
        // Track list and record
        var main=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));page.Controls.Add(main,0,1);
        var left=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0,0,20,0)};left.RowStyles.Add(new RowStyle(SizeType.Absolute,40));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));main.Controls.Add(left,0,0);
        var searchRow=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,65));searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));searchRow.RowStyles.Add(new RowStyle(SizeType.Percent,100));left.Controls.Add(searchRow,0,0);
        searchCaption.Dock=DockStyle.Fill;searchCaption.TextAlign=ContentAlignment.MiddleLeft;searchCaption.ForeColor=MusicStyle.Muted;searchRow.Controls.Add(searchCaption,0,0);search.Dock=DockStyle.Fill;search.BorderStyle=BorderStyle.FixedSingle;search.Font=new Font("Segoe UI",11);search.Margin=new Padding(0,5,0,5);search.TextChanged+=(s,e)=>Filter();searchRow.Controls.Add(search,1,0);
        tracks.Dock=DockStyle.Fill;tracks.DrawMode=DrawMode.OwnerDrawFixed;tracks.ItemHeight=44;tracks.BorderStyle=BorderStyle.None;tracks.IntegralHeight=false;tracks.BackColor=MusicStyle.Paper;
        tracks.DrawItem+=DrawTrack;tracks.SelectedIndexChanged+=(s,e)=>SelectionChanged();left.Controls.Add(tracks,0,1);
        var right=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Margin=Padding.Empty};right.RowStyles.Add(new RowStyle(SizeType.Percent,100));right.RowStyles.Add(new RowStyle(SizeType.Absolute,46));right.RowStyles.Add(new RowStyle(SizeType.Absolute,78));right.RowStyles.Add(new RowStyle(SizeType.Absolute,46));main.Controls.Add(right,1,0);
        record.Dock=DockStyle.Fill;right.Controls.Add(record,0,0);
        selectionTitle.Dock=DockStyle.Fill;selectionTitle.Font=new Font("Segoe UI",15,FontStyle.Bold);selectionTitle.TextAlign=ContentAlignment.MiddleCenter;selectionTitle.AutoEllipsis=true;right.Controls.Add(selectionTitle,0,1);
        details.Dock=DockStyle.Fill;details.Font=new Font("Segoe UI",9);details.ForeColor=MusicStyle.Muted;details.TextAlign=ContentAlignment.TopCenter;right.Controls.Add(details,0,2);
        var listen=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=Padding.Empty};
        listen.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));listen.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));listen.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,46));listen.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));listen.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        playOriginal.Dock=DockStyle.Fill;playOriginal.Margin=new Padding(0,4,6,4);stopPlay.Dock=DockStyle.Fill;stopPlay.Margin=new Padding(0,4,0,4);
        nowPlaying.Dock=DockStyle.Fill;nowPlaying.TextAlign=ContentAlignment.MiddleLeft;nowPlaying.ForeColor=MusicStyle.Gold;nowPlaying.Font=new Font("Segoe UI",9,FontStyle.Bold);nowPlaying.AutoEllipsis=true;nowPlaying.Margin=new Padding(8,0,0,0);
        listen.Controls.Add(new Label(),0,0);listen.Controls.Add(playOriginal,1,0);listen.Controls.Add(stopPlay,2,0);listen.Controls.Add(nowPlaying,3,0);right.Controls.Add(listen,0,3);
        // "Your music" card
        card.Dock=DockStyle.Fill;card.Margin=new Padding(0,12,0,0);page.Controls.Add(card,0,2);
        var body=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,BackColor=Color.White,Margin=Padding.Empty};
        body.RowStyles.Add(new RowStyle(SizeType.Absolute,24));body.RowStyles.Add(new RowStyle(SizeType.Absolute,44));body.RowStyles.Add(new RowStyle(SizeType.Absolute,40));body.RowStyles.Add(new RowStyle(SizeType.Absolute,50));body.RowStyles.Add(new RowStyle(SizeType.Percent,100));card.Controls.Add(body);
        musicCaption.Dock=DockStyle.Fill;musicCaption.ForeColor=MusicStyle.Gold;musicCaption.Font=new Font("Segoe UI",8.5f,FontStyle.Bold);musicCaption.TextAlign=ContentAlignment.MiddleLeft;body.Controls.Add(musicCaption,0,0);
        var fileRow=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));fileRow.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.Controls.Add(fileRow,0,1);
        music.Dock=DockStyle.Fill;music.Font=new Font("Segoe UI",12);music.BorderStyle=BorderStyle.FixedSingle;music.Margin=new Padding(0,6,12,0);fileRow.Controls.Add(music,0,0);
        browse.Dock=DockStyle.Fill;browse.Margin=new Padding(0,3,10,3);fileRow.Controls.Add(browse,1,0);playSong.Dock=DockStyle.Fill;playSong.Margin=new Padding(0,3,0,3);fileRow.Controls.Add(playSong,2,0);
        var optionRow=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,Margin=Padding.Empty};body.Controls.Add(optionRow,0,2);
        loop.Text="Ganzen Song wiederholen";loop.Checked=true;loop.AutoSize=true;loop.Margin=new Padding(0,10,8,0);optionRow.Controls.Add(loop);
        loopEdit.Width=86;loopEdit.Height=32;loopEdit.Margin=new Padding(0,4,22,0);optionRow.Controls.Add(loopEdit);
        optionRow.Controls.Add(new Label {Width=1,Height=24,BackColor=MusicStyle.Line,Margin=new Padding(0,8,22,0)});
        matchLoudness.AutoSize=true;matchLoudness.Margin=new Padding(0,10,10,0);optionRow.Controls.Add(matchLoudness);
        gain.AutoSize=false;gain.Height=30;gain.Width=170;gain.Minimum=-24;gain.Maximum=24;gain.TickFrequency=4;gain.SmallChange=1;gain.LargeChange=4;gain.Value=0;gain.BackColor=Color.White;gain.Margin=new Padding(0,6,4,0);optionRow.Controls.Add(gain);
        gainLabel.AutoSize=true;gainLabel.Margin=new Padding(0,10,0,0);gainLabel.Font=new Font("Segoe UI",9,FontStyle.Bold);optionRow.Controls.Add(gainLabel);
        var actionRow=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,200));actionRow.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.Controls.Add(actionRow,0,3);
        var tools=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,Margin=Padding.Empty};actionRow.Controls.Add(tools,0,0);
        outputCaption.AutoSize=true;outputCaption.Margin=new Padding(0,14,6,0);tools.Controls.Add(outputCaption);
        outputTarget.DropDownStyle=ComboBoxStyle.DropDownList;outputTarget.Width=150;outputTarget.Margin=new Padding(0,10,14,0);tools.Controls.Add(outputTarget);
        foreach(var b in new[]{applyPatch,batch,change}){b.Width=148;b.Height=36;b.Margin=new Padding(0,6,8,0);tools.Controls.Add(b);}
        build.Dock=DockStyle.Fill;build.Margin=new Padding(0,5,0,3);build.Font=new Font("Segoe UI",11,FontStyle.Bold);build.Enabled=false;actionRow.Controls.Add(build,1,0);
        var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,60));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.Controls.Add(footer,0,4);
        folderLabel.AutoEllipsis=true;folderLabel.UseMnemonic=false;folderLabel.Dock=DockStyle.Fill;folderLabel.Padding=new Padding(0,4,0,0);folderLabel.ForeColor=MusicStyle.Muted;folderLabel.Font=new Font("Segoe UI",8);folderLabel.TextAlign=ContentAlignment.MiddleLeft;footer.Controls.Add(folderLabel,0,0);
        status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleRight;status.Font=new Font("Segoe UI",9);status.AutoEllipsis=true;footer.Controls.Add(status,1,0);
        folderLabel.Text="RomFS: "+Directory.GetParent(root).FullName;
        // Events
        browse.Click+=(s,e)=>{using(var d=new OpenFileDialog {Filter=UiLanguage.T("Musik (MP3, WAV)|*.mp3;*.wav","Music (MP3, WAV)|*.mp3;*.wav")})if(d.ShowDialog(this)==DialogResult.OK)music.Text=d.FileName;};
        foreach(Control target in new Control[]{music,card,body,fileRow,optionRow,actionRow,tools}){
            target.AllowDrop=true;
            target.DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effect=DragDropEffects.Copy;card.Highlight=true;}};
            target.DragLeave+=(s,e)=>card.Highlight=false;
            target.DragDrop+=(s,e)=>{card.Highlight=false;var paths=(string[])e.Data.GetData(DataFormats.FileDrop);if(paths.Length==1)music.Text=paths[0];};
        }
        music.TextChanged+=(s,e)=>{loopRegion=null;SelectionChanged();};loop.CheckedChanged+=(s,e)=>SelectionChanged();loopEdit.Click+=EditLoop;
        matchLoudness.CheckedChanged+=(s,e)=>UpdateGainLabel();gain.ValueChanged+=(s,e)=>UpdateGainLabel();
        playOriginal.Click+=PlayOriginal;playSong.Click+=PlaySong;stopPlay.Click+=(s,e)=>PreviewPlayer.Stop();
        PreviewPlayer.StateChanged+=PlayerChanged;spin.Tick+=(s,e)=>{record.Angle=(record.Angle+4)%360;record.Invalidate();};
        build.Click+=Build;applyPatch.Click+=ApplyPatch;batch.Click+=(s,e)=>{PreviewPlayer.Stop();using(var dialog=new BatchWindow(root,catalog.Where(t=>t.Reason==null),SelectedOutputTarget))dialog.ShowDialog(this);};change.Click+=async(s,e)=>{string selected=ChooseFolder(this);if(selected!=null){root=selected;await LoadTracks();}};
        languageMenu.ShowImageMargin=false;languageMenu.Items.Add(germanLanguage);languageMenu.Items.Add(englishLanguage);language.Click+=(s,e)=>{if(!busy)languageMenu.Show(language,new Point(0,language.Height));};germanLanguage.Click+=async(s,e)=>await ChangeLanguage(false);englishLanguage.Click+=async(s,e)=>await ChangeLanguage(true);
        ApplyLanguage();PlayerChanged();
        Shown+=async(s,e)=>{if(!preview)await LoadTracks();};
        FormClosing+=(s,e)=>{if(busy){e.Cancel=true;MessageBox.Show(this,UiLanguage.T("Bitte warten, bis die aktuelle Prüfung oder Umwandlung fertig ist.","Please wait until the current scan or conversion has finished."));}};
        FormClosed+=(s,e)=>{PreviewPlayer.StateChanged-=PlayerChanged;PreviewPlayer.Stop();spin.Dispose();};
    }
    ModOutputTarget SelectedOutputTarget {get{return outputTarget.SelectedIndex==2?ModOutputTarget.ShareablePatch:outputTarget.SelectedIndex==1?ModOutputTarget.NintendoSwitch:ModOutputTarget.Emulator;}}
    async Task ChangeLanguage(bool english){if(busy||UiLanguage.English==english)return;UiLanguage.Set(english);ApplyLanguage();search.Clear();await LoadTracks();}
    void ApplyLanguage(){
        Text=UiLanguage.T("Odyssey Music • Musikliste","Odyssey Music • Music List");pageTitle.Text=UiLanguage.T("Musikliste","Music List");searchCaption.Text=UiLanguage.T("Suche","Search");musicCaption.Text=UiLanguage.T("DEINE MUSIK   ·   MP3 oder WAV hier hineinziehen","YOUR MUSIC   ·   Drop an MP3 or WAV file here");
        build.Text=UiLanguage.T("Mod erstellen","Create mod");change.Text=UiLanguage.T("Ordner ändern","Change folder");browse.Text=UiLanguage.T("MP3 wählen …","Choose MP3 …");batch.Text=UiLanguage.T("Stapelmodus …","Batch mode …");language.Text=(UiLanguage.English?"English":"Deutsch")+"  ▼";germanLanguage.Text="Deutsch";englishLanguage.Text="English";germanLanguage.Checked=!UiLanguage.English;englishLanguage.Checked=UiLanguage.English;
        int selected=outputTarget.SelectedIndex<0?0:outputTarget.SelectedIndex;outputCaption.Text=UiLanguage.T("Ausgabe:","Output:");outputTarget.BeginUpdate();outputTarget.Items.Clear();outputTarget.Items.Add("Emulator");outputTarget.Items.Add("Nintendo Switch");outputTarget.Items.Add(UiLanguage.T("Patch zum Teilen","Shareable patch"));outputTarget.SelectedIndex=selected;outputTarget.EndUpdate();
        applyPatch.Text=UiLanguage.T("Patch anwenden …","Apply patch …");loopEdit.Text=UiLanguage.T("Loop …","Loop …");
        playOriginal.Text=UiLanguage.T("▶  Original","▶  Original");playSong.Text=UiLanguage.T("▶  Dein Song","▶  Your song");
        matchLoudness.Text=UiLanguage.T("Lautstärke ans Original anpassen","Match the original's loudness");
        UpdateGainLabel();PlayerChanged();record.Invalidate();Filter();
    }
    void UpdateGainLabel(){gainLabel.Text=(gain.Value>0?"+":gain.Value<0?"−":"±")+Math.Abs(gain.Value*0.5).ToString("0.0")+" dB";}
    MusicOptions CurrentOptions(MusicTrack t){
        return new MusicOptions {Loop=t!=null&&!t.Layered&&loop.Checked?loopRegion:null,MatchLoudness=matchLoudness.Checked,GainDb=gain.Value*0.5};
    }
    MusicTrack Selected {get{return tracks.SelectedItem as MusicTrack;}}
    void DrawTrack(object sender,DrawItemEventArgs e) {
        if(e.Index<0)return;var t=(MusicTrack)tracks.Items[e.Index];bool selected=(e.State&DrawItemState.Selected)!=0;var g=e.Graphics;
        using(var bg=new SolidBrush(MusicStyle.Paper))g.FillRectangle(bg,e.Bounds);
        if(selected){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=MusicStyle.Round(new RectangleF(e.Bounds.X+2,e.Bounds.Y+2,e.Bounds.Width-6,e.Bounds.Height-4),10))g.FillPath(Brushes.White,path);
            using(var accent=new SolidBrush(MusicStyle.Gold))g.FillRectangle(accent,e.Bounds.Left+2,e.Bounds.Top+10,4,e.Bounds.Height-20);
            g.SmoothingMode=SmoothingMode.Default;
        }
        var color=t.Reason==null?MusicStyle.Ink:MusicStyle.Muted;
        using(var number=new Font("Segoe UI",16,FontStyle.Bold))TextRenderer.DrawText(g,t.Number.ToString("00"),number,new Rectangle(e.Bounds.X+16,e.Bounds.Y,43,e.Bounds.Height),selected?MusicStyle.Gold:color,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        int right=e.Bounds.Right-14,mid=e.Bounds.Y+e.Bounds.Height/2;
        if(t.Reason!=null)right-=MusicStyle.Badge(g,UiLanguage.T("NICHT UNTERSTÜTZT","NOT SUPPORTED"),MusicStyle.Muted,right,mid)+6;
        else if(t.Layered)right-=MusicStyle.Badge(g,UiLanguage.T("MEHRSPUR","LAYERED"),MusicStyle.Layered,right,mid)+6;
        else if(t.Notice!=null)right-=MusicStyle.Badge(g,UiLanguage.T("RHYTHMUS","RHYTHM"),MusicStyle.Rhythm,right,mid)+6;
        if(PreviewPlayer.Playing&&PreviewPlayer.Tag=="original:"+t.Key)right-=MusicStyle.Badge(g,"♪",MusicStyle.Gold,right,mid)+6;
        using(var name=new Font("Segoe UI",13))TextRenderer.DrawText(g,t.Name,name,new Rectangle(e.Bounds.X+68,e.Bounds.Y,Math.Max(10,right-e.Bounds.X-76),e.Bounds.Height),color,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
    }
    void SelectionChanged() {
        var t=Selected;build.Enabled=!busy&&t!=null&&t.Reason==null;record.Track=t;record.Invalidate();
        selectionTitle.Text=t==null?UiLanguage.T("Musik auswählen","Select music"):t.Number.ToString("00")+"  "+t.Name;
        details.Text=t==null?UiLanguage.T("Originalreihenfolge aus deinem Spiel.\nEinträge mit – werden noch nicht unterstützt.","Original order from your game.\nEntries marked with – are not supported yet."):(t.Reason==null?UiLanguage.T("ERSETZBAR","REPLACEABLE"):UiLanguage.T("NOCH NICHT UNTERSTÜTZT\n","NOT SUPPORTED YET\n")+t.Reason)+"\n"+(t.Notice==null?"":t.Notice+"\n")+(t.File??t.Key)+(t.TrackNo==-2?UiLanguage.T(" · alle Musikstämme"," · all music stems"):t.TrackNo>0?UiLanguage.T(" · Spielspur "," · game track ")+t.TrackNo:"");
        bool fixedTiming=t!=null&&t.Notice!=null,customAllowed=t==null||!t.Layered,custom=loopRegion!=null&&customAllowed&&(fixedTiming||loop.Checked);
        if(!busy){loop.Enabled=!fixedTiming;if(!loop.Enabled)loop.Checked=true;loop.Text=custom?UiLanguage.T("Loop ","Loop ")+loopRegion.Describe()+(fixedTiming?UiLanguage.T(" (eigene Länge)"," (custom length)"):""):fixedTiming?UiLanguage.T("Originalzeit und -schleife bleiben erhalten","Original timing and loop are preserved"):UiLanguage.T("Ganzen Song wiederholen","Loop entire song");}
        loopEdit.Visible=customAllowed;loopEdit.Enabled=!busy&&t!=null&&t.Reason==null&&customAllowed&&loop.Checked;
        playOriginal.Enabled=!busy&&!loadingPreview&&t!=null&&t.File!=null&&File.Exists(Path.Combine(root,"stream",t.File));
        playSong.Enabled=!busy&&!loadingPreview&&t!=null&&t.Reason==null&&File.Exists(music.Text);
        matchLoudness.Enabled=gain.Enabled=!busy;
        if(PreviewPlayer.Playing&&PreviewPlayer.Tag!=null&&PreviewPlayer.Tag.StartsWith("original:")&&(t==null||PreviewPlayer.Tag!="original:"+t.Key))PreviewPlayer.Stop();
    }
    void PlayerChanged(){
        if(IsDisposed)return;
        if(InvokeRequired){BeginInvoke((Action)PlayerChanged);return;}
        bool playing=PreviewPlayer.Playing;string tag=PreviewPlayer.Tag;
        stopPlay.Enabled=playing;record.Spinning=playing;if(playing)spin.Start();else spin.Stop();record.Invalidate();
        nowPlaying.Text=!playing?"":tag!=null&&tag.StartsWith("song")?UiLanguage.T("♪ Dein Song","♪ Your song"):UiLanguage.T("♪ Original","♪ Original");
        tracks.Invalidate();
    }
    async void PlayOriginal(object sender,EventArgs e){
        var t=Selected;if(t==null||t.File==null||loadingPreview)return;
        string path=Path.Combine(root,"stream",t.File);string key=t.Key;
        loadingPreview=true;SelectionChanged();status.Text=UiLanguage.T("Original wird geladen …","Loading original …");
        try{
            if(cachedOriginalPath!=path){var format=await Task.Run(()=>HutlandAudio.DecodeOriginal(path));cachedOriginal=format;cachedOriginalPath=path;}
            var f=cachedOriginal;
            PreviewPlayer.Play(HutlandAudio.Stereo(f),f.SampleRate,f.Looping?f.LoopStart:0,f.Looping?f.LoopEnd:0,"original:"+key);
            status.Text=UiLanguage.T("Original: ","Original: ")+LoopRegion.Time(f.SampleCount/(double)f.SampleRate)+(f.Looping?UiLanguage.T(", Loop ab ",", loops from ")+LoopRegion.Time(f.LoopStart/(double)f.SampleRate):"");
        }catch(Exception ex){status.Text=UiLanguage.T("Abspielen fehlgeschlagen.","Playback failed.");MessageBox.Show(this,ex.Message,UiLanguage.T("Fehler","Error"));}
        finally{loadingPreview=false;SelectionChanged();}
    }
    // Plays the song as it will sound in the game: same sample rate, loudness and loop.
    async void PlaySong(object sender,EventArgs e){
        var t=Selected;if(t==null||t.Reason!=null||loadingPreview||!File.Exists(music.Text))return;
        string input=music.Text,streamPath=Path.Combine(root,"stream",t.File),soundData=root,file=t.File;var options=CurrentOptions(t);
        loadingPreview=true;SelectionChanged();status.Text=UiLanguage.T("Dein Song wird vorbereitet …","Preparing your song …");
        try{
            int rate=await Task.Run(()=>HutlandAudio.TargetRate(soundData,file));
            string key=input+"|"+rate;
            if(cachedSongKey!=key){cachedSong=await Task.Run(()=>HutlandAudio.Decode(input,rate));cachedSongKey=key;}
            short[][] raw=cachedSong;double gainDb=0,original=Loudness.Silent,song=Loudness.Silent;
            short[][] audio=await Task.Run(()=>{
                if(options.MatchLoudness){original=Loudness.Original(streamPath);song=Loudness.Measure(raw,rate);}
                gainDb=Loudness.GainFor(options,original,song);
                return Math.Abs(gainDb)<0.01?raw:Loudness.Apply(raw,gainDb);
            });
            int loopStart=0,loopEnd=audio[0].Length;
            if(options.Loop!=null){loopStart=(int)Math.Round(options.Loop.Start*rate);loopEnd=Math.Min(audio[0].Length,(int)Math.Round(options.Loop.End*rate));}
            else if(!loop.Checked)loopEnd=0;
            PreviewPlayer.Play(audio,rate,loopStart,loopEnd,"song");
            status.Text=(options.MatchLoudness?UiLanguage.T("Original ","Original ")+Loudness.Format(original)+UiLanguage.T(" · Song "," · song ")+Loudness.Format(song)+" · ":"")+UiLanguage.T("Anpassung ","Adjustment ")+gainDb.ToString("+0.0;-0.0;0.0")+" dB";
        }catch(Exception ex){status.Text=UiLanguage.T("Abspielen fehlgeschlagen.","Playback failed.");MessageBox.Show(this,ex.Message,UiLanguage.T("Fehler","Error"));}
        finally{loadingPreview=false;SelectionChanged();}
    }
    void Filter() {
        string key=Selected==null?null:Selected.Key;tracks.BeginUpdate();tracks.Items.Clear();
        foreach(var t in catalog.Where(t=>!t.Hidden&&(t.Number.ToString("00")+" "+t.Name+" "+t.Key+" "+t.File).IndexOf(search.Text,StringComparison.CurrentCultureIgnoreCase)>=0))tracks.Items.Add(t);
        int at=-1;for(int i=0;i<tracks.Items.Count;i++)if(((MusicTrack)tracks.Items[i]).Key==key)at=i;
        tracks.SelectedIndex=at>=0?at:tracks.Items.Count>0?0:-1;tracks.EndUpdate();count.Text=tracks.Items.Count+" / "+catalog.Count(t=>!t.Hidden)+"  "+UiLanguage.T("TITEL","TRACKS");SelectionChanged();
    }
    async Task LoadTracks() {
        bool english=UiLanguage.English;busy=true;build.Enabled=false;batch.Enabled=false;change.Enabled=false;language.Enabled=false;search.Enabled=false;catalog.Clear();tracks.Items.Clear();SelectionChanged();status.Text=UiLanguage.T("Musikliste wird geprüft …","Scanning music list …");
        folderLabel.Text="RomFS: "+Directory.GetParent(root).FullName;cachedOriginalPath=null;
        try{catalog=await Task.Run(()=>MusicCatalog.Scan(root,english));Filter();status.Text=catalog.Count(t=>!t.Hidden&&t.Reason==null)+UiLanguage.T(" sichtbare Titel ersetzbar"," visible tracks replaceable");}
        catch(Exception ex){status.Text=UiLanguage.T("Einlesen fehlgeschlagen.","Scan failed.");MessageBox.Show(this,ex.Message,UiLanguage.T("Musikliste","Music List"));}
        finally{busy=false;change.Enabled=true;language.Enabled=true;search.Enabled=true;batch.Enabled=catalog.Any(t=>t.Reason==null);SelectionChanged();}
    }
    async void ApplyPatch(object sender,EventArgs e){
        if(busy)return;
        string patch;
        using(var picker=new OpenFileDialog {Filter=UiLanguage.T("Odyssey-Patch (*.zip)|*.zip","Odyssey patch (*.zip)|*.zip")}){
            if(picker.ShowDialog(this)!=DialogResult.OK)return;patch=picker.FileName;
        }
        var choice=MessageBox.Show(this,UiLanguage.T("Wohin soll die fertige Mod?\nJa = Emulator, Nein = Nintendo Switch, Abbrechen = nichts erstellen.\n\nDie fertige Mod enthält Spieldaten und darf nicht weitergegeben werden.","Where should the playable mod go?\nYes = emulator, No = Nintendo Switch, Cancel = do nothing.\n\nThe playable mod contains game data and must not be redistributed."),UiLanguage.T("Patch anwenden","Apply patch"),MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
        if(choice==DialogResult.Cancel)return;
        var target=choice==DialogResult.No?ModOutputTarget.NintendoSwitch:ModOutputTarget.Emulator;
        busy=true;applyPatch.Enabled=false;build.Enabled=false;batch.Enabled=false;change.Enabled=false;
        try{
            string result=await Task.Run(()=>PatchPackage.Apply(patch,root,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"My Mods"),target));
            MessageBox.Show(this,UiLanguage.T("Patch mit deinem RomFS-Dump erfolgreich angewendet. Die fertige Mod bitte nicht teilen.","Patch applied using your RomFS dump. Do not share the resulting playable mod."),UiLanguage.T("Fertig","Done"));
            System.Diagnostics.Process.Start("explorer.exe",'"'+result+'"');
        }catch(Exception ex){MessageBox.Show(this,ex.Message,UiLanguage.T("Fehler","Error"));}
        finally{busy=false;applyPatch.Enabled=true;batch.Enabled=true;change.Enabled=true;SelectionChanged();}
    }
    async void EditLoop(object sender,EventArgs e) {
        var t=Selected;if(busy||t==null||t.Reason!=null)return;
        if(!File.Exists(music.Text)){MessageBox.Show(this,UiLanguage.T("Bitte zuerst deine MP3 oder WAV auswählen.","Please choose your MP3 or WAV file first."));return;}
        PreviewPlayer.Stop();
        string input=music.Text,soundData=root,target=t.File;busy=true;loopEdit.Enabled=false;build.Enabled=false;status.Text=UiLanguage.T("Musik wird für den Loop-Editor eingelesen …","Reading music for the loop editor …");
        LoopEditor editor=null;
        try{
            int rate=await Task.Run(()=>HutlandAudio.TargetRate(soundData,target));
            var current=loopRegion;string key=input+"|"+rate;
            if(cachedSongKey!=key){cachedSong=await Task.Run(()=>HutlandAudio.Decode(input,rate));cachedSongKey=key;}
            editor=new LoopEditor(cachedSong,rate,Path.GetFileName(input),current);
            status.Text="";
        }catch(Exception ex){status.Text=UiLanguage.T("Einlesen fehlgeschlagen.","Reading failed.");MessageBox.Show(this,ex.Message,UiLanguage.T("Fehler","Error"));}
        finally{busy=false;SelectionChanged();}
        if(editor==null)return;
        using(editor){if(editor.ShowDialog(this)==DialogResult.OK){loopRegion=editor.Result;SelectionChanged();}}
    }
    async void Build(object sender,EventArgs e) {
        var t=Selected;if(busy||t==null||t.Reason!=null)return;
        if(!File.Exists(music.Text)){MessageBox.Show(this,UiLanguage.T("Bitte deine MP3 oder WAV auswählen oder ins Musikfeld ziehen.","Please choose your MP3 or WAV file, or drop it into the music field."));return;}
        var options=CurrentOptions(t);LoopRegion region=options.Loop;
        if(t.Notice!=null&&region==null&&MessageBox.Show(this,t.Notice+UiLanguage.T("\n\nFortfahren?","\n\nContinue?"),UiLanguage.T("Feste Originalzeit","Fixed original timing"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        if(t.Notice!=null&&region!=null&&MessageBox.Show(this,UiLanguage.T("Eigener Loop für einen Rhythmus-Titel: Länge und Schleife kommen aus deinem Loop statt aus dem Original.\n\nDas Spiel richtet Takt und Tonart mancher Geräusche und Animationen weiter nach dem Originalsong aus; die laufen dann nicht im Takt deiner Musik.\n\nFortfahren?","Custom loop for a rhythm track: duration and loop come from your loop instead of the original.\n\nThe game keeps timing some sounds and animations to the original song's tempo and key, so they will not follow your music.\n\nContinue?"),UiLanguage.T("Eigener Loop","Custom loop"),MessageBoxButtons.OKCancel,MessageBoxIcon.Warning)!=DialogResult.OK)return;
        PreviewPlayer.Stop();
        string input=music.Text,target=t.File,soundData=root;bool repeat=loop.Checked;ModOutputTarget output=SelectedOutputTarget;busy=true;loopEdit.Enabled=false;build.Enabled=false;batch.Enabled=false;change.Enabled=false;language.Enabled=false;outputTarget.Enabled=false;tracks.Enabled=false;search.Enabled=false;music.Enabled=false;browse.Enabled=false;loop.Enabled=false;applyPatch.Enabled=false;SelectionChanged();
        try{string result=await Task.Run(()=>HutlandAudio.Build(input,soundData,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"My Mods"),repeat,s=>BeginInvoke((Action)(()=>status.Text=s)),target,t.TrackNo,output,options));
            status.Text=UiLanguage.T("Fertig.","Done.");MessageBox.Show(this,output==ModOutputTarget.ShareablePatch?UiLanguage.T("Patch erstellt. Teile nur SHARE-THIS-PATCH.zip. Der Empfänger braucht seinen eigenen unveränderten RomFS-Dump.","Patch created. Share only SHARE-THIS-PATCH.zip. The recipient needs their own unmodified RomFS dump."):output==ModOutputTarget.NintendoSwitch?UiLanguage.T("Switch-Mod erstellt. Kopiere den enthaltenen atmosphere-Ordner auf die SD-Karte.","Switch mod created. Copy the included atmosphere folder to the SD card."):UiLanguage.T("Emulator-Mod erstellt. Kopiere den enthaltenen Ordner Odyssey-Music ins Mod-Verzeichnis.","Emulator mod created. Copy the included Odyssey-Music folder to the mod directory."),UiLanguage.T("Fertig","Done"));System.Diagnostics.Process.Start("explorer.exe",'"'+result+'"');
        }catch(Exception ex){status.Text=UiLanguage.T("Erstellen fehlgeschlagen.","Build failed.");MessageBox.Show(this,ex.Message,UiLanguage.T("Fehler","Error"));}
        finally{busy=false;batch.Enabled=true;change.Enabled=true;language.Enabled=true;outputTarget.Enabled=true;tracks.Enabled=true;search.Enabled=true;music.Enabled=true;browse.Enabled=true;loop.Enabled=true;applyPatch.Enabled=true;SelectionChanged();}
    }
    public void TestAndRender(string path) {
        catalog=MusicCatalog.Scan(root,UiLanguage.English);
        batch.Enabled=true;
        if(catalog.Count!=144||catalog.Count(t=>!t.Hidden)!=83||catalog[82].Key!="StmRsBgmTitle")throw new Exception("Originalnamen/Reihenfolge, Startbildschirm oder versteckte Randomizer-Zusätze unerwartet.");
        if(catalog.Count(t=>t.Reason==null)!=142)throw new Exception("Erwartet werden 142 kompatible Ziele.");
        if(catalog[24].File!="RsBgmCitySessionAll.nk.48.dspadpcm.bfstm"||catalog[51].File!="RsbgmBossKnuckle.nk.48.dspadpcm.bfstm"||catalog[57].File!="RsBgmBossDragon.fs.48.dspadpcm.bfstm")throw new Exception("BFSAR-Dateizuordnung fehlerhaft.");
        if(catalog.Where(t=>t.Number<=83).Select(t=>t.Key).Distinct().Count()!=83)throw new Exception("Doppelte Kennungen in der Originalmusikliste.");
        if(catalog[76].TrackNo!=-2||catalog[76].Reason!=null)throw new Exception("Weltkarten-Mehrstammziel wurde nicht freigegeben.");
        Filter();if(!build.Enabled||Selected.Number!=1)throw new Exception("Hutland nicht verfügbar.");
        tracks.SelectedIndex=1;if(!build.Enabled||loop.Enabled||Selected.Notice==null)throw new Exception("Fossilfälle-Modus fehlerhaft.");
        tracks.SelectedIndex=2;if(!build.Enabled||Selected.TrackNo!=1||loop.Enabled)throw new Exception("8-Bit-Spielspur wurde nicht korrekt zugeordnet.");
        search.Text=catalog[78].Name;if(tracks.Items.Count<1||!tracks.Items.Cast<MusicTrack>().Any(t=>t.Number==79))throw new Exception("Suche oder Nummerierung fehlerhaft.");
        search.Text="KeinTitelXYZ";if(build.Enabled||Selected!=null)throw new Exception("Leere Suche fehlerhaft.");
        search.Text="";tracks.SelectedIndex=0;status.Text=catalog.Count(t=>!t.Hidden&&t.Reason==null)+UiLanguage.T(" sichtbare Titel ersetzbar"," visible tracks replaceable");
        ShowInTaskbar=false;Show();PerformLayout();Application.DoEvents();SavePreview(path);
        tracks.SelectedIndex=2;SavePreview(Path.ChangeExtension(path,"8bit.png"));
        tracks.SelectedIndex=27;SavePreview(Path.ChangeExtension(path,"unsupported.png"));
        record.Spinning=true;record.Angle=40;nowPlaying.Text=UiLanguage.T("♪ Original","♪ Original");tracks.SelectedIndex=82;loopRegion=new LoopRegion(12.5,151.25);music.Text=path;loopRegion=new LoopRegion(12.5,151.25);card.Highlight=true;SelectionChanged();SavePreview(Path.ChangeExtension(path,"playing.png"));
        record.Spinning=false;card.Highlight=false;
        Size=MinimumSize;PerformLayout();Application.DoEvents();SavePreview(Path.ChangeExtension(path,"small.png"));Hide();
    }
    void SavePreview(string path){Application.DoEvents();using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));bitmap.Save(path,System.Drawing.Imaging.ImageFormat.Png);}}
}
