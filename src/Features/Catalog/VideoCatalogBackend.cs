using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

internal static class VideoCatalogBackend {
    internal const string ArchiveSource = "Internet Archive";
    internal const string CommonsSource = "Wikimedia Commons";
    const int ArchivePageSize = 8;
    const int CommonsPageSize = 16;
    const int JsonLimit = 2 * 1024 * 1024;

    // Catalog pages are one-based. Run the synchronous lookup away from the UI thread.
    internal static List<CatalogEntry> Search(string source, string query, int page) {
        return Search(source, query, page, GetJson);
    }

    internal static List<CatalogEntry> Search(string source, string query, int page, Func<string, object> fetch) {
        if (page < 1 || page > 1000) throw new ArgumentOutOfRangeException("page");
        query = (query ?? "").Trim();
        if (query.Length > 200) throw new ArgumentException("Tối đa 200 ký tự tìm kiếm.", "query");

        if (string.Equals(source, ArchiveSource, StringComparison.OrdinalIgnoreCase)) return SearchArchive(query, page, fetch);
        if (string.Equals(source, CommonsSource, StringComparison.OrdinalIgnoreCase)) return SearchCommons(query, page, fetch);
        throw new ArgumentException("Nguồn video chưa hỗ trợ.", "source");
    }

    static List<CatalogEntry> SearchArchive(string query, int page, Func<string, object> fetch) {
        // Internet Archive advanced search and Item Metadata API use public JSON.
        string filter = "mediatype:movies AND NOT access-restricted-item:true";
        filter += query.Length == 0 ? " AND collection:prelinger" : " AND \"" + query.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        string url = "https://archive.org/advancedsearch.php?q=" + Encode(filter) +
            "&fl%5B%5D=identifier&fl%5B%5D=title&fl%5B%5D=year&rows=" + Number(ArchivePageSize) +
            "&page=" + Number(page) + "&output=json";
        if (query.Length == 0) url += "&sort%5B%5D=downloads%20desc";
        object search = fetch(url);
        RequireSuccess(search);
        object response = Read(search, "response");
        if (response == null) throw new IOException("Internet Archive không trả danh sách kết quả.");

        var results = new List<CatalogEntry>();
        var identifiers = new HashSet<string>(StringComparer.Ordinal);
        foreach (object doc in Items(Read(response, "docs")).Take(ArchivePageSize)) {
            string identifier = StringValue(Read(doc, "identifier"));
            if (!SafeSegment(identifier) || !identifiers.Add(identifier)) continue;
            string encoded = Encode(identifier);
            object item = fetch("https://archive.org/metadata/" + encoded);
            RequireSuccess(item);
            object metadata = Read(item, "metadata");
            if (True(Read(item, "is_dark")) || True(Read(metadata, "access-restricted-item"))) continue;

            object video = Items(Read(item, "files"))
                .Where(file => !True(Read(file, "private")) && IsMediaPath(StringValue(Read(file, "name"))))
                .Where(file => FileParts(StringValue(Read(file, "name"))).All(SafeSegment))
                .OrderBy(file => FormatOrder(StringValue(Read(file, "name"))))
                .ThenBy(file => PositiveSize(Read(file, "size")))
                .FirstOrDefault();
            if (video == null) continue;
            string fileName = StringValue(Read(video, "name"));
            string title = FirstText(Read(doc, "title"), Read(metadata, "title"), identifier);
            string detail = FirstText(Read(doc, "year"), Read(metadata, "year"));
            string format = FirstText(Read(video, "format"), Extension(fileName).ToUpperInvariant());
            long bytes = PositiveSize(Read(video, "size"));
            results.Add(new CatalogEntry {
                Title = title,
                Detail = Metadata(ArchiveSource, detail, format, bytes),
                Uri = "https://archive.org/download/" + encoded + "/" + string.Join("/", FileParts(fileName).Select(Encode)),
                Cover = "https://archive.org/services/img/" + encoded,
                Pages = new string[0]
            });
        }
        return results;
    }

