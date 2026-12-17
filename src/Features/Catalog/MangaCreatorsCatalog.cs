using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

internal static class MangaCreatorsCatalog {
    internal const string Source = "MANGA Plus Creators";
    static readonly Uri Home = new Uri("https://mangaplus-creators.jp/");
    static readonly Regex Anchors = new Regex(@"<a\b(?<attrs>[^>]*?)>(?<body>.*?)</a\s*>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
    static readonly Regex Attributes = new Regex(@"(?<name>[\w:-]+)\s*=\s*(?:""(?<value>[^""]*)""|'(?<value>[^']*)')",
        RegexOptions.CultureInvariant);
    static readonly Regex EpisodePath = new Regex(@"^/episodes/[A-Za-z0-9_-]{1,80}/?$",
        RegexOptions.CultureInvariant);
    const int BodySize = 2 * 1024 * 1024;

    internal static List<CatalogEntry> Search(string query, int page) {
        if (page > 1) return new List<CatalogEntry>();
        query = (query ?? "").Trim();
        string relative = query.Length == 0
            ? "titles/recent/"
            : "keywords/?q=" + Uri.EscapeDataString(query) + "&t=work";
        return ParseCatalogue(Get(new Uri(Home, relative)));
    }

    internal static List<CatalogEntry> Chapters(CatalogEntry title) {
        if (title == null || EpisodeUrl(title.Uri) == null) {
            throw new ArgumentException("Cần một kết quả xuất bản công khai từ MANGA Plus Creators.");
        }

        // The public work listing links directly to a published episode, not a full chapter feed.
        return new List<CatalogEntry> {
            new CatalogEntry { Title = title.Title, Detail = title.Detail, Uri = title.Uri,
                Cover = title.Cover, Pages = new string[0] }
        };
    }

    internal static string[] ResolvePages(CatalogEntry chapter) {
        throw new NotSupportedException("MANGA Plus Creators: chọn Mở nguồn để đọc chương công khai trên trang của nhà phát hành.");
    }

    internal static List<CatalogEntry> ParseCatalogue(string html) {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        var titles = new List<KeyValuePair<string, string>>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match anchor in Anchors.Matches(html)) {
            string address = null;
            bool title = false;
            foreach (Match attribute in Attributes.Matches(anchor.Groups["attrs"].Value)) {
                string name = attribute.Groups["name"].Value;
                string value = attribute.Groups["value"].Value;
                if (name.Equals("href", StringComparison.OrdinalIgnoreCase))
                    address = EpisodeUrl(WebUtility.HtmlDecode(value));
                else if (name.Equals("class", StringComparison.OrdinalIgnoreCase))
                    title = Regex.Split(value, @"\s+").Contains("title-area", StringComparer.Ordinal);
            }
            if (address == null) continue;
            string label = WebUtility.HtmlDecode(Regex.Replace(anchor.Groups["body"].Value, "<[^>]*>", " "));
            label = Regex.Replace(label, @"\s+", " ").Trim();
            if (label.Length == 0) continue;
            if (title && seen.Add(address)) titles.Add(new KeyValuePair<string, string>(address, label));
            if (!title && (label.StartsWith("#", StringComparison.Ordinal) || label.Equals("One-shot", StringComparison.OrdinalIgnoreCase)))
                labels[address] = label;
        }

        var entries = new List<CatalogEntry>();
        foreach (var title in titles.Take(40)) {
            string chapter;
            labels.TryGetValue(title.Key, out chapter);
            entries.Add(new CatalogEntry {
                Title = title.Value,
                Detail = Source + (String.IsNullOrEmpty(chapter) ? "" : " · " + chapter) + " · Đọc trên trang nguồn",
                Uri = title.Key,
                Pages = new string[0]
            });
        }
        return entries;
    }

    static string EpisodeUrl(string value) {
        Uri link;
        if (String.IsNullOrWhiteSpace(value) || !Uri.TryCreate(Home, value, out link)
            || !link.Host.Equals(Home.Host, StringComparison.OrdinalIgnoreCase) || link.Scheme != Uri.UriSchemeHttps
            || !link.IsDefaultPort || link.UserInfo.Length > 0 || !EpisodePath.IsMatch(link.AbsolutePath))
            return null;
        return new Uri(Home, link.AbsolutePath.TrimEnd('/') + "/").AbsoluteUri;
    }

    static string Get(Uri url) {
        string temporary = Path.Combine(Path.GetTempPath(), "rinachi-creators-" + Guid.NewGuid().ToString("N") + ".html");
        try {
            string contentType = PublicCatalogHttp.Fetch(url.AbsoluteUri, temporary, "text/html", false, BodySize, 20);
            if (!contentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase))
                throw new IOException("MANGA Plus Creators không trả trang HTML.");
            if (new FileInfo(temporary).Length > BodySize)
                throw new IOException("Danh mục vượt giới hạn dung lượng.");
            return File.ReadAllText(temporary);
        } finally {
            File.Delete(temporary);
        }
    }
}
