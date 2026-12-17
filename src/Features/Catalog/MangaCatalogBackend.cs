using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

internal static class MangaCatalogBackend {
    internal const string MangaDexSource = "MangaDex";
    const string Api = "https://api.mangadex.org";
    const string Website = "https://mangadex.org";
    const int SearchSize = 24;
    const int FeedSize = 100;
    const int MaximumResponseChars = 4 * 1024 * 1024;

    internal static List<CatalogEntry> Search(string source, string query, int page) {
        if (!String.Equals(source, MangaDexSource, StringComparison.OrdinalIgnoreCase)) {
            throw new ArgumentException("Nguồn manga này chưa được cấu hình.", "source");
        }
        page = Math.Max(1, page);
        if (page > 416) return new List<CatalogEntry>();

        string title = (query ?? "").Trim();
        string request = "/manga?limit=" + SearchSize.ToString(CultureInfo.InvariantCulture)
            + "&offset=" + ((page - 1) * SearchSize).ToString(CultureInfo.InvariantCulture)
            + "&includes%5B%5D=cover_art&contentRating%5B%5D=safe";
        if (title.Length > 0) {
            request += "&title=" + Uri.EscapeDataString(title) + "&order%5Brelevance%5D=desc";
        } else {
            request += "&order%5BfollowedCount%5D=desc";
        }

        return ParseTitles(Get(request));
    }

    internal static List<CatalogEntry> Chapters(CatalogEntry title) {
        string mangaId = EntityId(title, "title");
        string request = "/manga/" + mangaId + "/feed?limit=" + FeedSize.ToString(CultureInfo.InvariantCulture)
            + "&includes%5B%5D=scanlation_group&order%5Bchapter%5D=desc&order%5BpublishAt%5D=desc"
            + "&includeFutureUpdates=0&includeEmptyPages=0&includeExternalUrl=0&contentRating%5B%5D=safe";
        return ParseChapters(Get(request), title.Cover);
    }

    internal static string[] ResolvePages(CatalogEntry chapter) {
        string chapterId = EntityId(chapter, "chapter");
        // MangaDex@Home supplies a temporary base URL. Resolve it at the point of use.
        return ParsePages(Get("/at-home/server/" + chapterId + "?forcePort443=true"));
    }

    internal static List<CatalogEntry> ParseTitles(Dictionary<string, object> response) {
        var entries = new List<CatalogEntry>();
        foreach (object item in ArrayValue(response, "data")) {
            var entity = item as Dictionary<string, object>;
            var attributes = Child(entity, "attributes");
            string id = ValidId(Text(entity, "id"));
            if (id == null || Text(entity, "type") != "manga") continue;

            string title = Localized(Child(attributes, "title"));
            if (title.Length == 0) title = id;

            string cover = null;
            foreach (object relationship in ArrayValue(entity, "relationships")) {
                var relation = relationship as Dictionary<string, object>;
                if (Text(relation, "type") != "cover_art") continue;
                string filename = Text(Child(relation, "attributes"), "fileName");
                if (IsPathSegment(filename)) {
                    cover = "https://uploads.mangadex.org/covers/" + id + "/" + Uri.EscapeDataString(filename) + ".256.jpg";
                }
                break;
            }

            string status = Text(attributes, "status");
            string year = Text(attributes, "year");
            entries.Add(new CatalogEntry {
                Title = title,
                Detail = JoinDetails("MangaDex", year, status),
                Uri = Website + "/title/" + id,
                Cover = cover
            });
        }
        return entries;
    }

    internal static List<CatalogEntry> ParseChapters(Dictionary<string, object> response, string cover) {
        var entries = new List<CatalogEntry>();
        foreach (object item in ArrayValue(response, "data")) {
            var entity = item as Dictionary<string, object>;
            var attributes = Child(entity, "attributes");
            string id = ValidId(Text(entity, "id"));
            if (id == null || Text(entity, "type") != "chapter"
                || Text(attributes, "externalUrl").Length > 0) continue;

            string number = Text(attributes, "chapter");
            string volume = Text(attributes, "volume");
            string name = Text(attributes, "title");
            string language = Text(attributes, "translatedLanguage");
            string group = String.Join(", ", ScanlationGroups(entity));
            entries.Add(new CatalogEntry {
                Title = JoinDetails((volume.Length > 0 ? "Tập " + volume + " / " : "")
                    + (number.Length > 0 ? "Chương " + number : "Chương lẻ"), name),
                Detail = JoinDetails("MangaDex", language, group),
                Uri = Website + "/chapter/" + id,
                Cover = cover
            });
        }
        return entries;
    }

