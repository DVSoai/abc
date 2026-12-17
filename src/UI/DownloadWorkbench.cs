using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class StudioClone {
    sealed class VideoTransfer {
        internal string Url, Path, Quality, Status="Đang chờ";
        internal bool Active {get{return Status=="Đang chờ"||Status=="Đang tải";}}
    }

    Panel BuildDownloadWorkbench() {
        var outer=new Panel{Dock=DockStyle.Fill,BackColor=Canvas};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(4)};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,49));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
        var heading=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));
        var headingTitle=Caption("Tải video",12,true);
        headingTitle.Anchor=AnchorStyles.Left;
        heading.Controls.Add(headingTitle,0,0);
        var link=(WorkspaceButton)Style(new WorkspaceButton{Text="Tải qua link",MinimumSize=new Size(146,35),Glyph="\uE71B"},true);
        link.Anchor=AnchorStyles.Right;heading.Controls.Add(link);layout.Controls.Add(heading);

        var bar=Card();bar.RowCount=1;bar.ColumnCount=2;bar.Padding=new Padding(5,1,5,1);
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,318));
        bar.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
        bar.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
        var sources=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true,Margin=Padding.Empty};
        var controls=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Margin=Padding.Empty};
        var logs=DialogButton("Nhật ký",88);var queueButton=DialogButton("Hàng đợi 0 / 5",122);
        var find=DialogButton("Tìm kiếm",86);
        var search=new TextBox{Dock=DockStyle.Top,AccessibleName="Tìm video đã tải",BackColor=Toolbar,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};
        search.HandleCreated+=delegate{SendMessage(search.Handle,0x1501,new IntPtr(1),"Tìm video đã tải…");};
        controls.Controls.AddRange(new Control[]{logs,find,queueButton});
        bar.Controls.Add(sources,0,0);bar.Controls.Add(controls,1,0);layout.Controls.Add(bar);
        var videoBarRow=layout.RowStyles[1];
        layout.SizeChanged+=delegate{
            bool stacked=layout.ClientSize.Width<1050;
            int targetRow=stacked?1:0;
            if(bar.GetRow(controls)==targetRow)return;
            bar.SuspendLayout();
            bar.RowCount=stacked?2:1;
            if(stacked){
                bar.SetColumnSpan(sources,2);
                bar.SetCellPosition(controls,new TableLayoutPanelCellPosition(0,1));
                bar.SetColumnSpan(controls,2);
            }else{
                bar.SetColumnSpan(controls,1);
                bar.SetColumnSpan(sources,1);
                bar.SetCellPosition(controls,new TableLayoutPanelCellPosition(1,0));
            }
            videoBarRow.Height=stacked?104:52;
            bar.ResumeLayout(true);
        };

        var catalog=new DownloadCatalogView(path=>{
            try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
            catch(Exception error){MessageBox.Show(this,error.Message);}
        });
        catalog.Dock=DockStyle.Fill;
        var library=new Panel{Dock=DockStyle.Fill,Padding=new Padding(9)};
        library.Controls.Add(catalog);
        library.Controls.Add(search);
        var resultsHost=new Panel{Dock=DockStyle.Fill};
        layout.Controls.Add(resultsHost);
        var status=Caption("",9,false);layout.Controls.Add(status);
        outer.Controls.Add(layout);
        string history=Preference("video-history");
        Action<string> recordVideo=path=>{
            Directory.CreateDirectory(Path.GetDirectoryName(history));
            if(!File.Exists(history)||!File.ReadLines(history).Contains(path,StringComparer.OrdinalIgnoreCase))
                File.AppendAllText(history,path+Environment.NewLine);
        };
        var jobs=new List<VideoTransfer>();
        var messages=new List<string>();
        var queueItems=new ListBox{Dock=DockStyle.Fill,BackColor=Canvas,ForeColor=Ink};
        bool running=false;

        Action refresh=delegate{
            queueButton.Text="Hàng đợi "+jobs.Count(item=>item.Active)+" / 5";
            int selection=queueItems.SelectedIndex;
            queueItems.Items.Clear();
            foreach(var job in jobs)queueItems.Items.Add(job.Status+"   ·   "+Path.GetFileName(job.Path));
            if(selection>=0&&selection<queueItems.Items.Count)queueItems.SelectedIndex=selection;
            string[] paths=File.Exists(history)?File.ReadAllLines(history):new string[0];
            string term=search.Text.Trim();
            catalog.ShowFiles(paths.Where(path=>File.Exists(path) && Path.GetFileName(path).IndexOf(term,StringComparison.CurrentCultureIgnoreCase)>=0)
                .Distinct(StringComparer.OrdinalIgnoreCase));
        };
        Action<string> log=message=>{
            string entry=DateTime.Now.ToString("HH:mm:ss")+"  "+message;
            messages.Add(entry);
            try{
                string file=Preference("video-download-log");
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.AppendAllText(file,entry+Environment.NewLine);
            } catch(IOException){} catch(UnauthorizedAccessException){}
        };
        Action safeRefresh=delegate{try{refresh();}catch(Exception error){status.Text=error.Message;}};
        Action pump=async delegate{
            if(running)return;
            running=true;
            try{
                while(true){
                    var job=jobs.FirstOrDefault(item=>item.Status=="Đang chờ");
                    if(job==null)break;
                    job.Status="Đang tải";
                    status.Text="Đang tải "+Path.GetFileName(job.Path);
                    safeRefresh();log(status.Text);
                    try{
                        string warning=await Task.Run(()=>{
                            if(PlatformVideo.CanHandle(job.Url))PlatformVideo.Download(job.Url,job.Path,job.Quality);
                            else VideoDownloadPage.Download(job.Url,job.Path);
                            return DownloadPreferences.InspectVideo(job.Quality,job.Path);
                        });
                        job.Status="Hoàn tất";status.Text="Đã lưu "+job.Path;log(status.Text);
                        if(warning.Length>0){status.Text=warning;log(Path.GetFileName(job.Path)+" · "+warning);}
                        try{
                            recordVideo(job.Path);
                        }catch(Exception error){log("Tệp đã lưu. Không ghi được lịch sử: "+error.Message);}
                    }catch(Exception error){
                        job.Status="Lỗi";status.Text=error.Message;
                        log("Lỗi tải "+Path.GetFileName(job.Path)+": "+error.Message);
                    }
                    safeRefresh();
                }
            }finally{running=false;safeRefresh();}
        };
        search.TextChanged+=delegate{safeRefresh();};
        outer.VisibleChanged+=delegate{if(outer.Visible)safeRefresh();};
        Action<string,string> enqueue=(address,title)=>{
            if(jobs.Count(item=>item.Active)>=5){status.Text="Hàng đợi đã đủ 5 mục.";return;}
            Uri uri;
            if(!Uri.TryCreate(address,UriKind.Absolute,out uri)||(uri.Scheme!="https"&&uri.Scheme!="http")||uri.UserInfo.Length>0){
                status.Text="Nhập liên kết HTTP hoặc HTTPS đến tệp video.";return;
            }
            bool platform=PlatformVideo.CanHandle(uri.AbsoluteUri);
            string extension=Path.GetExtension(uri.AbsolutePath).ToLowerInvariant();
            if(!new[]{".mp4",".webm",".mov",".mkv",".ogv"}.Contains(extension))extension=".mp4";
            string folder=DownloadPreferences.VideoFolder;
            try{Directory.CreateDirectory(folder);}
            catch(IOException error){status.Text=error.Message;return;}
            catch(UnauthorizedAccessException error){status.Text=error.Message;return;}
            using(var save=new SaveFileDialog{InitialDirectory=folder,FileName=title+extension,
                Filter=platform?"Video MP4|*.mp4":"Video|*.mp4;*.webm;*.mov;*.mkv;*.ogv|Tất cả|*.*",DefaultExt="mp4"}){
                if(save.ShowDialog(this)!=DialogResult.OK)return;
                if(platform && !save.FileName.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase)){status.Text="Chọn đuôi .mp4 cho video từ nền tảng.";return;}
                if(File.Exists(save.FileName)||jobs.Any(item=>item.Active&&string.Equals(item.Path,save.FileName,StringComparison.OrdinalIgnoreCase))){
                    status.Text="Chọn tên tệp đầu ra chưa tồn tại và không trùng hàng đợi.";return;
                }
                jobs.Add(new VideoTransfer{Url=uri.AbsoluteUri,Path=save.FileName,Quality=DownloadPreferences.Quality});safeRefresh();pump();
            }
        };
        Func<string,bool> selectSource=null;
        Action focusQuery=null;
        var network=BuildDiscovery(false,enqueue,(select,focus)=>{selectSource=select;focusQuery=focus;});
        Action<Control> show=view=>{resultsHost.Controls.Clear();resultsHost.Controls.Add(view);};
        var tabs=new Dictionary<string,WorkspaceButton>();
        Action<string> importHongguo=path=>{
            try{
                var header=new byte[8];
                using(var file=File.OpenRead(path)){
                    if(file.Read(header,0,8)!=8 || System.Text.Encoding.ASCII.GetString(header,4,4)!="ftyp")
                        throw new IOException("Tệp đã chọn chưa phải MP4 hợp lệ.");
                }
                recordVideo(path);
                status.Text="Đã thêm vào mục Đã tải: "+Path.GetFileName(path);
                log(status.Text);
                search.Clear();
                show(library);
                foreach(var tab in tabs)tab.Value.BackColor=tab.Key=="Mở rộng"?Color.FromArgb(48,59,78):Toolbar;
                safeRefresh();
            }catch(Exception error){status.Text=error.Message;}
        };
        Action findHongguo=null;
        var hongguo=BuildHongguoDiscovery(enqueue,importHongguo,findAction=>findHongguo=findAction);
        Action<string,string> activate=(name,tab)=>{
            if(name!="Đã tải" && name!="Hongguo" && !selectSource(name))return;
            foreach(var entry in tabs)entry.Value.BackColor=entry.Key==tab?Color.FromArgb(48,59,78):Toolbar;
            if(name=="Đã tải"){show(library);safeRefresh();}
            else show(name=="Hongguo"?hongguo:network);
        };
        foreach(string name in new[]{"Hongguo","Huolong","Mở rộng","Douyin","BiliBili","Xiaohongshu"}){
            string captured=name;
            var button=DialogButton(name,name=="Xiaohongshu"?141:name=="Hongguo"?116:104);
            button.Margin=new Padding(2,3,2,1);
            button.Glyph=name=="Mở rộng"?"\uE712":"\uE714";
            sources.Controls.Add(button);tabs.Add(name,button);
            if(name=="Mở rộng"){
                var extra=new ContextMenuStrip();
                foreach(string provider in new[]{"Internet Archive","Wikimedia Commons","Đã tải"}){
                    string capturedProvider=provider;
                    extra.Items.Add(provider,null,delegate{activate(capturedProvider,captured);});
                }
                button.Click+=delegate{extra.Show(button,new Point(0,button.Height));};
                button.Disposed+=delegate{extra.Dispose();};
            }else button.Click+=delegate{activate(captured,captured);};
        }
        find.Click+=delegate{
            if(library.Parent==resultsHost)search.Focus();
            else if(hongguo.Parent==resultsHost)findHongguo();
            else focusQuery();
        };
        activate("Hongguo","Hongguo");
        link.Click+=delegate {
            if(!link.Enabled)return;
            link.Enabled=false;
            try{
                using(var prompt=StudioDialog("Tải qua link",615,170)){
                    var box=new TextBox{Width=550,AccessibleName="URL video trực tiếp",BackColor=Toolbar,ForeColor=Ink};
                    var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(14)};
                    var next=DialogButton("Chọn nơi lưu",145);next.DialogResult=DialogResult.OK;
                    panel.Controls.Add(Caption("URL trực tiếp đến tệp video",10,true));panel.Controls.Add(box);panel.Controls.Add(next);
                    prompt.Controls.Add(panel);prompt.AcceptButton=next;
                    if(prompt.ShowDialog(this)==DialogResult.OK)enqueue(box.Text.Trim(),"video");
                }
            }finally{link.Enabled=true;}
        };
        queueButton.Click+=delegate{
            using(var dialog=StudioDialog("Hàng đợi tải video",750,455)){
                var actions=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true};
                var retry=DialogButton("Thử lại");var remove=DialogButton("Bỏ khỏi hàng đợi",145);
                var close=DialogButton("Đóng",75);
                Action update=delegate {
                    int index=queueItems.SelectedIndex;
                    var item=index>=0&&index<jobs.Count?jobs[index]:null;
                    retry.Enabled=item!=null&&item.Status=="Lỗi"&&jobs.Count(job=>job.Active)<5;
                    remove.Enabled=item!=null&&item.Status!="Đang tải";
                };
                EventHandler selection=delegate{update();};
                queueItems.SelectedIndexChanged+=selection;
                retry.Click+=delegate{
                    if(!retry.Enabled)return;
                    jobs[queueItems.SelectedIndex].Status="Đang chờ";safeRefresh();pump();
                };
                remove.Click+=delegate{
                    if(!remove.Enabled)return;
                    jobs.RemoveAt(queueItems.SelectedIndex);safeRefresh();
                };
                close.Click+=delegate{dialog.Close();};dialog.CancelButton=close;
                actions.Controls.AddRange(new Control[]{retry,remove,close});
                try{
                    dialog.Controls.Add(queueItems);dialog.Controls.Add(actions);safeRefresh();update();
                    dialog.ShowDialog(this);
                }finally{dialog.Controls.Remove(queueItems);queueItems.SelectedIndexChanged-=selection;}
            }
        };
        logs.Click+=delegate{
            using(var dialog=StudioDialog("Nhật ký tải video",790,500)){
                var textbox=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Canvas,ForeColor=Ink};
                string filename=Preference("video-download-log");
                try{textbox.Lines=File.Exists(filename)?File.ReadLines(filename).Reverse().Take(200).Reverse().ToArray():messages.ToArray();}
                catch(Exception error){textbox.Text=error.Message;}
                dialog.Controls.Add(textbox);dialog.ShowDialog(this);
            }
        };
        safeRefresh();
        return outer;
    }
}






