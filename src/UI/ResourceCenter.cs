using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class StudioClone {
    sealed class ResourceEntry {
        internal readonly string Title, Description, Source, LocalFile;
        internal readonly ResourcePackage Package;
        internal ResourceEntry(string title,string description,string source,ResourcePackage package=null,string localFile=null) {
            Title=title;Description=description;Source=source;Package=package;LocalFile=localFile;
        }
    }

    ResourceEntry[][] ResourceCatalog() {
        string manga="https://github.com/zyddnys/manga-image-translator";
        string modelRoot=ModelsDirectory;
        return new[]{
            new[]{new ResourceEntry("Whisper Small · cân bằng","Nhận dạng giọng nói cục bộ · khoảng 486 MB.","https://huggingface.co/Systran/faster-whisper-small",ResourcePackage.Small),
                  new ResourceEntry("M2M100 · dịch đa ngôn ngữ","Model CTranslate2 INT8 cho dịch văn bản cục bộ.","https://huggingface.co/auralmira/m2m100-418M-ct2-int8",ResourcePackage.M2m100),
                  new ResourceEntry("VieNeu TTS · tiếng Việt","Bộ ONNX v3 Turbo và codec MOSS Nano.","https://huggingface.co/pnnbao-ump/VieNeu-TTS-v3-Turbo",ResourcePackage.VieNeu)},
            new[]{new ResourceEntry("Bộ xử lý Manga Image Translator · CPU","Python và thư viện xử lý ảnh cài trong môi trường riêng.",manga,ResourcePackage.MangaRuntime),
                  new ResourceEntry("Phát hiện vùng chữ truyện tranh","Xác định vị trí chữ và tạo mặt nạ trong ảnh truyện.",manga+"/releases",ResourcePackage.MangaDetector),
                  new ResourceEntry("OCR 48px · chữ ngang và chữ dọc","Đọc chữ trong khung thoại và vùng văn bản đã phát hiện.",manga+"/releases",ResourcePackage.MangaOcr),
                  new ResourceEntry("LaMa · xóa chữ và phục hồi nền","LaMa MPE phục hồi nền sau khi bỏ chữ gốc.",manga+"/releases",ResourcePackage.MangaLama)},
            new[]{new ResourceEntry("Whisper Base · gọn nhẹ","Faster-Whisper · nhận dạng nhanh, dùng ít bộ nhớ · khoảng 148 MB.","https://huggingface.co/Systran/faster-whisper-base",ResourcePackage.Base),
                  new ResourceEntry("Whisper Medium · chất lượng cao","Faster-Whisper · nhận dạng lời thoại và tạo phụ đề · khoảng 1,53 GB.","https://huggingface.co/Systran/faster-whisper-medium",ResourcePackage.Medium),
                  new ResourceEntry("Silero VAD v6","Phát hiện khoảng có tiếng nói trong STT.","",null,Path.Combine(modelRoot,"silero_vad_v6.onnx"))},
            new[]{new ResourceEntry("Chatterbox · đa ngôn ngữ","Bộ trọng số đa ngôn ngữ khoảng 3,2 GB.","https://huggingface.co/ResembleAI/chatterbox",ResourcePackage.Chatterbox),
                  new ResourceEntry("Piper · tiếng Việt","Giọng VAIS1000 · tải model khoảng 63 MB, cần bộ chạy Piper để phát giọng.","https://huggingface.co/rhasspy/piper-voices/tree/main/vi/vi_VN/vais1000/medium",ResourcePackage.Piper),
                  new ResourceEntry("Kokoro v1.1 INT8 · tiếng Anh và Trung","Gói sherpa-onnx khoảng 147 MB trước khi giải nén.","https://k2-fsa.github.io/sherpa/onnx/tts/pretrained_models/kokoro.html",ResourcePackage.Kokoro)},
            new[]{new ResourceEntry("RapidOCR · nhận dạng chữ trong ảnh","Ba model ONNX nhận dạng chữ, chiều chữ và vùng chữ.","https://github.com/RapidAI/RapidOCR",ResourcePackage.RapidOcr)},
            new[]{new ResourceEntry("Python cục bộ","Python 3.12.10 độc lập, dùng để chuẩn bị và giải nén các gói tài nguyên.",
                "https://www.python.org/downloads/release/python-31210/",ResourcePackage.LocalPython)}};
    }

    static void OpenResource(string address) {
        Process.Start(new ProcessStartInfo(address){UseShellExecute=true});
    }

    static string ResourceFolder(ResourceEntry entry,string root) {
        if(entry.Package!=null)return Path.Combine(root,entry.Package.Folder);
        return entry.LocalFile==null?"":Path.GetDirectoryName(entry.LocalFile);
    }

    static bool ResourceReady(ResourceEntry entry,string root) {
        return entry.Package==null?entry.LocalFile!=null && File.Exists(entry.LocalFile):entry.Package.Ready(ResourceFolder(entry,root));
    }

    static string ResourceState(ResourceEntry entry,string root) {
        bool ready=ResourceReady(entry,root);
        if(entry.Package==null) {
            if(entry.Source.Length==0)return ready?"Sẵn sàng":"Thiếu tệp";
            return ready?"Có tệp · chưa nối bộ chạy":"Chưa tích hợp bộ chạy";
        }
        if(ready && (entry.Package==ResourcePackage.Piper || entry.Package==ResourcePackage.MangaDetector ||
            entry.Package==ResourcePackage.MangaOcr || entry.Package==ResourcePackage.MangaLama || entry.Package==ResourcePackage.RapidOcr))
            return "Có model";
        return ready?"Đã cài":entry.Package.HasPartialFiles(ResourceFolder(entry,root))?"Thiếu tệp · có thể cài lại":"Chưa tải";
    }

    void ShowResourceStudio(IWin32Window owner=null,bool downloads=false,int expandedGroup=-1) {
        using(var dialog=StudioDialog("Trung tâm tài nguyên",930,698)) {
            dialog.BackColor=SettingsSurface;dialog.MinimumSize=new Size(690,485);
            string root=ModelsDirectory;
            var groups=ResourceCatalog();
            string[] headings={"Tài nguyên cần thiết","Tài nguyên dịch truyện","Nhận dạng giọng nói và phụ đề","Giọng đọc ngoại tuyến","Nhận dạng chữ trong ảnh","Thư viện cần thiết"};
            int[] icons={6,2,1,4,2,0};
            var openGroups=new[]{true,false,true,downloads,false,false};
            if(expandedGroup>=0&&expandedGroup<openGroups.Length) {
                for(int i=0;i<openGroups.Length;i++)openGroups[i]=i==expandedGroup;
            }
            var selection=new HashSet<ResourcePackage>();
            CancellationTokenSource running=null;
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(21,12,21,12),ColumnCount=1,RowCount=3,BackColor=SettingsSurface};
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,49));
            var header=SettingsStack();SettingsAdd(header,SettingsText("Trung tâm tài nguyên",18,true));
            var directory=SettingsGroup(header,"Thư mục tài nguyên");
            var directoryLine=new TableLayoutPanel{ColumnCount=2,RowCount=1,AutoSize=true,Margin=Padding.Empty,BackColor=directory.BackColor};
            directoryLine.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));directoryLine.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,137));
            var directoryText=SettingsInput("Thư mục tài nguyên",root,false);directoryText.ReadOnly=true;
            directoryLine.Controls.Add(new SettingsEditSurface(directoryText){Dock=DockStyle.Fill,Margin=Padding.Empty},0,0);
            var browse=SettingsButton("Mở thư mục",129);browse.LineIcon="folder";browse.Margin=new Padding(7,0,0,0);
            directoryLine.Controls.Add(browse,1,0);SettingsAdd(directory,directoryLine);
            layout.Controls.Add(header,0,0);
            var viewport=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=new Padding(0,1,0,0),BackColor=SettingsSurface};
            var listing=SettingsStack();viewport.Controls.Add(listing);layout.Controls.Add(viewport,0,1);

            var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var summary=SettingsText("",9,false,true);summary.AutoSize=false;summary.AutoEllipsis=true;summary.Dock=DockStyle.Fill;
            summary.TextAlign=ContentAlignment.MiddleLeft;footer.Controls.Add(summary,0,0);
            var actions=SettingsLine();var batch=SettingsButton("Tải model đã chọn",160,true);batch.LineIcon="download";
            var check=SettingsButton("Kiểm tra lại",112);check.LineIcon="reset";
            var close=SettingsButton("Đóng",72);actions.Controls.AddRange(new Control[]{batch,check,close});footer.Controls.Add(actions,1,0);
            layout.Controls.Add(footer,0,2);dialog.Controls.Add(layout);
            Action sync=delegate {
                int ready=groups.SelectMany(group=>group).Count(item=>ResourceReady(item,root));
                summary.Text=ready+" tài nguyên có trên máy"+(selection.Count==0?"":" · Đã chọn "+selection.Count);
                batch.Enabled=running==null && selection.Count>0;
            };
            Action render=null;
            Func<ResourcePackage[],Task> download=async packages=>{
                if(running!=null || packages.Length==0)return;
                long needed=packages.Sum(package=>package.Maximum);
                var capacity=needed/1000000.0;
                var names=string.Join(", ",packages.Select(package=>package.Name));
                try {
                    long free=new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root))).AvailableFreeSpace;
                    if(free<needed){summary.Text="Không đủ dung lượng. Cần khoảng "+capacity.ToString("0")+" MB trống.";return;}
                } catch(Exception error){summary.Text="Không kiểm tra được dung lượng. "+error.Message;return;}
                if(!ConfirmResourceDownload(dialog,names,capacity)) {
                    summary.Text="Đã hủy trước khi tải.";return;
                }
                var operation=new CancellationTokenSource();running=operation;
                listing.Enabled=check.Enabled=batch.Enabled=false;close.Text="Dừng";
                var progress=new Progress<string>(text=>{if(running==operation && !dialog.IsDisposed)summary.Text=text;});
                string result="";
                try {
                    foreach(var package in packages) {
                        result=await Task.Run(()=>package.Install(root,operation.Token,progress));selection.Remove(package);
                    }
                    if(packages.Length>1)result="Đã xử lý "+packages.Length+" gói đã chọn.";
                } catch(Exception error){result=operation.IsCancellationRequested?"Đã dừng tải tài nguyên.":error.Message;}
                finally {
                    running=null;operation.Dispose();listing.Enabled=check.Enabled=true;close.Text="Đóng";render();summary.Text=result;
                }
            };
            Action<ResourceEntry> remove=entry=>{
                if(MessageBox.Show(dialog,"Gỡ "+entry.Title+" để giải phóng dung lượng? Tệp ngoài gói được giữ lại.",
                    "Gỡ cài đặt tài nguyên",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                try {
                    entry.Package.Remove(root);
                    render();summary.Text="Đã gỡ "+entry.Title+".";
                } catch(Exception error){render();summary.Text="Không gỡ được tài nguyên. "+error.Message;}
            };
            Action<ResourceEntry> details=entry=>ShowResourceDetails(dialog,entry,root,download);
            render=delegate {
                int scroll=-viewport.AutoScrollPosition.Y;
                selection.RemoveWhere(package=>package.Ready(Path.Combine(root,package.Folder)));
                listing.SuspendLayout();
                foreach(Control old in listing.Controls.Cast<Control>().ToArray())old.Dispose();
                listing.Controls.Clear();listing.RowCount=0;listing.RowStyles.Clear();
                for(int group=0;group<groups.Length;group++) {
                    int index=group;
                    int available=groups[group].Count(entry=>ResourceReady(entry,root));
                    string symbol=openGroups[group]?"▾  ":"▸  ";
                    var bar=SettingsButton(symbol+headings[group]+"   ·   "+available+"/"+groups[group].Length,215);
                    bar.TextAlign=ContentAlignment.MiddleLeft;bar.Margin=new Padding(0,3,0,5);bar.Height=40;
                    bar.Click+=delegate{openGroups[index]=!openGroups[index];render();};SettingsAdd(listing,bar);
                    if(!openGroups[group])continue;
                    if(group==0) {
                        var missing=new[]{ResourcePackage.Small,ResourcePackage.M2m100,ResourcePackage.VieNeu,ResourcePackage.RapidOcr}
                            .Where(package=>!package.Ready(Path.Combine(root,package.Folder))).ToArray();
                        var bundle=SettingsButton("Cài tài nguyên cần thiết",206,true);bundle.LineIcon="download";
                        bundle.Margin=new Padding(10,2,2,7);bundle.TextAlign=ContentAlignment.MiddleLeft;
                        bundle.Enabled=missing.Length>0;
                        bundle.Click+=async delegate{await download(missing);};SettingsAdd(listing,bundle);
                        var note=SettingsText("Whisper Small, M2M100, VieNeu TTS và RapidOCR.",9,false,true);
                        note.Margin=new Padding(10,1,0,7);SettingsAdd(listing,note);
                    }
                    foreach(var entry in groups[group]) {
                        var row=new WorkspaceCard{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,RowCount=1,ColumnCount=4,Margin=new Padding(8,0,0,6),
                            Padding=new Padding(9,5,10,5),BackColor=Color.FromArgb(27,33,43)};
                        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,26));row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,34));
                        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                        var tick=new CheckBox{AutoSize=true,Anchor=AnchorStyles.None,AccessibleName="Chọn "+entry.Title};
                        bool downloadable=entry.Package!=null && !entry.Package.Ready(ResourceFolder(entry,root));
                        tick.Visible=downloadable;
                        tick.Checked=entry.Package!=null && selection.Contains(entry.Package);
                        tick.CheckedChanged+=delegate{if(tick.Checked)selection.Add(entry.Package);else selection.Remove(entry.Package);sync();};
                        row.Controls.Add(tick,0,0);
                        var spot=new Panel{Size=new Size(30,38),Anchor=AnchorStyles.None,Margin=Padding.Empty};
                        int glyph=icons[group];Color tint=group==1?Color.FromArgb(40,97,80):group==3?Color.FromArgb(133,81,47):Color.FromArgb(78,64,132);
                        spot.Paint+=(sender,e)=>SettingsIcons.Draw(e.Graphics,new Rectangle(1,7,23,23),glyph,tint);row.Controls.Add(spot,1,0);
                        var description=SettingsStack();description.BackColor=row.BackColor;
                        var title=SettingsText(entry.Title+"   ·   "+ResourceState(entry,root),9.5f,true);
                        title.Margin=new Padding(0,2,0,1);SettingsAdd(description,title);
                        var hint=SettingsText(entry.Description,8.5f,false,true);hint.Margin=new Padding(0,1,4,3);SettingsAdd(description,hint);
                        row.Controls.Add(description,2,0);
                        var buttons=SettingsLine();buttons.BackColor=row.BackColor;buttons.Anchor=AnchorStyles.None;
                        var info=SettingsButton("Chi tiết",73);info.Height=34;info.AccessibleName="Chi tiết "+entry.Title;
                        info.Click+=delegate{details(entry);};buttons.Controls.Add(info);
                        if(downloadable) {
                            var fetch=SettingsButton("Tải",69,true);fetch.LineIcon="download";fetch.Height=34;
                            fetch.Click+=async delegate{await download(new[]{entry.Package});};buttons.Controls.Add(fetch);
                        } else if(ResourceReady(entry,root)) {
                            var open=SettingsButton("Mở thư mục",112);open.LineIcon="folder";open.Height=34;
                            open.Click+=delegate{try{OpenResource(ResourceFolder(entry,root));}catch(Exception error){summary.Text=error.Message;}};
                            buttons.Controls.Add(open);
                        }
                        if(entry.Package!=null && entry.Package.ManagedInstall(root)) {
                            var uninstall=SettingsButton("Gỡ cài đặt",94);uninstall.LineIcon="trash";uninstall.Height=34;
                            uninstall.Click+=delegate{remove(entry);};buttons.Controls.Add(uninstall);
                        }
                        row.Controls.Add(buttons,3,0);SettingsAdd(listing,row);
                    }
                }
                listing.ResumeLayout(true);viewport.AutoScrollPosition=new Point(0,scroll);sync();
            };
            browse.Click+=delegate{try{OpenResource(root);}catch(Exception error){summary.Text=error.Message;}};
            batch.Click+=async delegate{await download(selection.ToArray());};
            check.Click+=delegate{render();};close.Click+=delegate{if(running!=null)running.Cancel();else dialog.Close();};
            dialog.FormClosing+=(sender,args)=>{if(running!=null){running.Cancel();args.Cancel=true;}};
            dialog.CancelButton=close;render();dialog.ShowDialog(owner??this);
        }
    }

    bool ConfirmResourceDownload(IWin32Window owner,string names,double capacity) {
        using(var dialog=StudioDialog("Xác nhận tải tài nguyên",580,256)) {
            dialog.BackColor=SettingsSurface;
            var stack=SettingsStack();stack.Padding=new Padding(19,12,19,8);
            SettingsAdd(stack,SettingsText("Xác nhận tải tài nguyên",15,true));
            var card=SettingsGroup(stack,"MODEL ĐÃ CHỌN");
            var items=SettingsText(names,10,true);items.MaximumSize=new Size(490,0);SettingsAdd(card,items);
            SettingsAdd(card,SettingsText("Cần khoảng "+capacity.ToString("0")+" MB trống trong thư mục model.",9,false,true));
            var row=SettingsLine();var cancel=SettingsButton("Quay lại",105);cancel.DialogResult=DialogResult.Cancel;
            var start=SettingsButton("Tải model",120,true);start.LineIcon="download";start.DialogResult=DialogResult.OK;
            row.Controls.Add(cancel);row.Controls.Add(start);SettingsAdd(stack,row);dialog.Controls.Add(stack);
            dialog.CancelButton=cancel;dialog.Shown+=delegate{cancel.Focus();};
            return dialog.ShowDialog(owner)==DialogResult.OK;
        }
    }

    void ShowResourceDetails(IWin32Window owner,ResourceEntry entry,string root,Func<ResourcePackage[],Task> download) {
        using(var dialog=StudioDialog("Chi tiết tài nguyên",656,365)) {
            dialog.BackColor=SettingsSurface;
            var stack=SettingsStack();stack.Padding=new Padding(20,14,20,7);
            SettingsAdd(stack,SettingsText(entry.Title,15,true));
            var card=SettingsGroup(stack,"THÔNG TIN TÀI NGUYÊN");
            var description=SettingsText(entry.Description,10,false,true);description.MaximumSize=new Size(550,0);SettingsAdd(card,description);
            var state=SettingsText(ResourceState(entry,root),9,true);SettingsAdd(card,state);
            string path=ResourceFolder(entry,root);
            if(path.Length>0) {
                var location=SettingsText(path,8,false,true);location.MaximumSize=new Size(550,0);SettingsAdd(card,location);
            }
            if(entry.Package==null && entry.Source.Length>0)SettingsAdd(card,SettingsText("Xem mã nguồn và hướng dẫn bộ chạy tại trang dự án.",9,false,true));
            var buttons=SettingsLine();
            if(entry.Source.Length>0) {
                var source=SettingsButton("Xem nguồn",108);
                source.Click+=delegate{try{OpenResource(entry.Source);}catch(Exception error){state.Text=error.Message;}};buttons.Controls.Add(source);
            }
            if(ResourceReady(entry,root) && path.Length>0) {
                var open=SettingsButton("Mở thư mục",124);open.LineIcon="folder";
                open.Click+=delegate{try{OpenResource(path);}catch(Exception error){state.Text=error.Message;}};buttons.Controls.Add(open);
            }
            if(entry.Package!=null && !entry.Package.Ready(ResourceFolder(entry,root))) {
                var install=SettingsButton("Tải / Cài",115,true);install.LineIcon="download";
                install.Click+=async delegate{dialog.Close();await download(new[]{entry.Package});};buttons.Controls.Add(install);
            }
            var close=SettingsButton("Đóng",77);close.Click+=delegate{dialog.Close();};buttons.Controls.Add(close);dialog.CancelButton=close;
            SettingsAdd(stack,buttons);dialog.Controls.Add(stack);dialog.ShowDialog(owner);
        }
    }
}