    static List<CatalogEntry> SearchCommons(string query, int page, Func<string, object> fetch) {
        // Commons CirrusSearch supports filetype:video in the File namespace.
        string search = (query.Length == 0 ? "nature" : query) + " filetype:video";
        string url = "https://commons.wikimedia.org/w/api.php?action=query&format=json&formatversion=2" +
            "&generator=search&gsrnamespace=6&gsrlimit=" + Number(CommonsPageSize) +
            "&gsroffset=" + Number((page - 1) * CommonsPageSize) +
            "&gsrsearch=" + Encode(search) + "&prop=imageinfo&iiprop=url%7Cmime%7Cmediatype%7Csize&iiurlwidth=320";
        object result = fetch(url);
        RequireSuccess(result);
        var entries = new List<CatalogEntry>();
        var addresses = new HashSet<string>(StringComparer.Ordinal);
        foreach (object file in Items(Read(Read(result, "query"), "pages"))
            .OrderBy(hit => NumericOrder(Read(hit, "index")))) {
            object info = Items(Read(file, "imageinfo")).FirstOrDefault();
            string mime = StringValue(Read(info, "mime"));
            string type = StringValue(Read(info, "mediatype"));
            string address = WikimediaAsset(Read(info, "url"));
            if (address.Length == 0 || !addresses.Add(address)) continue;
            var uri = new Uri(address);
            if (!mime.StartsWith("video/", StringComparison.OrdinalIgnoreCase) &&
                !(type.Equals("VIDEO", StringComparison.OrdinalIgnoreCase) && Extension(uri.AbsolutePath) == "ogv")) continue;
            if (!IsMediaPath(uri.AbsolutePath)) continue;
            string title = FirstText(Read(file, "title"), Uri.UnescapeDataString(uri.Segments.Last()));
            if (title.StartsWith("File:", StringComparison.OrdinalIgnoreCase)) title = title.Substring(5);
            entries.Add(new CatalogEntry {
                Title = title,
                Detail = Metadata(CommonsSource, "", Extension(uri.AbsolutePath).ToUpperInvariant(), PositiveSize(Read(info, "size"))),
                Uri = address,
                Cover = WikimediaAsset(Read(info, "thumburl")),
                Pages = new string[0]
            });
        }
        return entries;
    }

    static object GetJson(string address) {
        var serializer = new JavaScriptSerializer { MaxJsonLength = JsonLimit, RecursionLimit = 32 };
        return serializer.DeserializeObject(PublicCatalogHttp.Json(address,JsonLimit));
    }
    static void RequireSuccess(object response) {
        if (Read(response, "error") != null) throw new IOException("Nguồn danh mục trả về lỗi.");
    }

    static object Read(object item, string key) {
        var dictionary = item as IDictionary<string, object>;
        object value;
        return dictionary != null && dictionary.TryGetValue(key, out value) ? value : null;
    }

    static IEnumerable<object> Items(object value) {
        return value as object[] ?? new object[0];
    }

    static string StringValue(object value) {
        return value is string || value is ValueType ? Convert.ToString(value, CultureInfo.InvariantCulture).Trim() : "";
    }

    static string FirstText(params object[] values) {
        foreach (object value in values) {
            string candidate = value is object[] ? FirstText((object[])value) : StringValue(value);
            if (candidate.Length != 0) return candidate;
        }
        return "";
    }

    static bool True(object value) {
        string text = StringValue(value);
        return text.Equals("true", StringComparison.OrdinalIgnoreCase) || text == "1" || text.Equals("yes", StringComparison.OrdinalIgnoreCase);
    }

    static string Metadata(string source, string year, string format, long bytes) {
        string size = bytes > 0 && bytes < long.MaxValue ? (bytes / 1048576.0).ToString("0.##", CultureInfo.CurrentCulture) + " MiB" : "";
        return string.Join(" · ", new[] { source, year, format, size }.Where(part => part.Length > 0));
    }

    static string WikimediaAsset(object value) {
        Uri result;
        return Uri.TryCreate(StringValue(value), UriKind.Absolute, out result) &&
            result.Scheme == Uri.UriSchemeHttps &&
            result.Host.Equals("upload.wikimedia.org", StringComparison.OrdinalIgnoreCase) &&
            result.UserInfo.Length == 0 ? result.AbsoluteUri : "";
    }

    static bool SafeSegment(string value) {
        return value.Length > 0 && value != "." && value != ".." &&
            value.IndexOfAny(new[] { '/', '\\' }) < 0 && !value.Any(char.IsControl);
    }

    static string[] FileParts(string value) { return value.Split('/'); }
    static string Encode(string value) { return Uri.EscapeDataString(value); }
    static string Number(int value) { return value.ToString(CultureInfo.InvariantCulture); }

    static string Extension(string path) {
        int dot = path.LastIndexOf('.');
        return dot < 0 || dot < path.LastIndexOf('/') ? "" : path.Substring(dot + 1).ToLowerInvariant();
    }

    static bool IsMediaPath(string path) { return FormatOrder(path) < 3; }

    static int FormatOrder(string path) {
        switch (Extension(path)) {
            case "mp4": return 0;
            case "webm": return 1;
            case "ogv": return 2;
            default: return 3;
        }
    }

    static long PositiveSize(object value) {
        long count;
        return long.TryParse(StringValue(value), NumberStyles.None, CultureInfo.InvariantCulture, out count) && count > 0 ? count : long.MaxValue;
    }

    static int NumericOrder(object value) {
        int index;
        return int.TryParse(StringValue(value), NumberStyles.None, CultureInfo.InvariantCulture, out index) ? index : int.MaxValue;
    }
}

