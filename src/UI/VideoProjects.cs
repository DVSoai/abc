using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal sealed class VideoProject {
    internal const string Extension=".rncclone";
    internal string Name, Source;
    internal decimal Start, End;
    internal bool Trim;



    internal void Save(string file) {
        var culture=CultureInfo.InvariantCulture;
        using(var output=new StreamWriter(new FileStream(file,FileMode.CreateNew))) {
            output.WriteLine("RINACHI-CLONE-VIDEO-1");
            output.WriteLine(Name);
            output.WriteLine(Source);
            output.WriteLine(Trim ? "1" : "0");
            output.WriteLine(Start.ToString(culture));
            output.WriteLine(End.ToString(culture));
        }
    }
    internal static VideoProject Load(string file) {
        var info=new FileInfo(file);
        if(info.Length>4*1024*1024)throw new IOException("Tệp dự án vượt quá giới hạn.");
        using(var input=new StreamReader(file)) {
            if(input.ReadLine()=="RINACHI-CLONE-VIDEO-3")return ReadTimelineSummary(input.ReadToEnd());
        }
        if(info.Length>65536)throw new IOException("Tệp dự án cũ vượt quá giới hạn.");
        string[] lines=File.ReadAllLines(file);
        decimal start,end;
        bool legacy=lines.Length==6 && lines[0]=="RINACHI-CLONE-VIDEO-1";
        bool current=lines.Length==8 && lines[0]=="RINACHI-CLONE-VIDEO-2";
        if((!legacy && !current) ||
            string.IsNullOrWhiteSpace(lines[1]) || !Path.IsPathRooted(lines[2]) ||
            (lines[3]!="1" && lines[3]!="0") ||
            !decimal.TryParse(lines[4],NumberStyles.Number,CultureInfo.InvariantCulture,out start) ||
            !decimal.TryParse(lines[5],NumberStyles.Number,CultureInfo.InvariantCulture,out end) ||
            start<0 || start>86400 || end<0 || end>86400 || (lines[3]=="1" && end<=start))
            throw new FormatException("Tệp dự án clone không hợp lệ.");
        return new VideoProject{Name=lines[1],Source=lines[2],Trim=lines[3]=="1",Start=start,End=end};
    }
    static VideoProject ReadTimelineSummary(string body) {
        try {
            var serializer=new JavaScriptSerializer{MaxJsonLength=4*1024*1024};
            var project=serializer.DeserializeObject(body) as Dictionary<string,object>;
            object rawName, rawClips;
            if(project==null || !project.TryGetValue("name",out rawName) ||
               !project.TryGetValue("clips",out rawClips) ||
               string.IsNullOrWhiteSpace(rawName as string))
                throw new FormatException("Tệp timeline không hợp lệ.");
            var clips=rawClips as object[];
            if(clips==null)throw new FormatException("Danh sách clip không hợp lệ.");
            string source="";
            if(clips.Length>0) {
                var first=clips[0] as Dictionary<string,object>;
                object path;
                if(first!=null && first.TryGetValue("path",out path))source=path as string ?? "";
            }
            return new VideoProject{Name=(string)rawName,Source=source};
        } catch(ArgumentException error) {
            throw new FormatException("Tệp timeline không hợp lệ.",error);
        } catch(InvalidOperationException error) {
            throw new FormatException("Tệp timeline không hợp lệ.",error);
        }
    }
    internal void Export(string target) {
        MediaPage.ConvertVideo(Source,target,Trim?Start:0,Trim?(decimal?)End:null);
    }
}

