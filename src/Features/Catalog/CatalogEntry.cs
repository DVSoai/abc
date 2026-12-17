using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

internal sealed class CatalogEntry {
    public string Title, Detail, Uri, Cover;
    public string[] Pages;
    public List<CatalogEntry> Children;
}

internal static class MangaSource {
    internal const string JsonName="Danh mục JSON";
    internal static readonly string[] Names={"MangaDex","Weeb Central",MangaCreatorsCatalog.Source,"MangaTown","MangaKatana",JsonName};
    internal static string BrowserHome(string source) {
        switch(source) {
            case "Weeb Central": return "https://weebcentral.com/";
            case "MangaTown": return "https://www.mangatown.com/";
            case "MangaKatana": return "https://mangakatana.com/";
            default: return null;
        }
    }
    internal static string DownloadLimit(string source) {
        if(BrowserHome(source)!=null)return source+": chưa có đường tải chương được xác minh trong bản clone.";
        return null;
    }
    static JavaScriptSerializer Json {get{return new JavaScriptSerializer{MaxJsonLength=1048576};}}

    internal static List<CatalogEntry> Search(string source,string location,string query,int page) {
        if(source==MangaCreatorsCatalog.Source)return MangaCreatorsCatalog.Search(query,page);
        string limit=DownloadLimit(source);
        if(limit!=null)throw new NotSupportedException(limit);
        if(source!=JsonName)return MangaCatalogBackend.Search(source,query,page);
        Uri feed;
        if(!Uri.TryCreate(location,UriKind.Absolute,out feed)||
            (feed.Scheme!="https" && !(feed.Scheme=="http"&&feed.IsLoopback)) || feed.UserInfo.Length>0)
            throw new ArgumentException("Nhập URL HTTPS của danh mục JSON.");
        var req=(HttpWebRequest)WebRequest.Create(feed);
        req.Accept="application/json";req.Timeout=req.ReadWriteTimeout=15000;
        req.AllowAutoRedirect=false;
        IEnumerable<object> data;
        using(var response=(HttpWebResponse)req.GetResponse())
        using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
            var buffer=new char[1048577];
            int count=reader.ReadBlock(buffer,0,buffer.Length);
            if(count==buffer.Length)throw new IOException("Danh mục JSON lớn hơn 1 MiB.");
            var root=Json.Deserialize<Dictionary<string,object>>(new string(buffer,0,count));
            data=ReadArray(root,"titles");
        }
        return data.OfType<Dictionary<string,object>>().Where(row=>ReadText(row,"title").IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0)
            .Skip((page-1)*18).Take(18).Select(row=>{
                string title=ReadText(row,"title");
                var chapters=ReadArray(row,"chapters").OfType<Dictionary<string,object>>().Select(ch=>new CatalogEntry{
                    Title=ReadText(ch,"title"),Detail=title,Pages=ReadArray(ch,"pages").Select(item=>Resolve(feed,Convert.ToString(item))).Where(url=>url!=null).ToArray()
                }).Where(ch=>ch.Pages.Length>0&&ch.Pages.Length<=300).ToArray();
                return new CatalogEntry{Title=title,Detail=chapters.Length+" chương",Cover=Resolve(feed,ReadText(row,"cover")),
                    Children=chapters.ToList()};
            }).ToList();
    }
    static IEnumerable<object> ReadArray(Dictionary<string,object> row,string key) {
        object value;
        if(row==null || !row.TryGetValue(key,out value) || value is string || value is IDictionary || !(value is IEnumerable))
            throw new IOException("Danh mục JSON cần mảng "+key+".");
        return ((IEnumerable)value).Cast<object>();
    }
    static string ReadText(Dictionary<string,object> row,string key){object value;return row.TryGetValue(key,out value)?Convert.ToString(value):"";}
    static string Resolve(Uri location,string value) {
        if(value.Length==0)return null;
        var url=new Uri(location,value);
        if((url.Scheme!="https" && !(url.Scheme=="http"&&url.IsLoopback)) || url.UserInfo.Length>0)throw new IOException("Liên kết trong danh mục phải dùng HTTPS.");
        return url.AbsoluteUri;
    }
    internal static List<CatalogEntry> Chapters(string source,CatalogEntry title) {
        if(source==MangaCreatorsCatalog.Source)return MangaCreatorsCatalog.Chapters(title);
        if(source!=JsonName)return MangaCatalogBackend.Chapters(title);
        return title.Children;
    }
    internal static string[] Pages(string source,CatalogEntry chapter) {
        if(source==MangaCreatorsCatalog.Source)return MangaCreatorsCatalog.ResolvePages(chapter);
        return source==JsonName?chapter.Pages:MangaCatalogBackend.ResolvePages(chapter);
    }

}