    internal static string[] ParsePages(Dictionary<string, object> response) {
        Uri node;
        if (!Uri.TryCreate(Text(response, "baseUrl"), UriKind.Absolute, out node)
            || node.Scheme != Uri.UriSchemeHttps || !node.IsDefaultPort
            || node.UserInfo.Length > 0 || node.Query.Length > 0 || node.Fragment.Length > 0
            || !IsMangaDexHost(node.DnsSafeHost)) {
            throw new IOException("Địa chỉ máy chủ ảnh MangaDex không hợp lệ.");
        }

        var chapter = Child(response, "chapter");
        string hash = Text(chapter, "hash");
        if (!IsPathSegment(hash)) throw new IOException("MangaDex không cung cấp mã chương hợp lệ.");
        string mode = "data";
        object[] pages = ArrayValue(chapter, "data");
        if (pages.Length == 0) {
            mode = "data-saver";
            pages = ArrayValue(chapter, "dataSaver");
        }
        if (pages.Length == 0) throw new IOException("MangaDex không cung cấp trang ảnh cho chương này.");

        string prefix = node.AbsoluteUri.TrimEnd('/') + "/" + mode + "/" + Uri.EscapeDataString(hash) + "/";
        var links = new List<string>(pages.Length);
        foreach (object entry in pages) {
            string name = entry as string;
            if (!IsPathSegment(name)) throw new IOException("Tên trang do MangaDex trả về không hợp lệ.");
            links.Add(prefix + Uri.EscapeDataString(name));
        }
        return links.ToArray();
    }

    static Dictionary<string, object> Get(string path) {
        var serializer = new JavaScriptSerializer { MaxJsonLength = MaximumResponseChars };
        var json=serializer.DeserializeObject(PublicCatalogHttp.Json(Api+path,MaximumResponseChars)) as Dictionary<string,object>;
        if(json==null || Text(json,"result")!="ok")throw new IOException("MangaDex không trả về kết quả hợp lệ.");
        return json;
    }
    static string EntityId(CatalogEntry entry, string kind) {
        Uri link;
        if (entry != null && Uri.TryCreate(entry.Uri, UriKind.Absolute, out link)
            && link.Scheme == Uri.UriSchemeHttps && link.Host == "mangadex.org") {
            string[] parts = link.AbsolutePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && parts[0] == kind) {
                string id = ValidId(parts[1]);
                if (id != null) return id;
            }
        }
        throw new ArgumentException("Liên kết MangaDex không hợp lệ.", "entry");
    }

    static string ValidId(string value) {
        Guid id;
        return Guid.TryParseExact(value, "D", out id) ? id.ToString("D") : null;
    }

    static bool IsMangaDexHost(string host) {
        return host.Equals("mangadex.org", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".mangadex.org", StringComparison.OrdinalIgnoreCase)
            || host.Equals("mangadex.network", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".mangadex.network", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsPathSegment(string value) {
        return !String.IsNullOrEmpty(value) && value != "." && value != ".."
            && value.IndexOfAny(new[] { '/', '\\', '?', '#', '%' }) < 0;
    }

    static IEnumerable<string> ScanlationGroups(Dictionary<string, object> entity) {
        foreach (object item in ArrayValue(entity, "relationships")) {
            var relation = item as Dictionary<string, object>;
            if (Text(relation, "type") != "scanlation_group") continue;
            string name = Text(Child(relation, "attributes"), "name");
            string id = ValidId(Text(relation, "id"));
            if (name.Length > 0) yield return name;
            else if (id != null) yield return "Nhóm " + id;
        }
    }

    static string JoinDetails(params string[] parts) {
        return String.Join(" · ", parts.Where(piece => piece.Length > 0));
    }

    static string Localized(Dictionary<string, object> titles) {
        foreach (string lang in new[] { "vi", "en", "ja-ro", "ja" }) {
            string title = Text(titles, lang);
            if (title.Length > 0) return title;
        }
        if (titles != null) {
            foreach (object value in titles.Values) {
                string title = value as string;
                if (!String.IsNullOrWhiteSpace(title)) return title;
            }
        }
        return "";
    }

    static Dictionary<string, object> Child(Dictionary<string, object> source, string key) {
        object value;
        return source != null && source.TryGetValue(key, out value) ? value as Dictionary<string, object> : null;
    }

    static object[] ArrayValue(Dictionary<string, object> source, string key) {
        object value;
        return source != null && source.TryGetValue(key, out value) ? value as object[] ?? new object[0] : new object[0];
    }

    static string Text(Dictionary<string, object> source, string key) {
        object value;
        return source != null && source.TryGetValue(key, out value) && value != null
            ? Convert.ToString(value, CultureInfo.InvariantCulture) : "";
    }
}


