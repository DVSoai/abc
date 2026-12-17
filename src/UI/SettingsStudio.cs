using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Speech.Synthesis;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class StudioClone {
    const int ReviewSettingsPage=3;

    sealed class SettingsValue {
        internal int Page;
        internal Func<string> Read;
        internal Action Reset;
        internal string Saved;
    }

    static Color SettingsSurface=Color.FromArgb(23,28,36);
    static Color SettingsField=Color.FromArgb(35,43,56);
    static Color SettingsBorder=Color.FromArgb(55,67,87);
    static Color SettingsSelection=Color.FromArgb(39,53,76);

    static TableLayoutPanel SettingsStack() {
        return new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
            ColumnCount=1,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=SettingsSurface};
    }

    static void SettingsAdd(TableLayoutPanel host,Control item) {
        int row=host.RowCount++;
        host.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        item.Dock=DockStyle.Top;
        host.Controls.Add(item,0,row);
    }

    static Label SettingsText(string text,float size=9,bool bold=false,bool muted=false) {
        return new Label{Text=text,AutoSize=true,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),
            ForeColor=muted?Muted:Ink,Margin=new Padding(0,3,0,7),UseMnemonic=false};
    }

    static WorkspaceButton SettingsButton(string text,int width=125,bool primary=false) {
        var button=(WorkspaceButton)Style(new WorkspaceButton{Text=text},primary);
        button.AutoSize=false;button.Size=new Size(width,38);button.FlatAppearance.BorderColor=SettingsBorder;
        button.FlatAppearance.BorderSize=0;button.CleanOutline=true;
        if(!primary)button.BackColor=SettingsField;
        return button;
    }

    static FlowLayoutPanel SettingsLine() {
        return new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=false,
            Margin=new Padding(0,1,0,2),Padding=Padding.Empty,BackColor=SettingsSurface};
    }

    static ComboBox SettingsCombo(string label,params string[] choices) {
            var box=new SettingsDropDown{AccessibleName=label,DropDownStyle=ComboBoxStyle.DropDownList,
            FlatStyle=FlatStyle.Flat,BackColor=SettingsField,ForeColor=Ink,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=27};
        box.Items.AddRange(choices);
        if(choices.Length>0)box.SelectedIndex=0;
        box.DrawItem+=(sender,e)=>{
            if(e.Index<0)return;
            bool selected=(e.State&DrawItemState.Selected)!=0 && (e.State&DrawItemState.ComboBoxEdit)==0;
            using(var fill=new SolidBrush(selected?SettingsSelection:SettingsField))e.Graphics.FillRectangle(fill,e.Bounds);
            var text=new Rectangle(e.Bounds.X+7,e.Bounds.Y,Math.Max(1,e.Bounds.Width-11),e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics,Convert.ToString(box.Items[e.Index]),box.Font,text,
                box.Enabled&&(box.ItemAvailable==null||box.ItemAvailable(e.Index))?Ink:Muted,
                TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        };
        return box;
    }

    static void SettingsRow(TableLayoutPanel host,string label,Control input,int labelWidth=118) {
        var textbox=input as TextBox;
        if(textbox!=null)input=new SettingsEditSurface(textbox);
        var row=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=2,RowCount=1,
            Margin=new Padding(0,1,0,8),BackColor=host.BackColor};
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,labelWidth));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        var caption=SettingsText(label);caption.Anchor=AnchorStyles.Left;caption.Margin=new Padding(0,0,8,0);
        input.Dock=DockStyle.Fill;input.Margin=new Padding(0,0,1,0);
        row.Controls.Add(caption,0,0);row.Controls.Add(input,1,0);SettingsAdd(host,row);
    }

    static TableLayoutPanel SettingsGroup(TableLayoutPanel host,string name) {
        var group=new WorkspaceCard{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,
            BackColor=Color.FromArgb(27,33,43),Padding=new Padding(17,11,17,9),Margin=new Padding(0,6,0,8)};
        var heading=SettingsText(name,9,false,false);heading.ForeColor=Color.FromArgb(191,207,233);
        SettingsAdd(group,heading);SettingsAdd(host,group);return group;
    }

    static TextBox SettingsInput(string label,string value,bool multiline) {
        return new SettingsTextBox{Text=value,AccessibleName=label,BackColor=SettingsField,ForeColor=Ink,
            BorderStyle=BorderStyle.None,Multiline=multiline,Height=multiline?96:31,ScrollBars=ScrollBars.None};
    }

    void ShowSettingsStudio(int initialPage=0) {
        using(var dialog=StudioDialog("Thiết lập chung",1180,900)) {
            var screen=Screen.FromControl(this).WorkingArea;
            dialog.Size=new Size(Math.Min(1180,screen.Width-18),Math.Min(900,screen.Height-18));
            dialog.MinimumSize=new Size(Math.Min(820,dialog.Width),Math.Min(610,dialog.Height));
            dialog.BackColor=SettingsSurface;
            string[] names={"Cấu hình AI","Lồng tiếng","Dịch truyện","Review phim","Giọng đọc","Phụ đề","Tải xuống","AI MCP"};
            string[] descriptions={"Nguồn AI dùng chung","Dịch, giọng & nhịp đọc","Nguồn dịch & xử lý ảnh","AI, giọng & nhịp lời dẫn",
                "TTS · Đọc văn bản","Nhận dạng & ngắt câu","Chất lượng & lưu trữ","Nguồn AI & thao tác"};
            Color[] badges={Color.FromArgb(39,103,81),Color.FromArgb(37,111,112),Color.FromArgb(39,103,81),
                Color.FromArgb(117,75,150),Color.FromArgb(142,86,47),Color.FromArgb(45,112,142),
                Color.FromArgb(54,83,145),Color.FromArgb(75,59,125)};
            var values=new Dictionary<string,SettingsValue>(StringComparer.Ordinal);
            var folders=new HashSet<string>();
            var pages=new Panel[names.Length];var stacks=new TableLayoutPanel[names.Length];var navigation=new SettingsNavButton[names.Length];
            int current=initialPage;
            var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=3,Margin=Padding.Empty,BackColor=SettingsSurface};
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,220));shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute,90));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute,64));

            var header=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Color.FromArgb(26,32,41)};
            var heading=SettingsText("Thiết lập chung",20,true);heading.Location=new Point(21,17);header.Controls.Add(heading);
            var intro=SettingsText("Điều chỉnh Rinachi theo cách bạn làm việc.",9,false,true);intro.Location=new Point(22,57);header.Controls.Add(intro);
            var indicator=new SettingsStatus();indicator.SetChanged(false);indicator.Anchor=AnchorStyles.Top|AnchorStyles.Right;
            indicator.Location=new Point(Math.Max(20,dialog.ClientSize.Width-172),18);header.Controls.Add(indicator);
            header.Resize+=delegate{indicator.Left=Math.Max(20,header.Width-indicator.Width-20);};
            header.Paint+=(sender,e)=>{using(var line=new Pen(SettingsBorder))e.Graphics.DrawLine(line,0,header.Height-1,header.Width,header.Height-1);};
            shell.Controls.Add(header,0,0);shell.SetColumnSpan(header,2);

            var nav=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,
                AutoScroll=true,BackColor=Color.FromArgb(21,26,34),Padding=new Padding(9,13,7,8),Margin=new Padding(0,0,7,0)};
            var navLabel=SettingsText("DANH MỤC THIẾT LẬP",8,true,true);navLabel.Margin=new Padding(0,4,0,13);nav.Controls.Add(navLabel);
            var body=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=SettingsSurface};
            shell.Controls.Add(nav,0,1);shell.Controls.Add(body,1,1);

            var footer=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=header.BackColor};
            var message=SettingsText("Lưu để áp dụng các thay đổi.",9,false,true);message.Location=new Point(18,23);footer.Controls.Add(message);
            var actions=SettingsLine();actions.BackColor=footer.BackColor;actions.Dock=DockStyle.Right;
            actions.Padding=new Padding(0,9,16,0);
            var close=SettingsButton("Đóng",82);var save=SettingsButton("Lưu cài đặt",146,true);
            save.LineIcon="save";actions.Controls.Add(close);actions.Controls.Add(save);footer.Controls.Add(actions);
            footer.Paint+=(sender,e)=>{using(var line=new Pen(SettingsBorder))e.Graphics.DrawLine(line,0,0,footer.Width,0);};
            shell.Controls.Add(footer,0,2);shell.SetColumnSpan(footer,2);

            Action refresh=delegate {
                bool dirty=values.Values.Any(item=>item.Read()!=item.Saved);
                indicator.SetChanged(dirty);
                indicator.Left=Math.Max(20,header.Width-indicator.Width-21);
                save.Enabled=dirty;
            };
            Action refreshSharedSources=()=>{};
            Action refreshComicSources=()=>{};
            Action resetReviewWeb=()=>{};
            Action<int> select=page=>{
                current=page;
                for(int i=0;i<pages.Length;i++) {
                    pages[i].Visible=i==page;navigation[i].Active=i==page;navigation[i].Invalidate();
                }
                pages[page].BringToFront();
                if(page==AssistantSettingsPage)refreshSharedSources();
                if(page==2)refreshComicSources();
                message.Text="Lưu để áp dụng các thay đổi.";
            };
            for(int page=0;page<names.Length;page++) {
                int index=page;
                var item=new SettingsNavButton{Text=names[page],Description=descriptions[page],IconIndex=page,Badge=badges[page],
                    Size=new Size(190,62),Margin=new Padding(0,0,0,6)};
                navigation[page]=item;item.Click+=delegate{select(index);};nav.Controls.Add(item);
                var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(17,17,20,13),Visible=false,BackColor=SettingsSurface};
                var stack=SettingsStack();
                var head=new TableLayoutPanel{ColumnCount=2,RowCount=2,AutoSize=true,Margin=new Padding(0,0,0,4)};
                head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,153));
                var pageTitle=SettingsText(names[page],16,true);pageTitle.Margin=new Padding(0,3,0,3);
                var pageSubtitle=SettingsText(page==0?"Nguồn AI dùng chung cho dịch, lồng tiếng, review phim và trợ lý MCP.":
                    page==1?"Chỉnh ngữ cảnh, quy tắc dịch, giọng lồng và nhịp đọc. Nguồn AI lấy từ Cấu hình AI.":
                    page==2?"Chọn nguồn trực tuyến hoặc cục bộ, thứ tự đọc và chất lượng phục hồi nền.":
                    page==ReviewSettingsPage?"Thiết lập nguồn viết, ngữ cảnh, giọng đọc và nhịp lời dẫn review.":
                    page==4?"Thiết lập model, giọng và tốc độ đọc cho TTS.":
                    page==5?"Chọn model nhận dạng và cách chia dòng phụ đề.":
                    page==6?"Quản lý chất lượng video, bộ nhớ đệm và nơi lưu tệp.":
                    page==7?"Chọn nguồn AI của trợ lý và cách trợ lý thực hiện yêu cầu.":descriptions[page],9,false,true);
                pageSubtitle.Margin=new Padding(0,0,0,3);
                head.Controls.Add(pageTitle,0,0);head.Controls.Add(pageSubtitle,0,1);
                var reset=SettingsButton("Về mặc định",140);reset.LineIcon="reset";reset.Anchor=AnchorStyles.Right;
                var right=SettingsLine();
                reset.Width=116;right.Controls.Add(reset);
                right.Controls.Add(SettingsText((page+1).ToString("00")+" / 08",8,true,true));
                head.ColumnStyles[1].Width=176;
                head.Controls.Add(right,1,0);head.SetRowSpan(right,2);
                reset.Click+=delegate {
                    foreach(var itemValue in values.Values.Where(value=>value.Page==index))itemValue.Reset();
                    if(index==ReviewSettingsPage)resetReviewWeb();
                    refresh();message.Text="Đã trả mục này về mặc định. Bấm Lưu cài đặt để áp dụng.";
                };
                SettingsAdd(stack,head);scroll.Controls.Add(stack);body.Controls.Add(scroll);
                stacks[page]=stack;pages[page]=scroll;
            }
            var resourceCard=new WorkspaceCard{Size=new Size(190,112),ColumnCount=1,Padding=new Padding(11,8,8,6),
                Margin=new Padding(0,3,0,0),BackColor=SettingsField};
            var resourceLabel=SettingsText("Tài nguyên cục bộ",9,true);resourceLabel.Margin=new Padding(0,0,0,4);
            var resourceDetails=SettingsText("Quản lý model và kiểm tra môi trường chạy.",8,false,true);
            resourceDetails.MaximumSize=new Size(162,0);resourceDetails.Margin=new Padding(0,0,0,3);
            var resources=SettingsButton("Tải tài nguyên",156);resources.LineIcon="download";resources.Height=33;
            resources.Click+=delegate{ShowResourceDownloads(dialog);};
            SettingsAdd(resourceCard,resourceLabel);SettingsAdd(resourceCard,resourceDetails);SettingsAdd(resourceCard,resources);
            nav.Controls.Add(resourceCard);

            Action<int,string,Func<string>,Action> bind=(page,key,read,reset)=>
                values.Add(key,new SettingsValue{Page=page,Read=read,Reset=reset,Saved=read()});
            Func<int,TableLayoutPanel,string,string,bool,bool,TextBox> field=(page,host,label,key,folder,multiline)=>{
                var box=SettingsInput(label,ReadPreference(key),multiline);
                if(folder) {
                    folders.Add(key);
                    var pair=new TableLayoutPanel{AutoSize=true,ColumnCount=2,RowCount=1,Margin=Padding.Empty,BackColor=host.BackColor};
                    pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));pair.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,126));
                    var pick=SettingsButton("Chọn thư mục",118);pick.Margin=new Padding(7,0,0,0);
                    pick.Click+=delegate {using(var picker=new FolderBrowserDialog{SelectedPath=Directory.Exists(box.Text)?box.Text:""})
                        if(picker.ShowDialog(dialog)==DialogResult.OK)box.Text=picker.SelectedPath;};
                    var edit=new SettingsEditSurface(box){Dock=DockStyle.Fill,Margin=Padding.Empty};
                    pair.Controls.Add(edit,0,0);pair.Controls.Add(pick,1,0);
                    SettingsRow(host,label,pair);
                } else SettingsRow(host,label,box);
                bind(page,key,()=>box.Text.Trim(),()=>box.Clear());box.TextChanged+=delegate{refresh();};return box;
            };
            Func<int,TableLayoutPanel,string,string,string[],string[],ComboBox> choice=(page,host,label,key,labels,ids)=>{
                var box=SettingsCombo(label,labels);
                box.SelectedIndex=Math.Max(0,Array.IndexOf(ids,ReadPreference(key)));
                SettingsRow(host,label,box);
                bind(page,key,()=>ids[box.SelectedIndex],()=>box.SelectedIndex=0);box.SelectedIndexChanged+=delegate{refresh();};return box;
            };

            Func<AssistantSource,bool> configured;
            Func<AssistantSource,string> modelName;
            Func<IEnumerable<AssistantSource>> sharedSources;
            TableLayoutPanel localAi;
            Action<bool> selectAiMode;
            BuildAiConfiguration(stacks[0],dialog,bind,refresh,report=>message.Text=report,
                out configured,out modelName,out sharedSources,out localAi,out selectAiMode);
            field(0,localAi,"Thư mục model","models-directory",true,false);
            refreshComicSources=BuildComicSettings(stacks[2],bind,choice,configured,refresh,
                ()=>ShowResourceStudio(dialog,false,1));

            string[] windows;
            using(var synth=new SpeechSynthesizer())windows=synth.GetInstalledVoices().Where(item=>item.Enabled).Select(item=>item.VoiceInfo.Name).ToArray();
            var capcutDrafts=new List<Tuple<CheckBox,TextBox>>();
            bool syncingCapCut=false;
            Action<CheckBox,TextBox> shareCapCut=(mode,address)=>{
                var currentFields=Tuple.Create(mode,address);
                capcutDrafts.Add(currentFields);
                Action<bool> sync=changingMode=>{
                    if(syncingCapCut)return;
                    syncingCapCut=true;
                    try {
                        foreach(var fields in capcutDrafts.Where(fields=>fields!=currentFields)){
                            fields.Item2.Text=address.Text;
                            if(changingMode)fields.Item1.Checked=mode.Checked;
                        }
                    } finally{syncingCapCut=false;}
                };
                mode.CheckedChanged+=delegate{sync(true);};
                address.TextChanged+=delegate{sync(false);};
            };
            var webCapacity=BuildDubbingSettings(stacks[1],windows,bind,choice,refresh,()=>select(0),shareCapCut);
            resetReviewWeb=()=>{foreach(var limit in webCapacity)limit.Value=4;};
            BuildReviewSettings(stacks[3],windows,dialog,bind,choice,refresh,report=>message.Text=report,configured,webCapacity,shareCapCut);
            BuildTtsSettings(stacks[4],windows,dialog,bind,refresh,report=>message.Text=report,shareCapCut);
            BuildSubtitleSettings(stacks[5],dialog,bind,choice,refresh,()=>ShowResourceStudio(dialog,false,2));
            BuildDownloadSettings(stacks[6],dialog,bind,refresh);
            refreshSharedSources=BuildAssistantSettings(stacks[7],
                source=>configured(source)&&source.AcceptsChatModel(modelName(source)),modelName,sharedSources,bind,refresh,
                offline=>{select(0);selectAiMode(offline);});

            close.Click+=delegate{dialog.Close();};dialog.CancelButton=close;
            dialog.FormClosing+=(sender,args)=>{
                if(values.Values.Any(value=>value.Read()!=value.Saved) && MessageBox.Show(dialog,"Đóng cửa sổ và bỏ các thay đổi chưa lưu?",
                    "Thiết lập chung",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)args.Cancel=true;
            };
            save.Click+=delegate {
                try {
                    var changes=values.Where(pair=>pair.Value.Read()!=pair.Value.Saved).ToArray();
                    foreach(var pair in changes)ValidateSettings(pair.Key,pair.Value.Read(),folders,values);
                    foreach(var pair in changes) {
                        string data=pair.Value.Read();
                        string stored=pair.Key.StartsWith("assistant-key-",StringComparison.Ordinal)?AssistantSource.EncodeKey(data):data;
                        LibraryPage.SaveFolder(Preference(pair.Key),stored);pair.Value.Saved=data;
                    }
                    if(changes.Length>0&&AssistantSource.Find(ReadPreference("assistant-source"))==null)
                        LibraryPage.SaveFolder(Preference("assistant-source"),values["assistant-source"].Read());
                    if(changes.Any(pair=>pair.Value.Page==4 || pair.Key=="review-capcut-url"))ReloadVoiceDefaults();
                    if(changes.Any(pair=>pair.Value.Page==5))ReloadRecognitionDefaults();
                    if(changes.Any(pair=>pair.Key==DownloadPreferences.CacheKey))CatalogDiskCache.Prune();
                    RefreshAssistant();refresh();message.Text="Đã lưu cài đặt.";
                } catch(Exception error){message.Text=error.Message;refresh();}
            };
            dialog.Shown+=delegate{navigation[current].Focus();};
            dialog.Controls.Add(shell);select(current);refresh();dialog.ShowDialog(this);
        }
    }

    static void ValidateSettings(string key,string value,HashSet<string> folders,Dictionary<string,SettingsValue> values) {
        if((key=="voiceover-capcut-private"||key=="voiceover-capcut-url")&&values["voiceover-capcut-private"].Read()=="1")
            CapCutServiceUri(values["voiceover-capcut-url"].Read());
        if((key=="tts-capcut-private"||key=="tts-capcut-url")&&values["tts-capcut-private"].Read()=="1")
            CapCutServiceUri(values["tts-capcut-url"].Read());
        if(value.Length==0) {
            if(key=="review-capcut-url" && values["review-voice-engine"].Read()=="capcut")throw new ArgumentException("Nhập URL dịch vụ CapCut TTS.");
            return;
        }
        if(folders.Contains(key) && !Directory.Exists(value))throw new IOException("Thư mục chưa tồn tại: "+value);
        if((key==DownloadPreferences.ExportKey ||
            (key==DownloadPreferences.VideoKey&&value!=DownloadPreferences.VideoDefault) ||
            (key==DownloadPreferences.MangaKey&&value!=DownloadPreferences.MangaDefault))&&!Directory.Exists(value))
            throw new IOException("Thư mục chưa tồn tại: "+value);
        if(AssistantSource.Options.Any(source=>source.EditableEndpoint&&source.EndpointKey==key))AssistantSource.ValidateUrl(value);
        if(key=="review-capcut-url" || (key=="review-voice-engine" && value=="capcut"))
            CapCutServiceUri(values["review-capcut-url"].Read());
        int speed;
        if((key=="voice-rate" || key=="voiceover-rate") && (!int.TryParse(value,out speed)||speed < -10||speed > 10))
            throw new ArgumentException("Tốc độ giọng đọc phải từ -10 đến 10.");
    }

    static Uri CapCutServiceUri(string address) {
        Uri uri;
        if(!Uri.TryCreate(address,UriKind.Absolute,out uri)||(uri.Scheme!="https"&&uri.Scheme!="http")||
            uri.UserInfo.Length>0||uri.Query.Length>0||uri.Fragment.Length>0)
            throw new ArgumentException("Nhập URL gốc HTTP hoặc HTTPS của dịch vụ CapCut.");
        return uri;
    }
}
