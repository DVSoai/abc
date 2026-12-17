using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class StudioClone {
    Panel BuildDiscovery(bool manga,Action<string,string> enqueueVideo,Action<Func<string,bool>,Action> bindVideo=null) {
        var host=new Panel{Dock=DockStyle.Fill,BackColor=Canvas};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(5)};
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var filters=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true};
        var source=new ComboBox{Width=160,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Toolbar,ForeColor=Ink,AccessibleName="Nguồn danh mục"};
        source.Items.AddRange(manga?MangaSource.Names:new object[]{"Hongguo","Huolong","Douyin","BiliBili","Xiaohongshu","Internet Archive","Wikimedia Commons"});
        source.SelectedIndex=manga?0:3;
        var location=new TextBox{Width=235,AccessibleName="URL danh mục JSON",Visible=false};
        var phrase=new TextBox{Width=260,AccessibleName=manga?"Tìm tên truyện":"Tìm video",BackColor=Toolbar,ForeColor=Ink};
        var search=DialogButton("Tìm kiếm",92);
        if(bindVideo!=null){
            source.Visible=false;
            phrase.AutoSize=false;
            phrase.Height=33;
            phrase.Margin=new Padding(6,4,5,4);
            phrase.HandleCreated+=delegate{SendMessage(phrase.Handle,0x1501,new IntPtr(1),"Tìm video hoặc dán liên kết…");};
        }
        filters.Controls.AddRange(new Control[]{source,location,phrase,search});layout.Controls.Add(filters);

        var rows=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Canvas,Padding=new Padding(4)};
        layout.Controls.Add(rows);
        var footer=new FlowLayoutPanel{AutoSize=true,Anchor=AnchorStyles.None,WrapContents=false};
        var back=DialogButton("Trang trước",94);var next=DialogButton("Trang sau",94);
        var parent=DialogButton("Về danh mục",105);parent.Visible=false;
        var counter=Caption("Trang 1",9,false);
        footer.Controls.AddRange(new Control[]{back,counter,next,parent});layout.Controls.Add(footer);
        var status=Caption("Chọn nguồn và nhập từ khóa.",9,false);layout.Controls.Add(status);host.Controls.Add(layout);
        string currentSource=null,currentQuery="",currentLocation="";
        int page=1;
        CatalogEntry mangaTitle=null;
        bool busy=false;
        int generation=0;
        Action<bool> lockControls=blocked=>{
            busy=blocked;source.Enabled=phrase.Enabled=search.Enabled=location.Enabled=!blocked;
            back.Enabled=!blocked && page>1;next.Enabled=!blocked;
            parent.Enabled=!blocked;
        };
        Action<List<CatalogEntry>,Action<CatalogEntry>> render=(entries,choose)=>{
            int renderId=++generation;
            while(rows.Controls.Count>0)rows.Controls[0].Dispose();
            foreach(var item in entries){
                var tile=Card();tile.Dock=DockStyle.None;tile.Width=manga?157:137;tile.Height=manga?233:225;tile.RowCount=3;tile.Padding=new Padding(7);
                tile.RowStyles.Add(new RowStyle(SizeType.Percent,100));tile.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
                tile.RowStyles.Add(new RowStyle(SizeType.Absolute,25));
                var cover=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Toolbar,Cursor=Cursors.Hand};
                var title=new Label{Text=item.Title,Dock=DockStyle.Fill,ForeColor=Ink,AutoEllipsis=true,Cursor=Cursors.Hand};
                var desc=new Label{Text=item.Detail,Dock=DockStyle.Fill,ForeColor=Muted,AutoEllipsis=true,Font=new Font("Segoe UI",8)};
                cover.Click+=delegate{choose(item);};title.Click+=delegate{choose(item);};
                tile.Controls.Add(cover);tile.Controls.Add(title);tile.Controls.Add(desc);rows.Controls.Add(tile);
                Uri image;
                if(Uri.TryCreate(item.Cover,UriKind.Absolute,out image)&&image.Scheme=="https")
                    FillCatalogCover(cover,image,()=>generation==renderId);
            }
        };
        Func<string,string> browserHome=selected=>manga?MangaSource.BrowserHome(selected):
            selected=="Huolong"?"https://apps.apple.com/cn/app/id6756595533":null;
        Action<string> openBrowser=address=>{
            try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(address){UseShellExecute=true});}
            catch(Exception error){status.Text=error.Message;}
        };
        Action load=null;
        var stopChapter=DialogButton("Dừng tải",110);stopChapter.Visible=false;footer.Controls.Add(stopChapter);
        System.Threading.CancellationTokenSource chapterJob=null;
        stopChapter.Click+=delegate{if(chapterJob!=null){chapterJob.Cancel();stopChapter.Enabled=false;status.Text="Dừng sau trang hiện tại…";}};
        Action<CatalogEntry> downloadChapter=async chapter=>{
            if(busy)return;
            string root=DownloadPreferences.MangaFolder;
            string raw=(mangaTitle==null?"":mangaTitle.Title+" - ")+chapter.Title;
            string name=CatalogFilename(raw,"Chương");
            lockControls(true);status.Text="Đang lấy trang và tải chương…";
            var job=chapterJob=new System.Threading.CancellationTokenSource();stopChapter.Visible=stopChapter.Enabled=true;
            IProgress<string> report=new Progress<string>(message=>{if(chapterJob==job&&!job.IsCancellationRequested)status.Text=message;});
            try{
                string saved=await Task.Run(()=>MangaDownloadPage.DownloadChapter(root,name,MangaSource.Pages(currentSource,chapter),
                    currentSource+Environment.NewLine+chapter.Detail+Environment.NewLine+chapter.Uri,job.Token,(done,total)=>report.Report(name+" · "+done+" / "+total+" trang"),chapterUri:currentSource=="MangaDex"?chapter.Uri:null));
                LibraryPage.SaveFolder(LibraryPage.Config(true),root);
                status.Text="Đã lưu "+LibraryPage.Pages(saved).Length+" trang vào "+saved;
             }catch(OperationCanceledException){status.Text="Đã dừng. Mở Kho manga để tải tiếp.";}
            catch(Exception error){status.Text=error.Message;}
            finally{chapterJob=null;job.Dispose();stopChapter.Visible=false;lockControls(false);}
        };
        Action<CatalogEntry> openTitle=async title=>{
            if(busy)return;
            lockControls(true);status.Text="Đang xem danh sách chương…";
            try{
                var chapters=await Task.Run(()=>MangaSource.Chapters(currentSource,title));
                mangaTitle=title;parent.Visible=true;back.Visible=next.Visible=false;
                counter.Text=title.Title;
                if(currentSource==MangaCreatorsCatalog.Source){
                    render(chapters,item=>openBrowser(item.Uri));
                    status.Text="Chọn chương để đọc trên trang nhà phát hành.";
                }else{
                    render(chapters,downloadChapter);
                    status.Text=chapters.Count+" chương · chọn để tải";
                }
            }catch(Exception error){status.Text=error.Message;}
            finally{lockControls(false);}
        };
        load=async delegate{
            if(busy)return;
            lockControls(true);status.Text="Đang đọc danh mục…";
            int requested=page;
            try{
                List<CatalogEntry> result=await Task.Run(()=>{
                    Func<List<CatalogEntry>> fetch=()=>manga
                        ?MangaSource.Search(currentSource,currentLocation,currentQuery,requested)
                        :PlatformVideo.Sources.Contains(currentSource)?PlatformVideo.Lookup(currentSource,currentQuery,requested)
                        :VideoCatalogBackend.Search(currentSource,currentQuery,requested);
                    string cacheKey=string.Join("\n",manga?"manga":"video",currentSource,currentLocation,currentQuery);
                    return requested==1?CatalogDiskCache.FirstPage(cacheKey,fetch):fetch();
                });
                counter.Text="Trang "+page+" · "+result.Count+" mục";
                Action<CatalogEntry> action=manga?openTitle:new Action<CatalogEntry>(item=>enqueueVideo(item.Uri,CatalogFilename(item.Title,"video")));
                render(result,action);
                status.Text=result.Count==0?"Không tìm thấy mục nào.":"Chọn "+(manga?"truyện để xem chương.":"video để chọn nơi tải.");
                lockControls(false);next.Enabled=result.Count>=(currentSource=="Internet Archive"?8:currentSource=="Wikimedia Commons"?16:currentSource=="BiliBili"?12:currentSource==MangaSource.JsonName?18:24);
            }catch(Exception error){status.Text=error.Message;lockControls(false);next.Enabled=false;}
        };
        Action start=delegate {
            if(busy)return;
            string selected=(string)source.SelectedItem;
            string home=browserHome(selected);
            if(home!=null){openBrowser(home);return;}
            if(string.IsNullOrWhiteSpace(phrase.Text)&&selected!=MangaCreatorsCatalog.Source){status.Text="Nhập từ khóa hoặc liên kết.";return;}
            currentSource=selected;currentQuery=phrase.Text.Trim();currentLocation=location.Text.Trim();
            page=1;mangaTitle=null;parent.Visible=false;back.Visible=next.Visible=true;load();
        };
        search.Click+=delegate{start();};
        phrase.KeyDown+=(sender,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;start();}};
        Action syncSource=delegate{
            if(busy)return;
            ++generation;
            while(rows.Controls.Count>0)rows.Controls[0].Dispose();
            currentSource=null;page=1;
            parent.Visible=false;back.Visible=next.Visible=true;
            back.Enabled=next.Enabled=false;counter.Text="Trang 1";
            string selected=(string)source.SelectedItem;
            location.Visible=manga && selected==MangaSource.JsonName;
            string home=browserHome(selected);
            if(home!=null){
                ++generation;
                while(rows.Controls.Count>0)rows.Controls[0].Dispose();
                phrase.Visible=false;
                back.Enabled=next.Enabled=false;
                parent.Visible=false;
                counter.Text="";
                search.Text="Mở nguồn";
                status.Text=selected+": chưa có đường tải được xác minh trong bản clone.";
                return;
            }
            phrase.Visible=true;
            search.Text=selected=="Douyin" || selected=="Xiaohongshu" || selected=="Hongguo"?"Đọc liên kết":"Tìm kiếm";
            status.Text=selected=="Douyin" || selected=="Xiaohongshu" || selected=="Hongguo"?"Dán URL video công khai của nguồn đã chọn.":"Chọn nguồn và nhập từ khóa.";
        };
        source.SelectedIndexChanged+=delegate{syncSource();};
        if(bindVideo!=null){
            bindVideo(selected=>{
                if(busy)return false;
                phrase.Clear();source.SelectedItem=selected;syncSource();return true;
            },()=>{if(phrase.Visible)phrase.Focus();else search.Focus();});
            syncSource();
        }
        back.Click+=delegate{if(!busy&&page>1){page--;load();}};
        next.Click+=delegate{if(!busy&&currentSource!=null){page++;load();}};
        parent.Click+=delegate{if(busy)return;mangaTitle=null;parent.Visible=false;back.Visible=next.Visible=true;load();};
        back.Enabled=next.Enabled=false;
        return host;
    }

    static string CatalogFilename(string title,string fallback) {
        string result=new string((title??"").Select(ch=>Path.GetInvalidFileNameChars().Contains(ch)?'_':ch).Take(100).ToArray()).Trim().TrimEnd('.');
        return result.Length==0?fallback:result;
    }

    static async void FillCatalogCover(PictureBox cover,Uri uri,Func<bool> showing,bool keepRatio=false) {
        try{
            var bitmap=await Task.Run(()=>{
                byte[] cached=CatalogDiskCache.Read("poster",uri.AbsoluteUri);
                if(cached!=null){
                    try{return CatalogCoverBitmap(cached,keepRatio);}
                    catch(ArgumentException){}
                }
                var request=(HttpWebRequest)WebRequest.Create(uri);
                request.Timeout=request.ReadWriteTimeout=5000;
                request.AllowAutoRedirect=false;
                using(var response=(HttpWebResponse)request.GetResponse())
                using(var input=response.GetResponseStream())
                using(var data=new MemoryStream()){
                    var buffer=new byte[4096];
                    int read;
                    while((read=input.Read(buffer,0,buffer.Length))>0){
                        if(data.Length+read>CatalogDiskCache.EntryLimit)return null;
                        data.Write(buffer,0,read);
                    }
                    byte[] bytes=data.ToArray();
                    var result=CatalogCoverBitmap(bytes,keepRatio);
                    CatalogDiskCache.Write("poster",uri.AbsoluteUri,bytes);
                    return result;
                }
            });
            if(bitmap==null)return;
            if(cover.IsDisposed||!showing()){bitmap.Dispose();return;}
            cover.Image=bitmap;cover.Disposed+=delegate{bitmap.Dispose();};
        }catch(Exception){}
    }

    static Bitmap CatalogCoverBitmap(byte[] bytes,bool keepRatio) {
        using(var data=new MemoryStream(bytes,false))
        using(var image=Image.FromStream(data)){
            if(!keepRatio)return new Bitmap(image,128,156);
            double scale=Math.Min(1,Math.Min(240.0/image.Width,320.0/image.Height));
            return new Bitmap(image,Math.Max(1,(int)(image.Width*scale)),Math.Max(1,(int)(image.Height*scale)));
        }
    }
}