partial class StudioClone {
    static string ProjectsFolder {
        get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Rinachi Studio-clone","Projects");}
    }

    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr flags, string text);

    Panel BuildProjectsView(bool comic=false) {
        string projectFolder = comic ? Path.Combine(ProjectsFolder,"Comics") : ProjectsFolder;
        string extension = comic ? ".rcomicclone" : VideoProject.Extension;
        string fileFilter = comic ? "Dự án dịch truyện|*.rcomicclone" : "Dự án video|*.rncclone";
        string sourceFilter = comic ? "Ảnh|*.png;*.jpg;*.jpeg;*.bmp" : "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm";
        var host=new Panel{Dock=DockStyle.Fill,BackColor=Canvas};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(6,9,8,5),ColumnCount=1,RowCount=3};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,56));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,51));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var heading=new TableLayoutPanel{ColumnCount=2,RowCount=1,Dock=DockStyle.Fill,Margin=Padding.Empty};
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,250));
        heading.Controls.Add(Caption("Dự án",21,true),0,0);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
        var create=Style(new WorkspaceButton{Text="+  Tạo dự án",MinimumSize=new Size(106,36)},true);
        var open=Style(new WorkspaceButton{Text="Mở từ tệp",Glyph="\uE8B7",MinimumSize=new Size(118,36)});
        buttons.Controls.Add(create);buttons.Controls.Add(open);heading.Controls.Add(buttons,1,0);
        layout.Controls.Add(heading,0,0);

        var middle=new TableLayoutPanel{ColumnCount=2,RowCount=1,Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(0,0,0,5)};
        middle.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        var filterColumn=new ColumnStyle(SizeType.Absolute,438);
        middle.ColumnStyles.Add(filterColumn);
        middle.SizeChanged+=delegate{
            float width=Math.Min(438,Math.Max(260,middle.ClientSize.Width-105));
            if(filterColumn.Width!=width)filterColumn.Width=width;
        };
        var recent=Caption("Gần đây    0",11,true);
        recent.AutoSize=false;recent.Dock=DockStyle.Fill;recent.Margin=Padding.Empty;
        recent.TextAlign=ContentAlignment.MiddleLeft;
        middle.Controls.Add(recent,0,0);
        var filters=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=Padding.Empty};
        filters.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,54));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,93));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,54));
        var grid=Style(new WorkspaceButton{Text="Lưới"});
        var lines=Style(new WorkspaceButton{Text="Danh sách"});
        var reload=Style(new WorkspaceButton{Text="↻",AccessibleName="Làm mới dự án"});
        foreach(var button in new[]{reload,lines,grid}){
            button.AutoSize=false;button.Dock=DockStyle.Fill;button.Margin=new Padding(3,4,2,4);
            button.Padding=new Padding(1);
        }
        var search=new TextBox{Dock=DockStyle.Fill,AutoSize=false,BackColor=PanelColor,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle,
            AccessibleName="Tìm dự án",Margin=new Padding(1,5,7,5)};
        search.HandleCreated+=(sender,e)=>SendMessage(search.Handle,0x1501,new IntPtr(1),"Tìm dự án…");
        search.KeyDown+=(sender,e)=>{if(e.KeyCode==Keys.Enter)e.SuppressKeyPress=true;};
        filters.Controls.Add(search,0,0);filters.Controls.Add(reload,1,0);
        filters.Controls.Add(lines,2,0);filters.Controls.Add(grid,3,0);
        middle.Controls.Add(filters,1,0);
        layout.Controls.Add(middle,0,1);

        var surface=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0,4,0,0)};
        var items=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,HideSelection=false,MultiSelect=false,
            BackColor=PanelColor,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};
        items.Columns.Add("Tên dự án",330);items.Columns.Add("Tệp media",390);
        var empty=Card();empty.Dock=DockStyle.Top;empty.Height=108;empty.RowCount=2;
        empty.RowStyles.Add(new RowStyle(SizeType.Percent,52));empty.RowStyles.Add(new RowStyle(SizeType.Percent,48));
        var noProjects=Caption("Chưa có dự án",11,true);noProjects.Anchor=AnchorStyles.None;
        var hint=Caption("Tạo dự án mới hoặc mở tệp "+extension+" để bắt đầu.",10,false);hint.Anchor=AnchorStyles.None;
        empty.Controls.Add(noProjects);empty.Controls.Add(hint);
        surface.Controls.Add(items);surface.Controls.Add(empty);layout.Controls.Add(surface,0,2);host.Controls.Add(layout);

        Action refresh=delegate {
            items.BeginUpdate();
            try {
                items.Items.Clear();
                string[] files=Directory.Exists(projectFolder)
                    ?Directory.GetFiles(projectFolder,"*"+extension):new string[0];
                int count=0;
                foreach(string file in files.OrderByDescending(File.GetLastWriteTimeUtc)) {
                    VideoProject project;
                    try{project=VideoProject.Load(file);}catch(IOException){continue;}catch(FormatException){continue;}
                    count++;
                    if(project.Name.IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)<0)continue;
                    items.Items.Add(new MiscProjectRow(project,file));
                }
                recent.Text="Gần đây    "+count;
                empty.Visible=items.Items.Count==0;items.Visible=!empty.Visible;
                noProjects.Text=count==0?"Chưa có dự án":"Không tìm thấy dự án";
                hint.Text=count==0?"Tạo dự án mới hoặc mở tệp "+extension+" để bắt đầu.":"Thử từ khóa khác.";
            } finally {items.EndUpdate();}
        };
        reload.Click+=delegate{refresh();};search.TextChanged+=delegate{refresh();};
        Action<View> changeView=delegate(View mode){items.View=mode;lines.BackColor=mode==View.Details?Color.FromArgb(46,59,83):Toolbar;
            grid.BackColor=mode==View.Tile?Color.FromArgb(46,59,83):Toolbar;};
        items.TileSize=new Size(280,58);lines.Click+=delegate{changeView(View.Details);};grid.Click+=delegate{changeView(View.Tile);};
        changeView(View.Details);
        Action<string> edit=file=>{if(comic)OpenComicProject(file);else OpenVideoProject(file,refresh);};
        items.ItemActivate+=delegate{if(items.SelectedItems.Count>0)edit((string)items.SelectedItems[0].Tag);};

        create.Click+=delegate {
            using(var input=new OpenFileDialog{Title=comic?"Chọn ảnh cho dự án mới":"Chọn video cho dự án mới",Filter=sourceFilter}) {
                if(input.ShowDialog(this)!=DialogResult.OK)return;
                try {
                    Directory.CreateDirectory(projectFolder);
                    var project=new VideoProject{Name=Path.GetFileNameWithoutExtension(input.FileName),Source=input.FileName,End=1};
                    var file=Path.Combine(projectFolder,Guid.NewGuid().ToString("N")+extension);
                    project.Save(file);refresh();edit(file);
                } catch(Exception error){MessageBox.Show(this,error.Message);}
            }
        };
        open.Click+=delegate{
            using(var input=new OpenFileDialog{Filter=fileFilter})if(input.ShowDialog(this)==DialogResult.OK)edit(input.FileName);
        };
        if(!comic)videoProjectRefresh=refresh;else refreshChapters=refresh;
        refresh();
        return host;
    }

    void OpenComicProject(string file) {
        try {
            var project=VideoProject.Load(file);
            if(File.Exists(file+".pages.json")){ShowChapterEditor(file,project.Name);return;}
            using(var editor=StudioDialog("Dịch truyện · "+project.Name,1120,715)){
                var view=Unwrap(ComicTranslationPage.Create(project.Source,file+".translation.txt",
                    engine=>engine==2?EnsureTaskResources("Nhận dạng chữ với Manga CPU",
                        ResourcePackage.MangaRuntime,ResourcePackage.MangaDetector,ResourcePackage.MangaOcr):
                        EnsureTaskResources("Nhận dạng chữ trong ảnh",ResourcePackage.RapidOcr),
                    translating=>EnsureTaskResources("Xử lý trang Manga CPU",ResourcePackage.MangaRuntime,
                        ResourcePackage.MangaDetector,ResourcePackage.MangaOcr,ResourcePackage.MangaLama,
                        translating?ResourcePackage.M2m100:null)));
                editor.Controls.Add(view);
                editor.ShowDialog(this);
            }
        } catch(Exception error){MessageBox.Show(this,error.Message);}
    }

    sealed class MiscProjectRow : ListViewItem {
        internal MiscProjectRow(VideoProject project,string file):base(project.Name) {
            SubItems.Add(Path.GetFileName(project.Source));Tag=file;
        }
    }

    VideoEditorSession videoEditor;
    Action videoProjectRefresh;
    bool closeAfterVideo;

    internal async void OpenVideoProject(string file, Action refresh) {
        if(videoEditor!=null) {
            ShowVideoPage();
            return;
        }
        var session=new VideoEditorSession(file);
        session.CloseCancelled+=delegate{closeAfterVideo=false;};
        videoEditor=session;
        ShowVideoPage();
        try {
            await session.Run();
            var refreshPage=refresh ?? videoProjectRefresh;
            if(refreshPage!=null)refreshPage();
        } catch(Exception error) {
            if(!IsDisposed)MessageBox.Show(this,error.Message,"Edit Video");
        } finally {
            videoEditor=null;
            if(!IsDisposed) {
                if(currentPage==session.Surface)ShowVideoPage();
                else body.Controls.Remove(session.Surface);
                session.Surface.Dispose();
                if(closeAfterVideo) {
                    closeAfterVideo=false;
                    BeginInvoke((Action)Close);
                }
            }
        }
    }

    void CloseWithVideoEditor(object sender, FormClosingEventArgs args) {
        if(args.Cancel || videoEditor==null || args.CloseReason==CloseReason.WindowsShutDown)return;
        if(closeAfterVideo) {
            args.Cancel=true;
            return;
        }
        if(videoEditor.RequestClose()) {
            closeAfterVideo=true;
            args.Cancel=true;
            ShowVideoPage();
        }
    }
}
