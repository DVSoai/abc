using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal static class ComicTranslationPage {
    internal static string ReadText(string image) {
        string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\.."));
        string script=Path.Combine(root,"AI","comic_ocr.ps1");
        string temp=Path.Combine(Path.GetTempPath(),"rinachi-ocr-"+Guid.NewGuid().ToString("N")+".txt");
        try {
            var info=new ProcessStartInfo("powershell.exe","-NoProfile -NonInteractive -File \""+script+
                "\" -InputFile \""+image+"\" -OutputFile \""+temp+"\"") {
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true
            };
            using(var p=Process.Start(info)) {
                string error=p.StandardError.ReadToEnd();
                p.WaitForExit();
                if(p.ExitCode!=0 || !File.Exists(temp))throw new IOException(error.Trim());
            }
            return File.ReadAllText(temp);
        } finally {File.Delete(temp);}
    }

    internal static string ReadMangaPage(string image,string modelRoot) {
        var settings=new ComicSettings();
        string runtime=Path.Combine(modelRoot,ResourcePackage.MangaRuntime.Folder);
        string detector=Path.Combine(modelRoot,ResourcePackage.MangaDetector.Folder);
        string ocr=Path.Combine(modelRoot,ResourcePackage.MangaOcr.Folder);
        if(!ResourcePackage.MangaRuntime.Ready(runtime)||!ResourcePackage.MangaDetector.Ready(detector)||!ResourcePackage.MangaOcr.Ready(ocr))
            throw new IOException("Thiếu Manga CPU, model phát hiện chữ hoặc OCR 48px. Kiểm tra Tài nguyên.");
        return SpeechProcess.Execute(Path.Combine(runtime,"python","python.exe"),
            new[]{"-I","-B","-X","utf8",Path.Combine(SpeechProcess.ProjectRoot,"editor","manga_ocr_worker.py"),image,runtime,detector,ocr,
                settings.DetectionSize.ToString(System.Globalization.CultureInfo.InvariantCulture),settings.ReadingOrder},
            System.Threading.CancellationToken.None,info=>info.WorkingDirectory=runtime).TrimEnd();
    }

    internal sealed class MangaPageResult {
        public string[] original {get;set;}
        public string[] translated {get;set;}
        public string language {get;set;}
        public int[][] regions {get;set;}
        public int maskPixels {get;set;}
    }

    internal static MangaPageResult ProcessMangaPage(string image,string modelRoot,string source,string target,
        string clean,string output,ComicSettings settings=null,Action<string> log=null) {
        settings=settings??new ComicSettings();
        if(!File.Exists(image))throw new FileNotFoundException("Chưa chọn ảnh Manga.",image);
        if(output!=null && (!SpeechDetectionPage.LanguageCodes.Contains(source) ||
            !SpeechDetectionPage.LanguageCodes.Skip(1).Contains(target)))
            throw new ArgumentException("Ngôn ngữ dịch không hợp lệ.");
        var destinations=new[]{clean,output}.Where(path=>path!=null).Select(Path.GetFullPath).ToArray();
        if(destinations.Length==0||destinations.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=destinations.Length||
            destinations.Any(path=>File.Exists(path)||!Path.GetExtension(path).Equals(".png",StringComparison.OrdinalIgnoreCase)))
            throw new IOException("Chọn tên tệp PNG mới cho từng kết quả.");
        var packages=new[]{ResourcePackage.MangaRuntime,ResourcePackage.MangaDetector,ResourcePackage.MangaOcr,ResourcePackage.MangaLama};
        var missing=packages.FirstOrDefault(package=>!package.Ready(Path.Combine(modelRoot,package.Folder)));
        if(missing!=null)throw new IOException("Thiếu "+missing.Name+". Kiểm tra Tài nguyên.");
        string runtime=Path.Combine(modelRoot,ResourcePackage.MangaRuntime.Folder);
        string staging=SpeechProcess.StageDirectory(Path.GetDirectoryName(destinations[0]));
        string stagedClean=Path.Combine(staging,"clean.png");
        string stagedOutput=output==null?null:Path.Combine(staging,"translation.png");
        var serializer=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        Func<object,string> run=request=>SpeechProcess.Execute(Path.Combine(runtime,"python","python.exe"),
            new[]{"-I","-B","-X","utf8",Path.Combine(SpeechProcess.ProjectRoot,"editor","manga_page_worker.py")},
            CancellationToken.None,info=>info.WorkingDirectory=staging,input:serializer.Serialize(request));
        try {
            var result=serializer.Deserialize<MangaPageResult>(run(new{
                phase="prepare",
                image=Path.GetFullPath(image),runtime,detector=Path.Combine(modelRoot,ResourcePackage.MangaDetector.Folder),
                ocr=Path.Combine(modelRoot,ResourcePackage.MangaOcr.Folder),lama=Path.Combine(modelRoot,ResourcePackage.MangaLama.Folder),
                source,clean=stagedClean,detectLanguage=output!=null,
                readingOrder=settings.ReadingOrder,detectionSize=settings.DetectionSize,inpaintingSize=settings.InpaintingSize}));
            if(result==null||result.original==null||result.regions==null||result.regions.Length!=result.original.Length)
                throw new IOException("Bộ chạy không trả đủ kết quả trang Manga.");
            if(output!=null) {
                string m2m=Path.Combine(modelRoot,ResourcePackage.M2m100.Folder);
                result.translated=settings.Translate(result.original,result.language,target,()=>{
                    if(!ResourcePackage.M2m100.Ready(m2m))return null;
                    return new AiTranslationRoute{Name="M2M100",Translate=(texts,language,name,token)=>
                        serializer.Deserialize<string[]>(run(new{phase="translate",runtime,m2m,texts,source=result.language,target}))};
                },log);
                run(new{phase="render",runtime,clean=stagedClean,output=stagedOutput,target,
                    result.regions,result.translated,fontSize=settings.FontSize});
            }
            var published=new System.Collections.Generic.List<string>();
            try {
                foreach(var pair in new[]{new{Stage=stagedClean,Destination=clean},new{Stage=stagedOutput,Destination=output}}) {
                    if(pair.Destination==null)continue;
                    using(var imageFile=Image.FromFile(pair.Stage)){if(imageFile.Width==0)throw new IOException("Ảnh kết quả không hợp lệ.");}
                    File.Move(pair.Stage,pair.Destination);published.Add(pair.Destination);
                }
            } catch {
                foreach(string path in published)File.Delete(path);
                throw;
            }
            return result;
        } finally {Directory.Delete(staging,true);}
    }

    internal static void Export(string source,string copy,string translation) {
        using(var image=Image.FromFile(source))
        using(var font=new Font("Segoe UI",Math.Max(18,image.Width/42f),GraphicsUnit.Pixel))
        using(var sample=new Bitmap(1,1))
        using(var sizing=Graphics.FromImage(sample)) {
            int padding=Math.Max(10,image.Width/30);
            int captionWidth=Math.Max(1,image.Width-2*padding);
            int captionHeight=(int)Math.Ceiling(sizing.MeasureString(translation,font,captionWidth).Height)+2*padding;
            using(var canvas=new Bitmap(image.Width,checked(image.Height+captionHeight)))
            using(var draw=Graphics.FromImage(canvas)) {
                draw.Clear(Color.White);
                draw.DrawImageUnscaled(image,0,0);
                draw.DrawString(translation,font,Brushes.Black,
                    new RectangleF(padding,image.Height+padding,captionWidth,captionHeight-2*padding));
                using(var file=new FileStream(copy,FileMode.CreateNew))canvas.Save(file,ImageFormat.Png);
            }
        }
    }

    internal static TabPage Create(string projectImage=null,string translationFile=null,Func<int,bool> prepareOcr=null,
        Func<bool,bool> prepareManga=null) {
        var page=new TabPage("Dịch truyện");
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=6,Padding=new Padding(14)};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,55));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,45));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var select=new Button{Text="Mở ảnh và nhận dạng chữ",AutoSize=true};
        var engine=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=190,Visible=prepareOcr!=null,
            AccessibleName="Bộ nhận dạng chữ"};
        engine.Items.AddRange(new object[]{"OCR Windows","RapidOCR","Manga CPU · OCR 48px"});
        engine.SelectedIndex=0;
        var write=new Button{Text="Xuất PNG kèm bản dịch",AutoSize=true,Enabled=false};
        var clean=new Button{Text="Xóa chữ LaMa",AutoSize=true,Visible=prepareManga!=null};
        var fullPage=new Button{Text="Dịch cả trang",AutoSize=true,Visible=prepareManga!=null};
        var sourceLanguage=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=112,Visible=prepareManga!=null,
            AccessibleName="Ngôn ngữ nguồn Manga"};
        sourceLanguage.Items.AddRange(SpeechDetectionPage.LanguageNames);
        sourceLanguage.SelectedIndex=0;
        var targetLanguage=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=105,Visible=prepareManga!=null,
            AccessibleName="Ngôn ngữ đích Manga"};
        targetLanguage.Items.AddRange(SpeechDetectionPage.LanguageNames.Skip(1).ToArray());
        targetLanguage.SelectedIndex=0;
        var preview=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom};
        var original=new TextBox{Dock=DockStyle.Fill,Multiline=true,ScrollBars=ScrollBars.Vertical,AccessibleName="Chữ nhận dạng"};
        var translated=new TextBox{Dock=DockStyle.Fill,Multiline=true,ScrollBars=ScrollBars.Vertical,AccessibleName="Bản dịch"};
        var status=new Label{AutoSize=true,Text="OCR dùng ngôn ngữ nhận dạng đã cài trên Windows."};
        string source=null;
        if(projectImage!=null){
            using(var image=Image.FromFile(projectImage))preview.Image=new Bitmap(image);
            source=projectImage;
            if(File.Exists(translationFile))translated.Text=File.ReadAllText(translationFile);
        }
        Action enableExport=delegate{
            clean.Enabled=fullPage.Enabled=select.Enabled&&source!=null;
            write.Enabled=select.Enabled && source!=null && !string.IsNullOrWhiteSpace(translated.Text);
        };
        translated.TextChanged+=delegate{enableExport();};
        select.Click+=async delegate{
            using(var dialog=new OpenFileDialog{Filter="Ảnh|*.png;*.jpg;*.jpeg;*.bmp"}) {
                if(dialog.ShowDialog(layout.FindForm())!=DialogResult.OK)return;
                try{
                    int backend=engine.SelectedIndex;
                    if(backend>0&&!prepareOcr(backend)){status.Text="Đã hủy nhận dạng.";return;}
                    using(var image=Image.FromFile(dialog.FileName)) {
                        var old=preview.Image;preview.Image=new Bitmap(image);
                        if(old!=null)old.Dispose();
                    }
                    source=dialog.FileName;original.Clear();translated.Clear();
                    select.Enabled=false;write.Enabled=false;status.Text="Đang nhận dạng chữ…";
                    string path=source;
                    original.Text=await Task.Run(()=>backend==2?ReadMangaPage(path,StudioClone.ModelsDirectory):
                        backend==1?SpeechProcess.Execute(SpeechProcess.StudioPython,
                        new[]{"-I","-B","-X","utf8",Path.Combine(SpeechProcess.ProjectRoot,"editor","rapidocr_worker.py"),path,
                            Path.Combine(StudioClone.ModelsDirectory,ResourcePackage.RapidOcr.Folder)},System.Threading.CancellationToken.None):ReadText(path));
                    status.Text="Đã nhận dạng. Nhập hoặc dán bản dịch vào ô bên phải.";
                }catch(Exception error){status.Text=error.Message;}
                finally{select.Enabled=true;enableExport();}
            }
        };
        write.Click+=delegate{
            using(var dialog=new SaveFileDialog{Filter="PNG|*.png",DefaultExt="png",FileName="trang-da-dich.png"}) {
                if(dialog.ShowDialog(layout.FindForm())!=DialogResult.OK)return;
                try{Export(source,dialog.FileName,translated.Text);status.Text="Đã lưu "+dialog.FileName;}
                catch(Exception error){status.Text=error.Message;}
            }
        };
        Func<bool,Task> renderPage=async translate=>{
            if(source==null||!select.Enabled||prepareManga==null)return;
            using(var file=new SaveFileDialog{Filter="Ảnh PNG|*.png",DefaultExt="png",
                FileName=Path.GetFileNameWithoutExtension(source)+(translate?"-da-dich.png":"-da-xoa-chu.png")}) {
                if(file.ShowDialog(layout.FindForm())!=DialogResult.OK)return;
                select.Enabled=false;enableExport();
                try {
                    string from=SpeechDetectionPage.LanguageCodes[sourceLanguage.SelectedIndex];
                    string to=SpeechDetectionPage.LanguageCodes[targetLanguage.SelectedIndex+1];
                    var settings=new ComicSettings();
                    if(!prepareManga(translate&&from!=to&&settings.NeedsM2m)){status.Text="Đã hủy xử lý trang.";return;}
                    string path=source;string destination=file.FileName;
                    status.Text=translate?(settings.Local?"Đang nhận dạng, dịch cục bộ và phục hồi nền…":
                        "Đang nhận dạng. Văn bản OCR và ghi chú sẽ được gửi tới nguồn dịch trực tuyến."):
                        "Đang nhận dạng và xóa chữ bằng LaMa…";
                    var messages=new System.Collections.Generic.List<string>();
                    var result=await Task.Run(()=>ProcessMangaPage(path,StudioClone.ModelsDirectory,from,to,
                        translate?null:destination,translate?destination:null,settings,messages.Add));
                    using(var rendered=Image.FromFile(destination)) {
                        var previous=preview.Image;preview.Image=new Bitmap(rendered);if(previous!=null)previous.Dispose();
                    }
                    original.Text=string.Join(Environment.NewLine,result.original);
                    if(translate)translated.Text=string.Join(Environment.NewLine,result.translated);
                    status.Text=(result.original.Length==0?"Không phát hiện chữ. ":"Đã xử lý "+result.original.Length+" vùng chữ. ")+
                        string.Join(" ",messages.Where(message=>message.StartsWith("Đã chuyển",StringComparison.Ordinal)).Distinct())+
                        " "+destination;
                } catch(Exception error){status.Text=error.Message;}
                finally{select.Enabled=true;enableExport();}
            }
        };
        clean.Click+=async delegate{await renderPage(false);};
        fullPage.Click+=async delegate{await renderPage(true);};
        layout.Controls.Add(select,0,0);
        layout.Controls.Add(engine,1,0);
        layout.Controls.Add(preview,0,1);layout.SetRowSpan(preview,3);
        layout.Controls.Add(original,1,1);
        layout.Controls.Add(new Label{Text="Bản dịch",AutoSize=true},1,2);
        layout.Controls.Add(translated,1,3);
        var commands=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};
        commands.Controls.Add(write);
        commands.Controls.AddRange(new Control[]{clean,sourceLanguage,targetLanguage,fullPage});
        if(translationFile!=null){
            var save=new Button{Text="Lưu bản dịch",AutoSize=true};
            save.Click+=delegate {
                try{LibraryPage.SaveFolder(translationFile,translated.Text);status.Text="Đã lưu bản dịch.";}
                catch(Exception error){status.Text=error.Message;}
            };
            commands.Controls.Add(save);
        }
        enableExport();
        layout.Controls.Add(commands,1,4);
        layout.Controls.Add(status,0,5);layout.SetColumnSpan(status,2);page.Controls.Add(layout);return page;
    }
}



