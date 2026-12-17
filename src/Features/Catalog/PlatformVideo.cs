using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal static class PlatformVideo {
    internal static readonly string[] Sources={"Hongguo","BiliBili","Douyin","Xiaohongshu"};

    static string ToolLocation {
        get {
            string project=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\.."));
            return Path.Combine(project,"tools","yt-dlp.exe");
        }
    }

    internal static string SourceOf(string value) {
        Uri uri;
        if(!Uri.TryCreate(value,UriKind.Absolute,out uri)||uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo.Length!=0)return null;
        string domain=uri.IdnHost;
        if(Host(domain,"hongguoduanju.com") && Regex.IsMatch(uri.AbsolutePath,@"^/player/[0-9]+/?$"))return "Hongguo";
        if(Host(domain,"bilibili.com")||Host(domain,"bilibili.tv")||Host(domain,"b23.tv"))return "BiliBili";
        if(Host(domain,"douyin.com")||Host(domain,"iesdouyin.com"))return "Douyin";
        if(Host(domain,"xiaohongshu.com")||Host(domain,"xhslink.com"))return "Xiaohongshu";
        return null;
    }

    static bool Host(string host,string domain) {
        return host.Equals(domain,StringComparison.OrdinalIgnoreCase)||host.EndsWith("."+domain,StringComparison.OrdinalIgnoreCase);
    }

    static bool IsDirectVideo(string url) {
        Uri uri;
        if(!Uri.TryCreate(url,UriKind.Absolute,out uri))return false;
        return new[]{".mp4",".webm",".mov",".mkv",".ogv"}.Contains(Path.GetExtension(uri.AbsolutePath),StringComparer.OrdinalIgnoreCase);
    }

    internal static bool CanHandle(string url) {
        return SourceOf(url)!=null && !IsDirectVideo(url);
    }

    static string Run(string arguments,int seconds) {
        if(!File.Exists(ToolLocation))throw new FileNotFoundException("Thiếu yt-dlp.exe trong thư mục tools của project.");
        const string standard="--ignore-config --no-plugin-dirs --no-cache-dir --no-js-runtimes --no-remote-components --no-cookies --no-cookies-from-browser --no-playlist --color never --encoding utf-8 --socket-timeout 15 --retries 1 ";
        using(var process=Process.Start(new ProcessStartInfo(ToolLocation,standard+arguments){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,
            StandardErrorEncoding=Encoding.UTF8,StandardOutputEncoding=Encoding.UTF8
        })) {
            Task<string> output=process.StandardOutput.ReadToEndAsync();
            Task<string> error=process.StandardError.ReadToEndAsync();
            if(!process.WaitForExit(seconds*1000)){
                process.Kill();process.WaitForExit();
                throw new IOException("Nguồn video không phản hồi trong thời gian chờ.");
            }
            if(process.ExitCode!=0){
                string text=error.GetAwaiter().GetResult().Trim();
                if(text.Length>1200)text=text.Substring(text.Length-1200);
                throw new IOException(text.Length==0?"Nguồn video chưa trả tệp công khai.":text);
            }
            return output.GetAwaiter().GetResult();
        }
    }

    internal static List<CatalogEntry> Lookup(string source,string input,int page) {
        if(page<1 || page>10)throw new ArgumentOutOfRangeException("page");
        if(string.IsNullOrWhiteSpace(input)||input.Length>300)throw new ArgumentException("Nhập tối đa 300 ký tự.");
        string kind=SourceOf(input);
        if(kind!=null) {
            if(kind!=source)throw new ArgumentException("Liên kết không thuộc nguồn đã chọn.");
            return Parse(Run("--skip-download --dump-json -- "+Quote(input),45),source);
        }
        if(source!="BiliBili")throw new ArgumentException("Nguồn này nhận liên kết video công khai.");
        if(Uri.IsWellFormedUriString(input,UriKind.Absolute))throw new ArgumentException("Liên kết BiliBili không hợp lệ.");
        int start=(page-1)*12+1;
        int end=page*12;
        string expression="bilisearch"+end+":"+input;
        return Parse(Run("--yes-playlist --flat-playlist --skip-download --dump-json --playlist-items "+
            start+":"+end+" -- "+Quote(expression),55),source);
    }

    static List<CatalogEntry> Parse(string output,string source) {
        var json=new JavaScriptSerializer{MaxJsonLength=4194304};
        var results=new List<CatalogEntry>();
        foreach(string line in output.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
            var entry=json.Deserialize<Dictionary<string,object>>(line);
            string url=Value(entry,"webpage_url");
            if(SourceOf(url)!=source)url=Value(entry,"url");
            string id=Value(entry,"id");
            if(source=="BiliBili" && SourceOf(url)!=source){
                Uri page;
                if(Uri.TryCreate(url,UriKind.Absolute,out page) &&
                   Host(page.IdnHost,"bilibili.com") && page.IsDefaultPort && page.UserInfo.Length==0){
                    var key=Regex.Match(page.AbsolutePath,@"^/video/(BV[0-9A-Za-z]{10}|av[0-9]+)/?$");
                    if(key.Success)url="https://www.bilibili.com/video/"+key.Groups[1].Value+"/";
                }
                if(SourceOf(url)!=source && Regex.IsMatch(id,@"^(?:BV[0-9A-Za-z]{10}|av[0-9]+|[0-9]+)$"))
                    url="https://www.bilibili.com/video/"+(char.IsDigit(id[0])?"av":"")+id+"/";
            }
            if(SourceOf(url)!=source || results.Any(item=>item.Uri==url))continue;
            string title=Value(entry,"title");
            if(title.Length==0)title=id.Length>0?id:new Uri(url).AbsolutePath;
            string cover=Value(entry,"thumbnail");
            Uri image;
            if(source=="BiliBili" && Uri.TryCreate(cover,UriKind.Absolute,out image) && image.Scheme=="http" &&
                image.UserInfo.Length==0 && image.IsDefaultPort && Host(image.IdnHost,"hdslb.com"))
                cover=new UriBuilder(image){Scheme="https",Port=-1}.Uri.AbsoluteUri;
            results.Add(new CatalogEntry{Title=title,Detail=source,Uri=url,Cover=cover});
        }
        return results;
    }

    static string Value(Dictionary<string,object> data,string key) {
        object value;
        return data!=null && data.TryGetValue(key,out value)?Convert.ToString(value):"";
    }

    internal static void Download(string url,string output) {
        Download(url,output,DownloadPreferences.Quality);
    }

    internal static void Download(string url,string output,string quality) {
        if(!CanHandle(url))throw new ArgumentException("Cần liên kết video công khai thuộc nguồn hỗ trợ.");
        if(File.Exists(output))throw new IOException("Hãy chọn tên tệp mới.");
        string targetFolder=Path.GetDirectoryName(Path.GetFullPath(output));
        string stage=Path.Combine(targetFolder,".rinachi-video-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try {
            string format=SourceOf(url)=="Hongguo"?"b[ext=mp4]":"bv*+ba/b";
            string result=Path.Combine(stage,"result.mp4");
            try {
                Run("--no-progress -f "+Quote(format)+" -S "+Quote(DownloadPreferences.FormatSort(quality))+
                    " --merge-output-format mp4 --remux-video mp4 "+
                    "--paths "+Quote(stage)+" --output \"result.%(ext)s\" -- "+Quote(url),600);
            } catch(IOException error) {
                if(!BiliPublicMp4.CanUse(url) ||
                    error.Message.IndexOf("unable to download video data: HTTP Error 403",StringComparison.OrdinalIgnoreCase)<0)throw;
                File.Delete(result);
                BiliPublicMp4.Download(url,result,quality);
            }
            if(!File.Exists(result)||new FileInfo(result).Length==0)throw new IOException("Nguồn chưa cấp được video để xuất MP4.");
            File.Move(result,output);
        } finally {
            foreach(string file in Directory.GetFiles(stage))File.Delete(file);
            Directory.Delete(stage);
        }
    }

    static string Quote(string value) {
        if(value.IndexOfAny(new[]{'"','\r','\n','\0'})>=0 || value.EndsWith("\\",StringComparison.Ordinal))
            throw new ArgumentException("Tham số có ký tự không hợp lệ.");
        return "\""+value+"\"";
    }
}





