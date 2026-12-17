using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal static class BiliPublicMp4 {
    const string Api="https://api.bilibili.com";
    const string Player="https://www.bilibili.com/";

    internal static bool CanUse(string address) {
        var url=new Uri(address);
        return (url.Host=="www.bilibili.com" || url.Host=="bilibili.com" || url.Host=="m.bilibili.com")
            && Regex.IsMatch(url.AbsolutePath,@"^/video/BV[0-9A-Za-z]{10}/?$");
    }

    internal static void Download(string address,string file,string quality="best") {
        var page=new Uri(address);
        string bvid=page.AbsolutePath.TrimEnd('/').Substring("/video/".Length);
        var part=Regex.Match(page.Query,@"(?:^\?|&)p=([0-9]+)(?:&|$)");
        int pageNumber=1;
        if(part.Success && (!Int32.TryParse(part.Groups[1].Value,out pageNumber) || pageNumber<1))
            throw new IOException("Số phần của video BiliBili không hợp lệ.");
        var meta=Data("/x/web-interface/view?bvid="+bvid);
        var pages=ArrayField(meta,"pages");
        if(pageNumber>pages.Length)throw new IOException("Không tìm thấy phần video đã chọn.");
        string cid=Field(pages[pageNumber-1] as Dictionary<string,object>,"cid");
        if(!Regex.IsMatch(cid,@"^[0-9]+$"))throw new IOException("Trình phát không trả mã phần video.");
        string level=DownloadPreferences.NormalizeQuality(quality)=="360"?"16":"32";
        var play=Data("/x/player/playurl?bvid="+bvid+"&cid="+cid+"&platform=html5&fnval=1&qn="+level);
        var urls=ArrayField(play,"durl");
        if(urls.Length!=1)throw new IOException("Trình phát công khai chưa trả một tệp MP4.");
        Uri media;
        if(!Uri.TryCreate(Field(urls[0] as Dictionary<string,object>,"url"),UriKind.Absolute,out media)
           || media.Scheme!="https" || media.UserInfo.Length!=0 || !media.IsDefaultPort
           || !media.AbsolutePath.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase) || !MediaHost(media.IdnHost))
            throw new IOException("Không xác nhận được địa chỉ MP4 do trình phát trả về.");
        string type=PublicCatalogHttp.Fetch(media.AbsoluteUri,file,"video/mp4",false,2147483648L,600,Player);
        using(var input=File.OpenRead(file)){
            var header=new byte[8];
            if(!type.StartsWith("video/mp4",StringComparison.OrdinalIgnoreCase) || input.Read(header,0,8)!=8
               || System.Text.Encoding.ASCII.GetString(header,4,4)!="ftyp")
                throw new IOException("Trình phát chưa trả tệp MP4 hợp lệ.");
            long size;
            if(Int64.TryParse(Field(urls[0] as Dictionary<string,object>,"size"),out size) && size>0 && input.Length!=size)
                throw new IOException("Tệp MP4 chưa đủ dữ liệu.");
        }
    }

    static bool MediaHost(string host) {
        return host.EndsWith(".bilivideo.com",StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".bilivideo.cn",StringComparison.OrdinalIgnoreCase)
            || host.Equals("upos-hz-mirrorakam.akamaized.net",StringComparison.OrdinalIgnoreCase);
    }

    static Dictionary<string,object> Data(string route) {
        var root=new JavaScriptSerializer{MaxJsonLength=2097152}
            .Deserialize<Dictionary<string,object>>(PublicCatalogHttp.Json(Api+route,2097152));
        string code=Field(root,"code");
        object data;
        if(code=="0" && root.TryGetValue("data",out data) && data is Dictionary<string,object>)
            return (Dictionary<string,object>)data;
        throw new IOException("Trình phát BiliBili không trả nội dung công khai (mã "+code+").");
    }

    static object[] ArrayField(Dictionary<string,object> root,string key) {
        object value;
        if(root.TryGetValue(key,out value) && value is System.Collections.IList)
            return ((System.Collections.IList)value).Cast<object>().ToArray();
        return new object[0];
    }

    static string Field(Dictionary<string,object> root,string key) {
        object value;
        return root!=null && root.TryGetValue(key,out value)?Convert.ToString(value,System.Globalization.CultureInfo.InvariantCulture):"";
    }
}


