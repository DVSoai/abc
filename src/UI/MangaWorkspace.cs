using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class StudioClone {
    Panel mangaContent, mangaLibraryView, mangaDownloadView;
    void ShowMangaLibrary() { ShowMangaView(mangaLibraryView); }

    Panel BuildMangaWorkspace() {
        var shell=new Panel{Dock=DockStyle.Fill,BackColor=Canvas};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,158));
        mangaContent=new Panel{Dock=DockStyle.Fill,Padding=new Padding(2,0,8,0)};
        mangaLibraryView=BuildOfflineShelf();
        mangaDownloadView=Unwrap(MangaDownloadPage.Create());
        var menu=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,BackColor=PanelColor,Padding=new Padding(7)};
        var explore=DialogButton("Khám phá",133);
        var direct=DialogButton("Tải qua link",133);
        var catalog=BuildDiscovery(true,null);
        var library=DialogButton("Thư viện",133);
        var folder=DialogButton("Thư mục tải",133);
        explore.Click+=delegate{ShowMangaView(catalog);};
        direct.Click+=delegate{ShowMangaView(mangaDownloadView);};
        library.Click+=delegate{ShowMangaLibrary();};
        folder.Click+=delegate{
            using(var dialog=new FolderBrowserDialog()){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                try{
                    LibraryPage.SaveFolder(Preference(DownloadPreferences.MangaKey),dialog.SelectedPath);
                    LibraryPage.SaveFolder(LibraryPage.Config(true),dialog.SelectedPath);
                    ShowMangaLibrary();
                }
                catch(Exception error){MessageBox.Show(this,error.Message);}
            }
        };
        menu.Controls.AddRange(new Control[]{explore,library,direct,folder});
        layout.Controls.Add(mangaContent);layout.Controls.Add(menu);shell.Controls.Add(layout);
        ShowMangaLibrary();return shell;
    }
    void ShowMangaView(Panel panel) {
        mangaContent.Controls.Clear();mangaContent.Controls.Add(panel);ApplyStudioPalette(panel);
    }


    Action refreshShelf;
    internal sealed class OfflineChapter {
        internal string Book,Name,DirectoryPath,Provider;
        internal string[] Files;
        internal int Total;
        internal bool Ready;
        public override string ToString(){return Name;}
        static string Natural(string text){return Regex.Replace(text,@"\d+",m=>m.Value.PadLeft(12,'0'));}
        static string Field(Dictionary<string,object> row,string key){
            object v;return row!=null&&row.TryGetValue(key,out v)?Convert.ToString(v):"";
        }
        static string Title(Dictionary<string,object> row,string key,string fallback){
            object v;
            if(!row.TryGetValue(key,out v))return fallback;
            string name=Field(v as Dictionary<string,object>,"title");
            return string.IsNullOrWhiteSpace(name)?fallback:name;
        }
        static OfflineChapter Load(DirectoryInfo dir,string parent){
            string name=dir.Name,book=parent??name;
            var match=Regex.Match(name,@"(?i)^(.+?)\s+[-–·]\s+((?:chương|chapter|chap|ch\.?|#)?\s*\d+.*)$");
            if(match.Success&&parent==null){book=match.Groups[1].Value;name=match.Groups[2].Value;}
            var images=LibraryPage.Pages(dir.FullName).Concat(Directory.GetFiles(dir.FullName,"*.webp"))
                .Where(f=>(File.GetAttributes(f)&FileAttributes.ReparsePoint)==0&&!Path.GetFileName(f).StartsWith("."))
                .OrderBy(f=>Natural(Path.GetFileName(f))).ToArray();
            var c=new OfflineChapter{Book=book,Name=name,Files=images,Total=images.Length,DirectoryPath=dir.FullName,Provider="Trên máy",Ready=images.Length>0};
            string manifest=Path.Combine(dir.FullName,"chapter.json");
            if(File.Exists(manifest)){
                if(new FileInfo(manifest).Length>2097152)return null;
                var row=MangaDownloadPage.Manifest(dir.FullName);
                if(row==null)return null;
                c.Book=Title(row,"book",book);c.Name=Title(row,"chapter",name);
                object value;
                if(row.TryGetValue("book",out value)){
                    string provider=Field(value as Dictionary<string,object>,"provider");if(provider!="")c.Provider=provider;
                }
                int.TryParse(Field(row,"total"),out c.Total);
                if(!row.ContainsKey("files")&&row.TryGetValue("page_files",out value)&&value is Dictionary<string,object>){
                    row["files"]=((Dictionary<string,object>)value).OrderBy(pair=>Natural(pair.Key)).Select(pair=>pair.Value).ToArray();
                }
                if(row.TryGetValue("files",out value)&&value is object[]){
                    var known=images.ToDictionary(f=>Path.GetFileName(f),StringComparer.OrdinalIgnoreCase);
                    c.Files=((object[])value).OfType<string>().Where(known.ContainsKey).Select(n=>known[n]).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                }
                c.Ready=Field(row,"status")=="Hoàn tất"&&c.Total>0&&c.Total==c.Files.Length&&c.Files.All(f=>new FileInfo(f).Length>0);
            }
            return c.Files.Length==0&&!File.Exists(manifest)?null:c;
        }
        internal static OfflineChapter[] Scan(string path){
            var chapters=new List<OfflineChapter>();
            if(!Directory.Exists(path))return chapters.ToArray();
            Action<DirectoryInfo,string> visit=null;
            visit=(dir,parent)=>{
                try{
                    if(dir.Name.StartsWith(".")||(dir.Attributes&FileAttributes.ReparsePoint)!=0)return;
                    int before=chapters.Count;
                    if(parent==null)foreach(var child in dir.GetDirectories())visit(child,dir.Name);
                    if(chapters.Count!=before)return;
                    var item=Load(dir,parent);if(item!=null)chapters.Add(item);
                }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(InvalidOperationException){}
            };
            foreach(var dir in new DirectoryInfo(path).GetDirectories())visit(dir,null);
            return chapters.OrderBy(c=>c.Book).ThenBy(c=>Natural(c.Name)).ToArray();
        }
        internal void Export(string path){
            if(Files.Length==0)throw new IOException("Chương chưa tải đủ.");
            using(var file=new FileStream(path,FileMode.CreateNew))
            using(var zip=new ZipArchive(file,ZipArchiveMode.Create)){
                int n=0;
                foreach(string page in Files){
                    var entry=zip.CreateEntry((++n).ToString("D4")+Path.GetExtension(page),CompressionLevel.NoCompression);
                    using(var output=entry.Open())using(var input=File.OpenRead(page))input.CopyTo(output);
                }
            }
        }
    }
    static Bitmap MangaPageImage(string path,int edge){
        if(path.EndsWith(".webp",StringComparison.OrdinalIgnoreCase)){
            string tmp=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".png");
            try{
                using(var timeout=new System.Threading.CancellationTokenSource(10000))
                    SpeechProcess.Execute("ffmpeg.exe",new[]{"-v","error","-nostdin","-n","-i",path,"-frames:v","1","-update","1",tmp},timeout.Token);
                return MangaPageImage(tmp,edge);
            }finally{File.Delete(tmp);}
        }
        using(var img=Image.FromFile(path)){
            double factor=Math.Min(1,edge/(double)Math.Max(img.Width,img.Height));
            return new Bitmap(img,Math.Max(1,(int)(factor*img.Width)),Math.Max(1,(int)(factor*img.Height)));
        }
    }
    void TranslateOffline(string path){
        try{
            string root=Path.Combine(ProjectsFolder,"Comics");Directory.CreateDirectory(root);
            string file=Path.Combine(root,Guid.NewGuid()+".rcomicclone");
            new VideoProject{Name=Path.GetFileName(Path.GetDirectoryName(path))+" · "+Path.GetFileNameWithoutExtension(path),Source=path,End=1}.Save(file);
            OpenComicProject(file);
        }catch(Exception e){MessageBox.Show(this,e.Message);}
    }
    Panel BuildOfflineShelf(){
        var host=new Panel{Dock=DockStyle.Fill,BackColor=Canvas};
        var grid=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(8)};
        StudioShapes.ThemeNativeDark(grid);
        var header=new FlowLayoutPanel{Dock=DockStyle.Top,Height=58,AutoScroll=true,WrapContents=false,Padding=new Padding(6)};
        var heading=SettingsText("Thư viện trên máy",15,true);heading.Margin=new Padding(4,6,15,0);
        var back=SettingsButton("Các bộ truyện",142);back.LineIcon="list";
        var search=SettingsInput("Tìm trong thư viện","",false);
        var field=new SettingsEditSurface(search){Width=296};
        var reload=SettingsButton("Làm mới",108);reload.LineIcon="reset";
        header.Controls.AddRange(new Control[]{heading,back,field,reload});
        var summary=SettingsText("",10,false,true);summary.AutoSize=false;summary.Dock=DockStyle.Top;summary.Height=38;summary.Padding=new Padding(16,6,0,0);
        var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=56,WrapContents=false,BackColor=PanelColor,Padding=new Padding(6)};
        var note=SettingsText("",10);note.AutoSize=false;note.Height=36;note.AutoEllipsis=true;note.TextAlign=ContentAlignment.MiddleLeft;
        var read=SettingsButton("Đọc chương",146,true);read.LineIcon="play";
        var resume=SettingsButton("Tải tiếp chương",158);resume.LineIcon="download";
        var translate=SettingsButton("Dựng / dịch chương",184);translate.LineIcon="translate";
        var export=SettingsButton("Xuất CBZ",123);export.LineIcon="save";
        footer.Resize+=delegate{note.Width=Math.Max(130,footer.Width-521);};
        footer.Controls.AddRange(new Control[]{note,read,resume,translate,export});
        host.Controls.AddRange(new Control[]{grid,summary,header,footer});
        OfflineChapter[] records=new OfflineChapter[0],book=null;OfflineChapter selected=null;
        int generation=0,scanId=0;
        Action<OfflineChapter> choose=c=>{
            selected=c;read.Visible=read.Enabled=c!=null&&c.Ready;
            resume.Visible=resume.Enabled=c!=null&&!c.Ready;
            translate.Enabled=export.Enabled=c!=null&&c.Files.Length>0;
            note.Text=c==null?"Chọn một chương để xem trạng thái.":c.Name+" · "+(c.Ready?"Đã tải đủ":"Chưa tải đủ")+" · "+c.Files.Length+"/"+c.Total+" trang";
            foreach(Control button in grid.Controls)if(button.Tag is OfflineChapter)button.BackColor=button.Tag==c?Color.FromArgb(69,57,95):SettingsField;
        };
        read.Click+=delegate{if(selected!=null&&selected.Ready)OpenOfflineReader(book,selected);};
        translate.Click+=delegate{if(selected!=null)ImportChapter(selected);};
        resume.Click+=delegate{if(selected!=null&&!selected.Ready)ResumeChapter(selected);};
        export.Click+=async delegate{
            var item=selected;if(item==null||item.Files.Length==0)return;
            using(var picker=new SaveFileDialog{FileName=Path.GetFileName(item.DirectoryPath)+".cbz",Filter="Comic Book ZIP|*.cbz"}){
                if(picker.ShowDialog(this)!=DialogResult.OK)return;
                string dest=picker.FileName,staging=dest+"."+Guid.NewGuid()+".part";
                try{export.Enabled=false;await Task.Run(()=>item.Export(staging));File.Move(staging,dest);note.Text="Đã xuất "+Path.GetFileName(dest);}
                catch(Exception ex){note.Text=ex.Message;}
                finally{if(File.Exists(staging))File.Delete(staging);export.Enabled=selected!=null&&selected.Files.Length>0;}
            }
        };
        Action render=null;
        Action<OfflineChapter[]> open=items=>{book=items;if(search.Text=="")render();else search.Clear();};
        render=async delegate{
            int current=++generation;
            while(grid.Controls.Count>0)grid.Controls[0].Dispose();
            choose(null);grid.AutoScrollPosition=Point.Empty;footer.Visible=back.Visible=book!=null;
            ((SettingsTextBox)search).Hint=book==null?"Tìm bộ truyện đã tải…":"Tìm số hoặc tên chapter trong bộ…";search.Invalidate();
            string q=search.Text.Trim();
            if(book!=null){
                var hits=book.Where(c=>c.Name.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0).ToArray();
                summary.Text=book[0].Book+" · "+hits.Length+" chương · "+hits.Count(c=>c.Ready)+" đã tải đủ";
                foreach(var chapter in hits){
                    var btn=SettingsButton(chapter.Name,183);btn.Tag=chapter;btn.Height=49;
                    btn.ForeColor=chapter.Ready?Color.FromArgb(132,222,187):Color.FromArgb(239,188,128);
                    btn.Click+=delegate{choose(chapter);};
                    btn.MouseDown+=(s,e)=>{choose(chapter);if(e.Clicks==2&&e.Button==MouseButtons.Left)(chapter.Ready?read:resume).PerformClick();};
                    btn.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){choose(chapter);(chapter.Ready?read:resume).PerformClick();e.SuppressKeyPress=true;}};
                    var menu=new ContextMenuStrip{BackColor=SettingsField,ForeColor=Ink};
                    foreach(var action in new[]{chapter.Ready?read:resume,translate,export}){
                        var mi=menu.Items.Add(action.Text,null,delegate{choose(chapter);action.PerformClick();});mi.Enabled=action==read||action==resume||chapter.Files.Length>0;
                    }
                    btn.ContextMenuStrip=menu;btn.Disposed+=delegate{menu.Dispose();};grid.Controls.Add(btn);
                }
                if(hits.Length==0)grid.Controls.Add(SettingsText("Không tìm thấy kết quả phù hợp."));
                return;
            }
            var groups=records.GroupBy(c=>c.Provider+"\n"+c.Book).Where(g=>g.First().Book.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0).ToArray();
            summary.Text="Thư viện của bạn · "+groups.Length+" bộ truyện · "+groups.Sum(g=>g.Count())+" chương";
            if(groups.Length==0)grid.Controls.Add(SettingsText(q==""?"Thư viện chưa có bộ truyện nào.\nTải chương từ Khám phá để thêm vào thư viện.":"Không tìm thấy kết quả phù hợp.",11));
            var covers=new List<Tuple<PictureBox,string>>();
            foreach(var group in groups){
                var items=group.ToArray();var first=items[0];
                var panel=new Panel{Width=208,Height=346,BackColor=PanelColor,Margin=new Padding(7)};
                var image=new PictureBox{Location=new Point(8,8),Width=192,Height=201,BackColor=Canvas,SizeMode=PictureBoxSizeMode.Zoom,Cursor=Cursors.Hand};
                image.Disposed+=delegate{if(image.Image!=null)image.Image.Dispose();};
                var title=SettingsText(first.Book,11,true);title.AutoSize=false;title.Bounds=new Rectangle(9,215,191,30);title.AutoEllipsis=true;
                var label=SettingsText(items.Count(c=>c.Ready)+" chương đã tải đủ · "+items.Count(c=>!c.Ready)+" tải dở\n"+first.Provider,9,false,true);label.Location=new Point(9,248);
                var button=SettingsButton("Xem chương",192,true);button.Location=new Point(8,299);button.BackColor=Color.FromArgb(151,103,222);button.ForeColor=Color.White;
                button.Click+=delegate{open(items);};image.DoubleClick+=delegate{open(items);};
                var menu=new ContextMenuStrip{BackColor=SettingsField,ForeColor=Ink};menu.Items.Add("Xem các chương trong bộ",null,delegate{open(items);});
                panel.ContextMenuStrip=menu;panel.Disposed+=delegate{menu.Dispose();};
                panel.Controls.AddRange(new Control[]{image,title,label,button});grid.Controls.Add(panel);
                string cover=items.SelectMany(c=>c.Files).FirstOrDefault();if(cover!=null)covers.Add(Tuple.Create(image,cover));
            }
            foreach(var pair in covers){
                if(generation!=current||host.IsDisposed)return;
                try{var img=await Task.Run(()=>MangaPageImage(pair.Item2,440));if(pair.Item1.IsDisposed||current!=generation)img.Dispose();else pair.Item1.Image=img;}
                catch(Exception){if(!pair.Item1.IsDisposed)pair.Item1.AccessibleDescription="Chưa có ảnh bìa";}
            }
        };
        back.Click+=delegate{open(null);};search.TextChanged+=delegate{render();};
        refreshShelf=async delegate{
            int id=++scanId;string path=DownloadPreferences.MangaFolder;
            if(!Directory.Exists(path))path=ReadPreference("manga-library");
            summary.Text="Đang đọc thư viện…";
            try{
                var previous=selected;var found=await Task.Run(()=>OfflineChapter.Scan(path));
                if(id==scanId&&!host.IsDisposed){records=found;
                    var match=found.FirstOrDefault(c=>previous!=null&&c.DirectoryPath==previous.DirectoryPath);
                    open(match==null?null:found.Where(c=>c.Book==match.Book&&c.Provider==match.Provider).ToArray());
                    if(match!=null)choose(match);}
            }catch(Exception e){if(!host.IsDisposed&&id==scanId)summary.Text=e.Message;}
        };
        reload.Click+=delegate{refreshShelf();};
        host.VisibleChanged+=delegate{if(host.Visible&&host.FindForm()!=null)refreshShelf();};
        return host;
    }


    static string ReaderKey(string path){
        using(var hash=System.Security.Cryptography.SHA256.Create())
            return "reader-"+BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(path.ToUpperInvariant()))).Replace("-","");
    }
    void OpenOfflineReader(OfflineChapter[] book,OfflineChapter initial){
        var chapters=book.Where(c=>c.Ready).ToArray();
        using(var reader=StudioDialog("Đọc truyện · "+initial.Book,1150,820)){
            var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=96,Padding=new Padding(5),BackColor=PanelColor};
            var canvas=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.FromArgb(12,15,20)};
            var image=new PictureBox{SizeMode=PictureBoxSizeMode.StretchImage};canvas.Controls.Add(image);
            var thumbnails=new FlowLayoutPanel{Dock=DockStyle.Left,Width=138,AutoScroll=true,Visible=false,FlowDirection=FlowDirection.TopDown,WrapContents=false,BackColor=PanelColor};
            StudioShapes.ThemeNativeDark(thumbnails);
            var picker=SettingsCombo("Chọn chương đang đọc",chapters.Select(c=>c.Name).ToArray());picker.Width=184;
            var label=SettingsText("",10,true);label.AutoSize=false;label.Height=38;label.Width=163;label.TextAlign=ContentAlignment.MiddleCenter;
            var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=50,Padding=new Padding(4),BackColor=PanelColor};
            var slider=new TrackBar{TickStyle=TickStyle.None,Minimum=0,Width=405,AccessibleName="Vị trí trang đang đọc"};
            StudioShapes.ThemeNativeDark(canvas,slider);
            var current=initial;int page=0;double zoom=1;bool fitPage=false,updating=false;
            Action persist=delegate{
                try{LibraryPage.SaveFolder(Preference(ReaderKey(current.DirectoryPath)),page.ToString());}
                catch(Exception ex){label.Text=ex.Message;}
            };
            Action scale=delegate{
                if(image.Image==null)return;
                double ratio=Math.Max(10,canvas.ClientSize.Width-23)/(double)image.Image.Width;
                if(fitPage)ratio=Math.Min(ratio,Math.Max(10,canvas.ClientSize.Height-10)/(double)image.Image.Height);
                image.Size=new Size(Math.Max(1,(int)(image.Image.Width*ratio*zoom)),Math.Max(1,(int)(image.Image.Height*ratio*zoom)));
                image.Location=new Point(Math.Max(0,(canvas.ClientSize.Width-image.Width)/2)+canvas.AutoScrollPosition.X,canvas.AutoScrollPosition.Y);
                label.Text="Trang "+(page+1)+" / "+current.Files.Length+" · "+Math.Round(zoom*100)+"%";
            };
            Action<int> show=n=>{
                page=Math.Max(0,Math.Min(n,current.Files.Length-1));updating=true;
                slider.Maximum=current.Files.Length-1;slider.Value=page;updating=false;
                var old=image.Image;image.Image=null;if(old!=null)old.Dispose();
                try{image.Image=MangaPageImage(current.Files[page],6400);canvas.AutoScrollPosition=Point.Empty;scale();}
                catch(Exception ex){label.Text=ex.Message;}
            };
            int batch=0;
            Action drawPages=async delegate{
                int id=++batch;
                while(thumbnails.Controls.Count>0)thumbnails.Controls[0].Dispose();
                if(!thumbnails.Visible)return;
                var files=current.Files;
                for(int n=0;n<files.Length;n++){
                    if(batch!=id||reader.IsDisposed||!thumbnails.Visible)return;
                    int index=n;
                    var box=new PictureBox{Width=105,Height=132,AccessibleName="Trang "+(n+1),SizeMode=PictureBoxSizeMode.Zoom,Cursor=Cursors.Hand};
                    box.Click+=delegate{show(index);};
                    box.Disposed+=delegate{if(box.Image!=null)box.Image.Dispose();};
                    thumbnails.Controls.Add(box);
                    try{
                        var frame=await Task.Run(()=>MangaPageImage(files[index],148));
                        if(batch!=id||box.IsDisposed)frame.Dispose();else box.Image=frame;
                    }catch(Exception){if(!box.IsDisposed)box.BackColor=SettingsField;}
                }
            };
            Action restore=delegate{int saved;int.TryParse(ReadPreference(ReaderKey(current.DirectoryPath)),out saved);show(saved);drawPages();};
            picker.SelectedIndex=Array.IndexOf(chapters,current);
            picker.SelectedIndexChanged+=delegate{persist();current=chapters[picker.SelectedIndex];restore();};
            slider.ValueChanged+=delegate{if(!updating)show(slider.Value);};
            Func<string,int,Action,WorkspaceButton> button=(text,width,act)=>{var b=SettingsButton(text,width);b.Click+=delegate{act();};return b;};
            var exit=button("Thoát đọc",111,reader.Close);reader.CancelButton=exit;
            var widthFit=button("Vừa chiều rộng",141,()=>{fitPage=false;zoom=1;scale();});
            var pageFit=button("Vừa trang",105,()=>{fitPage=true;zoom=1;scale();});
            bar.Controls.AddRange(new Control[]{exit,button("Chương trước",130,()=>{if(picker.SelectedIndex>0)picker.SelectedIndex--;}),picker,
                button("Chương sau",121,()=>{if(picker.SelectedIndex+1<chapters.Length)picker.SelectedIndex++;}),
                widthFit,pageFit,button("−",43,()=>{zoom=Math.Max(.25,zoom-.25);scale();}),button("+",43,()=>{zoom=Math.Min(3,zoom+.25);scale();}),
                button("Ảnh nhỏ",104,()=>{thumbnails.Visible=!thumbnails.Visible;drawPages();scale();}),
                button("Lưu vị trí đọc",131,persist),button("Dịch chương",140,()=>ImportChapter(current)),
                button("Thử lại",94,()=>show(page))});
            bar.SetFlowBreak(bar.Controls[8],true);
            footer.Controls.AddRange(new Control[]{button("Trang trước",112,()=>show(page-1)),slider,button("Trang sau",112,()=>show(page+1)),label});
            footer.Resize+=delegate{slider.Width=Math.Max(100,footer.Width-465);};
            reader.Controls.AddRange(new Control[]{canvas,thumbnails,bar,footer});reader.KeyPreview=true;
            reader.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Right||e.KeyCode==Keys.Left){show(page+(e.KeyCode==Keys.Right?1:-1));e.SuppressKeyPress=true;}};
            reader.Shown+=delegate{restore();};reader.FormClosing+=delegate{batch++;persist();};
            reader.ResizeEnd+=delegate{scale();};reader.ShowDialog(this);
            if(image.Image!=null)image.Image.Dispose();
        }
    }
}

