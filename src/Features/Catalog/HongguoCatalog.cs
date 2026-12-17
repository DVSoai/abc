using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

internal sealed class HongguoTopic {
    public string Slug, Label;
    public override string ToString() { return Label; }
}

internal sealed class HongguoSeries {
    public string Title, Cover, Address;
    public int Episodes;
    public string[] Tags;
}

internal sealed class HongguoCatalogPage {
    public List<HongguoTopic> Topics=new List<HongguoTopic>();
    public List<HongguoSeries> Series=new List<HongguoSeries>();
    public bool HasNext;
}

internal sealed class HongguoEpisode {
    internal int Number;
    internal string Address;
    public override string ToString() {return "Tập "+Number;}
}

internal static class HongguoCatalog {
    const string Origin="https://hongguoduanju.com";
    static readonly string[] Categories={"comic-drama","real-drama","ai-drama"};
    static readonly Regex Links=new Regex(@"<a\b(?<attrs>[^>]*?)>(?<body>.*?)</a\s*>",
        RegexOptions.IgnoreCase|RegexOptions.Singleline);
    static readonly Regex Pictures=new Regex(@"<img\b(?<attrs>[^>]*?)>",RegexOptions.IgnoreCase);
    static readonly Dictionary<string,string> TopicLabels=new Dictionary<string,string>{
        {"玄幻","Huyền huyễn"},{"剧情","Chính kịch"},{"奇幻","Kỳ ảo"},{"科幻","Khoa học viễn tưởng"},
        {"冒险","Phiêu lưu"},{"动作","Hành động"},{"综艺","Giải trí"},{"爱情","Tình cảm"},
        {"年代","Phim thời kỳ"},{"传奇","Truyền kỳ"},{"成长","Trưởng thành"},{"家庭","Gia đình"},
        {"家族","Gia tộc"},{"萌宝","Em bé"},{"悬疑","Bí ẩn"},{"惊悚","Giật gân"},{"恐怖","Kinh dị"},
        {"志怪","Chí quái"},{"古装","Cổ trang"},{"都市","Đô thị"},{"青春","Thanh xuân"},
        {"喜剧","Hài kịch"},{"灾难","Thảm họa"},{"战争","Chiến tranh"},{"魔幻","Ma huyễn"}
    };

    internal static HongguoCatalogPage Read(int category,string topic,int page) {
        if(category<0 || category>=Categories.Length || page<1)throw new ArgumentOutOfRangeException();
        if(!String.IsNullOrEmpty(topic) && !Regex.IsMatch(topic,@"^[a-z0-9-]+$"))
            throw new ArgumentException("Chủ đề Hongguo không hợp lệ.");
        string root="/category/"+Categories[category];
        string path=String.IsNullOrEmpty(topic)?root:root+"/"+topic;
        string url=Origin+path+(page==1?"":"?page="+page);
        Func<HongguoCatalogPage> fetch=()=>Parse(ReadHtml(url),root,path,page);
        return page==1?CatalogDiskCache.FirstPage("hongguo\n"+url,fetch):fetch();
    }

