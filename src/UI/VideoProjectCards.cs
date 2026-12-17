using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class StudioClone {
    Action createQuickVideo;
    Control BuildVideoProjectCards() {
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(8),BackColor=Canvas};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,66));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var titleRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
        titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));titleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,278));
        titleRow.Controls.Add(SettingsText("Dự án",24,true),0,0);
        var load=SettingsButton("Mở từ tệp",115);load.LineIcon="folder";
        var create=SettingsButton("+ Tạo dự án",124,true);
        var commands=SpeechActions(Canvas,create,load);commands.FlowDirection=FlowDirection.RightToLeft;
        titleRow.Controls.Add(commands,1,0);layout.Controls.Add(titleRow,0,0);
        var recentRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
        recentRow.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        recentRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));recentRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,430));
        var count=SettingsText("Gần đây",12,true);recentRow.Controls.Add(count,0,0);
        var search=SettingsInput("Tìm dự án gần đây","",false);
        search.HandleCreated+=delegate{SendMessage(search.Handle,0x1501,new IntPtr(1),"Tìm dự án…");};
        var reload=SettingsButton("",38);reload.LineIcon="reset";reload.AccessibleName="Làm mới dự án gần đây";reload.Padding=Padding.Empty;
        var list=SettingsButton("Danh sách",89);var grid=SettingsButton("Lưới",63);
        var edit=new SettingsEditSurface(search){Dock=DockStyle.Fill,Margin=new Padding(3,0,5,0)};
        var filters=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=Padding.Empty};
        filters.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(var control in new[]{reload,list,grid}) {
            filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,control.Width+6));
            control.Dock=DockStyle.Fill;
            control.Margin=new Padding(3,5,3,5);
        }
        filters.Controls.Add(edit,0,0);filters.Controls.Add(reload,1,0);filters.Controls.Add(list,2,0);filters.Controls.Add(grid,3,0);
        recentRow.Controls.Add(filters,1,0);layout.Controls.Add(recentRow,0,1);
        recentRow.ClientSizeChanged+=delegate {
            float width=Math.Min(430,Math.Max(0,recentRow.Width-118));
            if(recentRow.ColumnStyles[1].Width!=width)recentRow.ColumnStyles[1].Width=width;
        };
        var scroll=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,
            BackColor=Canvas,Padding=new Padding(2,2,9,0)};
        StudioShapes.ThemeNativeDark(scroll);
        layout.Controls.Add(scroll,0,2);
        var files=new List<Tuple<VideoProject,string>>();
        var thumbs=new Dictionary<string,Image>(StringComparer.OrdinalIgnoreCase);
        var inProgress=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var workers=new SemaphoreSlim(2,2);
        bool tiles=false;
        Func<int> cardWidth=()=>{
            int available=Math.Max(1,scroll.ClientSize.Width-scroll.Padding.Horizontal-10-SystemInformation.VerticalScrollBarWidth);
            return tiles?Math.Min(305,available):available;
        };
        Action refreshCards=null;
        Action<string> thumb=async delegate(string source) {
            if(!File.Exists(source)||thumbs.ContainsKey(source)||!inProgress.Add(source))return;
            await workers.WaitAsync();
            string temp=Path.Combine(Path.GetTempPath(),"rinachi-project-"+Guid.NewGuid().ToString("N")+".png");
            try {
                var bitmap=await Task.Run(()=>{
                    SpeechProcess.Execute("ffmpeg.exe",new[]{"-nostdin","-v","error","-n","-i",source,"-frames:v","1",
                        "-vf","scale=160:88:force_original_aspect_ratio=decrease","-update","1",temp},CancellationToken.None);
                    using(var decoded=Image.FromFile(temp))return new Bitmap(decoded);
                });
                if(layout.IsDisposed){bitmap.Dispose();return;}
                thumbs[source]=bitmap;
                foreach(var item in scroll.Controls.Cast<Control>().SelectMany(card=>card.Controls.Cast<Control>()).OfType<PictureBox>())
                    if(string.Equals(item.Tag as string,source,StringComparison.OrdinalIgnoreCase))item.Image=bitmap;
            } catch(Exception) {if(!layout.IsDisposed)thumbs[source]=null;}
            finally{inProgress.Remove(source);workers.Release();File.Delete(temp);}
        };
        Action<string> editProject=path=>OpenVideoProject(path,null);
        refreshCards=delegate {
            if(layout.IsDisposed)return;
            scroll.SuspendLayout();
            try {
                scroll.FlowDirection=tiles?FlowDirection.LeftToRight:FlowDirection.TopDown;
                scroll.WrapContents=tiles;
                while(scroll.Controls.Count>0)scroll.Controls[0].Dispose();
                SettingsSelect(list,!tiles);SettingsSelect(grid,tiles);
                foreach(var record in files.Where(item=>item.Item1.Name.IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0)) {
                    var project=record.Item1;var path=record.Item2;
                    var card=new WorkspaceCard{Width=cardWidth(),
                        Height=tiles?193:96,ColumnCount=tiles?2:4,RowCount=tiles?3:1,BackColor=PanelColor,
                        Margin=new Padding(2,0,8,9),Padding=new Padding(10,7,9,7)};
                    if(!tiles) {
                        card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,119));card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                        card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,91));card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,43));
                    } else {
                        card.RowStyles.Add(new RowStyle(SizeType.Absolute,87));card.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                        card.RowStyles.Add(new RowStyle(SizeType.Absolute,38));card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                        card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,43));
                    }
                    Image thumbImage;thumbs.TryGetValue(project.Source??"",out thumbImage);
                    var picture=new PictureBox{Tag=project.Source,Image=thumbImage,BackColor=Canvas,SizeMode=PictureBoxSizeMode.Zoom,
                        Dock=DockStyle.Fill,Margin=new Padding(3,3,9,3)};
                    picture.DoubleClick+=delegate{editProject(path);};
                    card.Controls.Add(picture,0,0);if(tiles)card.SetColumnSpan(picture,2);
                    var info=SettingsStack();info.BackColor=PanelColor;
                    var name=SettingsText(project.Name,11,true);name.AutoSize=false;name.AutoEllipsis=true;name.Height=23;
                    name.DoubleClick+=delegate{editProject(path);};SettingsAdd(info,name);
                    SettingsAdd(info,SettingsText(File.GetLastWriteTime(path).ToString("dd/MM/yyyy · HH:mm"),8,false,true));
                    var location=SettingsText(Path.GetDirectoryName(path),8,false,true);location.AutoEllipsis=true;location.AutoSize=false;location.Height=17;
                    if(!tiles)SettingsAdd(info,location);
                    card.Controls.Add(info,tiles?0:1,tiles?1:0);if(tiles)card.SetColumnSpan(info,2);
                    var launch=SettingsButton("Mở dự án",84,true);launch.Anchor=AnchorStyles.Right;launch.Height=34;
                    launch.Click+=delegate{editProject(path);};
                    var more=SettingsButton("…",36);more.Padding=Padding.Empty;more.Height=34;more.Anchor=AnchorStyles.Right;
                    more.AccessibleName="Thao tác dự án "+project.Name;
                    var menu=new ContextMenuStrip();
                    menu.Items.Add("Mở thư mục dự án",null,delegate{try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.GetDirectoryName(path)){UseShellExecute=true});}catch(Exception error){MessageBox.Show(this,error.Message);}});
                    menu.Items.Add("Sao chép đường dẫn",null,delegate{Clipboard.SetText(path);});
                    more.Click+=delegate{menu.Show(more,new Point(0,more.Height));};
                    card.Disposed+=delegate{menu.Dispose();};
                    card.Controls.Add(launch,tiles?0:2,tiles?2:0);card.Controls.Add(more,tiles?1:3,tiles?2:0);
                    scroll.Controls.Add(card);if(!string.IsNullOrEmpty(project.Source))thumb(project.Source);
                }
                if(scroll.Controls.Count==0)scroll.Controls.Add(SettingsText(files.Count==0?"Chưa có dự án":"Không tìm thấy dự án",11,true,true));
                count.Text="Gần đây   "+files.Count;
            } finally{scroll.ResumeLayout();}
        };
        Action refresh=delegate {
            files.Clear();
            if(Directory.Exists(ProjectsFolder))
                foreach(var path in Directory.EnumerateFiles(ProjectsFolder,"*"+VideoProject.Extension).OrderByDescending(File.GetLastWriteTimeUtc)) {
                    try{files.Add(Tuple.Create(VideoProject.Load(path),path));}catch(IOException){}catch(FormatException){}
                }
            refreshCards();
        };
        list.Click+=delegate{tiles=false;refreshCards();};grid.Click+=delegate{tiles=true;refreshCards();};
        search.TextChanged+=delegate{refreshCards();};reload.Click+=delegate{refresh();};
        scroll.ClientSizeChanged+=delegate {
            int width=cardWidth();
            foreach(var card in scroll.Controls.OfType<WorkspaceCard>())card.Width=width;
        };
        load.Click+=delegate {
            using(var dialog=new OpenFileDialog{Filter="Dự án video|*.rncclone"})if(dialog.ShowDialog(this)==DialogResult.OK)editProject(dialog.FileName);
        };
        create.Click+=delegate {
            using(var dialog=new OpenFileDialog{Filter="Video|*.mp4;*.mkv;*.mov;*.avi;*.webm;*.rnv"})if(dialog.ShowDialog(this)==DialogResult.OK)try{
                Directory.CreateDirectory(ProjectsFolder);
                string path=Path.Combine(ProjectsFolder,Guid.NewGuid().ToString("N")+VideoProject.Extension);
                new VideoProject{Name=Path.GetFileNameWithoutExtension(dialog.FileName),Source=dialog.FileName}.Save(path);refresh();editProject(path);
            }catch(Exception error){MessageBox.Show(this,error.Message);}
        };
        createQuickVideo=create.PerformClick;
        layout.Disposed+=delegate{foreach(var image in thumbs.Values.Where(img=>img!=null))image.Dispose();};
        videoProjectRefresh=refresh;refresh();return layout;
    }
}
