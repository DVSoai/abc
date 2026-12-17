using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

internal static class DownloadPreferences {
    internal const string QualityKey="download-quality", CacheKey="catalog-cache-mb";
    internal const string VideoKey="video-download", MangaKey="manga-download", ExportKey="video-export-folder";
    internal const int CacheDefault=200, CacheMaximum=4096;
    internal static readonly string[] QualityIds={"best","2160","1440","1080","720","540","480","360"};
    internal static readonly string[] QualityLabels={"Cao nhất nền tảng cung cấp","4K · 2160p","2K · 1440p",
        "Full HD · 1080p","HD · 720p","540p","SD · 480p","360p"};

    internal static string NormalizeQuality(string value) {
        string id=(value??"").Trim().ToLowerInvariant().TrimEnd('p');
        return QualityIds.Contains(id)?id:"best";
    }

    internal static string Quality {get{return NormalizeQuality(StudioClone.ReadPreference(QualityKey));}}

    internal static int CacheMegabytes {
        get{
            int value;
            return int.TryParse(StudioClone.ReadPreference(CacheKey),NumberStyles.Integer,CultureInfo.InvariantCulture,out value)
                ?Math.Max(1,Math.Min(CacheMaximum,value)):CacheDefault;
        }
    }

    internal static string VideoDefault {get{return Path.Combine(StudioClone.DownloadStateFolder,"Output");}}
    internal static string MangaDefault {get{return Path.Combine(StudioClone.DownloadStateFolder,"MangaLibrary");}}

    internal static string MangaFolder {
        get{
            string folder=StudioClone.ReadPreference(MangaKey);
            if(folder.Length==0)folder=StudioClone.ReadPreference("manga-library");
            return Directory.Exists(folder)?folder:MangaDefault;
        }
    }

    internal static string VideoFolder {
        get{
            string folder=StudioClone.ReadPreference(VideoKey);
            return Directory.Exists(folder)?folder:VideoDefault;
        }
    }

    internal static string FormatSort(string quality) {
        string id=NormalizeQuality(quality);
        return (id=="best"?"res":"res:"+id)+",vcodec:h264,acodec:aac";
    }

    internal static string ResolutionWarning(string quality,int width,int height) {
        int target, actual=Math.Min(width,height);
        if(!int.TryParse(NormalizeQuality(quality),out target)||actual<=0||actual>=target)return "";
        return string.Format("Video tải về có độ phân giải {0}p, thấp hơn mức đã chọn {1}p.",actual,target);
    }

    internal static string InspectVideo(string quality,string path) {
        if(NormalizeQuality(quality)=="best")return "";
        using(var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(15))){
            try{
                string info=SpeechProcess.Execute("ffprobe.exe",new[]{"-v","error","-select_streams","v:0","-show_entries",
                    "stream=width,height","-of","csv=p=0:s=x",path},deadline.Token);
                string[] size=info.Trim().Split('x');
                int width,height;
                if(size.Length==2&&int.TryParse(size[0],out width)&&int.TryParse(size[1],out height))
                    return ResolutionWarning(quality,width,height);
            }catch(IOException){}
            catch(InvalidOperationException){}
            catch(System.ComponentModel.Win32Exception){}
            catch(OperationCanceledException){}
        }
        return "";
    }
}
