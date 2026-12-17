using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
﻿using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class MangaDownloadPage {
    static readonly JavaScriptSerializer codec=new JavaScriptSerializer{MaxJsonLength=2097152};
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,bool> active=new System.Collections.Concurrent.ConcurrentDictionary<string,bool>(StringComparer.OrdinalIgnoreCase);

    static string Signature(string[] urls){
        var paths=urls.Select(link=>{
            Uri u;
            if(!Uri.TryCreate(link,UriKind.Absolute,out u)||u.UserInfo.Length>0||(u.Scheme!="http"&&u.Scheme!="https"))
                throw new ArgumentException("Cần liên kết ảnh HTTP hoặc HTTPS cho từng trang.");
            return u.AbsolutePath;
        });
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n",paths)))).Replace("-","").ToLowerInvariant();
    }
    static string Protect(string[] urls){
        return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(codec.Serialize(urls)),null,DataProtectionScope.CurrentUser));
    }
    internal static Dictionary<string,object> Manifest(string folder){
        var file=new FileInfo(Path.Combine(folder,"chapter.json"));
        if(file.Length>2097152||(file.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Thông tin chương không hợp lệ.");
        var data=codec.Deserialize<Dictionary<string,object>>(File.ReadAllText(file.FullName));
        if(data==null)throw new IOException("Không đọc được thông tin chương.");
        return data;
    }
    internal static string[] Links(Dictionary<string,object> data){
        object field;
        if(!data.TryGetValue("clone_links",out field))return new string[0];
        try{return codec.Deserialize<string[]>(Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String((string)field),null,DataProtectionScope.CurrentUser)));}
        catch(CryptographicException){return new string[0];}
        catch(FormatException){return new string[0];}
    }
    internal static bool ValidPage(string file){
        try{
            if(!File.Exists(file)||(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return false;
            using(var input=File.OpenRead(file))using(var image=Image.FromStream(input,false,true))
                return image.Width>0&&image.Height>0&&(long)image.Width*image.Height<=50000000;
        }catch(Exception){return false;}
    }
    internal static string DownloadChapter(string root,string name,string[] urls,string credits=null,
        CancellationToken token=default(CancellationToken),Action<int,int> progress=null,string chapterUri=null){
        name=name.Trim();
        if(name.Length==0||name.EndsWith(".")||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
            throw new ArgumentException("Tên chương không hợp lệ.");
        Validate(urls);
        string folder=Path.Combine(root,name);
        if(Directory.Exists(folder)||File.Exists(folder))throw new IOException("Tên chương đã có trong kho. Chọn Tải tiếp chương trong Kho manga nếu chưa tải đủ.");
        Directory.CreateDirectory(folder);
        var info=new Dictionary<string,object>();
        if(!string.IsNullOrEmpty(chapterUri))info["mangadex_chapter"]=chapterUri;
        if(!string.IsNullOrWhiteSpace(credits))File.WriteAllText(Path.Combine(folder,"Nguon.txt"),credits);
        Transfer(folder,info,urls,token,progress);
        return folder;
    }
    static void Validate(string[] urls){
        if(urls==null||urls.Length<1||urls.Length>500)throw new ArgumentException("Cần từ 1 đến 500 liên kết ảnh.");
        Signature(urls);
    }
    internal static void Resume(string folder,string[] urls,CancellationToken token,Action<int,int> progress){
        var info=Manifest(folder);
        object uri;
        if(urls==null&&info.TryGetValue("mangadex_chapter",out uri))
            urls=MangaSource.Pages("MangaDex",new CatalogEntry{Uri=Convert.ToString(uri)});
        if(urls==null)urls=Links(info);
        Validate(urls);
        object total;
        if(info.TryGetValue("total",out total)&&Convert.ToInt32(total)>0&&Convert.ToInt32(total)!=urls.Length)
            throw new IOException("Số trang khác chương đang tải. Kiểm tra lại nguồn.");
        Transfer(folder,info,urls,token,progress);
    }
    static void Transfer(string folder,Dictionary<string,object> data,string[] urls,CancellationToken token,Action<int,int> progress){
        folder=Path.GetFullPath(folder);
        if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0||!active.TryAdd(folder,true))
            throw new IOException("Thư mục không hợp lệ hoặc chương đang tải.");
        try{
            string signature=Signature(urls);
            object old,raw;
            bool same=data.TryGetValue("source_signature",out old)&&signature==Convert.ToString(old);
            var mapping=data.TryGetValue("page_files",out raw)?raw as Dictionary<string,object>:null;
            var pages=new SortedDictionary<int,string>();
            if(same&&mapping!=null){
                for(int i=1;i<=urls.Length;i++){
                    object value;if(!mapping.TryGetValue(i.ToString(),out value))continue;
                    string name=value as string;
                    if(!string.IsNullOrWhiteSpace(name)&&Path.GetFileName(name)==name&&!name.Contains(":")&&
                        !pages.Values.Contains(name,StringComparer.OrdinalIgnoreCase)&&ValidPage(Path.Combine(folder,name)))pages[i]=name;
                }
            }
            if(!data.ContainsKey("book")){
                var title=Path.GetFileName(folder);
                var parts=System.Text.RegularExpressions.Regex.Match(title,@"(?i)^(.+?)\s+[-–·]\s+((?:chương|chapter|chap|ch\.?|#)?\s*\d+.*)$");
                data["book"]=new{title=parts.Success?parts.Groups[1].Value:title,provider=data.ContainsKey("mangadex_chapter")?"MangaDex":"Trên máy"};
                data["chapter"]=new{title=parts.Success?parts.Groups[2].Value:title};
            }
            data["source_signature"]=signature;data["clone_links"]=Protect(urls);data["total"]=urls.Length;
            Action<string> persist=status=>{
                data["files"]=pages.Values.ToArray();data["downloaded"]=pages.Count;data["status"]=status;
                data["page_files"]=pages.ToDictionary(p=>p.Key.ToString(),p=>p.Value);
                LibraryPage.SaveFolder(Path.Combine(folder,"chapter.json"),codec.Serialize(data));
                if(progress!=null)progress(pages.Count,urls.Length);
            };
            persist("Đang tải");
            try{
                for(int i=1;i<=urls.Length;i++){
                    token.ThrowIfCancellationRequested();
                    if(pages.ContainsKey(i))continue;
                    string temp=Path.Combine(folder,"."+Guid.NewGuid()+".part");
                    string name=i.ToString("D4")+".png";
                    if(File.Exists(Path.Combine(folder,name)))name=i.ToString("D4")+"-"+Guid.NewGuid().ToString("N")+".png";
                    try{
                        VideoDownloadPage.DownloadFile(urls[i-1],temp,"image/");
                        if(!ValidPage(temp))throw new IOException("Ảnh không hợp lệ hoặc vượt 50 triệu điểm ảnh.");
                        using(var image=Image.FromFile(temp))image.Save(temp+".png",ImageFormat.Png);
                        File.Move(temp+".png",Path.Combine(folder,name));
                        pages[i]=name;persist("Đang tải");
                    }finally{File.Delete(temp);File.Delete(temp+".png");}
                }
                persist("Hoàn tất");
            }catch(OperationCanceledException){persist("Đã dừng");throw;}
            catch(Exception){persist("Lỗi · có thể tải tiếp");throw;}
        }finally{bool ignored;active.TryRemove(folder,out ignored);}
    }

    internal static TabPage Create() {
        var page = new TabPage("Tải manga");
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1, Padding = new Padding(18) };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var name = new TextBox { Width = 360, Text = "Chương 01", AccessibleName = "Tên chương" };
        var urls = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical,
            AccessibleName = "Liên kết ảnh theo thứ tự trang" };
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var download = new Button { Text = "Tải vào Kho manga", AutoSize = true };
        var open = new Button { Text = "Đọc chương vừa tải", AutoSize = true, Enabled = false };
        var status = new Label { AutoSize = true };
        string chapter = null;
        open.Click += delegate {
            try { LibraryPage.ReadChapter(panel.FindForm(), chapter); }
            catch (Exception error) { status.Text = error.Message; }
        };
        var stop=new Button{Text="Dừng tải",AutoSize=true,Visible=false};
        CancellationTokenSource current=null;
        stop.Click+=delegate{if(current!=null){current.Cancel();stop.Enabled=false;status.Text="Dừng sau trang đang tải…";}};
        download.Click += async delegate {
            current=new CancellationTokenSource();stop.Visible=stop.Enabled=true;
            IProgress<string> update=new Progress<string>(text=>status.Text=text);
            string root = DownloadPreferences.MangaFolder;
            string title = name.Text;
            string[] links = urls.Lines.Select(line => line.Trim()).Where(line => line.Length > 0).ToArray();
            open.Enabled = download.Enabled = false;
            status.Text = "Đang tải chương…";
            try {
                chapter = await Task.Run(() => DownloadChapter(root,title,links,null,current.Token,(n,total)=>update.Report(n+" / "+total+" trang")));
                open.Enabled = true;
                LibraryPage.SaveFolder(LibraryPage.Config(true), root);
                status.Text = "Đã lưu " + chapter;
            } catch(OperationCanceledException){status.Text="Đã dừng. Mở Kho manga để tải tiếp.";} catch (Exception error) {
                status.Text = chapter != null && open.Enabled ? "Đã lưu " + chapter + ". " + error.Message : error.Message;
            } finally { current.Dispose();current=null;stop.Visible=false;download.Enabled=true; }
        };
        actions.Controls.Add(download);actions.Controls.Add(stop); actions.Controls.Add(open);
        panel.Controls.Add(name);
        panel.Controls.Add(new Label { Text = "Liên kết ảnh trực tiếp · mỗi dòng một trang", AutoSize = true });
        panel.Controls.Add(urls); panel.Controls.Add(actions); panel.Controls.Add(status); page.Controls.Add(panel);
        return page;
    }
}


