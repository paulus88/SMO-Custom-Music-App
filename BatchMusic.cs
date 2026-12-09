using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.IO.Compression;

public class BatchBuildItem {
    public string Input;
    public MusicTrack Track;
    public MusicOptions Options;
}

public static class BatchMusic {
    public const int MaximumFiles=200;
    public static List<BatchBuildItem> Assign(IList<string> inputs,IList<MusicTrack> available,bool random,Random rng) {
        int maximum=Math.Min(MaximumFiles,available==null?0:available.Count);
        if(inputs==null||inputs.Count<1||inputs.Count>maximum)throw new InvalidDataException(UiLanguage.T("Bitte 1 bis ","Please select 1 to ")+maximum+UiLanguage.T(" MP3- oder WAV-Dateien auswählen."," MP3 or WAV files."));
        if(available==null||available.Count<inputs.Count)throw new InvalidDataException(UiLanguage.T("Es gibt nicht genug unterstützte Zielstücke.","There are not enough supported target tracks."));
        foreach(string input in inputs){
            string ext=Path.GetExtension(input).ToLowerInvariant();
            if(!File.Exists(input)||(ext!=".mp3"&&ext!=".wav"))throw new InvalidDataException(UiLanguage.T("Ungültige Musikdatei: ","Invalid music file: ")+input);
        }
        var targets=available.OrderBy(t=>t.Number).ToList();
        if(random)for(int i=targets.Count-1;i>0;i--){int j=rng.Next(i+1);var t=targets[i];targets[i]=targets[j];targets[j]=t;}
        return inputs.Select((p,i)=>new BatchBuildItem {Input=p,Track=targets[i]}).ToList();
    }
    public static List<BatchBuildItem> AddHidden(IList<BatchBuildItem> visible,IList<string> inputs,IList<MusicTrack> hidden,bool random,Random rng) {
        if(visible==null||inputs==null||inputs.Count<1)throw new InvalidDataException(UiLanguage.T("Für die Randomizer-Abdeckung fehlt eine Musikdatei.","A music file is missing for randomizer coverage."));
        var result=visible.ToList();var extras=(hidden??new List<MusicTrack>()).Where(t=>t!=null&&t.Hidden&&t.Reason==null).OrderBy(t=>t.Number).ToList();
        for(int i=0;i<extras.Count;i++)result.Add(new BatchBuildItem {Input=inputs[random?rng.Next(inputs.Count):i%inputs.Count],Track=extras[i]});
        return result;
    }
}

