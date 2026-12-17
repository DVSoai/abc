using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;


partial class StudioClone {
    Control AutomationStudio() {
        var templates=new[]{"Video → chuyển mã MP4","Video → STT → SRT","Văn bản → TTS","Video → STT → dự án Edit",
            "Xuất bản · YouTube riêng tư","Xuất bản · TikTok","Xuất bản · Facebook Reels","Xuất bản · API riêng"};
        string[][] presets={new[]{"start","video","convert","done"},new[]{"start","video","stt","done"},
            new[]{"start","text","tts","done"},new[]{"start","video","stt","edit","done"},
            new[]{"start","video","youtube","done"},new[]{"start","video","tiktok","done"},
            new[]{"start","video","facebook","done"},new[]{"start","video","publish-api","done"}};
        var flow=AutoFlow.Template(presets[0]);
        var back=new Stack<string>();var forward=new Stack<string>();
        FlowNode selected=null, linkFrom=null;
        string workflowFile=null;float scale=1;
        CancellationTokenSource running=null;
        var gate=new ManualResetEventSlim(true);bool pauseNext=false;
        var history=new List<string>();
        var mutex=new Mutex(false,@"Local\Rinachi-Studio-Clone-Auto-Schedule");
        var planTimer=new System.Windows.Forms.Timer{Interval=1000};
        bool ownsSchedule=false,showingPlanEditor=false;
        ScheduleBook scheduleBook=null;
        string scheduleError=null;
        string schedulePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Rinachi Studio-clone","AutoSchedules.json");
        try {
            try{ownsSchedule=mutex.WaitOne(0);}catch(AbandonedMutexException){ownsSchedule=true;}
            scheduleBook=new ScheduleBook(schedulePath,ownsSchedule);
            if(!ownsSchedule)scheduleError="Cửa sổ Rinachi khác đang theo dõi lịch.";
        }catch(Exception error){scheduleError=error.Message;}
        var view=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,BackColor=Canvas};
        foreach(var height in new[]{52,51,0,48,45})view.RowStyles.Add(new RowStyle(height==0?SizeType.Percent:SizeType.Absolute,height==0?100:height));
        var trayHeight=new RowStyle(SizeType.Absolute,0);
        view.RowStyles.Add(trayHeight);
        var undo=SettingsButton("Hoàn tác",106);undo.LineIcon="reset";
        var redo=SettingsButton("Làm lại",83);
        var pick=SettingsCombo("Mẫu quy trình",templates);pick.Width=280;
        var use=SettingsButton("Dùng mẫu",112);use.LineIcon="nodes";
        var automatic=SettingsButton("Lịch tự động",112);
        automatic.LineIcon="nodes";
        var remove=SettingsButton("Xóa node",91);
        var save=SettingsButton("Lưu",69);save.LineIcon="save";
        var open=SettingsButton("Mở",69);open.LineIcon="folder";
        var toolbar=SpeechActions(PanelColor,undo,redo,pick,use,automatic,remove,save,open);toolbar.WrapContents=false;
        view.Controls.Add(toolbar,0,0);
        var start=SettingsButton("Khởi động luồng tự động hóa",241,true);
        var pause=SettingsButton("Tạm dừng sau bước",152);
        var check=SettingsButton("Kiểm tra",94);
        var resume=SettingsButton("Tiếp tục lượt",116);
        var stop=SettingsButton("Dừng",69);
        var logButton=SettingsButton("Tiến độ, lịch sử",163);logButton.LineIcon="list";
        var runBar=SpeechActions(PanelColor,start,pause,check,resume,stop,logButton);runBar.WrapContents=false;
        view.Controls.Add(runBar,0,1);
        var middle=new TableLayoutPanel{ColumnCount=3,RowCount=1,Dock=DockStyle.Fill,Margin=Padding.Empty};
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,181));middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        var inspectorWidth=new ColumnStyle(SizeType.Absolute,237);
        middle.ColumnStyles.Add(inspectorWidth);
        view.Controls.Add(middle,0,2);

        var palette=Card();palette.Padding=new Padding(9);palette.RowCount=3;
        palette.RowStyles.Add(new RowStyle(SizeType.Absolute,28));palette.RowStyles.Add(new RowStyle(SizeType.Absolute,35));
        palette.RowStyles.Add(new RowStyle(SizeType.Percent,100));palette.Controls.Add(SettingsText("Khối chức năng",11,true),0,0);
        var search=SettingsInput("Tìm khối chức năng","",false);
        palette.Controls.Add(new SettingsEditSurface(search){Dock=DockStyle.Fill},0,1);
        var paletteList=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
        StudioShapes.ThemeNativeDark(paletteList);
        palette.Controls.Add(paletteList,0,2);middle.Controls.Add(palette,0,0);

        var center=Card();center.Padding=new Padding(6);center.RowCount=2;
        center.RowStyles.Add(new RowStyle(SizeType.Absolute,42));center.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var percent=SettingsText("100%",9,false,true);percent.Margin=new Padding(0,10,7,0);percent.AccessibleName="Mức thu phóng";
        var toolsTip=new ToolTip();view.Disposed+=delegate{toolsTip.Dispose();};
        Func<string,string,WorkspaceButton> graphButton=(name,icon)=>{
            var button=SettingsButton("",43);button.Height=33;button.AccessibleName=name;button.LineIcon=icon;
            button.Padding=Padding.Empty;button.Margin=new Padding(2,2,2,1);
            toolsTip.SetToolTip(button,name);return button;
        };
        var fit=graphButton("Vừa khung","fit");var larger=graphButton("Phóng to","zoom-in");var smaller=graphButton("Thu nhỏ","zoom-out");
        var configureGraph=graphButton("Cấu hình node","configure");SettingsSelect(configureGraph,true);
        var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty,BackColor=PanelColor};
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var canvasTitle=SettingsText("Sơ đồ quy trình",9,true);canvasTitle.Anchor=AnchorStyles.Left;header.Controls.Add(canvasTitle,0,0);
        var graphTools=SpeechActions(PanelColor,percent,fit,larger,smaller,configureGraph);
        graphTools.WrapContents=false;header.Controls.Add(graphTools,1,0);
        center.Controls.Add(header,0,0);
        var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Canvas};
        StudioShapes.ThemeNativeDark(scroll);
        var graph=new FlowCanvas{Location=Point.Empty,BackColor=Canvas,AccessibleName="Sơ đồ quy trình",CanEdit=()=>running==null};
        scroll.Controls.Add(graph);center.Controls.Add(scroll,0,1);middle.Controls.Add(center,1,0);

        var inspector=Card();inspector.Padding=new Padding(9);inspector.RowCount=2;
        inspector.RowStyles.Add(new RowStyle(SizeType.Absolute,29));inspector.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        inspector.Controls.Add(SettingsText("Cấu hình node",11,true),0,0);
        var details=new Panel{Dock=DockStyle.Fill,AutoScroll=true};inspector.Controls.Add(details,0,1);middle.Controls.Add(inspector,2,0);
        StudioShapes.ThemeNativeDark(details);
        bool inspectorVisible=true;
        Action<bool> showInspector=visible=>{
            inspectorVisible=visible;inspector.Visible=visible;inspectorWidth.Width=visible?237:0;
            SettingsSelect(configureGraph,visible);
        };
        configureGraph.Click+=delegate{showInspector(!inspectorVisible);};

        var logLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,BackColor=PanelColor};
        logLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,83));logLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        logLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,131));
        logLayout.Controls.Add(SettingsText("Nhật ký",10,true),0,0);
        var status=SettingsText("Chưa chạy quy trình",9,false,true);status.Dock=DockStyle.Fill;status.AutoEllipsis=true;
        logLayout.Controls.Add(status,1,0);
        var logOpen=SettingsButton("Mở nhật ký",123);logLayout.Controls.Add(logOpen,2,0);view.Controls.Add(logLayout,0,3);
        var outputRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=1,Margin=new Padding(2,1,2,1),BackColor=Canvas};
        outputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,104));
        outputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int width in new[]{98,118,121})outputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));
        var workflowState=SettingsText("Quy trình Auto",8,false,true);workflowState.Anchor=AnchorStyles.Left;
        var outputs=SettingsCombo("Chọn tệp đầu ra","Chọn tệp đầu ra");outputs.Dock=DockStyle.Fill;outputs.Margin=new Padding(0,4,5,0);
        var openFile=SettingsButton("Mở tệp",94);var openFolder=SettingsButton("Mở thư mục",113);var push=SettingsButton("Đưa vào Edit",112);
        openFile.Height=openFolder.Height=push.Height=35;
        outputRow.Controls.Add(workflowState,0,0);outputRow.Controls.Add(outputs,1,0);
        outputRow.Controls.Add(openFile,2,0);outputRow.Controls.Add(openFolder,3,0);outputRow.Controls.Add(push,4,0);
        view.Controls.Add(outputRow,0,4);
        var tray=new AutoProgressTray(scheduleBook,scheduleError,()=>running!=null,()=>ownsSchedule,StudioDialog);
        bool trayOpen=false;
        view.Controls.Add(tray,0,5);
        Action fitTray=delegate{trayHeight.Height=trayOpen?Math.Min(266,Math.Max(163,(int)(view.ClientSize.Height*.32))):0;};
        view.SizeChanged+=delegate{fitTray();};
        Action<bool> toggleTray=value=>{
            trayOpen=value;tray.Visible=value;fitTray();
            logButton.Text=value?"Ẩn tiến độ, lịch sử":"Tiến độ, lịch sử";
            if(value)tray.RefreshPlans();
        };
        tray.CloseRequested+=delegate{toggleTray(false);};
        Action<string> announce=text=>{
            status.Text=text;history.Add(DateTime.Now.ToString("HH:mm:ss")+"  "+text);
            if(history.Count>2000)history.RemoveAt(0);
        };
        tray.Error+=announce;
        Action refreshButtons=delegate {
            bool idle=running==null;
            start.Enabled=idle;pause.Enabled=!idle&&!pauseNext;stop.Enabled=!idle;resume.Enabled=!idle&&(pauseNext||!gate.IsSet);
            check.Enabled=idle;paletteList.Enabled=idle;details.Enabled=idle;automatic.Enabled=scheduleBook!=null&&ownsSchedule&&idle;
            automatic.AccessibleDescription=scheduleError??"Thêm lịch cho quy trình hiện tại";
            undo.Enabled=idle&&back.Count>0;redo.Enabled=idle&&forward.Count>0;remove.Enabled=idle&&selected!=null;use.Enabled=open.Enabled=idle;
            string file=outputs.SelectedItem as string;
            openFile.Enabled=openFolder.Enabled=File.Exists(file);
            push.Enabled=openFile.Enabled&&new[]{".mp4",".mkv",".mov",".avi",".webm",VideoProject.Extension}.Contains(Path.GetExtension(file).ToLowerInvariant());
        };
        Action<string> rememberSnapshot=snapshot=>{back.Push(snapshot);forward.Clear();};
        Action remember=delegate{rememberSnapshot(flow.Serialize());};
        Action redraw=delegate {
            graph.Bind(flow,selected,scale);
            graph.Width=Math.Max(graph.Width,scroll.ClientSize.Width-18);graph.Height=Math.Max(graph.Height,scroll.ClientSize.Height-18);
            percent.Text=Math.Round(scale*100)+"%";refreshButtons();
        };
        scroll.Resize+=delegate{redraw();};
        Action inspect=null;
        inspect=delegate {
            while(details.Controls.Count>0)details.Controls[0].Dispose();
            var stack=SettingsStack();stack.BackColor=PanelColor;details.Controls.Add(stack);
            if(selected==null){
                var hint=SettingsText("Chọn một node trên sơ đồ để chỉnh cài đặt.",9,false,true);
                hint.MaximumSize=new Size(190,0);SettingsAdd(stack,hint);return;
            }
            var node=selected;
            SettingsAdd(stack,SettingsText(node.Title,10,true));
            var previous=flow.Nodes.FirstOrDefault(item=>item.Id==node.Parent);
            if(!AutoFlow.IsTrigger(node.Kind)&&node.Kind!="note") {
                if(node.Inputs==null || previous!=null)
                    SettingsAdd(stack,SettingsText(previous==null?"Đầu vào chưa nối":"Luồng từ: "+previous.Title,8,false,true));
                if(node.Inputs!=null) {
                    foreach(string port in FlowPorts.Data.Where(port=>node.SourceFor(port)!=null)) {
                        var source=flow.Nodes.First(item=>item.Id==node.SourceFor(port));
                        var label=SettingsText(port+" ← "+source.SourceLabel,8,false,true);
                        label.MaximumSize=new Size(190,0);SettingsAdd(stack,label);
                    }
                }
                if(node.Inputs!=null||previous!=null) {
                    var detach=SettingsButton("Ngắt kết nối đầu vào…",175);
                    detach.Click+=delegate {
                        var menu=new ContextMenuStrip();
                        if(previous!=null)menu.Items.Add("Ngắt luồng từ "+previous.Title,null,(s,e)=>{
                            remember();node.Parent=node.ParentFrom=node.ParentTo=null;inspect();redraw();announce("Đã ngắt luồng vào "+node.Title+".");
                        });
                        foreach(string port in FlowPorts.Data.Where(port=>node.SourceFor(port)!=null))
                            menu.Items.Add("Ngắt "+port,null,(s,e)=>{
                                remember();node.SetSource(port,null);inspect();redraw();announce("Đã ngắt cổng "+port+".");
                            });
                        menu.Closed+=(s,e)=>BeginInvoke((Action)menu.Dispose);
                        menu.Show(detach,new Point(0,detach.Height));
                    };
                    SettingsAdd(stack,detach);
                }
            }
            if(node.Kind!="done"&&node.Kind!="note") {
                var from=SettingsButton("Nối đầu ra tới node…",180);
                from.Click+=delegate{linkFrom=node;announce("Chọn node đích để nối từ "+node.Title+".");};
                SettingsAdd(stack,from);
            }
            Action<string> configure=value=>{remember();node.Value=value;announce("Đã cập nhật "+node.Title+".");redraw();};
            if(node.Kind=="translate-local" || node.Kind=="review-ai") {
                try{ConfigureAiNode(stack,flow,node,rememberSnapshot,redraw,announce);}
                catch(Exception error){SettingsAdd(stack,SettingsText(error.Message,8,false,true));}
            } else if(node.Kind=="schedule" || PublishSettings.IsNode(node.Kind)) {
                try {
                    if(node.Kind=="schedule")ConfigureScheduleNode(stack,node,configure,announce);
                    else ConfigurePublishNode(stack,node,configure,announce);
                } catch(Exception error){SettingsAdd(stack,SettingsText(error.Message,8,false,true));}
            } else if(new[]{"video","audio","srt","folder","library","project","current-project","episodes"}.Contains(node.Kind)) {
                var value=SettingsText(string.IsNullOrEmpty(node.Value)?"Chưa chọn nguồn":node.Value,8,false,true);
                value.MaximumSize=new Size(193,0);SettingsAdd(stack,value);
                var browse=SettingsButton(node.Kind=="folder"?"Chọn thư mục":"Chọn tệp đầu vào");browse.LineIcon="folder";
                browse.Click+=delegate {
                    string path=null;
                    if(node.Kind=="folder")using(var directory=new FolderBrowserDialog()){if(directory.ShowDialog(this)==DialogResult.OK)path=directory.SelectedPath;}
                    else using(var file=new OpenFileDialog{Filter=node.Kind=="srt"?"Phụ đề và văn bản|*.srt;*.txt":
                        node.Kind=="project"||node.Kind=="current-project"?"Dự án Rinachi|*.rncclone":
                        "Âm thanh hoặc video|*.mp4;*.mkv;*.mov;*.avi;*.webm;*.wav;*.mp3;*.m4a|Tất cả|*.*",Multiselect=node.Kind=="episodes"}) {
                        if(node.Kind=="library"||node.Kind=="episodes") {
                            string root=LibraryPage.LoadFolder(LibraryPage.Config(false));
                            file.InitialDirectory=Directory.Exists(root)?root:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rinachi Studio-clone","Downloads");
                        }
                        if(file.ShowDialog(this)==DialogResult.OK)path=node.Kind=="episodes"?string.Join(Environment.NewLine,file.FileNames):file.FileName;
                    }
                    if(path==null)return;remember();node.Value=path;value.Text=path;redraw();
                };
                var clear=SettingsButton("Xóa nguồn");
                clear.Click+=delegate{remember();node.Value="";value.Text="Chưa chọn nguồn";redraw();};
                SettingsAdd(stack,browse);SettingsAdd(stack,clear);
                if(node.Kind=="current-project") {
                    var current=SettingsButton("Dùng dự án đang mở",163);
                    current.Enabled=videoEditor!=null;
                    current.Click+=delegate{
                        if(videoEditor==null)return;
                        configure(videoEditor.ProjectPath);value.Text=node.Value;
                        announce("Dùng bản dự án đã lưu trên máy.");
                    };
                    SettingsAdd(stack,current);
                }
            } else if(node.Kind=="note") {
                SettingsAdd(stack,SettingsText("Nội dung ghi chú",9,true));
                var note=new SpeechEditor{Text=node.Value??"",MaxLength=2400,BackColor=SettingsField,AccessibleName="Nội dung ghi chú"};
                SettingsAdd(stack,new SettingsEditSurface(note){Height=168,MinimumSize=new Size(0,168)});
                bool captured=false;
                note.Enter+=delegate{captured=false;};
                note.TextChanged+=delegate{
                    if(!captured){remember();captured=true;}
                    node.Value=note.Text;redraw();
                };
            } else if(node.Kind=="text" || node.Kind=="download-urls" || node.Kind=="download-episodes") {
                bool links=node.Kind=="download-urls"||node.Kind=="download-episodes";
                if(links)SettingsAdd(stack,SettingsText("Một liên kết HTTPS trực tiếp tới tệp video trên mỗi dòng.",8,false,true));
                var input=new SpeechEditor{Text=node.Value??"",BackColor=SettingsField,AccessibleName=node.Title};
                var box=new SettingsEditSurface(input){Height=135,MinimumSize=new Size(0,135)};
                SettingsAdd(stack,box);
                var apply=SettingsButton("Áp dụng",103);
                apply.Click+=delegate{remember();node.Value=input.Text;announce("Đã cập nhật "+node.Title+".");redraw();};SettingsAdd(stack,apply);
            } else if(node.Kind=="condition") {
                string[] values={"video","srt","audio","project","text"};
                var filter=SettingsCombo("Chỉ chạy tiếp khi có","Video","Phụ đề SRT","Âm thanh","Dự án Edit","Văn bản");
                filter.SelectedIndex=Math.Max(0,Array.IndexOf(values,node.Value));
                SettingsAdd(stack,SettingsText("Chỉ chạy tiếp khi có"));SettingsAdd(stack,filter);
                var apply=SettingsButton("Áp dụng",110,true);apply.Click+=delegate{configure(values[filter.SelectedIndex]);};
                SettingsAdd(stack,apply);
            } else if(node.Kind=="translate"||node.Kind=="translate-srt") {
                var sources=new[]{new{Id=AiTranslationRouting.SharedId,Name=AiTranslationRouting.SharedName},
                    new{Id=AiTranslationRouting.GoogleId,Name=AiTranslationRouting.GoogleName}}
                    .Concat(AssistantSource.Options.Select(source=>new{source.Id,source.Name})).ToArray();
                var saved=(node.Value??"").Split('|');
                var provider=SettingsCombo("Nguồn dịch",sources.Select(source=>source.Name).ToArray());
                var language=SettingsCombo("Ngôn ngữ đích",SpeechDetectionPage.LanguageNames.Skip(1).ToArray());
                provider.SelectedIndex=Math.Max(0,Array.FindIndex(sources,source=>source.Id==saved[0]));
                language.SelectedIndex=saved.Length==2?Math.Max(0,Array.IndexOf(SpeechDetectionPage.LanguageCodes,saved[1])-1):0;
                SettingsAdd(stack,SettingsText("Nguồn dịch trong Cấu hình AI"));SettingsAdd(stack,provider);
                SettingsAdd(stack,SettingsText("Ngôn ngữ đích"));SettingsAdd(stack,language);
                var apply=SettingsButton("Áp dụng",110,true);
                apply.Click+=delegate{configure(sources[provider.SelectedIndex].Id+"|"+SpeechDetectionPage.LanguageCodes[language.SelectedIndex+1]);};
                SettingsAdd(stack,apply);
            } else if(node.Kind=="open-edit")SettingsAdd(stack,SettingsText("Chọn dự án trong đầu ra rồi bấm Đưa vào Edit để mở.",8,false,true));
            else if(node.Kind=="render")SettingsAdd(stack,SettingsText("Kết xuất bản dự án đã lưu sang MP4.",8,false,true));
            else if(node.Kind=="dub")SettingsAdd(stack,SettingsText("Dùng SRT đã nối hoặc Whisper có sẵn. Tạo WAV và thay âm thanh trong MP4 bằng giọng Windows.",8,false,true));
            else if(node.Kind=="stt")SettingsAdd(stack,SettingsText("Whisper "+SpeechDetectionPage.PreferredModel+" theo Thiết lập chung.",8,false,true));
            else if(node.Kind=="tts")SettingsAdd(stack,SettingsText("Tạo WAV bằng giọng Windows đã cài.",8,false,true));
        };
        Action<string> fillPalette=filter=>{
            while(paletteList.Controls.Count>0)paletteList.Controls[0].Dispose();
            foreach(var group in new[]{new[]{"KÍCH HOẠT","start","schedule"},new[]{"RINACHI · NGUỒN","library","current-project","text","episodes"},
                new[]{"RINACHI · XỬ LÝ","stt","translate-local","tts","review-ai","open-edit","translate","dub","edit"},new[]{"NGUỒN VÀO","video","folder","srt","audio","project"},
                new[]{"TẢI XUỐNG","download-urls","download-episodes"},new[]{"XỬ LÝ","convert","save","translate-srt","render"},
                new[]{"XUẤT BẢN","youtube","tiktok","facebook","publish-api"},new[]{"ĐIỀU KHIỂN","done","condition","note"}}) {
                var kinds=group.Skip(1).Where(kind=>AutoFlow.Labels[kind].IndexOf(filter,StringComparison.CurrentCultureIgnoreCase)>=0).ToArray();
                if(kinds.Length==0)continue;
                paletteList.Controls.Add(SettingsText(group[0],8,true,true));
                foreach(string kind in kinds) {
                    var button=SettingsButton(AutoFlow.Labels[kind],151);button.Height=31;button.Padding=new Padding(2);
                    button.TextAlign=ContentAlignment.MiddleLeft;
                    if(kind=="translate-local"||kind=="review-ai")button.LineIcon=kind=="translate-local"?"globe":"film";
                    button.Click+=delegate {
                        if(flow.Nodes.Count>=60){announce("Quy trình đã đủ 60 node.");return;}
                        remember();
                        if(AutoFlow.IsTrigger(kind)) {
                            var trigger=flow.Nodes.FirstOrDefault(item=>AutoFlow.IsTrigger(item.Kind));
                            if(trigger!=null) {
                                if(trigger.Kind!=kind){trigger.Kind=kind;trigger.Value="";}
                                selected=trigger;inspect();redraw();return;
                            }
                        }
                        var parent=AutoFlow.IsTrigger(kind)||kind=="note"?null:
                            selected!=null&&selected.Kind!="note"?selected:flow.Nodes.LastOrDefault(item=>item.Kind!="note");
                        while(parent!=null&&parent.Kind=="done")parent=flow.Nodes.FirstOrDefault(n=>n.Id==parent.Parent);
                        if(parent!=null&&!FlowCanvas.AcceptsInitialLink(kind,parent.Kind))parent=null;
                        selected=flow.Add(kind,parent==null?null:parent.Id);
                        if(kind=="note"||kind=="translate-local"||kind=="review-ai")showInspector(true);
                        inspect();redraw();graph.ShowNode(scroll,selected);
                    };
                    paletteList.Controls.Add(button);
                }
            }
        };
        search.TextChanged+=delegate{fillPalette(search.Text.Trim());};fillPalette("");
        graph.Chosen+=node=>{
            if(running!=null)return;
            if(node!=null&&linkFrom!=null) {
                var previous=flow.Serialize();
                try{flow.Connect(linkFrom,node);back.Push(previous);forward.Clear();announce("Đã nối "+linkFrom.Title+" → "+node.Title+".");}
                catch(Exception error){announce(error.Message);}
                linkFrom=null;
            }
            selected=node;inspect();redraw();
        };
        graph.PortChosen+=(node,port)=>{
            if(running!=null)return;
            if(linkFrom!=null) {
                try {
                    var previous=flow.Serialize();
                    string outputPort=FlowPorts.Ports(linkFrom.Kind,true).FirstOrDefault(from=>FlowPorts.Matches(from,port));
                    if(outputPort==null)throw new InvalidOperationException("Node nguồn không có đầu ra phù hợp với cổng "+port+".");
                    flow.ConnectPort(linkFrom,outputPort,node,port);rememberSnapshot(previous);
                    announce("Đã nối "+linkFrom.Title+" → "+port+" của "+node.Title+".");
                }catch(Exception error){announce(error.Message);}
                linkFrom=null;
            }
            showInspector(true);selected=node;inspect();redraw();
        };
        graph.PortsLinked+=(source,from,target,to,moving)=>{
            if(running!=null)return;
            linkFrom=null;
            try {
                string previous=flow.Serialize();
                if(moving==null)flow.ConnectPort(source,from,target,to);
                else flow.MoveConnection(moving,source,from,target,to);
                if(previous!=flow.Serialize())rememberSnapshot(previous);
                announce((moving==null?"Đã nối ":"Đã chuyển dây ")+source.Title+" → "+target.Title+" · "+to+".");
                showInspector(true);selected=target;inspect();redraw();
            } catch(Exception error){announce(error.Message);redraw();}
        };
        graph.WireDisconnected+=connection=>{
            if(running!=null)return;
            try {
                string previous=flow.Serialize();
                flow.Disconnect(connection);rememberSnapshot(previous);
                linkFrom=null;selected=connection.Target;inspect();redraw();
                announce("Đã ngắt dây "+connection.Source.Title+" → "+connection.Target.Title+" · "+connection.To+".");
            } catch(Exception error){announce(error.Message);redraw();}
        };
        graph.WireAborted+=announce;
        graph.Moved+=(node,point)=>{
            if(running!=null)return;remember();node.X=Math.Max(0,Math.Min(10000,point.X));node.Y=Math.Max(0,Math.Min(10000,point.Y));redraw();
        };
        Action<Stack<string>,Stack<string>> step=(source,destination)=>{
            if(source.Count==0)return;destination.Push(flow.Serialize());flow=AutoFlow.Read(source.Pop());selected=linkFrom=null;inspect();redraw();
        };
        undo.Click+=delegate{step(back,forward);};redo.Click+=delegate{step(forward,back);};
        use.Click+=delegate{remember();flow=AutoFlow.Template(presets[pick.SelectedIndex]);selected=linkFrom=null;inspect();redraw();announce("Đã áp dụng mẫu.");};
        remove.Click+=delegate{if(selected==null)return;remember();flow.Remove(selected);selected=linkFrom=null;inspect();redraw();};
        Action<float> zoomBy=change=>{
            float next=Math.Max(.32f,Math.Min(1.8f,scale+change));
            if(Math.Abs(next-scale)<.001f)return;
            var current=scroll.AutoScrollPosition;
            int cx=scroll.ClientSize.Width/2,cy=scroll.ClientSize.Height/2;
            float factor=next/scale;
            scale=next;redraw();
            scroll.AutoScrollPosition=new Point(Math.Max(0,(int)((cx-current.X)*factor-cx)),Math.Max(0,(int)((cy-current.Y)*factor-cy)));
        };
        larger.Click+=delegate{zoomBy(.1f);};
        smaller.Click+=delegate{zoomBy(-.1f);};
        graph.ZoomRequested+=zoomBy;
        fit.Click+=delegate {
            var size=FlowCanvas.ContentSize(flow);
            scale=flow.Nodes.Count==0?1:Math.Max(.32f,Math.Min(1,Math.Min((float)(scroll.ClientSize.Width-16)/size.Width,
                (float)(scroll.ClientSize.Height-16)/size.Height)));
            scroll.AutoScrollPosition=Point.Empty;redraw();
        };
        check.Click+=delegate{try{announce("Quy trình hợp lệ · "+flow.Validate().Length+" node.");}catch(Exception error){announce(error.Message);}};
        save.Click+=delegate {
            try {
                if(workflowFile==null)using(var file=new SaveFileDialog{Filter="Quy trình Rinachi|*.rncflow",DefaultExt="rncflow"}) {
                    if(file.ShowDialog(this)!=DialogResult.OK)return;workflowFile=file.FileName;
                }
                string temporary=workflowFile+"."+Guid.NewGuid().ToString("N")+".tmp";
                try {
                    File.WriteAllText(temporary,flow.Serialize());
                    if(File.Exists(workflowFile))File.Replace(temporary,workflowFile,null);
                    else File.Move(temporary,workflowFile);
                } finally {File.Delete(temporary);}
                workflowState.Text="Đã lưu quy trình";announce("Đã lưu "+Path.GetFileName(workflowFile)+".");
            } catch(Exception error){announce(error.Message);}
        };
        open.Click+=delegate {
            using(var file=new OpenFileDialog{Filter="Quy trình Rinachi|*.rncflow"})if(file.ShowDialog(this)==DialogResult.OK)try {
                if(new FileInfo(file.FileName).Length>1024*1024)throw new IOException("Tệp quy trình vượt quá giới hạn.");
                var restored=AutoFlow.Read(File.ReadAllText(file.FileName));remember();flow=restored;workflowFile=file.FileName;
                selected=linkFrom=null;inspect();redraw();workflowState.Text="Đã mở quy trình";announce("Đã mở quy trình.");
            }catch(Exception error){announce(error.Message);}
        };
        pause.Click+=delegate{pauseNext=true;announce("Sẽ tạm dừng sau bước hiện tại.");refreshButtons();};
        resume.Click+=delegate{pauseNext=false;gate.Set();announce("Đã tiếp tục lượt.");refreshButtons();};
        stop.Click+=delegate{if(running!=null)running.Cancel();gate.Set();};
        Action<Action> ui=action=>{if(!IsDisposed&&IsHandleCreated)Invoke(action);};
        Func<AutoFlow,string,ScheduledFlow,Task> execute=async (snapshot,folder,scheduled)=>{
            var job=new CancellationTokenSource();running=job;pauseNext=false;gate.Set();
            outputs.Items.Clear();outputs.Items.Add("Chọn tệp đầu ra");outputs.SelectedIndex=0;refreshButtons();
            tray.StartProgress();
            var lastNode=snapshot.Nodes.LastOrDefault(node=>node.Kind!="done");
            var runRecord=new AutoRunRecord{Id=Guid.NewGuid().ToString("N"),Output=folder,StartedUtc=DateTime.UtcNow,Route=AutoRunRecord.DescribeRoute(snapshot),
                Name=scheduled!=null?scheduled.Name:workflowFile!=null?Path.GetFileNameWithoutExtension(workflowFile):
                lastNode==null?"Quy trình Auto":lastNode.Title};
            bool keepGoing=tray.ContinueOnError;
            int retries=tray.RetryCount;
            string result="Hoàn tất";
            try {
                Action<string> tiktok=scheduled==null?(Action<string>)(request=>ui(()=>{
                    if(MessageBox.Show(this,request+"\r\n\r\nXác nhận gửi clip này lên TikTok?", "Đăng TikTok",
                        MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)job.Cancel();
                })):null;
                Func<string,bool> reserve=scheduled==null||!scheduled.Schedule.SkipProcessed?null:(Func<string,bool>)(key=>{
                    bool allowed=false;
                    ui(()=>allowed=scheduleBook.ReservePublication(scheduled,key));
                    return allowed;
                });
                Func<string,string> capcutImport=scheduled!=null?null:(Func<string,string>)(words=>{
                    string audio=null;
                    ui(()=>{
                        announce("Đang chờ nhập giọng CapCut Web.");
                        audio=ImportCapCutAutoVoice(words);
                    });
                    return audio;
                });
                await Task.Run(()=>snapshot.Run(folder,job.Token,text=>ui(()=>announce(text)),file=>ui(()=>{
                    outputs.Items.Add(file);outputs.SelectedIndex=outputs.Items.Count-1;
                }),delegate {
                    ui(()=>{if(pauseNext){gate.Reset();announce("Đã tạm dừng sau bước.");refreshButtons();}});
                    gate.Wait(job.Token);
                },tiktok,reserve,update=>ui(()=>tray.Record(update)),keepGoing,retries,capcutImport));
                announce("Đã hoàn tất quy trình.");
            } catch(OperationCanceledException){result="Đã dừng";if(!IsDisposed)announce("Đã dừng quy trình.");}
              catch(Exception error){result="Lỗi · "+error.Message;if(!IsDisposed)announce(error.Message);}
            finally {
                if(scheduled!=null)try{scheduleBook.Complete(scheduled,result);}
                catch(Exception error){if(!IsDisposed)announce(error.Message);}
                running=null;job.Dispose();pauseNext=false;gate.Set();if(!IsDisposed) {
                    runRecord.Files=Math.Max(0,outputs.Items.Count-1);runRecord.Status=result;
                    try{runRecord.Save();tray.ReloadHistory();}catch(Exception error){announce("Chưa lưu được lịch sử · "+error.Message);}
                    refreshButtons();tray.RefreshPlans();
                }
            }
        };
        Func<string,string> chooseDestination=buttonTitle=>{
            using(var destination=StudioDialog("Chọn thư mục lưu đầu ra Auto",680,196)) {
                var panel=SettingsStack();panel.Padding=new Padding(12);
                string previous=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
                var folderInput=SettingsInput("Thư mục đầu ra",Directory.Exists(previous)?previous:"",false);
                SettingsRow(panel,"Thư mục đầu ra",folderInput);
                var browse=SettingsButton("Chọn thư mục",128);browse.LineIcon="folder";
                var run=SettingsButton(buttonTitle,140,true);
                run.Click+=delegate {
                    if(Directory.Exists(folderInput.Text.Trim()))destination.DialogResult=DialogResult.OK;
                    else MessageBox.Show(destination,"Nhập đường dẫn đến thư mục đã có hoặc dùng Chọn thư mục.");
                };
                browse.Click+=delegate {
                    using(var picker=new FolderBrowserDialog{SelectedPath=folderInput.Text.Trim()})
                        if(picker.ShowDialog(destination)==DialogResult.OK)folderInput.Text=picker.SelectedPath;
                };
                SettingsAdd(panel,SpeechActions(panel.BackColor,browse,run));destination.Controls.Add(panel);destination.AcceptButton=run;
                return destination.ShowDialog(this)==DialogResult.OK?Path.GetFullPath(folderInput.Text.Trim()):null;
            }
        };
        Func<AutoFlow,bool,bool> confirmPublish=(snapshot,scheduled)=>{
            var nodes=snapshot.Nodes.Where(node=>PublishSettings.IsNode(node.Kind)&&PublishSettings.Read(node).Live).ToArray();
            if(nodes.Length==0)return true;
            if(scheduled&&nodes.Any(node=>node.Kind=="tiktok"))
                throw new InvalidOperationException("TikTok cần xác nhận từng clip. Có thể chạy thủ công hoặc đặt lịch chạy thử TikTok.");
            string modes=string.Join("\r\n",nodes.Select(node=>{
                var value=PublishSettings.Read(node);
                return node.Title+" · "+(node.Kind=="publish-api"?value.Target:PublishPrivacyName(value.Privacy))+
                    (node.Kind!="publish-api"&&!string.IsNullOrWhiteSpace(value.Target)?" · "+value.Target:"");
            }));
            return MessageBox.Show(this,(scheduled?"Cho phép lịch này tự gửi video khi đến giờ?":"Chạy các bước gửi video sau?")+"\r\n\r\n"+modes,
                "Xác nhận xuất bản",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
        };
        start.Click+=async delegate {
            if(running!=null||showingPlanEditor)return;
            showingPlanEditor=true;
            try {
                var snapshot=AutoFlow.Read(flow.Serialize());
                var missing=snapshot.MissingResources();
                string folder=chooseDestination("Chạy");
                if(folder==null||!confirmPublish(snapshot,false))return;
                if(!EnsureTaskResources("Chạy quy trình Auto",missing)){announce("Đã hủy lượt chạy Auto.");return;}
                snapshot.Validate();
                await execute(snapshot,folder,null);
            } catch(Exception error){announce(error.Message);}
            finally{showingPlanEditor=false;}
        };
        automatic.Click+=delegate {
            if(scheduleBook==null||!ownsSchedule||running!=null)return;
            showingPlanEditor=true;
            try {
                var snapshot=AutoFlow.Read(flow.Serialize());snapshot.Validate();
                if(snapshot.RequiresCapCutWeb())throw new InvalidOperationException("CapCut Web cần nhập tệp giọng đọc. Hãy chạy thủ công hoặc chọn nguồn giọng tự động.");
                var trigger=snapshot.Nodes.SingleOrDefault(node=>node.Kind=="schedule");
                if(trigger==null){announce("Thêm node Lịch chạy từ nhóm Kích hoạt và áp dụng giờ chạy trước.");return;}
                var schedule=AutoSchedule.Read(trigger.Value);
                if(!schedule.Next(DateTime.UtcNow,TimeZoneInfo.Local).HasValue)throw new InvalidOperationException("Lịch đang tắt hoặc thời điểm đã qua.");
                string folder=chooseDestination("Thêm lịch");if(folder==null||!confirmPublish(snapshot,true))return;
                var plan=scheduleBook.Arm(workflowFile==null?"Quy trình Auto":Path.GetFileNameWithoutExtension(workflowFile),snapshot.Serialize(),folder,schedule,
                    DateTime.UtcNow,TimeZoneInfo.Local);
                announce("Đã bật lịch tự động · "+plan.NextUtc.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm"));
                toggleTray(true);tray.SelectTab(1);
            } catch(Exception error){announce(error.Message);}
            finally{showingPlanEditor=false;}
        };
        planTimer.Tick+=async delegate {
            if(running!=null||showingPlanEditor)return;
            try {
                if(!ownsSchedule) {
                    try{ownsSchedule=mutex.WaitOne(0);}catch(AbandonedMutexException){ownsSchedule=true;}
                    if(!ownsSchedule)return;
                    scheduleBook=new ScheduleBook(schedulePath);
                    scheduleError=null;tray.SetScheduleBook(scheduleBook);refreshButtons();
                }
                if(scheduleBook==null)return;
                var plan=scheduleBook.Claim(DateTime.UtcNow,TimeZoneInfo.Local);
                if(plan==null)return;
                try {
                    var snapshot=AutoFlow.Read(plan.Workflow);
                    if(snapshot.Nodes.Any(node=>node.Kind=="tiktok"&&PublishSettings.Read(node).Live))
                        throw new InvalidOperationException("TikTok cần xác nhận trực tiếp.");
                    if(!Directory.Exists(plan.Output))throw new DirectoryNotFoundException("Thư mục đầu ra lịch chạy không còn.");
                    announce("Đến lịch · "+plan.Name);await execute(snapshot,plan.Output,plan);
                } catch(Exception error){scheduleBook.Complete(plan,"Lỗi · "+error.Message);announce(error.Message);}
            }catch(Exception error){planTimer.Stop();announce("Lịch tự động đã dừng · "+error.Message);}
        };
        tray.OpenRequested+=item=>{
            if(item==null||running!=null)return;
            try {
                var restored=AutoFlow.Read(item.Workflow);remember();flow=restored;
                selected=linkFrom=null;workflowFile=null;inspect();redraw();workflowState.Text="Sơ đồ đã chọn";
            }catch(Exception error){announce(error.Message);}
        };
        logButton.Click+=delegate{toggleTray(!trayOpen);};
        logOpen.Click+=delegate {
            using(var dialog=StudioDialog("Nhật ký Auto",760,495)) {
                var panel=Card();panel.RowCount=3;
                panel.RowStyles.Add(new RowStyle(SizeType.Absolute,43));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                panel.RowStyles.Add(new RowStyle(SizeType.Absolute,39));
                panel.Controls.Add(SettingsText("Nhật ký hoạt động",13,true),0,0);
                var text=new SpeechEditor{Dock=DockStyle.Fill,ReadOnly=true,BackColor=Canvas,AccessibleName="Nhật ký hoạt động",
                    Text=string.Join(Environment.NewLine,history)};
                panel.Controls.Add(new SettingsEditSurface(text){Dock=DockStyle.Fill},0,1);
                var close=SettingsButton("Đóng",85);close.Click+=delegate{dialog.Close();};panel.Controls.Add(SpeechActions(PanelColor,close),0,2);
                dialog.Controls.Add(panel);dialog.CancelButton=close;
                using(var timer=new System.Windows.Forms.Timer{Interval=400}) {
                    timer.Tick+=delegate{var latest=string.Join(Environment.NewLine,history);if(text.Text!=latest)text.Text=latest;};
                    timer.Start();dialog.ShowDialog(this);
                }
            }
        };
        outputs.SelectedIndexChanged+=delegate{
            var file=outputs.SelectedItem as string;
            openFile.Text=string.Equals(Path.GetExtension(file),".srt",StringComparison.OrdinalIgnoreCase)?"Xem phụ đề":"Mở tệp";
            refreshButtons();
        };
        Action<string> shell=path=>{try {Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}catch(Exception error){announce(error.Message);}};
        openFile.Click+=delegate{
            var file=outputs.SelectedItem as string;
            if(!File.Exists(file))return;
            try {
                if(string.Equals(Path.GetExtension(file),".srt",StringComparison.OrdinalIgnoreCase))PreviewAutoSubtitle(file);
                else shell(file);
            }catch(Exception error){announce(error.Message);}
        };
        openFolder.Click+=delegate{shell(Path.GetDirectoryName((string)outputs.SelectedItem));};
        push.Click+=delegate {
            try{string file=(string)outputs.SelectedItem;
                if(Path.GetExtension(file)!=VideoProject.Extension) {
                    Directory.CreateDirectory(ProjectsFolder);
                    string path=VoiceExport.Reserve(Path.Combine(ProjectsFolder,Path.GetFileNameWithoutExtension(file)+VideoProject.Extension),new string[0]);
                    new VideoProject{Name=Path.GetFileNameWithoutExtension(file),Source=file}.Save(path);file=path;
                }
                OpenVideoProject(file,null);
            }catch(Exception error){announce(error.Message);}
        };
        FormClosing+=delegate(object sender,FormClosingEventArgs e){
            if(running!=null){running.Cancel();gate.Set();e.Cancel=true;announce("Đang dừng Auto. Có thể đóng khi tác vụ dừng.");}
        };
        planTimer.Start();
        Disposed+=delegate{
            planTimer.Dispose();if(running!=null)running.Cancel();gate.Set();
            if(ownsSchedule)mutex.ReleaseMutex();mutex.Dispose();
        };
        inspect();redraw();return view;
    }

    static string ScheduleModeName(string value) {
        switch(value){case "interval":return "Theo chu kỳ";case "daily":return "Mỗi ngày";
            case "weekly":return "Ngày trong tuần";default:return "Ngày/giờ tùy chọn";}
    }

    sealed class FlowCanvas : Panel {
        const int NodeWidth=212, PortTop=52, PortSpacing=17;
        const string Video=FlowPorts.Video, Caption=FlowPorts.Caption, Audio=FlowPorts.Audio, Project=FlowPorts.Project,
            Words=FlowPorts.Words, Condition=FlowPorts.Condition, Any=FlowPorts.Any, Input=FlowPorts.Input;

        static readonly Dictionary<string,string> Descriptions=new Dictionary<string,string>{
            {"start","Chạy khi bấm nút"},{"schedule","Chạy theo lịch đã đặt"},{"video","Chọn một hoặc nhiều video"},
            {"convert","MP4 · H.264 · AAC"},{"review-ai","Viết lời dẫn · tạo giọng · dựng timeline"},
            {"translate-local","M2M100 · giữ thời gian SRT"},{"stt","Nhận dạng lời thoại · xuất SRT"},
            {"tts","Đọc văn bản hoặc SRT"},{"done","Kết thúc quy trình"},{"youtube","YouTube Data API · OAuth"},
            {"edit","Tạo timeline từ các tệp đã nối"},{"translate-srt","Dịch các câu trong tệp SRT"}
        };

        static Color PortColor(string name) {
            switch(name){
                case Video:return Color.FromArgb(101,179,249);
                case Caption:return Color.FromArgb(251,182,69);
                case Audio:return Color.FromArgb(57,204,189);
                case Project:return Color.FromArgb(167,185,224);
                case Any:case Input:case Condition:return Color.FromArgb(103,211,142);
                default:return Color.FromArgb(170,183,199);
            }
        }
        static int HeightFor(FlowNode node) {
            return node.Kind=="note"?111:PortTop+PortSpacing*Math.Max(FlowPorts.Ports(node.Kind,false).Length,FlowPorts.Ports(node.Kind,true).Length)+5;
        }
        sealed class PortHit {
            internal FlowNode Node;
            internal string Name;
            internal bool Output;
            internal PointF Position;
        }
        AutoFlow flow;
        FlowNode selection, dragging;
        FlowConnection[] connections=new FlowConnection[0];
        FlowConnection selectedWire, movingWire;
        PortHit wire, hover, grabbed;
        Point pointer;
        Point mouse, here;
        bool movedWire;
        float scale=1;
        internal event Action<FlowNode> Chosen;
        internal event Action<FlowNode,string> PortChosen;
        internal event Action<FlowNode,string,FlowNode,string,FlowConnection> PortsLinked;
        internal event Action<FlowConnection> WireDisconnected;
        internal event Action<string> WireAborted;
        internal event Action<FlowNode,Point> Moved;
        internal event Action<float> ZoomRequested;
        internal Func<bool> CanEdit;
        internal FlowCanvas(){DoubleBuffered=true;ResizeRedraw=true;TabStop=true;SetStyle(ControlStyles.Selectable,true);}
        internal static bool AcceptsInitialLink(string target,string source){
            if(target=="translate-local")return FlowPorts.Ports(source,true).Any(port=>port==Caption||port==Words);
            return target!="review-ai"||FlowPorts.Ports(source,true).Contains(Video);
        }
        internal void Bind(AutoFlow model,FlowNode selected,float zoom) {
            if((flow!=model||scale!=zoom)&&wire!=null)ResetWire();
            flow=model;selection=selected;scale=zoom;
            connections=model.Connections().ToArray();
            if(selectedWire!=null)selectedWire=connections.FirstOrDefault(link=>link.SameAs(selectedWire));
            var size=ContentSize(model);
            Width=Math.Max(490,(int)Math.Ceiling(size.Width*scale));
            Height=Math.Max(270,(int)Math.Ceiling(size.Height*scale));Invalidate();
        }
        internal static Size ContentSize(AutoFlow model) {
            return model.Nodes.Count==0?new Size(490,270):new Size(model.Nodes.Max(n=>n.X)+NodeWidth+31,
                model.Nodes.Max(n=>n.Y+HeightFor(n))+31);
        }
        RectangleF BoundsFor(FlowNode node) {
            Point p=node==dragging?here:new Point(node.X,node.Y);
            return new RectangleF(p.X*scale,p.Y*scale,NodeWidth*scale,HeightFor(node)*scale);
        }
        PointF PortPoint(RectangleF bounds,bool right,int index) {
            return new PointF(right?bounds.Right:bounds.Left,bounds.Top+(PortTop+PortSpacing*index)*scale);
        }
        PortHit Endpoint(FlowConnection connection,bool output) {
            var node=output?connection.Source:connection.Target;
            string name=output?connection.From:connection.To;
            int index=Array.IndexOf(FlowPorts.Ports(node.Kind,output),name);
            return new PortHit{Node=node,Name=name,Output=output,Position=PortPoint(BoundsFor(node),output,index)};
        }
        GraphicsPath WirePath(PointF from,PointF to) {
            float curve=Math.Max(20*scale,Math.Min(54*scale,Math.Abs(to.X-from.X)*.42f));
            var path=new GraphicsPath();
            path.AddBezier(from,new PointF(from.X+curve,from.Y),new PointF(to.X-curve,to.Y),to);
            return path;
        }
        void DrawWire(Graphics graphics,PointF from,PointF to,Color color,float thickness) {
            using(var path=WirePath(from,to))
            using(var pen=new Pen(color,Math.Max(1,thickness*scale)))graphics.DrawPath(pen,path);
        }
        FlowConnection HitWire(Point point) {
            if(flow.Nodes.Any(node=>BoundsFor(node).Contains(point)))return null;
            using(var hit=new Pen(Color.Black,Math.Max(10,7*scale))) {
                for(int index=connections.Length-1;index>=0;index--) {
                    var link=connections[index];
                    var from=Endpoint(link,true).Position;var to=Endpoint(link,false).Position;
                    if(point.Y<Math.Min(from.Y,to.Y)-6||point.Y>Math.Max(from.Y,to.Y)+6||
                        point.X<Math.Min(from.X,to.X)-60*scale||point.X>Math.Max(from.X,to.X)+60*scale)continue;
                    using(var path=WirePath(from,to))if(path.IsOutlineVisible(point,hit))return link;
                }
            }
            return null;
        }
        void DrawPorts(Graphics graphics,FlowNode node,Font font,bool right) {
            var names=FlowPorts.Ports(node.Kind,right);
            var bounds=BoundsFor(node);
            for(int index=0;index<names.Length;index++) {
                var point=PortPoint(bounds,right,index);
                float radius=Math.Max(2.5f,3.5f*scale);
                using(var circle=new SolidBrush(PortColor(names[index])))
                    graphics.FillEllipse(circle,point.X-radius,point.Y-radius,radius*2,radius*2);
                int inset=Math.Max(4,(int)(7*scale));int half=(int)(bounds.Width/2)-2*inset;
                int height=Math.Max(10,(int)(PortSpacing*scale));
                var label=new Rectangle(right?(int)bounds.Right-half-inset:(int)bounds.Left+inset,(int)point.Y-height/2,half,height);
                TextRenderer.DrawText(graphics,names[index],font,label,Muted,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|
                    TextFormatFlags.EndEllipsis|(right?TextFormatFlags.Right:TextFormatFlags.Left));
            }
        }
        internal void ShowNode(Panel viewport,FlowNode node) {
            var visible=viewport.AutoScrollPosition;
            var box=BoundsFor(node);
            if(box.Right>-visible.X+viewport.ClientSize.Width || box.Bottom>-visible.Y+viewport.ClientSize.Height)
                viewport.AutoScrollPosition=new Point(Math.Max(0,(int)box.Right-viewport.ClientSize.Width+20),
                    Math.Max(0,(int)box.Bottom-viewport.ClientSize.Height+20));
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);if(flow==null)return;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var dots=new SolidBrush(Color.FromArgb(43,53,68)))
                for(int y=e.ClipRectangle.Top/17*17;y<e.ClipRectangle.Bottom;y+=17)
                    for(int x=e.ClipRectangle.Left/17*17;x<e.ClipRectangle.Right;x+=17)e.Graphics.FillEllipse(dots,x,y,2,2);
            foreach(var connection in connections) {
                bool active=connection.SameAs(selectedWire);
                Color color=PortColor(connection.From);
                if(movedWire&&connection.SameAs(movingWire))color=Color.FromArgb(70,color);
                DrawWire(e.Graphics,Endpoint(connection,true).Position,Endpoint(connection,false).Position,color,active?3.1f:1.6f);
            }
            foreach(var node in flow.Nodes) {
                var r=Rectangle.Round(BoundsFor(node));if(r.Width<10)continue;
                if(node.Kind=="note") {
                    using(var shape=StudioShapes.Round(r,7))
                    using(var background=new SolidBrush(Color.FromArgb(34,40,54)))
                    using(var line=new Pen(node==selection?Accent:SettingsBorder)) {
                        e.Graphics.FillPath(background,shape);e.Graphics.DrawPath(line,shape);
                    }
                    int headerHeight=Math.Max(13,(int)(25*scale));
                    using(var band=new SolidBrush(node==selection?SettingsSelection:Color.FromArgb(48,56,79)))
                        e.Graphics.FillRectangle(band,r.X+3,r.Y+3,r.Width-6,headerHeight);
                    using(var font=new Font(Font.FontFamily,Math.Max(6,Font.Size*scale),FontStyle.Bold))
                        TextRenderer.DrawText(e.Graphics,"Ghi chú",font,new Rectangle(r.X+7,r.Y+3,r.Width-14,headerHeight),Ink,
                            TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
                    using(var font=new Font(Font.FontFamily,Math.Max(6,(Font.Size-.4f)*scale))) {
                        var bounds=new Rectangle(r.X+8,r.Y+headerHeight+8,r.Width-16,Math.Max(1,r.Height-headerHeight-13));
                        var text=string.IsNullOrWhiteSpace(node.Value)?"Ghi chú trên sơ đồ":node.Value;
                        TextRenderer.DrawText(e.Graphics,text,font,bounds,string.IsNullOrWhiteSpace(node.Value)?Muted:Ink,
                            TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
                    }
                    continue;
                }
                using(var shape=StudioShapes.Round(r,7))
                using(var bg=new SolidBrush(PanelColor))
                using(var rim=new Pen(node==selection?Accent:SettingsBorder)) {
                    e.Graphics.FillPath(bg,shape);e.Graphics.DrawPath(rim,shape);
                    var state=e.Graphics.Save();
                    e.Graphics.SetClip(shape);
                    using(var band=new SolidBrush(AutoFlow.IsTrigger(node.Kind)?Color.FromArgb(38,58,52):
                        node==selection?SettingsSelection:SettingsField))
                        e.Graphics.FillRectangle(band,r.X,r.Y,r.Width,26*scale);
                    e.Graphics.Restore(state);
                }
                using(var titleFont=new Font(Font.FontFamily,Math.Max(6,9f*scale),FontStyle.Bold))
                using(var portFont=new Font(Font.FontFamily,Math.Max(5,7.5f*scale))) {
                    int inset=Math.Max(4,(int)(8*scale));
                    string icon=node.Kind=="translate-local"?"globe":new[]{"review-ai","video","convert"}.Contains(node.Kind)?"film":null;
                    if(icon!=null) {
                        int size=Math.Max(9,(int)(16*scale));
                        SettingsIcons.DrawAction(e.Graphics,new Rectangle(r.X+inset,r.Y+((int)(26*scale)-size)/2,size,size),icon,Ink);
                        inset+=size+3;
                    }
                    TextRenderer.DrawText(e.Graphics,node.Title,titleFont,new Rectangle(r.X+inset,r.Y,r.Width-2*inset,(int)(26*scale)),
                        Ink,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
                    string description;
                    if(Descriptions.TryGetValue(node.Kind,out description))
                        TextRenderer.DrawText(e.Graphics,description,portFont,new Rectangle(r.X+inset,r.Y+(int)(28*scale),r.Width-2*inset,(int)(18*scale)),
                            Muted,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
                    DrawPorts(e.Graphics,node,portFont,false);DrawPorts(e.Graphics,node,portFont,true);
                }
            }
            if(selectedWire!=null&&(wire==null||!movedWire)) {
                var start=Endpoint(selectedWire,true);var end=Endpoint(selectedWire,false);
                Ring(e.Graphics,start.Position,PortColor(start.Name));Ring(e.Graphics,end.Position,PortColor(start.Name));
            }
            if(wire!=null&&movedWire) {
                Color color=hover==null||Compatible(wire,hover)?PortColor(wire.Name):Color.FromArgb(247,126,127);
                PointF next=hover==null?(PointF)pointer:hover.Position;
                DrawWire(e.Graphics,wire.Output?wire.Position:next,wire.Output?next:wire.Position,color,2.2f);
                if(hover!=null)Ring(e.Graphics,hover.Position,color);
                Ring(e.Graphics,wire.Position,PortColor(wire.Name));
            } else if(hover!=null)Ring(e.Graphics,hover.Position,PortColor(hover.Name));
        }
        void Ring(Graphics graphics,PointF point,Color color) {
            float radius=Math.Max(4,5f*scale);
            using(var pen=new Pen(color,1.5f))graphics.DrawEllipse(pen,point.X-radius,point.Y-radius,2*radius,2*radius);
        }
        static bool Compatible(PortHit from,PortHit to) {
            return from.Node!=to.Node&&from.Output!=to.Output&&
                (from.Output?FlowPorts.Matches(from.Name,to.Name):FlowPorts.Matches(to.Name,from.Name));
        }
        PortHit HitPort(Point point) {
            float width=Math.Max(7,8*scale),height=Math.Max(4,6*scale);
            foreach(var node in flow.Nodes.AsEnumerable().Reverse()) {
                var bounds=BoundsFor(node);
                PortHit nearest=null;
                float distance=height+1;
                foreach(bool output in new[]{true,false}) {
                    var names=FlowPorts.Ports(node.Kind,output);
                    for(int index=0;index<names.Length;index++) {
                        var pin=PortPoint(bounds,output,index);
                        float vertical=Math.Abs(point.Y-pin.Y);
                        if(Math.Abs(point.X-pin.X)<=width&&vertical<=height&&vertical<distance) {
                            nearest=new PortHit{Node=node,Name=names[index],Output=output,Position=pin};distance=vertical;
                        }
                    }
                }
                if(nearest!=null||bounds.Contains(point))return nearest;
            }
            return null;
        }
        protected override void OnMouseWheel(MouseEventArgs e) {
            if(wire!=null)return;
            if((ModifierKeys&Keys.Control)==Keys.Control&&ZoomRequested!=null)ZoomRequested(e.Delta>0?.1f:-.1f);
            else base.OnMouseWheel(e);
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            if(flow==null||(CanEdit!=null&&!CanEdit()))return;
            var port=HitPort(e.Location);
            var connection=port==null?HitWire(e.Location):ConnectionAt(port);
            if(e.Button==MouseButtons.Right) {
                if(connection!=null)ShowWireMenu(connection,e.Location);
                return;
            }
            if(e.Button!=MouseButtons.Left)return;
            Focus();
            if(port!=null) {
                if(connection!=null||port.Output) {
                    selectedWire=movingWire=connection;
                    grabbed=port;wire=connection==null?port:Endpoint(connection,!port.Output);
                    hover=null;pointer=mouse=e.Location;movedWire=false;
                    Capture=true;Cursor=Cursors.Cross;Invalidate();
                } else if(PortChosen!=null) {
                    selectedWire=null;PortChosen(port.Node,port.Name);
                }
                return;
            }
            selectedWire=connection;
            if(connection!=null){Invalidate();return;}
            var item=flow.Nodes.LastOrDefault(n=>BoundsFor(n).Contains(e.Location));if(Chosen!=null)Chosen(item);
            if(item==null)return;dragging=item;mouse=e.Location;here=new Point(item.X,item.Y);Capture=true;
        }
        FlowConnection ConnectionAt(PortHit port) {
            if(port.Output) {
                return selectedWire!=null&&selectedWire.Source==port.Node&&selectedWire.From==port.Name?selectedWire:null;
            }
            return connections.LastOrDefault(link=>link.Target==port.Node&&link.To==port.Name);
        }
        void ShowWireMenu(FlowConnection connection,Point location) {
            Focus();selectedWire=connection;Invalidate();
            var menu=new ContextMenuStrip();
            var disconnect=new ToolStripMenuItem("Ngắt dây"){ShortcutKeyDisplayString="Delete"};
            menu.Items.Add(disconnect);
            disconnect.Click+=delegate{if(WireDisconnected!=null&&(CanEdit==null||CanEdit()))WireDisconnected(connection);};
            menu.Closed+=delegate{BeginInvoke((Action)menu.Dispose);};
            menu.Show(this,location);
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);if(flow==null)return;
            if(dragging==null){
                pointer=e.Location;hover=HitPort(pointer);
                if(wire!=null&&(Math.Abs(pointer.X-mouse.X)>=4||Math.Abs(pointer.Y-mouse.Y)>=4))movedWire=true;
                Cursor=wire!=null?(hover==null||Compatible(wire,hover)?Cursors.Cross:Cursors.No):
                    (hover!=null||HitWire(pointer)!=null?Cursors.Hand:Cursors.Default);
                Invalidate();return;
            }
            here=new Point(dragging.X+(int)((e.X-mouse.X)/scale),dragging.Y+(int)((e.Y-mouse.Y)/scale));Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            base.OnMouseUp(e);
            if(e.Button!=MouseButtons.Left)return;
            if(wire!=null) {
                var anchor=wire;var start=grabbed;var moved=movingWire;var drop=HitPort(e.Location);
                bool dragged=movedWire||Math.Abs(e.X-mouse.X)>=4||Math.Abs(e.Y-mouse.Y)>=4;
                bool blank=drop==null&&ClientRectangle.Contains(e.Location)&&
                    (Parent==null||Parent.ClientRectangle.Contains(Parent.PointToClient(PointToScreen(e.Location))))&&
                    !flow.Nodes.Any(item=>BoundsFor(item).Contains(e.Location))&&HitWire(e.Location)==null;
                ResetWire();
                if(!dragged){if(!start.Output&&PortChosen!=null)PortChosen(start.Node,start.Name);return;}
                if(drop!=null&&drop.Node==start.Node&&drop.Name==start.Name&&drop.Output==start.Output)return;
                if(drop!=null&&anchor.Output!=drop.Output&&PortsLinked!=null) {
                    var source=anchor.Output?anchor:drop;var target=anchor.Output?drop:anchor;
                    PortsLinked(source.Node,source.Name,target.Node,target.Name,moved);
                } else if(blank&&moved!=null&&WireDisconnected!=null)WireDisconnected(moved);
                else if(drop!=null&&WireAborted!=null)WireAborted(anchor.Output?"Thả dây vào cổng đầu vào.":"Thả dây vào cổng đầu ra.");
                return;
            }
            var node=dragging;dragging=null;Capture=false;
            if(node!=null&&(node.X!=here.X||node.Y!=here.Y)&&Moved!=null)Moved(node,here);
        }
        void ResetWire() {
            wire=hover=grabbed=null;movingWire=null;movedWire=false;Capture=false;Cursor=Cursors.Default;Invalidate();
        }
        protected override void OnMouseCaptureChanged(EventArgs e) {
            base.OnMouseCaptureChanged(e);
            if(!Capture&&wire!=null)ResetWire();
            if(!Capture&&dragging!=null){dragging=null;Invalidate();}
        }
        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e);
            if(wire==null){hover=null;Cursor=Cursors.Default;Invalidate();}
        }
        protected override bool ProcessCmdKey(ref Message message,Keys keyData) {
            if(wire!=null&&keyData==Keys.Escape){ResetWire();return true;}
            if(selectedWire!=null&&keyData==Keys.Escape){selectedWire=null;Invalidate();return true;}
            if(keyData==Keys.Delete&&wire==null&&selectedWire!=null&&WireDisconnected!=null&&(CanEdit==null||CanEdit())) {
                WireDisconnected(selectedWire);return true;
            }
            return base.ProcessCmdKey(ref message,keyData);
        }
    }
}
