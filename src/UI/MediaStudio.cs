using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class StudioClone {
    static readonly string[][] LibraryTypes={
        new[]{".mp4",".mkv",".mov",".avi",".webm",".ts",".flv",".m4v",".3gp",".m2ts",".mpeg",".mpg",".rnv"},
        new[]{".wav",".mp3",".m4a",".flac",".ogg",".aac",".opus",".wma"},
        new[]{".png",".jpg",".jpeg",".bmp",".webp",".gif"},new[]{".srt",".ass",".vtt"}
    };
    static readonly string[] LibraryLabels={"Video","Âm thanh","Ảnh","Phụ đề"};
    static readonly Regex EpisodePattern=new Regex(@"(?i)^(.*?)\s*[-–·]?\s*(?:tập|tap|episode|ep)[ _.-]*(\d+)(?:\s+\[[\w-]+\])?$");
    static readonly Regex Incomplete=new Regex(@"(?i)\.(?:part|partial|temp|f\d+)\.");
    static readonly string[] Platforms={"Tất cả nguồn","Hongguo","Huolong","Douyin","Video khác"};
    internal sealed class ShelfFile {
        internal FileInfo File;
        internal string Title,Series,Platform;
        internal int Episode,Section;
        internal long Bytes,Stamp;
        internal bool Done;
        internal ShelfFile(FileInfo file,string root,bool export){
            File=file;Bytes=file.Length;Stamp=file.LastWriteTimeUtc.Ticks;
            Title=Path.GetFileNameWithoutExtension(file.Name);
            var match=EpisodePattern.Match(Title);
            if(match.Success)int.TryParse(match.Groups[2].Value,out Episode);
            Series=match.Success?match.Groups[1].Value.Trim():"";
            if(Series==""&&!string.Equals(file.DirectoryName,root,StringComparison.OrdinalIgnoreCase)&&Episode>0)Series=file.Directory.Name;
            Platform=Platforms.Skip(1).Take(3).FirstOrDefault(x=>Regex.IsMatch(file.FullName,@"(?i)\b"+x+@"\b"))??"Video khác";
            Section=Virtual||Regex.IsMatch(Title,@"(?i)(?:^|\s[-–]\s)gh[eé]p\s+\d+\s+t[aậ]p(?:\s*\(\d+\))?$")?1:export?2:0;
        }
        internal bool Virtual {get{return File.Extension.Equals(".rnv",StringComparison.OrdinalIgnoreCase);}}
        internal string Key {get{return Series==""?File.FullName:Path.Combine(File.DirectoryName,Series);}}
        internal bool Unchanged(){
            var now=new FileInfo(File.FullName);
            return now.Exists&&now.Length==Bytes&&now.LastWriteTimeUtc.Ticks==Stamp&&(now.Attributes&FileAttributes.ReparsePoint)==0;
        }
    }
    static IEnumerable<FileInfo> WalkShelf(string root,int kind,CancellationToken token){
        if(!Directory.Exists(root))yield break;
        var stack=new Stack<DirectoryInfo>();stack.Push(new DirectoryInfo(root));
        while(stack.Count>0){
            token.ThrowIfCancellationRequested();
            var dir=stack.Pop();FileInfo[] files;
            try{
                if((dir.Attributes&FileAttributes.ReparsePoint)!=0||dir.Name.StartsWith(".rinachi-download-"))continue;
                files=dir.GetFiles();
                foreach(var child in dir.GetDirectories())if(!child.Name.StartsWith("."))stack.Push(child);
            }catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
            foreach(var file in files){
                token.ThrowIfCancellationRequested();
                if((file.Attributes&FileAttributes.ReparsePoint)==0&&!file.Name.StartsWith(".")&&!Incomplete.IsMatch(file.Name)
                    &&LibraryTypes[kind].Contains(file.Extension,StringComparer.OrdinalIgnoreCase))yield return file;
            }
        }
    }
    internal static FileInfo[] StudioItems(string path,int kind,string query,bool newest){
        var rows=WalkShelf(path,kind,CancellationToken.None).Where(f=>f.Name.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0);
        return (newest?rows.OrderByDescending(f=>f.LastWriteTimeUtc):rows.OrderBy(f=>f.Name,StringComparer.CurrentCultureIgnoreCase)).ToArray();
    }
    static string ShelfSize(long bytes){
        return bytes<1024?bytes+" B":bytes>=1048576?(bytes/1048576.0).ToString("0.##")+" MB":(bytes/1024.0).ToString("0.#")+" KB";
    }
    static string ShelfDefault(int kind){
        if(kind==0)return DownloadPreferences.VideoFolder;
        return Path.Combine(DownloadStateFolder,new[]{"","TTS","StoryTranslation","Subtitles"}[kind],"Output");
    }
    static string ShelfRefs(int kind){return Preference("shelf-references-"+kind);}
    static void RememberShelf(int kind,IEnumerable<string> paths){
        var previous=ReadPreference("shelf-references-"+kind).Split('\n');
        LibraryPage.SaveFolder(ShelfRefs(kind),string.Join("\n",paths.Concat(previous).Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase)));
    }
    static List<ShelfFile> ReadShelf(int kind,CancellationToken token){
        var result=new Dictionary<string,ShelfFile>(StringComparer.OrdinalIgnoreCase);
        string home=ShelfDefault(kind),export=ReadPreference(DownloadPreferences.ExportKey);
        var roots=new[]{export,home,DownloadPreferences.VideoFolder,ReadPreference("media-library")}.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach(var root in roots)
            foreach(var f in WalkShelf(root,kind,token))
                if(!result.ContainsKey(f.FullName))result.Add(f.FullName,new ShelfFile(f,root,root==export&&export!=home));
        foreach(var path in ReadPreference("shelf-references-"+kind).Split('\n')){
            if(!File.Exists(path)||!LibraryTypes[kind].Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase))continue;
            var f=new FileInfo(path);
            if(!result.ContainsKey(f.FullName))result.Add(f.FullName,new ShelfFile(f,f.DirectoryName,false));
        }
        foreach(var line in ReadPreference("shelf-merged").Split('\n')){
            string[] fields=line.Split('\t');
            ShelfFile output;
            if(!result.TryGetValue(fields[0],out output))continue;
            output.Section=1;
            foreach(var source in fields.Skip(1)){
                ShelfFile file;if(result.TryGetValue(source,out file))file.Done=true;
            }
        }
        return result.Values.ToList();
    }

    void ShowMediaStudio(Action browseDownloads){
        using(var dialog=new ShelfWindow()){
            dialog.Icon=Icon;dialog.ShowDialog(this);
            if(dialog.Download){browseDownloads();return;}
            if(dialog.ProjectSource==null)return;
            try{
                Directory.CreateDirectory(ProjectsFolder);
                string path=dialog.CreatedProject??Path.Combine(ProjectsFolder,Guid.NewGuid()+VideoProject.Extension);
                if(dialog.CreatedProject==null)new VideoProject{Name=Path.GetFileNameWithoutExtension(dialog.ProjectSource),Source=dialog.ProjectSource}.Save(path);
                OpenVideoProject(path,delegate{});
            }catch(Exception e){MessageBox.Show(this,e.Message);}
        }
    }

    internal sealed class ShelfWindow:Form {
        internal string ProjectSource,CreatedProject;
        internal bool Download;
        int kind,section,filter,platform,page,revision;
        bool grid=true,loading;
        string series;
        readonly string[] searches=new string[4];
        readonly List<WorkspaceButton> tabs=new List<WorkspaceButton>(),sections=new List<WorkspaceButton>(),filters=new List<WorkspaceButton>(),sources=new List<WorkspaceButton>();
        readonly List<ShelfFile> marked=new List<ShelfFile>();
        List<ShelfFile> data=new List<ShelfFile>(),visible=new List<ShelfFile>();
        ShelfFile[] focus;
        CancellationTokenSource scan;
        readonly Color surface=Color.FromArgb(27,35,48);
        readonly FlowLayoutPanel cards,side,preview,bar,foot;
        readonly Label summary,heading,status,info;
        readonly PictureBox art;
        readonly TextBox search,range;
        readonly ComboBox order;
        readonly WorkspaceButton project,add,play,folder,back,select,merge,remove,prev,next,layout,applyRange,clear;
        readonly TableLayoutPanel body;
        readonly System.Windows.Forms.Timer debounce=new System.Windows.Forms.Timer{Interval=200};
        static WorkspaceButton Btn(string name,int width,Action action,string icon="",bool primary=false){
            var b=SettingsButton(name,width,primary);b.LineIcon=icon;b.Height=36;b.AccessibleName=name;
            b.Click+=delegate{action();};return b;
        }
        static FlowLayoutPanel Row(bool vertical=false){
            return new FlowLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,WrapContents=false,
                FlowDirection=vertical?FlowDirection.TopDown:FlowDirection.LeftToRight};
        }
        static Label Txt(string text,int width,int height,int size=10,bool bold=false){
            var l=SettingsText(text,size,bold,!bold);l.AutoSize=false;l.Size=new Size(width,height);l.TextAlign=ContentAlignment.MiddleLeft;
            l.AutoEllipsis=true;l.UseMnemonic=false;l.Margin=new Padding(6,2,4,2);l.BackColor=Color.Transparent;return l;
        }
        internal ShelfWindow(){
            Text="Kho · Rinachi Studio-clone";Font=new Font("Segoe UI",10);StartPosition=FormStartPosition.CenterParent;
            Size=new Size(1320,810);MinimumSize=new Size(1000,640);BackColor=Color.FromArgb(23,29,39);ForeColor=Ink;
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(12,8,12,8)};
            foreach(int h in new[]{64,57,50,0,57})root.RowStyles.Add(new RowStyle(h==0?SizeType.Percent:SizeType.Absolute,h==0?100:h));
            Controls.Add(root);
            var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};
            header.RowStyles.Add(new RowStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,105));header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,382));
            header.Controls.Add(Txt("Kho",96,50,23,true));summary=Txt("",300,50,12);summary.Dock=DockStyle.Fill;summary.Padding=Padding.Empty;header.Controls.Add(summary);
            var tools=Row();tools.Padding=new Padding(0,6,0,0);
            project=Btn("Dự án từ tệp…",153,PickProject,"folder");
            add=Btn("Thêm vào kho",153,AddFiles,"add");
            tools.Controls.AddRange(new Control[]{project,add,Btn("Thư mục",115,()=>OpenFolder(false),"folder"),Btn("Làm mới Kho",42,Reload,"reset"),Btn("Đóng Kho",42,Close,"close")});
            foreach(WorkspaceButton b in tools.Controls)if(b.Width==42)b.IconOnly=true;
            header.Controls.Add(tools);root.Controls.Add(header);
            var categories=Row();root.Controls.Add(categories);
            for(int i=0;i<4;i++){
                int k=i;var b=Btn(LibraryLabels[k],new[]{127,168,106,138}[k],()=>Switch(k),new[]{"film","wave","image","subtitle"}[i]);
                b.Height=44;b.Font=new Font("Segoe UI",12,FontStyle.Bold);tabs.Add(b);categories.Controls.Add(b);
            }
            bar=Row();root.Controls.Add(bar);
            for(int i=0;i<3;i++){
                int n=i;var b=Btn(new[]{"Tải về","Đã ghép","Đã xuất"}[n],108,()=>{section=n;filter=platform=0;ResetView();},new[]{"download","copy","folder"}[n]);
                sections.Add(b);bar.Controls.Add(b);
            }
            search=SettingsInput("Tìm trong kho","",false);var input=new SettingsEditSurface(search){Width=320,Height=37,Margin=new Padding(10,3,7,0)};
            order=SettingsCombo("Sắp xếp video","Mới nhất","Cũ nhất");order.Width=126;
            layout=Btn("Dạng danh sách",155,()=>{grid=!grid;Render();},"list");
            bar.Controls.AddRange(new Control[]{input,order,layout});
            bar.Resize+=delegate{input.Width=Math.Max(170,bar.Width-(kind==0?662:320));};
            body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,288));root.Controls.Add(body);
            side=Row(true);side.BackColor=surface;side.AutoScroll=true;side.Padding=new Padding(6);body.Controls.Add(side,0,0);
            side.Controls.Add(Txt("BỘ SƯU TẬP",160,36,9,true));
            for(int i=0;i<4;i++){
                int n=i;var b=Btn("",157,()=>{filter=n;ResetView();},new[]{"folder","clock","check","film"}[n]);filters.Add(b);side.Controls.Add(b);
            }
            side.Controls.Add(Txt("NỀN TẢNG",160,44,9,true));
            for(int i=0;i<Platforms.Length;i++){
                int n=i;var b=Btn(Platforms[n],157,()=>{platform=n;ResetView();});sources.Add(b);side.Controls.Add(b);
            }
            var middle=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(5,0,5,0)};
            middle.RowStyles.Add(new RowStyle(SizeType.Absolute,48));middle.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var title=Row();back=Btn("Quay lại",97,ResetView);heading=Txt("",300,36,12,true);
            prev=Btn("‹",39,()=>{page--;Render();});next=Btn("›",39,()=>{page++;Render();});
            title.Controls.AddRange(new Control[]{back,heading,prev,next});middle.Controls.Add(title);
            cards=Row();cards.WrapContents=true;cards.AutoScroll=true;middle.Controls.Add(cards);body.Controls.Add(middle,1,0);
            preview=Row(true);preview.AutoScroll=true;preview.Padding=new Padding(8);preview.BackColor=surface;body.Controls.Add(preview,2,0);
            art=new PictureBox{Width=248,Height=150,SizeMode=PictureBoxSizeMode.Zoom,BackColor=BackColor};
            info=Txt("Chọn video để xem trước",246,88);
            play=Btn("Phát",113,Play,"play",true);folder=Btn("Mở thư mục",141,()=>OpenFolder(true),"folder");
            var actions=Row();actions.Dock=DockStyle.None;actions.Size=new Size(268,46);actions.Controls.AddRange(new Control[]{play,folder});
            preview.Controls.AddRange(new Control[]{Txt("Xem trước",230,38,13,true),art,info,actions});
            StudioShapes.ThemeNativeDark(side,cards,preview);
            foot=Row();foot.Padding=new Padding(0,7,0,0);foot.BackColor=surface;root.Controls.Add(foot);
            status=Txt("",245,36);
            clear=Btn("Bỏ chọn",89,()=>{marked.Clear();FocusRow(null);Render();});
            select=Btn("Chọn tất cả",130,ToggleAll);
            range=SettingsInput("Khoảng tập cần ghép","",false);((SettingsTextBox)range).Hint="1-5";range.Width=68;var rangeWrap=new SettingsEditSurface(range){Width=72,Margin=new Padding(4,3,4,0)};
            applyRange=Btn("Chọn khoảng",118,SelectRange);
            merge=Btn("Ghép tập",121,Merge,"copy");remove=Btn("Xóa…",98,Delete,"trash");
            var close=Btn("Đóng",82,Close);CancelButton=close;
            foot.Controls.AddRange(new Control[]{status,clear,select,rangeWrap,applyRange,merge,remove,Btn("Tạo dự án",135,Create,"add",true),close});
            foot.Resize+=delegate{Fit();};
            cards.Resize+=delegate{
                if(!grid||kind!=0)foreach(Control c in cards.Controls)if(c.Tag is ShelfFile[])c.Width=Math.Max(265,cards.ClientSize.Width-34);
            };
            debounce.Tick+=delegate{debounce.Stop();ResetView();};
            search.TextChanged+=delegate{if(!loading){debounce.Stop();debounce.Start();}};
            order.SelectedIndexChanged+=delegate{page=0;Render();};
            Shown+=delegate{Switch(0);};
            FormClosed+=delegate{revision++;debounce.Dispose();if(scan!=null)scan.Cancel();SetImage(art,null);};
        }

        void Fit(){
            bool inSeries=kind==0&&series!=null;
            range.Parent.Visible=applyRange.Visible=inSeries;
            status.Visible=foot.Width>1150||!inSeries;status.Width=Math.Max(70,foot.Width-10-foot.Controls.Cast<Control>().Where(c=>c!=status&&c.Visible).Sum(c=>c.Width+c.Margin.Horizontal));
            heading.Width=Math.Max(90,body.Width-(kind==0?190:0)-345-(back.Visible?105:0)-(next.Visible?90:0));
        }
        void Switch(int index){
            loading=true;debounce.Stop();searches[kind]=search.Text;kind=index;search.Text=searches[kind]??"";
            ((SettingsTextBox)search).Hint=kind==0?"Tìm video, bộ phim hoặc nền tảng…":"Tìm trong kho "+LibraryLabels[kind].ToLowerInvariant()+"…";
            for(int i=0;i<4;i++){
                tabs[i].BackColor=i==kind?Color.FromArgb(166,184,227):BackColor;
                tabs[i].ForeColor=i==kind?Color.FromArgb(21,32,54):Ink;
            }
            foreach(var b in sections)b.Visible=kind==0;
            side.Visible=project.Visible=merge.Visible=remove.Visible=kind==0;
            foot.Controls[7].Visible=kind==0;select.Visible=clear.Visible=kind==0;add.Visible=kind!=0;
            body.ColumnStyles[0].Width=kind==0?190:0;
            bar.Controls[3].Width=Math.Max(170,bar.Width-(kind==0?662:320));
            art.Visible=kind==0||kind==2;info.Height=kind==3?200:88;loading=false;Reload();
        }
        async void Reload(){
            if(scan!=null)scan.Cancel();
            var request=scan=new CancellationTokenSource();int k=kind;
            data.Clear();marked.Clear();ResetView();summary.Text="Đang đọc kho…";
            try{
                var found=await Task.Run(()=>ReadShelf(k,request.Token));
                if(!request.IsCancellationRequested&&!IsDisposed){data=found;ResetView();}
            }catch(OperationCanceledException){}
            catch(Exception e){if(!IsDisposed&&!request.IsCancellationRequested)summary.Text=e.Message;}
            finally{if(scan==request)scan=null;request.Dispose();}
        }
        void ResetView(){page=0;series=null;marked.Clear();FocusRow(null);Render();}
        bool Match(ShelfFile r,int n){return n==0||n==1&&!r.Done||n==2&&r.Done||n==3&&r.Section==0;}
        void Render(){
            int version=++revision;cards.AutoScrollPosition=Point.Empty;
            cards.SuspendLayout();
            try{
                while(cards.Controls.Count>0)cards.Controls[0].Dispose();
                var rows=data.Where(r=>kind!=0||r.Section==section).ToList();
                summary.Text=rows.Count+(kind==0?" video · ":" tệp · ")+ShelfSize(rows.Sum(r=>r.Bytes));
                for(int i=0;i<sections.Count;i++)SettingsSelect(sections[i],section==i);
                for(int i=0;i<filters.Count;i++){
                    filters[i].Text=new[]{"Tất cả","Chưa xử lý","Đã xử lý","Video gốc"}[i]+"  "+rows.Count(r=>Match(r,i));
                    filters[i].AccessibleName=filters[i].Text;SettingsSelect(filters[i],filter==i);
                }
                for(int i=0;i<sources.Count;i++)SettingsSelect(sources[i],i==platform);
                var query=search.Text.Trim();
                rows=rows.Where(r=>(kind!=0||(Match(r,filter)&&(platform==0||r.Platform==Platforms[platform])&&(series==null||r.Key==series)))
                    &&(r.File.Name+" "+r.Series+" "+r.Platform).IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0).ToList();
                visible=(series!=null?rows.OrderBy(r=>r.Episode):order.SelectedIndex==0?rows.OrderByDescending(r=>r.Stamp):rows.OrderBy(r=>r.Stamp)).ToList();
                var groups=visible.GroupBy(r=>kind==0&&series==null?r.Key:r.File.FullName,StringComparer.OrdinalIgnoreCase).Select(g=>g.OrderBy(r=>r.Episode).ToArray()).ToList();
                const int batch=24;int last=Math.Max(0,(groups.Count-1)/batch);page=Math.Max(0,Math.Min(page,last));
                prev.Visible=next.Visible=last>0;prev.Enabled=page>0;next.Enabled=page<last;back.Visible=series!=null;
                heading.Text=(series!=null?Path.GetFileName(series):kind==0?"Tất cả video":"Kho "+LibraryLabels[kind].ToLowerInvariant())+" · "+visible.Count+(last>0?"    "+(page+1)+"/"+(last+1):"");
                layout.Text=grid&&kind==0?"Dạng danh sách":"Dạng lưới";layout.Visible=kind==0;
                if(groups.Count==0){
                    var blank=Txt(query.Length>0||filter!=0||platform!=0?"Không tìm thấy tệp phù hợp.":"Kho "+LibraryLabels[kind].ToLowerInvariant()+" đang trống",390,65,13,true);
                    cards.Controls.Add(blank);cards.SetFlowBreak(blank,true);
                    if(kind==0&&section==0)cards.Controls.Add(Btn("Khám phá video để tải",225,()=>{Download=true;Close();},"download",true));
                    if(kind!=0)cards.Controls.Add(Btn("Thêm vào kho",160,AddFiles,"add",true));
                }
                var pending=new List<Tuple<PictureBox,ShelfFile>>();
                foreach(var g in groups.Skip(page*batch).Take(batch))AddCard(g,pending);
                UpdateSelection();Fit();LoadPosters(pending,version);
            }finally{cards.ResumeLayout(true);}
        }
        void AddCard(ShelfFile[] group,List<Tuple<PictureBox,ShelfFile>> pending){
            bool poster=grid&&kind==0,collection=group.Length>1;
            var r=group[0];int w=poster?176:Math.Max(270,cards.ClientSize.Width-34);
            var card=new Panel{Size=new Size(w,poster?227:74),Margin=new Padding(5),BackColor=surface,Tag=group,Cursor=Cursors.Hand};
            string caption=collection?r.Series:r.File.Name;
            var title=Txt(caption,poster?w-14:w-180,poster?39:28,10,true);title.Location=new Point(poster?8:39,poster?120:8);
            var sub=Txt((collection?group.Length+" tập":ShelfSize(r.Bytes))+" · "+(kind==0?r.Platform:r.File.Directory.Name),title.Width,23,9);
            sub.Location=new Point(title.Left,poster?156:36);
            if(!poster){
                title.Anchor=sub.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;
            }
            var check=new CheckBox{Location=new Point(9,10),Size=new Size(20,20),AccessibleName="Chọn "+caption,BackColor=surface};
            check.Visible=kind==0;check.Click+=delegate{Toggle(group);};
            var go=Btn(collection?"Mở bộ":kind<=1?"Phát":"Mở",poster?w-16:100,()=>{FocusRow(group);Play();},collection?"list":"play");
            go.Location=new Point(poster?8:w-111,poster?184:17);
            card.Controls.AddRange(new Control[]{check,title,sub,go});
            if(!poster){go.Anchor=AnchorStyles.Right|AnchorStyles.Top;}
            if(poster){
                var box=new PictureBox{Size=new Size(w,118),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(15,20,28)};
                box.Disposed+=delegate{SetImage(box,null);};card.Controls.Add(box);box.SendToBack();pending.Add(Tuple.Create(box,r));
            }
            var menu=new ContextMenuStrip{BackColor=SettingsField,ForeColor=Ink,ShowImageMargin=false};
            menu.Items.Add(collection?"Mở bộ phim":kind==0?"Phát video":"Mở tệp",null,delegate{FocusRow(group);Play();});
            if(kind==0&&!collection)menu.Items.Add("Tạo dự án từ video này",null,delegate{StartProject(r.File.FullName);});
            menu.Items.Add("Mở thư mục",null,delegate{FocusRow(group);OpenFolder(true);});
            if(kind==0)menu.Items.Add(collection?"Xóa cả bộ khỏi ổ đĩa…":"Xóa khỏi ổ đĩa…",null,delegate{ConfirmDelete(group);});
            card.Disposed+=delegate{menu.Dispose();};
            foreach(Control c in card.Controls.Cast<Control>().Concat(new[]{card})){
                if(c==go||c==check)continue;
                c.ContextMenuStrip=menu;c.Click+=delegate{FocusRow(group);};
                c.DoubleClick+=delegate{FocusRow(group);Play();};
            }
            cards.Controls.Add(card);
        }
        static void SetImage(PictureBox target,Image image){
            var old=target.Image;target.Image=image;if(old!=null)old.Dispose();
        }
        static Bitmap Frame(string file){
            string temp=Path.Combine(Path.GetTempPath(),"shelf-"+Guid.NewGuid().ToString("N")+".png");
            try{
                if(Path.GetExtension(file).Equals(".rnv",StringComparison.OrdinalIgnoreCase))file=Expand(file)[0];
                using(var deadline=new CancellationTokenSource(10000))
                    SpeechProcess.Execute("ffmpeg.exe",new[]{"-nostdin","-v","error","-protocol_whitelist","file,pipe","-i",file,"-frames:v","1","-vf","scale=480:-2","-update","1","-n",temp},deadline.Token);
                using(var image=Image.FromFile(temp))return new Bitmap(image);
            }catch(Exception){return null;}
            finally{try{File.Delete(temp);}catch(IOException){}}
        }
        async void LoadPosters(List<Tuple<PictureBox,ShelfFile>> pending,int version){
            foreach(var pair in pending){
                if(version!=revision||IsDisposed)return;
                var bitmap=await Task.Run(()=>Frame(pair.Item2.File.FullName));
                if(version!=revision||pair.Item1.IsDisposed){if(bitmap!=null)bitmap.Dispose();return;}
                SetImage(pair.Item1,bitmap);
            }
        }
        async void FocusRow(ShelfFile[] group){
            focus=group;SetImage(art,null);UpdateSelection();
            if(group==null){play.Text=kind<=1?"Phát":"Mở";info.Text="Chưa chọn "+LibraryLabels[kind].ToLowerInvariant();return;}
            var r=group[0];play.Text=group.Length>1?"Mở bộ":kind<=1?"Phát":"Mở";
            info.Text=(group.Length>1?r.Series+" · "+group.Length+" tập":r.File.Name)+"\n"+ShelfSize(group.Sum(f=>f.Bytes))+"   ·   "+r.File.LastWriteTime.ToString("dd/MM/yyyy HH:mm");
            art.Visible=kind==0||kind==2;info.Height=kind==3?200:88;
            if(kind==3){
                try{using(var reader=r.File.OpenText()){char[] buffer=new char[190];info.Text=new string(buffer,0,reader.Read(buffer,0,buffer.Length));}}
                catch(IOException e){info.Text=e.Message;}
            }
            if(kind!=0&&kind!=2)return;
            var bitmap=await Task.Run(()=>Frame(r.File.FullName));
            if(IsDisposed||focus!=group){if(bitmap!=null)bitmap.Dispose();return;}
            SetImage(art,bitmap);if(bitmap==null)info.Text+="\nChưa có ảnh xem trước";
        }
        void UpdateSelection(){
            foreach(Control card in cards.Controls){
                var group=card.Tag as ShelfFile[];if(group==null)continue;
                var check=card.Controls.OfType<CheckBox>().First();
                check.CheckState=group.All(marked.Contains)?CheckState.Checked:group.Any(marked.Contains)?CheckState.Indeterminate:CheckState.Unchecked;
                card.BackColor=group==focus||check.CheckState!=CheckState.Unchecked?SettingsSelection:surface;
            }
            play.Enabled=folder.Enabled=focus!=null;clear.Enabled=focus!=null||marked.Count>0;
            select.Enabled=visible.Count>0;select.Text=visible.Count>0&&visible.All(marked.Contains)?"Bỏ chọn tất cả":"Chọn tất cả";
            merge.Enabled=marked.Count>=2&&!marked.Any(f=>f.Virtual);remove.Enabled=clear.Enabled;
            foot.Controls[7].Enabled=marked.Count>0||focus!=null;
            status.Text=marked.Count>0?"Đã chọn "+marked.Count+" tệp":focus==null?"Chọn tệp để xem trước":focus[0].Title;
        }
        void Toggle(IEnumerable<ShelfFile> rows){
            bool deselect=rows.All(marked.Contains);
            foreach(var r in rows)if(deselect)marked.Remove(r);else if(!marked.Contains(r))marked.Add(r);
            UpdateSelection();
        }
        void ToggleAll(){Toggle(visible);}
        void SelectRange(){
            var m=Regex.Match(range.Text,@"^\s*([1-9]\d*)\s*[-–]\s*([1-9]\d*)\s*$");
            int a,b;
            if(!int.TryParse(m.Groups[1].Value,out a)||!int.TryParse(m.Groups[2].Value,out b)||a>b){status.Text="Nhập khoảng 1-5";return;}
            var hits=visible.Where(r=>r.Episode>=a&&r.Episode<=b).ToArray();
            if(hits.Length==0){status.Text="Không có tập phù hợp";return;}
            marked.Clear();marked.AddRange(hits);UpdateSelection();
        }

        void Play(){
            if(focus==null)return;
            if(focus.Length>1){series=focus[0].Key;page=0;FocusRow(null);Render();return;}
            try{
                if(!focus[0].Unchanged())throw new IOException("Tệp đã thay đổi. Hãy làm mới Kho.");
                if(focus[0].Virtual){
                    PlayVirtual(focus[0].File.FullName);
                }else Process.Start(new ProcessStartInfo(focus[0].File.FullName){UseShellExecute=true});
            }catch(Exception e){info.Text=e.Message;}
        }
        void OpenFolder(bool selected){
            string path=selected&&focus!=null?focus[0].File.DirectoryName:kind==0&&section==2?ReadPreference(DownloadPreferences.ExportKey):ShelfDefault(kind);
            try{
                if(!Directory.Exists(path)){if(selected||kind==0&&section==2){status.Text="Thư mục chưa có dữ liệu";return;}Directory.CreateDirectory(path);}
                Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
            }catch(Exception e){info.Text=e.Message;}
        }
        void PickProject(){
            using(var picker=new OpenFileDialog{Title="Tạo dự án từ video",Filter="Video|"+string.Join(";",LibraryTypes[0].Select(x=>"*"+x))})
                if(picker.ShowDialog(this)==DialogResult.OK)StartProject(picker.FileName);
        }
        void StartProject(string path){
            if(!File.Exists(path)||!LibraryTypes[0].Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase))return;
            if(Path.GetExtension(path).Equals(".rnv",StringComparison.OrdinalIgnoreCase)){
                try{CreateMany(Expand(path));}catch(Exception ex){MessageBox.Show(this,ex.Message);}
                return;
            }
            ProjectSource=path;Close();
        }
        void Create(){
            var chosen=marked.Count>0?marked.ToArray():focus;
            if(chosen==null||chosen.Length==0)return;
            if(chosen.Length==1){StartProject(chosen[0].File.FullName);return;}
            try{CreateMany(chosen.SelectMany(f=>f.Virtual?Expand(f.File.FullName):new[]{f.File.FullName}).ToArray());}
            catch(Exception ex){MessageBox.Show(this,ex.Message);}
        }
        async void CreateMany(string[] paths){
            Enabled=false;summary.Text="Đang tạo dự án…";
            try{
                Directory.CreateDirectory(ProjectsFolder);
                string path=Path.Combine(ProjectsFolder,Guid.NewGuid()+VideoProject.Extension);
                string payload=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(paths);
                using(var limit=new CancellationTokenSource(TimeSpan.FromMinutes(5)))
                    await Task.Run(()=>SpeechProcess.Execute(SpeechProcess.StudioPython,new[]{"-B","-X","utf8",
                        Path.Combine(SpeechProcess.ProjectRoot,"editor","shelf_project.py"),path},limit.Token,null,payload));
                CreatedProject=path;ProjectSource=paths[0];Close();
            }catch(Exception e){MessageBox.Show(this,e.Message);summary.Text="Không tạo được dự án";}
            finally{if(!IsDisposed)Enabled=true;}
        }
        void AddFiles(){
            using(var picker=new OpenFileDialog{Title="Thêm tệp vào kho",Multiselect=true,Filter=LibraryLabels[kind]+"|"+string.Join(";",LibraryTypes[kind].Select(x=>"*"+x))})
                if(picker.ShowDialog(this)==DialogResult.OK){
                    try{RememberShelf(kind,picker.FileNames);search.Clear();Reload();}catch(Exception e){info.Text=e.Message;}
                }
        }
        void Delete(){ConfirmDelete(marked.Count>0?marked.ToArray():focus);}
        void ConfirmDelete(ShelfFile[] rows){
            if(rows==null||rows.Length==0)return;
            if(MessageBox.Show(this,"Xóa vĩnh viễn "+rows.Length+" video khỏi ổ đĩa?\n"+string.Join("\n",rows.Take(8).Select(r=>r.File.FullName))+
                (rows.Length>8?"\n… và "+(rows.Length-8)+" video khác":""),"Xóa khỏi ổ đĩa",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            try{
                foreach(var row in rows){
                    if(!row.Unchanged())throw new IOException("Tệp đã thay đổi. Hãy làm mới Kho.");
                    File.Delete(row.File.FullName);
                }
            }catch(Exception e){MessageBox.Show(this,e.Message);}
            Reload();
        }
        async void Merge(){
            var chosen=marked.OrderBy(r=>r.Series).ThenBy(r=>r.Episode).ToArray();
            if(chosen.Length<2)return;
            if(chosen.Any(f=>f.Virtual)){MessageBox.Show(this,"Hãy chọn các tập video gốc để ghép.");return;}
            using(var dialog=new Form{Text="Ghép tập",Size=new Size(615,430),BackColor=BackColor,ForeColor=Ink,StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog}){
                var rows=new ListBox{Dock=DockStyle.Fill,BackColor=SettingsField,ForeColor=Ink,BorderStyle=BorderStyle.None,DisplayMember="Name",Font=Font,ItemHeight=26};
                foreach(var r in chosen)rows.Items.Add(r.File);
                rows.SelectedIndex=0;
                Action<int> move=d=>{int i=rows.SelectedIndex;if(i<0||i+d<0||i+d>=rows.Items.Count)return;var item=rows.Items[i];rows.Items.RemoveAt(i);rows.Items.Insert(i+d,item);rows.SelectedIndex=i+d;};
                var buttons=Row();buttons.Dock=DockStyle.Bottom;buttons.Height=53;
                buttons.Controls.AddRange(new Control[]{Btn("Đưa lên",108,()=>move(-1),"up"),Btn("Đưa xuống",122,()=>move(1),"down"),Btn("Hủy",90,dialog.Close),Btn("Ghép video",152,()=>{dialog.DialogResult=DialogResult.OK;},"film",true)});
                var hint=Txt("Tạo video riêng · Giữ nguyên định dạng và chất lượng nguồn",570,55,11,true);hint.Dock=DockStyle.Top;
                var mode=SettingsCombo("Kiểu ghép","Ghép ảo · Phát trong Rinachi (mặc định)","Tạo video riêng · Giữ định dạng nguồn");
                mode.Dock=DockStyle.Top;
                hint.Text="Ghép ảo · Giữ nguyên các tập gốc để phát lại trong clone.";
                mode.SelectedIndexChanged+=delegate{hint.Text=mode.SelectedIndex==0?"Ghép ảo · Giữ nguyên các tập gốc để phát lại trong clone.":"Tạo video riêng · Giữ nguyên định dạng và chất lượng nguồn";};
                dialog.Controls.AddRange(new Control[]{rows,mode,hint,buttons});
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                string[] files=rows.Items.Cast<FileInfo>().Select(f=>f.FullName).ToArray();
                bool virtualMode=mode.SelectedIndex==0;
                string ext=virtualMode?".rnv":Path.GetExtension(files[0]);
                using(var picker=new SaveFileDialog{Title="Lưu video đã ghép",Filter="Video|*"+ext,DefaultExt=ext.TrimStart('.'),InitialDirectory=chosen[0].File.DirectoryName,
                    FileName=(chosen[0].Series==""?"Video":chosen[0].Series)+" - Ghép "+files.Length+" tập"+ext}){
                    if(picker.ShowDialog(this)!=DialogResult.OK)return;
                    string dest=picker.FileName;
                    if(!dest.EndsWith(ext,StringComparison.OrdinalIgnoreCase)||File.Exists(dest)){MessageBox.Show(this,"Chọn tên mới và giữ định dạng "+ext);return;}
                    Enabled=false;summary.Text="Đang ghép video…";
                    try{
                        if(chosen.Any(f=>!f.Unchanged()))throw new IOException("Tệp nguồn đã thay đổi.");
                        if(virtualMode)await Task.Run(()=>SaveVirtual(files,dest));else await Task.Run(()=>Join(files,dest));
                        RememberShelf(0,new[]{dest});
                        LibraryPage.SaveFolder(Preference("shelf-merged"),dest+"\t"+string.Join("\t",files)+"\n"+ReadPreference("shelf-merged"));
                        section=1;platform=filter=0;search.Clear();Reload();
                    }catch(Exception e){MessageBox.Show(this,e.Message);summary.Text="Không ghép được video";}
                    finally{Enabled=true;}
                }
            }
        }
        static string VirtualTool(string action,string path,string input=null){
            return SpeechProcess.Execute(SpeechProcess.StudioPython,new[]{"-B","-X","utf8",
                Path.Combine(SpeechProcess.ProjectRoot,"editor","rnv.py"),action,path},CancellationToken.None,
                info=>{if(action=="play")info.EnvironmentVariables["QT_MEDIA_BACKEND"]="ffmpeg";},input);
        }
        internal static void SaveVirtual(string[] files,string dest){
            var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=33554432};
            VirtualTool("create",dest,json.Serialize(files.Select(Path.GetFullPath).ToArray()));
        }
        internal static string[] Expand(string path){
            var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=33554432};
            return json.Deserialize<string[]>(VirtualTool("expand",path));
        }
        static void WriteConcat(string temp,string[] files){
            File.WriteAllLines(temp,files.Select(f=>"file '"+f.Replace('\\','/').Replace("'","'\\''")+"'"),new System.Text.UTF8Encoding(false));
        }
        async void PlayVirtual(string path){
            try{await Task.Run(()=>VirtualTool("play",path));}
            catch(Exception e){if(!IsDisposed)MessageBox.Show(this,e.Message,"Video ghép ảo");}
        }
        internal static void Join(string[] files,string dest){
            if(files.Length<2||files.Any(f=>f.IndexOfAny(new[]{'\r','\n'})>=0||!File.Exists(f)))throw new IOException("Kiểm tra các tập đã chọn.");
            string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".ffconcat");
            string output=Path.Combine(Path.GetDirectoryName(dest),"."+Guid.NewGuid()+Path.GetExtension(dest));
            try{
                WriteConcat(temp,files);
                using(var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(30)))
                    SpeechProcess.Execute("ffmpeg.exe",new[]{"-v","error","-nostdin","-n","-protocol_whitelist","file","-f","concat","-safe","0","-i",temp,"-c","copy",output},deadline.Token);
                File.Move(output,dest);
            }finally{File.Delete(temp);File.Delete(output);}
        }
    }
}