public static partial class HutlandAudio {
    static void MergeChanges(byte[] original,byte[] changed,byte[] combined,string label) {
        if(original.Length!=changed.Length||original.Length!=combined.Length)throw new InvalidDataException(label+UiLanguage.T(" hat eine unerwartete Größe."," has an unexpected size."));
        for(int i=0;i<original.Length;i++)if(changed[i]!=original[i]){
            if(combined[i]!=original[i]&&combined[i]!=changed[i])throw new InvalidDataException(UiLanguage.T("Überschneidende Änderungen in ","Overlapping changes in ")+label+".");
            combined[i]=changed[i];
        }
    }
    public static string BuildBatch(IList<BatchBuildItem> items,string soundData,string outputRoot,bool loop,Action<string> report) {
        return BuildBatch(items,soundData,outputRoot,loop,report,ModOutputTarget.Emulator);
    }
    public static string BuildBatch(IList<BatchBuildItem> items,string soundData,string outputRoot,bool loop,Action<string> report,ModOutputTarget outputTarget) {
        if(outputTarget==ModOutputTarget.ShareablePatch){
            string patchTemp=Path.Combine(Path.GetTempPath(),"OM-Patch-Batch-"+Guid.NewGuid().ToString("N"));
            try{string mod=BuildBatch(items,soundData,patchTemp,loop,report,ModOutputTarget.Emulator);return PatchPackage.Create(mod,soundData,outputRoot);}
            finally{if(Directory.Exists(patchTemp))Directory.Delete(patchTemp,true);}
        }
        if(items==null||items.Count<1||items.Count>BatchMusic.MaximumFiles)throw new InvalidDataException(UiLanguage.T("Ein Stapel muss 1 bis ","A batch must contain 1 to ")+BatchMusic.MaximumFiles+UiLanguage.T(" Musikdateien enthalten."," music files."));
        if(items.Any(x=>x==null||x.Track==null||x.Track.Reason!=null||!File.Exists(x.Input)))throw new InvalidDataException(UiLanguage.T("Der Stapel enthält einen ungültigen Eintrag.","The batch contains an invalid entry."));
        if(items.Select(x=>x.Track.File+"#"+x.Track.TrackNo).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=items.Count)throw new InvalidDataException(UiLanguage.T("Jede Spielspur darf im Stapel nur einmal vorkommen.","Each game track may appear only once in a batch."));
        soundData=GameMusicData.NormalizeRoot(soundData);Directory.CreateDirectory(outputRoot);
        string id=DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6);
        bool forSwitch=outputTarget==ModOutputTarget.NintendoSwitch;
        string destination=Path.Combine(outputRoot,(forSwitch?"Odyssey-Music-Switch-Batch-":"Odyssey-Music-Batch-")+id);
        string romfs=forSwitch?Path.Combine(destination,"atmosphere","contents","0100000000010000","romfs","SoundData"):Path.Combine(destination,"Odyssey-Music","romfs","SoundData");
        string temporary=Path.Combine(Path.GetTempPath(),"OM-"+Guid.NewGuid().ToString("N").Substring(0,10));
        byte[] originalArchive=File.ReadAllBytes(Path.Combine(soundData,"BgmResourceStdPrefetch.aras"));
        byte[] originalBfsar=File.ReadAllBytes(Path.Combine(soundData,"BgmData.bfsar"));
        byte[] combinedArchive=(byte[])originalArchive.Clone(),combinedBfsar=(byte[])originalBfsar.Clone();
        bool archiveChanged=false,bfsarChanged=false;var checks=new StringBuilder();var combinedStreams=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
        try {
            Directory.CreateDirectory(Path.Combine(romfs,"stream"));Directory.CreateDirectory(temporary);
            for(int i=0;i<items.Count;i++){
                var item=items[i];int number=i+1;
                report("["+number+"/"+items.Count+"] "+item.Track.Number.ToString("00")+" "+item.Track.Name+" ...");
                string single;
                try{single=Build(item.Input,soundData,temporary,loop,s=>report("["+number+"/"+items.Count+"] "+s),item.Track.File,item.Track.TrackNo,false,ModOutputTarget.Emulator,item.Options);}
                catch(Exception ex){throw new InvalidDataException(UiLanguage.T("Fehler bei Datei ","Error in file ")+number+"/"+items.Count+": „"+Path.GetFileName(item.Input)+"“\r\n"+UiLanguage.T("Ziel: ","Target: ")+item.Track.Number.ToString("00")+" "+item.Track.Name+"\r\n\r\n"+ex.Message,ex);}
                string made=Path.Combine(single,"Odyssey-Music","romfs","SoundData");
                byte[] originalStream=File.ReadAllBytes(Path.Combine(soundData,"stream",item.Track.File));
                byte[] patchedStream=File.ReadAllBytes(Path.Combine(made,"stream",item.Track.File));byte[] combinedStream;
                if(!combinedStreams.TryGetValue(item.Track.File,out combinedStream)){combinedStream=(byte[])patchedStream.Clone();combinedStreams.Add(item.Track.File,combinedStream);}
                else MergeChanges(originalStream,patchedStream,combinedStream,item.Track.File+UiLanguage.T(" / Spielspur "," / game track ")+item.Track.TrackNo);
                checks.AppendLine(number.ToString("00")+". "+Path.GetFileName(item.Input));
                checks.AppendLine("    -> "+item.Track.Number.ToString("00")+" "+item.Track.Name+" ("+item.Track.File+")");
                string check=Path.Combine(single,UiLanguage.T("PRUEFBERICHT.txt","VERIFICATION.txt"));if(File.Exists(check))checks.AppendLine(File.ReadAllText(check)).AppendLine();
            }
            // First combine every channel change for a stream. Only then create its
            // final prefetch once. Merging independently generated prefetch files
            // byte by byte can conflict because their shared INFO bytes describe
            // the complete multi-channel stream.
            foreach(var stream in combinedStreams){
                File.WriteAllBytes(Path.Combine(romfs,"stream",stream.Key),stream.Value);
                byte[] originalStream=File.ReadAllBytes(Path.Combine(soundData,"stream",stream.Key));
                GameRoute route=RouteForFile(soundData,stream.Key);
                if(route.PrefetchId<0)continue;
                try{combinedArchive=PatchArchive(combinedArchive,originalStream,stream.Value);archiveChanged=true;}
                catch(InvalidDataException archiveError){
                    try{combinedBfsar=PatchBfsarPrefetch(combinedBfsar,route.PrefetchId,originalStream,stream.Value);bfsarChanged=true;}
                    catch(Exception bfsarError){throw new InvalidDataException(UiLanguage.T("Prefetch für ","Prefetch for ")+stream.Key+UiLanguage.T(" konnte nicht zusammengeführt werden. Standardarchiv: "," could not be combined. Standard archive: ")+archiveError.Message+UiLanguage.T(" Eingebetteter Prefetch: "," Embedded prefetch: ")+bfsarError.Message,bfsarError);}
                }
            }
            if(archiveChanged)File.WriteAllBytes(Path.Combine(romfs,"BgmResourceStdPrefetch.aras"),combinedArchive);
            if(bfsarChanged)File.WriteAllBytes(Path.Combine(romfs,"BgmData.bfsar"),combinedBfsar);
            File.WriteAllText(Path.Combine(destination,UiLanguage.T("ZUORDNUNG-UND-PRUEFUNG.txt","MAPPING-AND-VERIFICATION.txt")),
                UiLanguage.T("Odyssey Music 1.1 - kombinierte Stapel-Mod mit finalem Prefetch-Aufbau\r\n\r\n","Odyssey Music 1.1 - combined batch mod with final prefetch generation\r\n\r\n")+checks+UiLanguage.T("\r\nNicht im Spiel getestet.\r\n","\r\nNot tested in the game.\r\n"),Encoding.UTF8);
            File.WriteAllText(Path.Combine(destination,"INSTALLATION.txt"),forSwitch?UiLanguage.T(
                "Konsole vollständig ausschalten. Den enthaltenen Ordner atmosphere auf die Wurzel der SD-Karte kopieren und Ordner zusammenführen.\r\nDie Mod liegt danach unter atmosphere/contents/0100000000010000/romfs/SoundData.\r\nAndere Musik-Mods für Super Mario Odyssey deaktivieren. Danach die Konsole über Atmosphère starten.\r\nZum Entfernen nur die von dieser Mod hinzugefügten Dateien beziehungsweise den Titelordner nach vorheriger Sicherung löschen.\r\n",
                "Fully power off the console. Copy the included atmosphere folder to the root of the SD card and merge the folders.\r\nThe mod will then be located at atmosphere/contents/0100000000010000/romfs/SoundData.\r\nDisable other music mods for Super Mario Odyssey, then start the console through Atmosphère.\r\nTo remove it, delete only the files added by this mod or the title folder after making a backup.\r\n"):UiLanguage.T(
                "Spiel beenden. Rechtsklick auf Super Mario Odyssey im Emulator > Mod-Verzeichnis öffnen.\r\nDen Ordner Odyssey-Music (enthält romfs) dort hinein kopieren und aktivieren.\r\nAndere Musik-Mods deaktivieren, da diese Stapel-Mod gemeinsame Archive enthalten kann.\r\nZum Rückgängigmachen diese Mod deaktivieren. Der Originaldump bleibt unverändert.\r\n",
                "Close the game. Right-click Super Mario Odyssey in the emulator > open the mod directory.\r\nCopy the included Odyssey-Music folder (it contains romfs) there and enable it.\r\nDisable other music mods because this batch mod may contain shared archives.\r\nTo undo the change, disable this mod. Your original dump remains unchanged.\r\n"),Encoding.UTF8);
            report(UiLanguage.T("Kombinierte Mod wird gepackt ...","Packing combined mod ..."));ZipFile.CreateFromDirectory(destination,destination+".zip");return destination;
        } catch {
            if(Directory.Exists(destination))Directory.Delete(destination,true);throw;
        } finally {
            if(Directory.Exists(temporary))Directory.Delete(temporary,true);
        }
    }
}

