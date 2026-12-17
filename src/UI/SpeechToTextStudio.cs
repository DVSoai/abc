using System;
using System.Drawing;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class StudioClone {
    readonly SpeechQueue sttQueue=new SpeechQueue();
    Action readRecognitionDefaults;
    void ReloadRecognitionDefaults(){if(readRecognitionDefaults!=null)readRecognitionDefaults();}
    static readonly string[] WhisperVariants=SpeechDetectionPage.ModelVariants;
    static readonly string[] WhisperTitles={"Whisper Small","Whisper Base","Whisper Medium"};

    Control SpeechToTextPage() {
        var layout=SpeechLayout(40);
        SpeechHeading(layout,"Nhận dạng giọng nói","Chuyển video và âm thanh thành văn bản hoặc phụ đề.",8,
            Color.FromArgb(33,91,115),sttQueue,()=>sttQueue.Open(this,"STT"));
        var settingsPanel=Card();var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
        var settings=SettingsStack();settings.BackColor=settingsPanel.BackColor;scroll.Controls.Add(settings);settingsPanel.Controls.Add(scroll);
        var source=SettingsInput("Tệp nguồn","",false);source.ReadOnly=true;
        var choose=SettingsButton("Chọn tệp",100);choose.LineIcon="folder";
        var pathRow=new TableLayoutPanel{ColumnCount=2,RowCount=1,AutoSize=true,Margin=Padding.Empty};
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        pathRow.Controls.Add(new SettingsEditSurface(source){Dock=DockStyle.Fill, Margin=new Padding(0,2,5,0)},0,0);
        pathRow.Controls.Add(choose,1,0);SettingsAdd(settings,SettingsText("Tệp nguồn",9,true));SettingsAdd(settings,pathRow);
        var play=SettingsButton("Phát âm thanh",137);
        var mute=SettingsButton("Tắt tiếng",86);
        var player=new SpeechPlayback();
        SettingsAdd(settings,SpeechActions(settings.BackColor,play,mute));
        var transport=new TableLayoutPanel{ColumnCount=2,RowCount=1,AutoSize=true,Margin=Padding.Empty};
        transport.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));transport.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,116));
        var seek=new TrackBar{TickStyle=TickStyle.None,AutoSize=false,Height=30,Minimum=0,Maximum=1000,Enabled=false,AccessibleName="Vị trí nghe"};
        seek.Dock=DockStyle.Fill;
        var position=SettingsText("00:00:00 / 00:00:00",8,false,true);position.Anchor=AnchorStyles.Left;
        transport.Controls.Add(seek,0,0);transport.Controls.Add(position,1,0);SettingsAdd(settings,transport);

        SettingsAdd(settings,SettingsText("Model nhận dạng · chạy trên máy",9,true));
        var modelRow=new TableLayoutPanel{ColumnCount=3,RowCount=1,AutoSize=true,Margin=Padding.Empty};
        for(int i=0;i<3;i++)modelRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));
        var models=WhisperTitles.Select(name=>SettingsButton(name)).ToArray();
        for(int i=0;i<models.Length;i++){models[i].Padding=Padding.Empty;models[i].Dock=DockStyle.Fill;models[i].Margin=new Padding(1);modelRow.Controls.Add(models[i],i,0);}
        SettingsAdd(settings,modelRow);
        var modelStatus=SettingsText("",8,false,true);
        var resources=SettingsButton("Mở Tài nguyên",130);resources.LineIcon="folder";
        resources.Click+=delegate{ShowResourceDownloads(this);};
        SettingsAdd(settings,modelStatus);
        var modelActions=SpeechActions(settings.BackColor,resources);SettingsAdd(settings,modelActions);

        var languages=new TableLayoutPanel{ColumnCount=2,RowCount=2,AutoSize=true,Margin=Padding.Empty,BackColor=settings.BackColor};
        languages.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));languages.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        var names=SpeechDetectionPage.LanguageNames;
        var language=SettingsCombo("Ngôn ngữ gốc",names);
        language.SelectedIndex=Math.Max(0,Array.IndexOf(SpeechDetectionPage.LanguageCodes,ReadPreference("stt-language")));
        var target=SettingsCombo("Ngôn ngữ dịch",new[]{"Giữ nguyên ngôn ngữ nhận dạng"}.Concat(names.Skip(1)).ToArray());
        languages.Controls.Add(SettingsText("Ngôn ngữ gốc",9,true),0,0);languages.Controls.Add(SettingsText("Ngôn ngữ dịch",9,true),1,0);
        language.Dock=target.Dock=DockStyle.Fill;languages.Controls.Add(language,0,1);languages.Controls.Add(target,1,1);
        SettingsAdd(settings,languages);
        SettingsAdd(settings,SettingsText("Dịch văn bản sau khi nhận dạng",9,true));
        var online=SettingsButton("Trực tuyến",110);var offline=SettingsButton("Cục bộ",104);
        SettingsAdd(settings,SpeechActions(settings.BackColor,online,offline));
        SettingsAdd(settings,SettingsText("Nguồn dịch",9,true));
        var providers=SettingsCombo("Nguồn dịch STT");
        SettingsAdd(settings,providers);
        var description=SettingsText("",8,false,true);SettingsAdd(settings,description);
        settings.SizeChanged+=delegate {
            modelStatus.MaximumSize=description.MaximumSize=new Size(Math.Max(150,settings.Width-12),0);
        };
        layout.Controls.Add(settingsPanel,0,1);

        var output=Card();output.RowCount=3;
        output.RowStyles.Add(new RowStyle(SizeType.AutoSize));output.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        output.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var heading=new TableLayoutPanel{ColumnCount=2,RowCount=1,Dock=DockStyle.Fill,AutoSize=true};
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        heading.Controls.Add(SettingsText("VĂN BẢN NHẬN DẠNG",9,true),0,0);
        var status=SettingsText("Chọn audio hoặc video để bắt đầu.",9,false,true);status.Dock=DockStyle.Fill;status.AutoEllipsis=true;
        heading.Controls.Add(status,1,0);output.Controls.Add(heading,0,0);
        var result=new SpeechEditor{AccessibleName="Văn bản nhận dạng",ReadOnly=true,BackColor=Canvas};
        output.Controls.Add(new SettingsEditSurface(result){Dock=DockStyle.Fill,MinimumSize=new Size(0,50)},0,1);
        var start=SettingsButton("Nhận dạng và lưu tệp",181,true);
        var add=SettingsButton("Thêm hàng đợi",125);
        var copy=SettingsButton("Sao chép",83);copy.Enabled=false;
        var vad=SettingsButton("Mốc Silero TSV",117);
        output.Controls.Add(SpeechActions(output.BackColor,start,add,copy,vad),0,2);layout.Controls.Add(output,1,1);

        int model=Array.IndexOf(WhisperVariants,SpeechDetectionPage.PreferredModel);
        bool translatedLocally=SubtitleProcessing.Mode=="local";
        string[] onlineNames=new[]{AiTranslationRouting.SharedName,AiTranslationRouting.GoogleName}
            .Concat(AssistantSource.Options.Where(option=>!option.Local).Select(option=>option.Name)).ToArray();
        string[] localNames=new[]{AiTranslationRouting.SharedName,"M2M100"}
            .Concat(AssistantSource.Options.Where(option=>option.Local).Select(option=>option.Name)).ToArray();
        Action syncProviders=delegate {
            bool translate=target.SelectedIndex>0;
            online.Enabled=offline.Enabled=providers.Enabled=translate;
            SettingsSelect(online,translate&&!translatedLocally);SettingsSelect(offline,translate&&translatedLocally);
            var labels=translatedLocally?localNames:onlineNames;
            string previous=Convert.ToString(providers.SelectedItem);
            providers.Items.Clear();providers.Items.AddRange(labels);
            int index=Array.IndexOf(labels,previous);
            providers.SelectedIndex=index>=0?index:0;
            description.Text=!translate?"Whisper chạy trên máy và giữ nguyên ngôn ngữ gốc. Mỗi mục hàng đợi giữ riêng lựa chọn khi thêm.":
                translatedLocally?"Dùng nguồn cục bộ từ Cấu hình AI hoặc chọn M2M100, LM Studio hay Ollama.":
                "Chọn một nguồn hoặc dùng thứ tự Cấu hình AI. Các nguồn đang bật có thể nhận văn bản để dịch. Mốc thời gian được giữ.";
        };
        online.Click+=delegate{translatedLocally=false;syncProviders();};
        offline.Click+=delegate{translatedLocally=true;syncProviders();};
        target.SelectedIndexChanged+=delegate{syncProviders();};syncProviders();
        Action syncModels=delegate {
            var missing=WhisperVariants.Select((name,i)=>new{Ready=HasWhisperFiles(SpeechDetectionPage.ModelDirectory(name)),Index=i}).ToArray();
            foreach(var item in missing)SettingsSelect(models[item.Index],item.Index==model);
            var notReady=missing.Where(item=>!item.Ready).Select(item=>WhisperTitles[item.Index]).ToArray();
            modelStatus.Text=notReady.Length==0?"Đã có ba model.":"Chưa có: "+string.Join(", ",notReady)+".";
            modelActions.Visible=notReady.Length>0;
        };
        for(int i=0;i<models.Length;i++){int index=i;models[i].Click+=delegate{model=index;syncModels();};}
        readRecognitionDefaults=delegate {
            model=Array.IndexOf(WhisperVariants,SpeechDetectionPage.PreferredModel);
            language.SelectedIndex=Math.Max(0,Array.IndexOf(SpeechDetectionPage.LanguageCodes,ReadPreference("stt-language")));
            translatedLocally=SubtitleProcessing.Mode=="local";syncProviders();syncModels();
        };
        resources.Click+=delegate{syncModels();};
        layout.VisibleChanged+=delegate{if(layout.Visible)syncModels();else player.Close();};
        layout.Disposed+=delegate{player.Dispose();};
        syncModels();

        Action syncStart=delegate{start.Enabled=File.Exists(source.Text)&&!sttQueue.Busy;add.Enabled=File.Exists(source.Text)&&!sttQueue.Full;};
        sttQueue.Changed+=syncStart;
        var timer=new System.Windows.Forms.Timer{Interval=250};
        Action clock=delegate {
            if(player.Duration<=0){seek.Value=0;position.Text="00:00:00 / 00:00:00";return;}
            int value=player.Position;
            seek.Value=(int)Math.Min(1000,Math.Max(0,1000L*value/player.Duration));
            Func<int,string> time=ms=>TimeSpan.FromMilliseconds(ms).ToString(@"hh\:mm\:ss");
            position.Text=time(value)+" / "+time(player.Duration);
            if(value>=player.Duration-25 && player.Playing){player.Playing=false;play.Text="Phát âm thanh";}
        };
        timer.Tick+=delegate {
            if(player.Duration<=0)return;
            try{clock();}catch(IOException error){player.Close();seek.Enabled=false;play.Text="Phát âm thanh";status.Text=error.Message;}
        };
        layout.VisibleChanged+=delegate{timer.Enabled=layout.Visible;if(!layout.Visible){play.Text="Phát âm thanh";seek.Enabled=false;}};
        timer.Enabled=true;layout.Disposed+=delegate{timer.Dispose();};
        choose.Click+=delegate {
            using(var file=new OpenFileDialog{Filter="Âm thanh và video|*.wav;*.mp3;*.m4a;*.aac;*.flac;*.ogg;*.mp4;*.mov;*.mkv;*.webm;*.avi|Tất cả|*.*"}) {
                if(file.ShowDialog(this)!=DialogResult.OK)return;
                player.Close();source.Text=file.FileName;seek.Enabled=false;
                play.Text="Phát âm thanh";status.Text="Sẵn sàng nhận dạng.";syncStart();clock();
            }
        };
        play.Click+=async delegate {
            play.Enabled=false;
            try {
                if(player.Duration==0)await player.OpenAsync(source.Text);
                if(layout.IsDisposed || !layout.Visible)return;
                player.Toggle();
                seek.Enabled=player.Duration>0;play.Text=player.Playing?"Tạm dừng":"Phát âm thanh";clock();
            } catch(OperationCanceledException){}
              catch(Exception error){if(!layout.IsDisposed)status.Text=error.Message;}
            finally{if(!layout.IsDisposed)play.Enabled=File.Exists(source.Text);}
        };
        mute.Click+=delegate {
            try{player.Mute(!player.Muted);mute.Text=player.Muted?"Bật tiếng":"Tắt tiếng";}
            catch(Exception error){status.Text=error.Message;}
        };
        seek.Scroll+=delegate {
            try{player.Seek((int)(seek.Value*(long)player.Duration/1000));clock();}
            catch(Exception error){status.Text=error.Message;}
        };
        copy.Click+=delegate{if(result.TextLength>0)try{Clipboard.SetText(result.Text);status.Text="Đã sao chép.";}catch(Exception error){status.Text=error.Message;}};
        result.TextChanged+=delegate{copy.Enabled=result.TextLength>0;};
        play.Enabled=mute.Enabled=false;
        source.TextChanged+=delegate{play.Enabled=mute.Enabled=File.Exists(source.Text);vad.Enabled=play.Enabled;};
        vad.Enabled=false;
        syncStart();

        Func<SpeechRecognition> prepare=delegate {
            try {
                syncModels();
                string from=SpeechDetectionPage.LanguageCodes[language.SelectedIndex];
                string to=SpeechDetectionPage.LanguageCodes[target.SelectedIndex];
                string mode=translatedLocally?"local":"online";
                string name=Convert.ToString(providers.SelectedItem);
                string providerId=name=="M2M100"?"m2m100":name==AiTranslationRouting.GoogleName?AiTranslationRouting.GoogleId:
                    name==AiTranslationRouting.SharedName?AiTranslationRouting.SharedId:
                    AssistantSource.Options.First(item=>item.Name==name).Id;
                bool needsTranslation=to.Length>0&&from!=to;
                var routes=needsTranslation?SubtitleProcessing.Routes(mode,from,to,providerId):null;
                bool needsModel=needsTranslation&&routes.Length==0&&from.Length>0&&SubtitleProcessing.CanOfferM2m(mode,providerId);
                if(needsTranslation&&routes.Length==0&&!needsModel)throw new InvalidOperationException(SubtitleProcessing.MissingSource(mode,from));
                using(var file=new SaveFileDialog{Filter="Bản chép lời TXT|*.txt|Phụ đề SRT|*.srt",DefaultExt="txt",
                    InitialDirectory=ReadPreference("stt-output"),FileName=Path.GetFileNameWithoutExtension(source.Text)}) {
                    if(file.ShowDialog(this)!=DialogResult.OK)return null;
                    if(File.Exists(file.FileName))throw new IOException("Chọn tên tệp mới.");
                    var job=new SpeechRecognition{Source=source.Text,Target=file.FileName,Model=WhisperVariants[model],
                        Language=from,LanguageTo=to,LanguageToName=Convert.ToString(target.SelectedItem),
                        TranslationRoutes=routes,Width=SpeechRecognition.LineWidth};
                    var translationModel=needsModel?ResourcePackage.M2m100:null;
                    if(!EnsureTaskResources("Nhận dạng giọng nói",ResourcePackage.WhisperVariant(job.Model),translationModel)) {
                        status.Text="Đã hủy nhận dạng.";return null;
                    }
                    if(needsModel) {
                        job.TranslationRoutes=SubtitleProcessing.Routes(mode,from,to,providerId);
                        if(job.TranslationRoutes.Length==0)throw new InvalidOperationException(SubtitleProcessing.MissingSource(mode,from));
                    }
                    syncModels();return job;
                }
            } catch(Exception error){status.Text=error.Message;return null;}
        };
        start.Click+=async delegate {
            var job=prepare();if(job==null)return;
            job.TranslationStatus=message=>{
                if(!status.IsDisposed&&status.IsHandleCreated)status.BeginInvoke((Action)(()=>status.Text=message));
            };
            string text=null;
            var item=new SpeechQueue.Item{Name=Path.GetFileName(job.Target),Work=token=>{text=job.Run(token);return job.Target;}};
            status.Text="Đang nhận dạng…";
            await sttQueue.Execute(item);
            if(item.State=="Hoàn tất") {
                result.Text=text;
                status.Text=(text.Length==0?"Không phát hiện lời thoại. ":"")+ "Đã lưu "+job.Target;
            } else status.Text=item.Details??item.State;
        };
        add.Click+=delegate {
            var job=prepare();if(job==null)return;
            sttQueue.Add(new SpeechQueue.Item{Name=Path.GetFileName(job.Target),Work=token=>{job.Run(token);return job.Target;}});
            status.Text="Đã thêm "+Path.GetFileName(job.Target)+" vào hàng đợi.";
        };
        vad.Click+=async delegate {
            using(var file=new SaveFileDialog{Filter="Mốc giọng nói|*.tsv",DefaultExt="tsv",
                FileName=Path.GetFileNameWithoutExtension(source.Text)+"-vad.tsv"}) {
                if(file.ShowDialog(this)!=DialogResult.OK)return;
                if(File.Exists(file.FileName)){status.Text="Chọn tên tệp mới.";return;}
                string path=source.Text;
                status.Text="Đang tìm khoảng có giọng nói…";vad.Enabled=false;
                try{await Task.Run(()=>SpeechDetectionPage.Run(path,file.FileName));result.Text=File.ReadAllText(file.FileName);status.Text="Đã lưu "+file.FileName;}
                catch(Exception error){status.Text=error.Message;}finally{if(!vad.IsDisposed)vad.Enabled=true;}
            }
        };
        return layout;
    }
}

