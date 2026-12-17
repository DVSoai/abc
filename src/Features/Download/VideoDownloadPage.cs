using System;
using System.IO;
using System.Net;

internal static class VideoDownloadPage {
    internal static void Download(string address,string output) {DownloadFile(address,output,"video/");}

    internal static void DownloadFile(string address,string output,string mimePrefix) {
        Uri url;
        if(!Uri.TryCreate(address,UriKind.Absolute,out url) ||
            (url.Scheme!="https" && url.Scheme!="http") || url.UserInfo.Length>0)
            throw new ArgumentException("Nhập đường dẫn video HTTP hoặc HTTPS.");
        if(File.Exists(output))throw new IOException("Hãy chọn tên tệp mới.");
        string part=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output)),Guid.NewGuid().ToString("N")+".partial");
        string cached=CleanupPage.CreatePartial();
        try {
            string type;
            if(url.Scheme=="https") {
                type=PublicCatalogHttp.Fetch(url.AbsoluteUri,cached,mimePrefix+"*, application/octet-stream",true,0,600);
                ValidateType(type,url,mimePrefix);
            } else {
                var request=(HttpWebRequest)WebRequest.Create(url);
                request.UserAgent="RinachiStudioClone/1.0 (desktop media catalog)";
                request.Timeout=request.ReadWriteTimeout=30000;
                using(var response=(HttpWebResponse)request.GetResponse()) {
                    ValidateType(response.ContentType,url,mimePrefix);
                    using(var input=response.GetResponseStream())
                    using(var file=new FileStream(cached,FileMode.CreateNew)) {
                        input.CopyTo(file);
                        if(response.ContentLength>=0 && response.ContentLength!=file.Length)
                            throw new IOException("Tệp tải chưa đầy đủ.");
                    }
                }
            }
            if(new FileInfo(cached).Length==0)throw new IOException("Tệp tải rỗng.");
            File.Copy(cached,part,false);
            File.Move(part,output);
        } finally {File.Delete(cached);File.Delete(part);}
    }

    static void ValidateType(string raw,Uri url,string prefix) {
        string type=(raw??"").Split(';')[0].Trim();
        if(type.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) ||
            type.Equals("application/octet-stream",StringComparison.OrdinalIgnoreCase))return;
        if(prefix=="video/" && url.AbsolutePath.EndsWith(".ogv",StringComparison.OrdinalIgnoreCase) &&
            type.Equals("application/ogg",StringComparison.OrdinalIgnoreCase))return;
        throw new IOException("Địa chỉ không trả về đúng loại tệp cần tải.");
    }
}
