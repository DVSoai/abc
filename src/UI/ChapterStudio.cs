using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class StudioClone {
    Action refreshChapters;
    void ResumeChapter(OfflineChapter chapter){
        try{
            var record=MangaDownloadPage.Manifest(chapter.DirectoryPath);
            var saved=MangaDownloadPage.Links(record);
            bool refresh=record.ContainsKey("mangadex_chapter");
            using(var dialog=StudioDialog("Xác nhận tải chương",640,355)){
                var host=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(16),RowCount=6,ColumnCount=1};
                foreach(int h in new[]{55,38,0,32,45,52})host.RowStyles.Add(new RowStyle(h==0?SizeType.Percent:SizeType.Absolute,h==0?100:h));
                var prompt=SettingsText("Bạn có muốn tải chương «"+chapter.Name+"» này không?",12,true);
                prompt.AutoSize=false;prompt.Dock=DockStyle.Fill;prompt.AutoEllipsis=true;
                host.Controls.Add(prompt);
                var custom=new CheckBox{Text="Nhập lại danh sách liên kết ảnh theo thứ tự trang",AutoSize=true,Checked=!refresh&&saved.Length==0,ForeColor=Ink};
                host.Controls.Add(custom);
                var box=SettingsInput("Liên kết ảnh theo thứ tự trang","",true);
                ((SettingsTextBox)box).Hint="Mỗi dòng một URL, bao gồm cả trang đã tải.";
                var surface=new SettingsEditSurface(box){Dock=DockStyle.Fill};
                var area=new Panel{Dock=DockStyle.Fill};
                var origin=SettingsText(refresh?"Nguồn MangaDex · Lấy lại liên kết khi tải.":"Nguồn ảnh · "+string.Join(", ",saved.Select(u=>new Uri(u).Host).Distinct()),10);
                origin.Dock=DockStyle.Fill;origin.AutoEllipsis=true;origin.AutoSize=false;area.Controls.AddRange(new Control[]{surface,origin});
                Action sync=()=>{dialog.Height=custom.Checked?435:355;surface.Visible=custom.Checked;origin.Visible=!custom.Checked;};
                custom.CheckedChanged+=delegate{sync();};sync();host.Controls.Add(area);
                int count=chapter.Files.Length,total=Math.Max(1,chapter.Total);
                var meter=new Panel{Dock=DockStyle.Fill,BackColor=SettingsField,Margin=new Padding(4,12,4,12)};
                meter.Paint+=(sender,e)=>{using(var fill=new SolidBrush(Accent))e.Graphics.FillRectangle(fill,0,0,(float)meter.Width*count/total,meter.Height);};
                host.Controls.Add(meter);
                var state=SettingsText(chapter.Files.Length+" / "+chapter.Total+" trang · Chỉ dùng lại trang khớp nguồn.",9);
                state.AutoSize=false;state.Dock=DockStyle.Fill;state.AutoEllipsis=true;host.Controls.Add(state);
                var row=SettingsLine();var start=SettingsButton("Tải tiếp chương",170,true);start.LineIcon="download";
                var cancel=SettingsButton("Hủy",117);row.Controls.AddRange(new Control[]{start,cancel});host.Controls.Add(row);dialog.Controls.Add(host);
                CancellationTokenSource job=null;
                Action stop=()=>{job.Cancel();cancel.Enabled=false;state.Text="Đang dừng sau trang hiện tại…";};
                dialog.FormClosing+=(s,e)=>{if(job!=null){e.Cancel=true;stop();}};
                cancel.Click+=delegate{if(job==null)dialog.Close();else stop();};dialog.CancelButton=cancel;
                start.Click+=async delegate{
                    string[] urls=custom.Checked?box.Lines.Select(l=>l.Trim()).Where(l=>l.Length>0).ToArray():null;
                    if(urls==null&&!refresh&&saved.Length==0){state.Text="Chương cũ thiếu nguồn. Hãy nhập liên kết ảnh.";return;}
                    job=new CancellationTokenSource();start.Enabled=custom.Enabled=box.Enabled=false;cancel.Text="Dừng tải";state.Text="Đang lấy trang…";
                    var current=job;
                    IProgress<Tuple<int,int>> update=new Progress<Tuple<int,int>>(pair=>{
                        if(job!=current||current.IsCancellationRequested)return;
                        total=pair.Item2;count=pair.Item1;meter.Invalidate();state.Text="Đang tải · "+pair.Item1+" / "+pair.Item2+" trang";
                    });
                    bool complete=false;
                    try{
                        await Task.Run(()=>MangaDownloadPage.Resume(chapter.DirectoryPath,urls,current.Token,(i,n)=>update.Report(Tuple.Create(i,n))));
                        complete=true;
                    }catch(OperationCanceledException){state.Text="Đã dừng. Các trang hoàn tất được giữ để tải tiếp.";}
                    catch(Exception error){state.Text=error.Message;}
                    finally{job.Dispose();job=null;cancel.Text="Hủy";cancel.Enabled=start.Enabled=custom.Enabled=box.Enabled=true;}
                    if(complete)dialog.Close();
                };
                dialog.ShowDialog(this);
            }
            refreshShelf();
        }catch(Exception e){MessageBox.Show(this,e.Message,"Tải tiếp chương");}
    }

    internal static string CreateChapter(string root,string name,string[] files){
        if(files.Length<1||files.Length>500||files.Any(p=>!File.Exists(p)))throw new IOException("Chọn từ 1 đến 500 ảnh hợp lệ.");
        Directory.CreateDirectory(root);
        string project=Path.Combine(root,Guid.NewGuid()+".rcomicclone");
        name=name.Replace('\r',' ').Replace('\n',' ');
        LibraryPage.SaveFolder(project+".pages.json",new JavaScriptSerializer().Serialize(files));
        new VideoProject{Name=name,Source=files[0],End=1}.Save(project);
        return project;
    }
    void ImportChapter(OfflineChapter item){
        try{
            var file=CreateChapter(Path.Combine(ProjectsFolder,"Comics"),item.Book+" · "+item.Name,item.Files);
            if(refreshChapters!=null)refreshChapters();
            OpenComicProject(file);
        }catch(Exception e){MessageBox.Show(this,e.Message,"Không nhập được chương");}
    }
    internal static void TranslatePages(string[] files,int[] indices,string folder,string from,string to,ComicSettings settings,
        CancellationToken token,Action<int,int> progress,Action<string,string,ComicSettings> renderer){
        Directory.CreateDirectory(folder);
        for(int i=0;i<indices.Length;i++){
            token.ThrowIfCancellationRequested();
            int n=indices[i];string page=files[n];
            if(!File.Exists(page))throw new IOException("Không tìm thấy trang "+(n+1));
            string dest=Path.Combine(folder,(n+1).ToString("D4")+".png");
            if(!File.Exists(dest)){
                if(renderer==null){
                    var result=ComicTranslationPage.ProcessMangaPage(page,ModelsDirectory,from,to,null,dest,settings);
                    LibraryPage.SaveFolder(dest+".json",new JavaScriptSerializer().Serialize(result));
                }
                else renderer(page,dest,settings);
            }
            if(!MangaDownloadPage.ValidPage(dest))throw new IOException("Ảnh kết quả không hợp lệ ở trang "+(n+1));
            progress(i+1,n);
        }
    }

    void ShowChapterEditor(string file,string name){
        string[] files=new JavaScriptSerializer().Deserialize<string[]>(File.ReadAllText(file+".pages.json"));
        if(files==null||files.Length<1||files.Length>500||files.Any(p=>string.IsNullOrEmpty(p)||!Regex.IsMatch(p,@"(?i)\.(png|jpe?g|bmp|gif|webp)$")))throw new IOException("Chọn từ 1 đến 500 ảnh hợp lệ.");
        using(var dialog=StudioDialog("Dịch truyện · "+name,1190,800)){
            dialog.MinimumSize=new Size(954,610);
            var header=new FlowLayoutPanel{Dock=DockStyle.Top,Height=58,Padding=new Padding(6),BackColor=PanelColor,AutoScroll=true,WrapContents=false};
            var back=SettingsButton("Quay lại dự án",143);back.Click+=delegate{dialog.Close();};dialog.CancelButton=back;
            var from=SettingsCombo("Ngôn ngữ gốc",SpeechDetectionPage.LanguageNames);from.Width=137;
            var to=SettingsCombo("Ngôn ngữ đích",SpeechDetectionPage.LanguageNames.Skip(1).ToArray());to.Width=126;
            var one=SettingsButton("Dịch trang đã chọn",175);one.LineIcon="translate";
            var all=SettingsButton("Dịch toàn bộ",142,true);all.LineIcon="translate";
            var cancel=SettingsButton("Hủy dịch",108);cancel.Visible=false;
            var config=SettingsButton("Thiết lập nguồn dịch",181);config.LineIcon="configure";
            config.Click+=delegate{ShowSettingsStudio(2);};
            header.Controls.AddRange(new Control[]{back,from,to,one,all,cancel,config});
            var side=new Panel{Dock=DockStyle.Left,Width=244,Padding=new Padding(9),BackColor=PanelColor};
            var search=SettingsInput("Tìm trang","",false);((SettingsTextBox)search).Hint="Tìm trang…";
            var pages=new ListBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,BackColor=SettingsField,ForeColor=Ink,IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=36,AccessibleName="Danh sách trang"};
            StudioShapes.ThemeNativeDark(pages);
            var title=SettingsText("DỊCH TRUYỆN · "+files.Length+" trang",11,true);title.AutoSize=false;title.Dock=DockStyle.Top;title.Height=38;
            side.Controls.AddRange(new Control[]{pages,new SettingsEditSurface(search){Dock=DockStyle.Top},title});
            var image=new PictureBox{Dock=DockStyle.Fill,BackColor=Canvas,SizeMode=PictureBoxSizeMode.Zoom};
            var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=59,Padding=new Padding(6),BackColor=PanelColor,WrapContents=false};
            var original=SettingsButton("Ảnh gốc",95);var result=SettingsButton("Bản dịch",104);
            var edit=SettingsButton("Sửa trang",112);var output=SettingsButton("Mở thư mục",140);output.LineIcon="folder";
            var status=SettingsText("",9);status.AutoSize=false;status.Height=36;status.AutoEllipsis=true;status.TextAlign=ContentAlignment.MiddleLeft;
            footer.Resize+=delegate{status.Width=Math.Max(160,footer.Width-514);};
            footer.Controls.AddRange(new Control[]{original,result,edit,status,output});
            dialog.Controls.AddRange(new Control[]{image,side,header,footer});
            int index=0;bool translated=false;
            string dest=File.Exists(file+".latest")?File.ReadAllText(file+".latest"):"";
            if(!Regex.IsMatch(dest,@"^[a-f0-9]{32}$"))dest="";
            string parent=file+".translations";
            Func<string> directory=()=>dest==""?null:Path.Combine(parent,dest);
            Func<int,string> path=n=>dest==""?null:Path.Combine(directory(),(n+1).ToString("D4")+".png");
            Action preview=delegate{
                var old=image.Image;image.Image=null;if(old!=null)old.Dispose();
                result.Enabled=File.Exists(path(index));output.Enabled=Directory.Exists(directory());
                if(!result.Enabled)translated=false;
                SettingsSelect(original,!translated);SettingsSelect(result,translated);
                try{
                    image.Image=MangaPageImage(translated?path(index):files[index],4096);
                    status.Text="Trang "+(index+1)+" / "+files.Length+" · "+name;
                }catch(Exception e){status.Text=e.Message;}
            };
            pages.DrawItem+=(s,e)=>{
                if(e.Index<0)return;
                int n=(int)pages.Items[e.Index];
                using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0?SettingsSelection:SettingsField))e.Graphics.FillRectangle(b,e.Bounds);
                TextRenderer.DrawText(e.Graphics,(File.Exists(path(n))?"✓  ":"    ")+(n+1).ToString("D3")+"   "+Path.GetFileName(files[n]),pages.Font,e.Bounds,Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            };
            pages.SelectedIndexChanged+=delegate{if(pages.SelectedIndex>=0){index=(int)pages.SelectedItem;preview();}};
            Action list=delegate{
                pages.Items.Clear();
                for(int i=0;i<files.Length;i++)if(((i+1)+" "+Path.GetFileName(files[i])).IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0)pages.Items.Add(i);
                if(pages.Items.Count>0)pages.SelectedIndex=0;
                one.Enabled=pages.Items.Count>0;
            };
            search.TextChanged+=delegate{list();};
            original.Click+=delegate{translated=false;preview();};result.Click+=delegate{translated=true;preview();};
            output.Click+=delegate{if(Directory.Exists(directory()))Process.Start(new ProcessStartInfo(directory()){UseShellExecute=true});};
            edit.Click+=delegate{TranslateOffline(files[index]);};
            CancellationTokenSource job=null;
            Action stop=delegate{job.Cancel();cancel.Enabled=false;status.Text="Dừng sau trang đang xử lý…";};
            cancel.Click+=delegate{stop();};dialog.FormClosing+=(s,e)=>{if(job!=null){e.Cancel=true;stop();}};
            Func<bool,Task> run=async whole=>{
                if(job!=null)return;
                var settings=new ComicSettings();
                var missing=new[]{ResourcePackage.MangaRuntime,ResourcePackage.MangaDetector,ResourcePackage.MangaOcr,ResourcePackage.MangaLama}
                    .Where(p=>!p.Ready(Path.Combine(ModelsDirectory,p.Folder))).Select(p=>p.Name).ToArray();
                if(missing.Length!=0){status.Text="Thiếu "+string.Join(", ",missing);return;}
                string source=SpeechDetectionPage.LanguageCodes[from.SelectedIndex],target=SpeechDetectionPage.LanguageCodes[to.SelectedIndex+1];
                int[] ids=whole?Enumerable.Range(0,files.Length).ToArray():new[]{index};
                string request=(settings.Local?"Cục bộ":"Trực tuyến")+" · "+string.Join(", ",settings.Order)+"\n"+from.Text+" → "+to.Text+"\n";
                if(!settings.Local)request+="Văn bản nhận dạng sẽ được gửi đến nguồn dịch đã cấu hình.\n";
                if(MessageBox.Show(dialog,request+"Dịch "+ids.Length+" trang?",whole?"Dịch toàn bộ":"Dịch trang đã chọn",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
                job=new CancellationTokenSource();cancel.Visible=cancel.Enabled=true;
                config.Visible=false;side.Enabled=edit.Enabled=one.Enabled=all.Enabled=from.Enabled=to.Enabled=false;
                int count=0;
                try{
                    string key=ReaderKey(request+"\n"+settings.Context+"\n"+settings.ReadingOrder+"-"+settings.DetectionSize+"-"+settings.InpaintingSize+"-"+settings.FontSize+"\n"+
                        string.Join("\n",files.Select(p=>p+" "+File.GetLastWriteTimeUtc(p).Ticks)));
                    string version=key.Substring(7,32);
                    dest=version;translated=false;preview();
                    string folder=directory();pages.Invalidate();status.Text="Đang dịch 0 / "+ids.Length+" trang…";
                    var current=job;
                    IProgress<Tuple<int,int>> update=new Progress<Tuple<int,int>>(pair=>{
                        if(job!=current)return;
                        pages.Invalidate();status.Text="Đã dịch "+pair.Item1+" / "+ids.Length+" · Trang "+(pair.Item2+1);
                    });
                    await Task.Run(()=>TranslatePages(files,ids,folder,source,target,settings,current.Token,(i,n)=>{count=i;update.Report(Tuple.Create(i,n));},null));
                    translated=true;preview();status.Text="Đã có bản dịch "+count+" / "+ids.Length+" trang.";
                }catch(OperationCanceledException){status.Text="Đã dừng · Giữ lại "+count+" trang đã dịch.";}
                catch(Exception e){status.Text="Đã xử lý "+count+" trang · "+e.Message;}
                finally{
                    if(count>0){
                        try{LibraryPage.SaveFolder(file+".latest",dest);}catch(IOException e){status.Text=e.Message;}
                    }
                    job.Dispose();job=null;cancel.Visible=false;
                    config.Visible=side.Enabled=edit.Enabled=all.Enabled=from.Enabled=to.Enabled=true;one.Enabled=pages.Items.Count>0;
                    output.Enabled=Directory.Exists(directory());result.Enabled=File.Exists(path(index));pages.Invalidate();
                }
            };
            one.Click+=async delegate{await run(false);};all.Click+=async delegate{await run(true);};
            list();dialog.ShowDialog(this);if(image.Image!=null)image.Image.Dispose();
        }
    }
}