    internal static HongguoCatalogPage Parse(string html,string root,string path,int page) {
        var result=new HongguoCatalogPage();
        result.Topics.Add(new HongguoTopic{Slug="",Label="Tất cả chủ đề"});
        var seenTopics=new HashSet<string>(StringComparer.Ordinal);
        var seenSeries=new HashSet<string>(StringComparer.Ordinal);
        foreach(Match anchor in Links.Matches(html)) {
            string href=Attribute(anchor.Groups["attrs"].Value,"href");
            string body=anchor.Groups["body"].Value;
            if(href==path+"?page="+(page+1))result.HasNext=true;
            if(href.StartsWith(root+"/",StringComparison.Ordinal)) {
                string slug=href.Substring(root.Length+1);
                if(!Regex.IsMatch(slug,@"^[a-z0-9-]+$") || !seenTopics.Add(slug))continue;
                string name=Plain(body), translated;
                if(name.Length>0)result.Topics.Add(new HongguoTopic{Slug=slug,Label=TopicLabels.TryGetValue(name,out translated)?translated:name});
                continue;
            }
            if(!Regex.IsMatch(href,@"^/detail\?series_id=[0-9]{8,24}$") || !seenSeries.Add(href))continue;
            string title=TextWithClass(body,"p","pc-title-").FirstOrDefault();
            if(String.IsNullOrWhiteSpace(title))continue;
            string episodeText=TextWithClass(body,"p","pc-episode-").FirstOrDefault()??"";
            int count;
            Int32.TryParse(Regex.Match(episodeText,@"[0-9]+").Value,out count);
            string cover=Pictures.Matches(body).Cast<Match>().Select(match=>match.Groups["attrs"].Value)
                .Where(attrs=>Attribute(attrs,"alt")==title).Select(attrs=>Attribute(attrs,"src")).FirstOrDefault();
            result.Series.Add(new HongguoSeries{Address=Origin+href,Title=title,Cover=PublicCover(cover),Episodes=count,
                Tags=TextWithClass(body,"span","pc-tag-text-").ToArray()});
        }
        if(result.Series.Count==0 && result.Topics.Count==1)
            throw new IOException("Hongguo chưa trả danh mục có thể đọc.");
        return result;
    }

    internal static List<HongguoEpisode> ReadEpisodes(HongguoSeries series) {
        if(!Regex.IsMatch(series.Address,@"^https://hongguoduanju\.com/detail\?series_id=[0-9]{8,24}$"))
            throw new ArgumentException("Địa chỉ bộ phim Hongguo không hợp lệ.");
        return ParseEpisodes(ReadHtml(series.Address));
    }

    internal static List<HongguoEpisode> ParseEpisodes(string html) {
        var episodes=new SortedDictionary<int,HongguoEpisode>();
        foreach(Match anchor in Links.Matches(html)) {
            string attrs=anchor.Groups["attrs"].Value;
            string href=Attribute(attrs,"href");
            int episode;
            if(Regex.IsMatch(href,@"^/player/[0-9]{8,24}$")
                && Attribute(attrs,"class").Contains("pc-episode-cell-")
                && Int32.TryParse(Plain(anchor.Groups["body"].Value),out episode)
                && episode>0 && !episodes.ContainsKey(episode))
                episodes.Add(episode,new HongguoEpisode{Number=episode,Address=Origin+href});
        }
        return episodes.Values.ToList();
    }

    static IEnumerable<string> TextWithClass(string body,string tag,string prefix) {
        foreach(Match item in Regex.Matches(body,"<"+tag+@"\b(?<attrs>[^>]*?)>(?<text>.*?)</"+tag+">",RegexOptions.Singleline))
            if(Attribute(item.Groups["attrs"].Value,"class").Split(' ').Any(name=>name.StartsWith(prefix,StringComparison.Ordinal)))
                yield return Plain(item.Groups["text"].Value);
    }

    static string Attribute(string attrs,string key) {
        return WebUtility.HtmlDecode(Regex.Match(attrs,@"(?:^|\s)"+key+"=\"([^\"]*)\"",RegexOptions.IgnoreCase).Groups[1].Value);
    }

    static string Plain(string html) {
        return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html,"<[^>]*>"," ")),@"\s+"," ").Trim();
    }

    static string PublicCover(string address) {
        Uri uri;
        if(!Uri.TryCreate(address,UriKind.Absolute,out uri) || uri.Scheme!="https" || !uri.IsDefaultPort || uri.UserInfo.Length!=0)
            return null;
        return uri.IdnHost.EndsWith(".byteimg.com",StringComparison.OrdinalIgnoreCase)?uri.AbsoluteUri:null;
    }

    static string ReadHtml(string address) {
        const int max=2097152;
        string file=Path.Combine(Path.GetTempPath(),"rinachi-hongguo-"+Guid.NewGuid().ToString("N")+".html");
        try {
            string type=PublicCatalogHttp.Fetch(address,file,"text/html",false,max,22);
            if(!type.StartsWith("text/html",StringComparison.OrdinalIgnoreCase)||new FileInfo(file).Length>max)
                throw new IOException("Hongguo trả nội dung danh mục không hợp lệ.");
            return File.ReadAllText(file);
        } finally {File.Delete(file);}
    }
}