internal sealed class SpeechPlayback : IDisposable {
    [DllImport("winmm.dll",CharSet=CharSet.Unicode)]
    static extern int mciSendString(string command,StringBuilder buffer,int size,IntPtr callback);
    readonly string alias="rinachi"+Guid.NewGuid().ToString("N");
    readonly Stopwatch silent=new Stopwatch();
    CancellationTokenSource opening;
    string previewFolder;
    int mutedPosition;
    bool open;
    internal bool Muted{get;private set;}
    internal bool Playing{get;set;}
    internal int Duration{get;private set;}
    internal int Position {get{return !open?0:Muted?(int)Math.Min(Duration,mutedPosition+silent.ElapsedMilliseconds):Value("status "+alias+" position");}}
    static string Run(string command) {
        var output=new StringBuilder(128);
        if(mciSendString(command,output,output.Capacity,IntPtr.Zero)!=0)
            throw new IOException("Không phát được tệp bằng bộ nghe Windows. Bạn vẫn có thể nhận dạng tệp.");
        return output.ToString();
    }
    static int Value(string command) {int value;return int.TryParse(Run(command),NumberStyles.Integer,CultureInfo.InvariantCulture,out value)?value:0;}
    internal async Task OpenAsync(string path) {
        if(!File.Exists(path))throw new IOException("Hãy chọn tệp âm thanh hoặc video.");
        if(Path.GetExtension(path).Equals(".wav",StringComparison.OrdinalIgnoreCase)) {
            try{OpenWave(path);return;}catch(IOException){Close();}
        }
        using(var job=new CancellationTokenSource()) {
            opening=job;
            string folder=SpeechProcess.StageDirectory(Path.GetTempPath());
            string audio=Path.Combine(folder,"preview.wav");
            try {
                await Task.Run(()=>{
                    string duration=SpeechProcess.Execute("ffprobe.exe",new[]{"-v","error","-show_entries","format=duration",
                        "-of","default=nw=1:nk=1",path},job.Token);
                    double seconds;var drive=new DriveInfo(Path.GetPathRoot(folder));
                    if(double.TryParse(duration.Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out seconds) &&
                        drive.AvailableFreeSpace<seconds*32000+2097152)
                        throw new IOException("Thiếu dung lượng để tạo âm thanh nghe thử.");
                    SpeechProcess.Execute("ffmpeg.exe",new[]{"-nostdin","-v","error","-n","-i",path,"-map","0:a:0",
                        "-ar","16000","-ac","1","-c:a","pcm_s16le",audio},job.Token);
                });
                job.Token.ThrowIfCancellationRequested();OpenWave(audio);previewFolder=folder;
            } finally {
                if(opening==job)opening=null;
                if(previewFolder!=folder)CleanFolder(folder);
            }
        }
    }
    void OpenWave(string path) {
        Run("open \""+path+"\" type waveaudio alias "+alias);open=true;
        try{Run("set "+alias+" time format milliseconds");Duration=Value("status "+alias+" length");}
        catch{Close();throw;}
    }
    internal void Toggle() {
        if(Playing) {
            if(Muted){mutedPosition=Position;silent.Reset();}else Run("pause "+alias);
            Playing=false;return;
        }
        int position=Position;
        if(position>=Duration-25)position=0;
        if(Muted){mutedPosition=position;silent.Restart();}
        else Run("play "+alias+" from "+position);
        Playing=true;
    }
    internal void Seek(int position) {
        if(!open)return;
        if(Muted){mutedPosition=position;silent.Reset();if(Playing && position<Duration)silent.Start();else Playing=false;return;}
        Run("seek "+alias+" to "+position);
        if(Playing && position<Duration)Run("play "+alias+" from "+position);
        else Playing=false;
    }
    internal void Mute(bool muted) {
        if(muted==Muted)return;
        if(open) {
            int position=Position;
            if(muted) {
                if(Playing)Run("pause "+alias);
                mutedPosition=position;silent.Reset();if(Playing)silent.Start();
            } else {
                silent.Reset();
                Run("seek "+alias+" to "+Math.Max(0,Math.Min(position,Duration-1)));
                if(Playing && position<Duration)Run("play "+alias+" from "+position);
            }
        }
        Muted=muted;
    }
    internal void Close() {
        if(opening!=null)opening.Cancel();
        if(open)mciSendString("close "+alias,null,0,IntPtr.Zero);
        open=Playing=false;Duration=0;
        mutedPosition=0;silent.Reset();
        if(previewFolder!=null){CleanFolder(previewFolder);previewFolder=null;}
    }
    static void CleanFolder(string folder){try{Directory.Delete(folder,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    public void Dispose(){Close();}
}