public class BatchWindow:Form {
    readonly string root;readonly List<MusicTrack> available,hidden;readonly ListBox files=new ListBox();readonly ListView mapping=new ListView();
    readonly RadioButton ordered=new RadioButton(),random=new RadioButton();readonly CheckBox loop=new CheckBox(),matchLoudness=new CheckBox {Checked=true};readonly TrackBar gain=new TrackBar();readonly Label gainLabel=new Label();readonly Label status=new Label();readonly ComboBox outputTarget=new ComboBox();
    readonly Button add=MusicStyle.Button(UiLanguage.T("Dateien hinzufügen …","Add files …")),remove=MusicStyle.Button(UiLanguage.T("Entfernen","Remove")),up=MusicStyle.Button(UiLanguage.T("Nach oben","Move up")),down=MusicStyle.Button(UiLanguage.T("Nach unten","Move down")),editLoop=MusicStyle.Button(UiLanguage.T("Loop …","Loop …")),mix=MusicStyle.Button(UiLanguage.T("Neu mischen","Shuffle again")),create=MusicStyle.Button(UiLanguage.T("Kombinierte Mod erstellen","Create combined mod"),true),close=MusicStyle.Button(UiLanguage.T("Schließen","Close"));
    List<MusicTrack> targetOrder;readonly Random rng=new Random();readonly int maxFiles;bool busy;
    // Loop per music file (the same file keeps the same loop wherever it is used).
    readonly Dictionary<string,LoopRegion> loops=new Dictionary<string,LoopRegion>(StringComparer.OrdinalIgnoreCase);
    public BatchWindow(string soundData,IEnumerable<MusicTrack> tracks):this(soundData,tracks,ModOutputTarget.Emulator){}
    public BatchWindow(string soundData,IEnumerable<MusicTrack> tracks,ModOutputTarget initialOutput) {
        root=soundData;var all=tracks.OrderBy(t=>t.Number).ToList();available=all.Where(t=>!t.Hidden).ToList();hidden=all.Where(t=>t.Hidden).ToList();targetOrder=available.ToList();maxFiles=Math.Min(BatchMusic.MaximumFiles,available.Count);
        Text=UiLanguage.T("Odyssey Music • Stapelmodus","Odyssey Music • Batch Mode");ClientSize=new Size(1000,760);MinimumSize=new Size(920,700);StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);BackColor=MusicStyle.Paper;ForeColor=MusicStyle.Ink;
        var page=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(22),ColumnCount=1,RowCount=6};
        page.RowStyles.Add(new RowStyle(SizeType.Absolute,76));page.RowStyles.Add(new RowStyle(SizeType.Absolute,42));page.RowStyles.Add(new RowStyle(SizeType.Percent,45));page.RowStyles.Add(new RowStyle(SizeType.Percent,55));page.RowStyles.Add(new RowStyle(SizeType.Absolute,44));page.RowStyles.Add(new RowStyle(SizeType.Absolute,58));Controls.Add(page);
        page.Controls.Add(new Label {Text=UiLanguage.T("Mehrere Songs auf einmal","Multiple songs at once"),Font=new Font("Segoe UI",22),ForeColor=MusicStyle.Gold,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter},0,0);
        var choice=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight};ordered.Text=UiLanguage.T("Der Reihe nach","In order");ordered.Checked=true;ordered.AutoSize=true;random.Text=UiLanguage.T("Zufällig","Random");random.AutoSize=true;mix.Width=125;mix.Height=31;mix.Enabled=false;choice.Controls.Add(new Label {Text=UiLanguage.T("Verteilung:","Assignment:"),AutoSize=true,Margin=new Padding(0,8,12,0)});choice.Controls.Add(ordered);choice.Controls.Add(random);choice.Controls.Add(mix);choice.Controls.Add(new Label {Text=UiLanguage.T("Eine MP3 darf mehrfach hinzugefügt werden.","The same MP3 may be added more than once."),AutoSize=true,ForeColor=MusicStyle.Muted,Margin=new Padding(18,8,0,0)});page.Controls.Add(choice,0,1);
        var filePanel=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};filePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));filePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,180));files.Dock=DockStyle.Fill;files.AllowDrop=true;filePanel.Controls.Add(files,0,0);
        var buttons=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,Padding=new Padding(10,0,0,0),WrapContents=false};foreach(var b in new[]{add,remove,up,down,editLoop}){b.Width=155;b.Height=34;b.Margin=new Padding(0,0,0,5);buttons.Controls.Add(b);}filePanel.Controls.Add(buttons,1,0);page.Controls.Add(filePanel,0,2);
        mapping.Dock=DockStyle.Fill;mapping.View=View.Details;mapping.FullRowSelect=true;mapping.GridLines=true;mapping.Columns.Add("#",45);mapping.Columns.Add(UiLanguage.T("Spiel-Musikstück","Game track"),330);mapping.Columns.Add(UiLanguage.T("Deine Datei","Your file"),370);mapping.Columns.Add("Loop",160);page.Controls.Add(mapping,0,3);
        var volume=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false};
        matchLoudness.Text=UiLanguage.T("Lautstärke jedes Songs ans jeweilige Original anpassen","Match each song to the loudness of its original");matchLoudness.AutoSize=true;matchLoudness.Margin=new Padding(0,10,14,0);volume.Controls.Add(matchLoudness);
        volume.Controls.Add(new Label {Text=UiLanguage.T("Feinregler:","Fine adjustment:"),AutoSize=true,Margin=new Padding(0,10,4,0)});
        gain.AutoSize=false;gain.Height=30;gain.Width=170;gain.Minimum=-24;gain.Maximum=24;gain.TickFrequency=4;gain.Value=0;gain.Margin=new Padding(0,6,4,0);volume.Controls.Add(gain);
        gainLabel.AutoSize=true;gainLabel.Margin=new Padding(0,10,0,0);gainLabel.Font=new Font("Segoe UI",9,FontStyle.Bold);volume.Controls.Add(gainLabel);
        gain.ValueChanged+=(s,e)=>UpdateGainLabel();UpdateGainLabel();page.Controls.Add(volume,0,4);
        var bottom=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=5,RowCount=1};bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,155));bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,220));bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,130));loop.Text=UiLanguage.T("Kurze Songs wiederholen","Repeat short songs");loop.Checked=true;loop.Dock=DockStyle.Fill;bottom.Controls.Add(loop,0,0);outputTarget.DropDownStyle=ComboBoxStyle.DropDownList;outputTarget.Items.Add("Emulator");outputTarget.Items.Add("Nintendo Switch");outputTarget.Items.Add(UiLanguage.T("Patch zum Teilen","Shareable patch"));outputTarget.SelectedIndex=initialOutput==ModOutputTarget.ShareablePatch?2:initialOutput==ModOutputTarget.NintendoSwitch?1:0;outputTarget.Dock=DockStyle.Fill;outputTarget.Margin=new Padding(5,11,10,8);bottom.Controls.Add(outputTarget,1,0);status.Text="0 / "+maxFiles+UiLanguage.T(" Dateien"," files");status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;bottom.Controls.Add(status,2,0);create.Dock=DockStyle.Fill;create.Enabled=false;bottom.Controls.Add(create,3,0);close.Dock=DockStyle.Fill;close.Margin=new Padding(10,0,0,0);bottom.Controls.Add(close,4,0);page.Controls.Add(bottom,0,5);
        add.Click+=(s,e)=>ChooseFiles();remove.Click+=(s,e)=>RemoveSelected();up.Click+=(s,e)=>MoveFile(-1);down.Click+=(s,e)=>MoveFile(1);editLoop.Click+=EditLoop;mix.Click+=(s,e)=>ShuffleTargets();ordered.CheckedChanged+=(s,e)=>{if(ordered.Checked){targetOrder=available.ToList();mix.Enabled=false;UpdateMapping();}};random.CheckedChanged+=(s,e)=>{if(random.Checked){mix.Enabled=true;ShuffleTargets();}};
        files.SelectedIndexChanged+=(s,e)=>UpdateButtons();files.DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};files.DragDrop+=(s,e)=>AddFiles((string[])e.Data.GetData(DataFormats.FileDrop));create.Click+=Build;close.Click+=(s,e)=>Close();FormClosing+=(s,e)=>{if(busy){e.Cancel=true;MessageBox.Show(this,UiLanguage.T("Bitte warten, bis die Stapel-Mod fertig ist.","Please wait until the batch mod has finished."));}};UpdateButtons();
    }
    List<string> Paths {get{return files.Items.Cast<string>().ToList();}}
    void UpdateGainLabel(){gainLabel.Text=(gain.Value>0?"+":gain.Value<0?"−":"±")+Math.Abs(gain.Value*0.5).ToString("0.0")+" dB";}
    LoopRegion LoopFor(string path){LoopRegion region;return loops.TryGetValue(path,out region)?region:null;}
    async void EditLoop(object sender,EventArgs e){
        int at=files.SelectedIndex;if(busy||at<0)return;string input=(string)files.Items[at];
        busy=true;SetBusy(false);status.Text=UiLanguage.T("Musik wird eingelesen …","Reading music …");short[][] decoded=null;
        try{decoded=await Task.Run(()=>HutlandAudio.Decode(input,48000));}
        catch(Exception ex){MessageBox.Show(this,ex.Message,UiLanguage.T("Fehler","Error"));}
        finally{busy=false;SetBusy(true);UpdateMapping();}
        if(decoded==null)return;
        using(var editor=new LoopEditor(decoded,48000,Path.GetFileName(input),LoopFor(input))){
            if(editor.ShowDialog(this)==DialogResult.OK){if(editor.Result==null)loops.Remove(input);else loops[input]=editor.Result;UpdateMapping();}
        }
    }
    void ChooseFiles(){using(var d=new OpenFileDialog {Filter=UiLanguage.T("Musik (MP3, WAV)|*.mp3;*.wav","Music (MP3, WAV)|*.mp3;*.wav"),Multiselect=true,Title=UiLanguage.T("1 bis ","Select 1 to ")+maxFiles+UiLanguage.T(" Musikdateien auswählen"," music files")})if(d.ShowDialog(this)==DialogResult.OK)AddFiles(d.FileNames);}
    void AddFiles(IEnumerable<string> paths){var current=Paths;foreach(string p in paths){string ext=Path.GetExtension(p).ToLowerInvariant();if(File.Exists(p)&&(ext==".mp3"||ext==".wav")&&current.Count<maxFiles)current.Add(p);}files.Items.Clear();files.Items.AddRange(current.Cast<object>().ToArray());if(random.Checked)ShuffleTargets();else UpdateMapping();}
    void RemoveSelected(){int at=files.SelectedIndex;if(at<0)return;files.Items.RemoveAt(at);if(files.Items.Count>0)files.SelectedIndex=Math.Min(at,files.Items.Count-1);UpdateMapping();}
    void MoveFile(int direction){int at=files.SelectedIndex,to=at+direction;if(at<0||to<0||to>=files.Items.Count)return;object value=files.Items[at];files.Items.RemoveAt(at);files.Items.Insert(to,value);files.SelectedIndex=to;UpdateMapping();}
    void ShuffleTargets(){targetOrder=available.ToList();for(int i=targetOrder.Count-1;i>0;i--){int j=rng.Next(i+1);var t=targetOrder[i];targetOrder[i]=targetOrder[j];targetOrder[j]=t;}UpdateMapping();}
    void UpdateButtons(){remove.Enabled=up.Enabled=down.Enabled=editLoop.Enabled=!busy&&files.SelectedIndex>=0;add.Enabled=!busy&&files.Items.Count<maxFiles;mix.Enabled=!busy&&random.Checked;}
    void UpdateMapping(){mapping.BeginUpdate();mapping.Items.Clear();var paths=Paths;for(int i=0;i<paths.Count;i++){var t=targetOrder[i];var row=new ListViewItem((i+1).ToString("00"));row.SubItems.Add(t.Number.ToString("00")+"  "+t.Name);row.SubItems.Add(Path.GetFileName(paths[i]));var region=LoopFor(paths[i]);row.SubItems.Add(region==null?"–":t.Layered?UiLanguage.T("(Mehrspur: Original)","(layered: original)"):region.Describe());mapping.Items.Add(row);}mapping.EndUpdate();status.Text=paths.Count+" / "+maxFiles+UiLanguage.T(" Dateien"," files");create.Enabled=!busy&&paths.Count>0;UpdateButtons();}
    async void Build(object sender,EventArgs e){var paths=Paths;if(busy||paths.Count<1)return;var visible=paths.Select((p,i)=>new BatchBuildItem {Input=p,Track=targetOrder[i]}).ToList();var items=BatchMusic.AddHidden(visible,paths,hidden,random.Checked,rng);
        foreach(var item in items)item.Options=new MusicOptions {Loop=item.Track.Layered?null:LoopFor(item.Input),MatchLoudness=matchLoudness.Checked,GainDb=gain.Value*0.5};
        int fixedTiming=items.Count(x=>x.Track.Notice!=null&&x.Options.Loop==null),customRhythm=items.Count(x=>x.Track.Notice!=null&&x.Options.Loop!=null);string note=paths.Count+UiLanguage.T(" Dateien werden zu einer gemeinsamen Mod verbunden.\n"," files will be combined into one mod.\n")+hidden.Count+UiLanguage.T(" versteckte Randomizer-Ziele werden automatisch mit denselben Dateien belegt."," hidden randomizer targets will automatically use the same files.")+(fixedTiming>0?"\n"+fixedTiming+UiLanguage.T(" Rhythmus-/Mehrspur-Titel behalten ihre feste Originallänge und Originalschleife."," rhythm/layered tracks retain their fixed original duration and loop."):"")+(customRhythm>0?"\n"+customRhythm+UiLanguage.T(" Rhythmus-Titel bekommen deinen eigenen Loop; Takt und Tonart der Spielwelt folgen dort weiter dem Original."," rhythm tracks get your custom loop; the game world keeps the original tempo and key there."):"")+UiLanguage.T("\n\nFortfahren?","\n\nContinue?");if(MessageBox.Show(this,note,UiLanguage.T("Stapel-Mod erstellen","Create batch mod"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
        ModOutputTarget output=outputTarget.SelectedIndex==2?ModOutputTarget.ShareablePatch:outputTarget.SelectedIndex==1?ModOutputTarget.NintendoSwitch:ModOutputTarget.Emulator;busy=true;SetBusy(false);try{string result=await Task.Run(()=>HutlandAudio.BuildBatch(items,root,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"My Mods"),loop.Checked,s=>BeginInvoke((Action)(()=>status.Text=s)),output));status.Text=UiLanguage.T("Fertig.","Done.");MessageBox.Show(this,output==ModOutputTarget.ShareablePatch?UiLanguage.T("Patch erstellt. Teile nur SHARE-THIS-PATCH.zip. Der Empfänger muss ihn mit seinem eigenen RomFS-Dump anwenden.","Patch created. Share only SHARE-THIS-PATCH.zip. The recipient must apply it using their own RomFS dump."):output==ModOutputTarget.NintendoSwitch?UiLanguage.T("Die kombinierte Switch-Mod wurde erstellt.","The combined Switch mod has been created."):UiLanguage.T("Die kombinierte Emulator-Mod wurde erstellt.","The combined emulator mod has been created."),UiLanguage.T("Fertig","Done"));System.Diagnostics.Process.Start("explorer.exe",'"'+result+'"');}catch(Exception ex){status.Text=UiLanguage.T("Erstellen fehlgeschlagen.","Build failed.");MessageBox.Show(this,ex.Message,UiLanguage.T("Fehler","Error"));}finally{busy=false;SetBusy(true);UpdateMapping();}}
    void SetBusy(bool enabled){files.Enabled=enabled;ordered.Enabled=enabled;random.Enabled=enabled;loop.Enabled=enabled;matchLoudness.Enabled=enabled;gain.Enabled=enabled;outputTarget.Enabled=enabled;create.Enabled=enabled&&files.Items.Count>0;close.Enabled=enabled;add.Enabled=enabled;UpdateButtons();}
    public void TestAndRender(string path){loops["02 - Zweiter Song.mp3"]=new LoopRegion(8.25,95.5);files.Items.Add("01 - Eigener Song.mp3");files.Items.Add("02 - Zweiter Song.mp3");files.Items.Add("03 - Dritter Song.wav");UpdateMapping();ShowInTaskbar=false;Show();PerformLayout();Application.DoEvents();using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));bitmap.Save(path,System.Drawing.Imaging.ImageFormat.Png);}Hide();}
}
