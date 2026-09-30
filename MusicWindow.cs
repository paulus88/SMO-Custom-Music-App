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
    public static readonly Color Paper=Color.FromArgb(246,245,239),Gold=Color.FromArgb(169,145,0),Ink=Color.FromArgb(57,57,54),Muted=Color.FromArgb(121,121,114);
    public static Button Button(string text,bool primary=false) {
        var b=new Button {Text=text,FlatStyle=FlatStyle.Flat,BackColor=primary?Gold:Color.White,ForeColor=primary?Color.White:Ink,Cursor=Cursors.Hand,Font=new Font("Segoe UI",10,FontStyle.Bold),Height=38};
        b.FlatAppearance.BorderSize=0;return b;
    }
}
public class RecordView:Control {
    public MusicTrack Track;
    public RecordView(){DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw,true);BackColor=MusicStyle.Paper;}
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        float size=Math.Min(Width-28,Height-28);if(size<40)return;
        float x=(Width-size)/2,y=(Height-size)/2;
        Color accent=Color.FromArgb(122,69,203);
        int n=Track==null?1:Track.Number;
        if(n>=2&&n<=4)accent=Color.FromArgb(60,141,115);
        else if(n<=10&&n>=5)accent=Color.FromArgb(198,111,57);
        else if(n>=11&&n<=13)accent=Color.FromArgb(63,119,74);
        else if(n>=14&&n<=17)accent=Color.FromArgb(49,145,166);
        else if(n>=21&&n<=28)accent=Color.FromArgb(52,106,152);
        else if(n>=29&&n<=33)accent=Color.FromArgb(72,150,168);
        else if(n>=34&&n<=36)accent=Color.FromArgb(189,81,81);
        else if(n>=37&&n<=39)accent=Color.FromArgb(112,78,151);
        else if(n>=40&&n<=48)accent=Color.FromArgb(94,90,152);
        var save=g.Save();g.TranslateTransform(x+size*.20f,y+size*.03f);g.RotateTransform(7);
        using(var shadow=new SolidBrush(Color.FromArgb(30,0,0,0)))g.FillRectangle(shadow,5,6,size*.70f,size*.61f);
        g.FillRectangle(Brushes.White,0,0,size*.70f,size*.61f);
        using(var cover=new LinearGradientBrush(new RectangleF(7,7,size*.70f-14,size*.61f-14),accent,Color.FromArgb(27,32,49),100))g.FillRectangle(cover,7,7,size*.70f-14,size*.61f-14);
        using(var moon=new SolidBrush(Color.FromArgb(235,232,195)))g.FillEllipse(moon,size*.40f,size*.08f,size*.18f,size*.18f);
        using(var landscape=new SolidBrush(Color.FromArgb(35,38,48))){g.FillPolygon(landscape,new[]{new PointF(7,size*.50f),new PointF(size*.15f,size*.32f),new PointF(size*.27f,size*.45f),new PointF(size*.48f,size*.30f),new PointF(size*.70f-7,size*.48f),new PointF(size*.70f-7,size*.61f-7),new PointF(7,size*.61f-7)});}
        using(var font=new Font("Segoe UI",Math.Max(7,size*.026f),FontStyle.Bold))g.DrawString("ODYSSEY / MUSIC",font,Brushes.White,14,15);
        g.Restore(save);
        float d=size*.86f,dx=x,dy=y+size*.15f;
        using(var shadow=new SolidBrush(Color.FromArgb(25,0,0,0)))g.FillEllipse(shadow,dx+5,dy+7,d,d);
        g.FillEllipse(Brushes.Black,dx,dy,d,d);
        using(var groove=new Pen(Color.FromArgb(34,34,37),1))for(float i=8;i<d*.31f;i+=4)g.DrawEllipse(groove,dx+i,dy+i,d-2*i,d-2*i);
        using(var gleam=new Pen(Color.FromArgb(50,115,115,120),2))g.DrawArc(gleam,dx+10,dy+10,d-20,d-20,210,58);
        float label=d*.40f,lx=dx+(d-label)/2,ly=dy+(d-label)/2;
        using(var brush=new SolidBrush(accent))g.FillEllipse(brush,lx,ly,label,label);
        using(var font=new Font("Segoe UI",Math.Max(11,d*.041f),FontStyle.Bold))
        using(var format=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            g.DrawString(UiLanguage.T("MUSIK","MUSIC"),font,Brushes.White,new RectangleF(lx,ly+label*.17f,label,label*.27f),format);
            g.DrawString(n.ToString("00"),font,Brushes.White,new RectangleF(lx,ly+label*.56f,label,label*.27f),format);
        }
        using(var center=new SolidBrush(MusicStyle.Paper))g.FillEllipse(center,dx+d/2-4,dy+d/2-4,8,8);
    }
}
public class MusicWindow:Form {
    readonly TextBox music=new TextBox(),search=new TextBox();
    readonly ListBox tracks=new ListBox();
    readonly Label status=new Label(),folderLabel=new Label(),details=new Label(),selectionTitle=new Label(),count=new Label(),pageTitle=new Label(),searchCaption=new Label(),musicCaption=new Label(),outputCaption=new Label();
    readonly Button build=MusicStyle.Button("Mod erstellen",true),change=MusicStyle.Button("Ordner ändern"),browse=MusicStyle.Button("MP3 wählen …"),batch=MusicStyle.Button("Stapelmodus …"),applyPatch=MusicStyle.Button("Patch anwenden …");
    readonly Button language=MusicStyle.Button("Deutsch ▼");readonly ContextMenuStrip languageMenu=new ContextMenuStrip();readonly ToolStripMenuItem germanLanguage=new ToolStripMenuItem(),englishLanguage=new ToolStripMenuItem();
    readonly ComboBox outputTarget=new ComboBox();
    readonly CheckBox loop=new CheckBox();readonly RecordView record=new RecordView();
    List<MusicTrack> catalog=new List<MusicTrack>();string root;bool busy;readonly bool preview;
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
        Text="Odyssey Music • Music List";ClientSize=new Size(1120,790);MinimumSize=new Size(1000,740);StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Segoe UI",10);BackColor=MusicStyle.Paper;ForeColor=MusicStyle.Ink;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.Dpi;
        var page=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(26,18,26,16),ColumnCount=1,RowCount=3};
        page.RowStyles.Add(new RowStyle(SizeType.Absolute,86));page.RowStyles.Add(new RowStyle(SizeType.Percent,100));page.RowStyles.Add(new RowStyle(SizeType.Absolute,174));Controls.Add(page);
        var header=new Panel {Dock=DockStyle.Fill};page.Controls.Add(header,0,0);
        pageTitle.ForeColor=MusicStyle.Gold;pageTitle.Font=new Font("Segoe UI",26);pageTitle.Dock=DockStyle.Top;pageTitle.Height=51;pageTitle.TextAlign=ContentAlignment.MiddleCenter;header.Controls.Add(pageTitle);
        var dots=new Label {Text="○   ○   ○   ●",ForeColor=MusicStyle.Gold,Dock=DockStyle.Bottom,Height=29,TextAlign=ContentAlignment.MiddleCenter};header.Controls.Add(dots);
        count.Text="… TITEL";count.TextAlign=ContentAlignment.MiddleRight;count.SetBounds(850,14,200,36);count.Anchor=AnchorStyles.Top|AnchorStyles.Right;count.Font=new Font("Segoe UI",12,FontStyle.Bold);count.ForeColor=MusicStyle.Gold;header.Controls.Add(count);count.BringToFront();
        header.SizeChanged+=(s,e)=>count.SetBounds(Math.Max(0,header.ClientSize.Width-180),14,175,36);
        pageTitle.Controls.Add(count);
        pageTitle.SizeChanged+=(s,e)=>count.SetBounds(Math.Max(0,pageTitle.ClientSize.Width-180),8,175,36);
        language.SetBounds(0,8,112,36);language.Anchor=AnchorStyles.Top|AnchorStyles.Left;pageTitle.Controls.Add(language);language.BringToFront();
        var main=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));page.Controls.Add(main,0,1);
        var left=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0,0,20,0)};left.RowStyles.Add(new RowStyle(SizeType.Absolute,38));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));main.Controls.Add(left,0,0);
        var searchRow=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,65));searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));left.Controls.Add(searchRow,0,0);
        searchCaption.Dock=DockStyle.Fill;searchCaption.TextAlign=ContentAlignment.MiddleLeft;searchCaption.ForeColor=MusicStyle.Muted;searchRow.Controls.Add(searchCaption,0,0);search.Dock=DockStyle.Fill;search.BorderStyle=BorderStyle.FixedSingle;search.Margin=new Padding(0,5,0,5);search.TextChanged+=(s,e)=>Filter();searchRow.Controls.Add(search,1,0);
        tracks.Dock=DockStyle.Fill;tracks.DrawMode=DrawMode.OwnerDrawFixed;tracks.ItemHeight=42;tracks.BorderStyle=BorderStyle.None;tracks.IntegralHeight=false;tracks.BackColor=MusicStyle.Paper;
        tracks.DrawItem+=DrawTrack;tracks.SelectedIndexChanged+=(s,e)=>SelectionChanged();left.Controls.Add(tracks,0,1);
        var right=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=Padding.Empty};right.RowStyles.Add(new RowStyle(SizeType.Percent,100));right.RowStyles.Add(new RowStyle(SizeType.Absolute,49));right.RowStyles.Add(new RowStyle(SizeType.Absolute,91));main.Controls.Add(right,1,0);
        record.Dock=DockStyle.Fill;right.Controls.Add(record,0,0);
        selectionTitle.Dock=DockStyle.Fill;selectionTitle.Font=new Font("Segoe UI",15,FontStyle.Bold);selectionTitle.TextAlign=ContentAlignment.MiddleCenter;right.Controls.Add(selectionTitle,0,1);
        details.Dock=DockStyle.Fill;details.Font=new Font("Segoe UI",9);details.ForeColor=MusicStyle.Muted;details.TextAlign=ContentAlignment.TopCenter;right.Controls.Add(details,0,2);
        var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=4,Padding=new Padding(0,12,0,0),Margin=Padding.Empty};footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,148));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,170));
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute,27));footer.RowStyles.Add(new RowStyle(SizeType.Absolute,42));footer.RowStyles.Add(new RowStyle(SizeType.Absolute,40));footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));page.Controls.Add(footer,0,2);
        musicCaption.ForeColor=MusicStyle.Muted;musicCaption.Dock=DockStyle.Fill;footer.Controls.Add(musicCaption,0,0);footer.SetColumnSpan(musicCaption,3);
        music.Dock=DockStyle.Fill;music.Font=new Font("Segoe UI",12);music.BorderStyle=BorderStyle.FixedSingle;music.Margin=new Padding(0,4,14,0);footer.Controls.Add(music,0,1);
        browse.Dock=DockStyle.Fill;browse.Margin=new Padding(0,0,12,0);footer.Controls.Add(browse,1,1);build.Dock=DockStyle.Fill;build.Margin=Padding.Empty;build.Enabled=false;footer.Controls.Add(build,2,1);
        var outputRow=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,Margin=Padding.Empty};loop.Text="Ganzen Song wiederholen";loop.Checked=true;loop.AutoSize=true;loop.Margin=new Padding(0,9,20,0);outputRow.Controls.Add(loop);outputCaption.AutoSize=true;outputCaption.Margin=new Padding(0,10,6,0);outputRow.Controls.Add(outputCaption);outputTarget.DropDownStyle=ComboBoxStyle.DropDownList;outputTarget.Width=145;outputTarget.Margin=new Padding(0,5,8,0);outputRow.Controls.Add(outputTarget);applyPatch.Width=135;applyPatch.Height=31;applyPatch.Margin=new Padding(0,4,0,0);outputRow.Controls.Add(applyPatch);footer.Controls.Add(outputRow,0,2);
        batch.Dock=DockStyle.Fill;batch.Margin=new Padding(0,5,12,0);batch.Enabled=false;footer.Controls.Add(batch,1,2);
        change.Dock=DockStyle.Fill;change.Margin=new Padding(0,5,0,0);footer.Controls.Add(change,2,2);
        folderLabel.Text="RomFS: "+Directory.GetParent(root).FullName;folderLabel.AutoEllipsis=true;folderLabel.Dock=DockStyle.Fill;folderLabel.ForeColor=MusicStyle.Muted;folderLabel.Font=new Font("Segoe UI",8);footer.Controls.Add(folderLabel,0,3);
        status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;status.Font=new Font("Segoe UI",9);footer.Controls.Add(status,1,3);footer.SetColumnSpan(status,2);
        browse.Click+=(s,e)=>{using(var d=new OpenFileDialog {Filter=UiLanguage.T("Musik (MP3, WAV)|*.mp3;*.wav","Music (MP3, WAV)|*.mp3;*.wav")})if(d.ShowDialog(this)==DialogResult.OK)music.Text=d.FileName;};
        music.AllowDrop=true;music.DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};music.DragDrop+=(s,e)=>{var paths=(string[])e.Data.GetData(DataFormats.FileDrop);if(paths.Length==1)music.Text=paths[0];};
        build.EnabledChanged+=(s,e)=>{build.BackColor=build.Enabled?MusicStyle.Gold:Color.FromArgb(225,223,212);};
        build.Click+=Build;applyPatch.Click+=ApplyPatch;batch.Click+=(s,e)=>{using(var dialog=new BatchWindow(root,catalog.Where(t=>t.Reason==null),SelectedOutputTarget))dialog.ShowDialog(this);};change.Click+=async(s,e)=>{string selected=ChooseFolder(this);if(selected!=null){root=selected;await LoadTracks();}};
        languageMenu.ShowImageMargin=false;languageMenu.Items.Add(germanLanguage);languageMenu.Items.Add(englishLanguage);language.Click+=(s,e)=>{if(!busy)languageMenu.Show(language,new Point(0,language.Height));};germanLanguage.Click+=async(s,e)=>await ChangeLanguage(false);englishLanguage.Click+=async(s,e)=>await ChangeLanguage(true);
        ApplyLanguage();
        Shown+=async(s,e)=>{if(!preview)await LoadTracks();};FormClosing+=(s,e)=>{if(busy){e.Cancel=true;MessageBox.Show(this,UiLanguage.T("Bitte warten, bis die aktuelle Prüfung oder Umwandlung fertig ist.","Please wait until the current scan or conversion has finished."));}};
    }
    ModOutputTarget SelectedOutputTarget {get{return outputTarget.SelectedIndex==2?ModOutputTarget.ShareablePatch:outputTarget.SelectedIndex==1?ModOutputTarget.NintendoSwitch:ModOutputTarget.Emulator;}}
    async Task ChangeLanguage(bool english){if(busy||UiLanguage.English==english)return;UiLanguage.Set(english);ApplyLanguage();search.Clear();await LoadTracks();}
    void ApplyLanguage(){
        Text=UiLanguage.T("Odyssey Music • Musikliste","Odyssey Music • Music List");pageTitle.Text=UiLanguage.T("Musikliste","Music List");searchCaption.Text=UiLanguage.T("Suche","Search");musicCaption.Text=UiLanguage.T("DEINE MUSIK   ·   MP3 oder WAV hier hineinziehen","YOUR MUSIC   ·   Drop an MP3 or WAV file here");
        build.Text=UiLanguage.T("Mod erstellen","Create mod");change.Text=UiLanguage.T("Ordner ändern","Change folder");browse.Text=UiLanguage.T("MP3 wählen …","Choose MP3 …");batch.Text=UiLanguage.T("Stapelmodus …","Batch mode …");language.Text=(UiLanguage.English?"English":"Deutsch")+"  ▼";germanLanguage.Text="Deutsch";englishLanguage.Text="English";germanLanguage.Checked=!UiLanguage.English;englishLanguage.Checked=UiLanguage.English;
        int selected=outputTarget.SelectedIndex<0?0:outputTarget.SelectedIndex;outputCaption.Text=UiLanguage.T("Ausgabe:","Output:");outputTarget.BeginUpdate();outputTarget.Items.Clear();outputTarget.Items.Add("Emulator");outputTarget.Items.Add("Nintendo Switch");outputTarget.Items.Add(UiLanguage.T("Patch zum Teilen","Shareable patch"));outputTarget.SelectedIndex=selected;outputTarget.EndUpdate();applyPatch.Text=UiLanguage.T("Patch anwenden …","Apply patch …");record.Invalidate();Filter();
    }
    MusicTrack Selected {get{return tracks.SelectedItem as MusicTrack;}}
    void DrawTrack(object sender,DrawItemEventArgs e) {
        if(e.Index<0)return;var t=(MusicTrack)tracks.Items[e.Index];bool selected=(e.State&DrawItemState.Selected)!=0;
        using(var bg=new SolidBrush(selected?Color.White:MusicStyle.Paper))e.Graphics.FillRectangle(bg,e.Bounds);
        if(selected)using(var pen=new SolidBrush(MusicStyle.Gold))e.Graphics.FillRectangle(pen,e.Bounds.Left,e.Bounds.Top+4,4,e.Bounds.Height-8);
        var color=t.Reason==null?MusicStyle.Ink:MusicStyle.Muted;
        using(var number=new Font("Segoe UI",16,FontStyle.Bold))TextRenderer.DrawText(e.Graphics,t.Number.ToString("00"),number,new Rectangle(e.Bounds.X+14,e.Bounds.Y,43,e.Bounds.Height),selected?MusicStyle.Gold:color,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        using(var name=new Font("Segoe UI",13))TextRenderer.DrawText(e.Graphics,t.Name,name,new Rectangle(e.Bounds.X+66,e.Bounds.Y,e.Bounds.Width-97,e.Bounds.Height),color,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
        TextRenderer.DrawText(e.Graphics,t.Reason==null?(selected?"●":""):"–",Font,new Rectangle(e.Bounds.Right-25,e.Bounds.Y,20,e.Bounds.Height),selected?MusicStyle.Gold:MusicStyle.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
    }
    void SelectionChanged() {
        var t=Selected;build.Enabled=!busy&&t!=null&&t.Reason==null;record.Track=t;record.Invalidate();
        selectionTitle.Text=t==null?UiLanguage.T("Musik auswählen","Select music"):t.Number.ToString("00")+"  "+t.Name;
        details.Text=t==null?UiLanguage.T("Originalreihenfolge aus deinem Spiel.\nEinträge mit – werden noch nicht unterstützt.","Original order from your game.\nEntries marked with – are not supported yet."):(t.Reason==null?UiLanguage.T("ERSETZBAR","REPLACEABLE"):UiLanguage.T("NOCH NICHT UNTERSTÜTZT\n","NOT SUPPORTED YET\n")+t.Reason)+"\n"+(t.Notice==null?"":t.Notice+"\n")+(t.File??t.Key)+(t.TrackNo==-2?UiLanguage.T(" · alle Musikstämme"," · all music stems"):t.TrackNo>0?UiLanguage.T(" · Spielspur "," · game track ")+t.TrackNo:"");
        if(!busy){loop.Enabled=t==null||t.Notice==null;if(!loop.Enabled)loop.Checked=true;loop.Text=loop.Enabled?UiLanguage.T("Ganzen Song wiederholen","Loop entire song"):UiLanguage.T("Originalzeit und -schleife bleiben erhalten","Original timing and loop are preserved");}
    }
    void Filter() {
        string key=Selected==null?null:Selected.Key;tracks.BeginUpdate();tracks.Items.Clear();
        foreach(var t in catalog.Where(t=>!t.Hidden&&(t.Number.ToString("00")+" "+t.Name+" "+t.Key+" "+t.File).IndexOf(search.Text,StringComparison.CurrentCultureIgnoreCase)>=0))tracks.Items.Add(t);
        int at=-1;for(int i=0;i<tracks.Items.Count;i++)if(((MusicTrack)tracks.Items[i]).Key==key)at=i;
        tracks.SelectedIndex=at>=0?at:tracks.Items.Count>0?0:-1;tracks.EndUpdate();count.Text=tracks.Items.Count+" / "+catalog.Count(t=>!t.Hidden)+"  "+UiLanguage.T("TITEL","TRACKS");SelectionChanged();
    }
    async Task LoadTracks() {
        bool english=UiLanguage.English;busy=true;build.Enabled=false;batch.Enabled=false;change.Enabled=false;language.Enabled=false;search.Enabled=false;catalog.Clear();tracks.Items.Clear();SelectionChanged();status.Text=UiLanguage.T("Musikliste wird geprüft …","Scanning music list …");
        folderLabel.Text="RomFS: "+Directory.GetParent(root).FullName;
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
    async void Build(object sender,EventArgs e) {
        var t=Selected;if(busy||t==null||t.Reason!=null)return;
        if(!File.Exists(music.Text)){MessageBox.Show(this,UiLanguage.T("Bitte deine MP3 oder WAV auswählen oder ins Musikfeld ziehen.","Please choose your MP3 or WAV file, or drop it into the music field."));return;}
        if(t.Notice!=null&&MessageBox.Show(this,t.Notice+UiLanguage.T("\n\nFortfahren?","\n\nContinue?"),UiLanguage.T("Feste Originalzeit","Fixed original timing"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        string input=music.Text,target=t.File,soundData=root;bool repeat=loop.Checked;ModOutputTarget output=SelectedOutputTarget;busy=true;build.Enabled=false;batch.Enabled=false;change.Enabled=false;language.Enabled=false;outputTarget.Enabled=false;tracks.Enabled=false;search.Enabled=false;music.Enabled=false;browse.Enabled=false;loop.Enabled=false;
        try{string result=await Task.Run(()=>HutlandAudio.Build(input,soundData,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"My Mods"),repeat,s=>BeginInvoke((Action)(()=>status.Text=s)),target,t.TrackNo,output));
            status.Text=UiLanguage.T("Fertig.","Done.");MessageBox.Show(this,output==ModOutputTarget.ShareablePatch?UiLanguage.T("Patch erstellt. Teile nur SHARE-THIS-PATCH.zip. Der Empfänger braucht seinen eigenen unveränderten RomFS-Dump.","Patch created. Share only SHARE-THIS-PATCH.zip. The recipient needs their own unmodified RomFS dump."):output==ModOutputTarget.NintendoSwitch?UiLanguage.T("Switch-Mod erstellt. Kopiere den enthaltenen atmosphere-Ordner auf die SD-Karte.","Switch mod created. Copy the included atmosphere folder to the SD card."):UiLanguage.T("Emulator-Mod erstellt. Kopiere den enthaltenen Ordner Odyssey-Music ins Mod-Verzeichnis.","Emulator mod created. Copy the included Odyssey-Music folder to the mod directory."),UiLanguage.T("Fertig","Done"));System.Diagnostics.Process.Start("explorer.exe",'"'+result+'"');
        }catch(Exception ex){status.Text=UiLanguage.T("Erstellen fehlgeschlagen.","Build failed.");MessageBox.Show(this,ex.Message,UiLanguage.T("Fehler","Error"));}
        finally{busy=false;batch.Enabled=true;change.Enabled=true;language.Enabled=true;outputTarget.Enabled=true;tracks.Enabled=true;search.Enabled=true;music.Enabled=true;browse.Enabled=true;loop.Enabled=true;SelectionChanged();}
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
        Size=MinimumSize;PerformLayout();Application.DoEvents();SavePreview(Path.ChangeExtension(path,"small.png"));Hide();
    }
    void SavePreview(string path){using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));bitmap.Save(path,System.Drawing.Imaging.ImageFormat.Png);}}
}
