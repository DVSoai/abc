using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

internal sealed class PublishSettings {
    public string Title{get;set;}
    public string Description{get;set;}
    public string Target{get;set;}
    public string Privacy{get;set;}
    public string Tags{get;set;}
    public string Category{get;set;}
    public string Field{get;set;}
    public string PublishAt{get;set;}
    public bool Live{get;set;}
    public bool DisableComment{get;set;}
    public bool DisableDuet{get;set;}
    public bool DisableStitch{get;set;}
    public bool Brand{get;set;}
    public bool Partnership{get;set;}
    public bool Generated{get;set;}
    public bool NotForKids{get;set;}
    internal static PublishSettings Defaults(string kind) {
        return new PublishSettings{Title="{filename}",Description="",Target="",Privacy=kind=="youtube"?"private":kind=="facebook"?"DRAFT":"",
            Tags="",Category="22",Field="file",PublishAt=""};
    }
    internal static bool IsNode(string kind){return kind=="youtube"||kind=="tiktok"||kind=="facebook"||kind=="publish-api";}
    internal static PublishSettings Read(FlowNode node) {
        return string.IsNullOrWhiteSpace(node.Value)?Defaults(node.Kind):PublishClient.Json.Deserialize<PublishSettings>(node.Value)??Defaults(node.Kind);
    }
    internal string Scope(FlowNode node){return "publish|"+node.Kind+"|"+node.Id+"|"+(Target??"").Trim();}
    internal void Validate(string kind) {
        if(kind=="publish-api") {
            PublishClient.Endpoint(Target,true);
            if(!Regex.IsMatch(Field??"",@"^[A-Za-z0-9_.-]{1,64}$"))throw new ArgumentException("Nhập tên trường tệp hợp lệ.");
        }
        if(kind=="facebook" && !Regex.IsMatch(Target??"",@"^[0-9]{1,32}$"))throw new ArgumentException("Nhập Facebook Page ID.");
        if(kind=="facebook" && Privacy!="DRAFT"&&Privacy!="PUBLISHED")throw new ArgumentException("Chọn Bản nháp hoặc Công khai.");
        if(kind=="youtube" && !new[]{"private","unlisted","public"}.Contains(Privacy))throw new ArgumentException("Chọn chế độ hiển thị YouTube.");
        if(kind=="youtube" && !Regex.IsMatch(Category??"",@"^[0-9]{1,3}$"))throw new ArgumentException("Danh mục YouTube cần là mã số.");
        if(kind=="youtube" && !string.IsNullOrWhiteSpace(PublishAt)) {
            DateTimeOffset when;
            if(Privacy!="private"||!DateTimeOffset.TryParse(PublishAt,CultureInfo.InvariantCulture,DateTimeStyles.AssumeLocal,out when)||when<=DateTimeOffset.Now)
                throw new ArgumentException("Lịch phát hành YouTube cần thời gian tương lai và quyền Riêng tư.");
        }
        if(kind=="tiktok" && Live && (string.IsNullOrWhiteSpace(Target)||
            !new[]{"SELF_ONLY","PUBLIC_TO_EVERYONE","MUTUAL_FOLLOW_FRIENDS","FOLLOWER_OF_CREATOR"}.Contains(Privacy)))
            throw new ArgumentException("Tải thông tin tài khoản TikTok và chọn quyền xem.");
        if(kind=="tiktok" && Partnership && Privacy=="SELF_ONLY")
            throw new ArgumentException("TikTok không cho đặt nội dung hợp tác thương hiệu ở chế độ Chỉ mình tôi.");
    }
}

internal static class PublishSecrets {
    internal sealed class Account {
        public string Access{get;set;}
        public string Refresh{get;set;}
        public string Client{get;set;}
        public string ClientSecret{get;set;}
        public string Label{get;set;}
    }
    static string PathFor(string scope) {
        using(var hash=SHA256.Create()) {
            var name=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(scope))).Replace("-","");
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rinachi Studio-clone","AutoCredentials",name+".dat");
        }
    }
    internal static Account Read(string scope) {
        string path=PathFor(scope);
        if(!File.Exists(path))return null;
        byte[] raw=ProtectedData.Unprotect(File.ReadAllBytes(path),Encoding.UTF8.GetBytes(scope),DataProtectionScope.CurrentUser);
        return PublishClient.Json.Deserialize<Account>(Encoding.UTF8.GetString(raw));
    }
    internal static void Save(string scope,Account value) {
        string path=PathFor(scope);Directory.CreateDirectory(Path.GetDirectoryName(path));
        if(value==null){File.Delete(path);return;}
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            byte[] raw=ProtectedData.Protect(Encoding.UTF8.GetBytes(PublishClient.Json.Serialize(value)),Encoding.UTF8.GetBytes(scope),DataProtectionScope.CurrentUser);
            File.WriteAllBytes(temporary,raw);
            if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);
        } finally{File.Delete(temporary);}
    }
}

internal sealed class PublishClient {
    internal static JavaScriptSerializer Json {get{return new JavaScriptSerializer{MaxJsonLength=1024*1024};}}
    readonly Uri fixture;
    internal PublishClient(Uri fixture=null) {
        if(fixture!=null && !fixture.IsLoopback)throw new ArgumentException("Máy chủ kiểm thử phải là loopback.");
        this.fixture=fixture;
    }
    internal static Uri Endpoint(string value,bool custom=false) {
        Uri uri;
        if(!Uri.TryCreate(value,UriKind.Absolute,out uri) || (uri.Scheme!="https"&&!(uri.Scheme=="http"&&uri.IsLoopback)) ||
           uri.UserInfo.Length>0||uri.Fragment.Length>0||(custom&&uri.Query.Length>0))
            throw new ArgumentException("Endpoint cần HTTPS, hoặc HTTP loopback để kiểm thử; không kèm thông tin đăng nhập.");
        return uri;
    }
    Uri Target(string url) {
        var uri=Endpoint(url);
        return fixture==null?uri:new Uri(fixture,uri.PathAndQuery.TrimStart('/'));
    }
    Uri Upload(string url,Func<string,bool> host) {
        Uri uri=Endpoint(url);
        if(fixture!=null && uri.IsLoopback && fixture.Authority==uri.Authority)return uri;
        if(uri.Scheme!="https" || uri.Port!=443 || !host(uri.Host))throw new IOException("Dịch vụ trả URL tải lên ngoài miền được phép.");
        return Target(url);
    }
    sealed class Reply {
        internal string Text,Location;
        internal int Status;
        internal Dictionary<string,object> Data(){return Json.Deserialize<Dictionary<string,object>>(Text)??new Dictionary<string,object>();}
    }
    static string Number(long n){return n.ToString(CultureInfo.InvariantCulture);}
    static Reply Request(Uri address,string verb,string contentType,long length,Action<Stream> write,CancellationToken cancel,
        string auth=null,params string[] headers) {
        cancel.ThrowIfCancellationRequested();
        var request=(HttpWebRequest)WebRequest.Create(address);
        request.Method=verb;request.AllowAutoRedirect=false;request.AllowWriteStreamBuffering=false;
        request.Timeout=120000;request.ReadWriteTimeout=120000;request.Accept="application/json";
        if(auth!=null)request.Headers[HttpRequestHeader.Authorization]=auth;
        for(int i=0;i<headers.Length;i+=2)request.Headers[headers[i]]=headers[i+1];
        using(cancel.Register(request.Abort))try {
            if(verb!="GET") {
                request.ContentType=contentType;request.ContentLength=length;
                if(write!=null)using(var output=request.GetRequestStream())write(output);
            }
            using(var response=(HttpWebResponse)request.GetResponse())
            using(var stream=response.GetResponseStream()) {
                int status=(int)response.StatusCode;
                if(status<200||status>=300)throw new IOException("Máy chủ xuất bản trả HTTP "+status+".");
                var buffer=new byte[8192];int size;
                using(var reply=new MemoryStream()) {
                    while((size=stream.Read(buffer,0,buffer.Length))>0) {
                        if(reply.Length+size>1024*1024)throw new IOException("Phản hồi xuất bản vượt giới hạn.");
                        reply.Write(buffer,0,size);
                    }
                    return new Reply{Status=status,Location=response.Headers[HttpResponseHeader.Location],Text=Encoding.UTF8.GetString(reply.ToArray())};
                }
            }
        }catch(WebException error) {
            cancel.ThrowIfCancellationRequested();
            using(var response=error.Response as HttpWebResponse) {
                if(response!=null)throw new IOException("Máy chủ xuất bản trả HTTP "+(int)response.StatusCode+". Kiểm tra quyền, token và định dạng video.");
            }
            throw new IOException("Không nhận được kết quả xuất bản ("+error.Status+"). Kiểm tra tài khoản trước khi chạy lại.");
        }
    }
    static Reply Message(Uri url,string body,CancellationToken cancel,string auth=null,string type="application/json; charset=utf-8",params string[] headers) {
        byte[] data=Encoding.UTF8.GetBytes(body);
        return Request(url,"POST",type,data.Length,stream=>stream.Write(data,0,data.Length),cancel,auth,headers);
    }
    static string Form(params string[] fields) {
        var values=new List<string>();
        for(int i=0;i<fields.Length;i+=2)values.Add(Uri.EscapeDataString(fields[i])+"="+Uri.EscapeDataString(fields[i+1]??""));
        return string.Join("&",values);
    }
    static string Get(Dictionary<string,object> data,string name) {
        object value;return data.TryGetValue(name,out value)?Convert.ToString(value,CultureInfo.InvariantCulture):"";
    }
    static Dictionary<string,object> Object(Dictionary<string,object> data,string name) {
        object value;return data.TryGetValue(name,out value)?value as Dictionary<string,object>??new Dictionary<string,object>():new Dictionary<string,object>();
    }
    static string Required(Dictionary<string,object> data,string name) {
        string value=Get(data,name);
        if(value.Length==0)throw new IOException("Máy chủ chưa xác nhận "+name+". Kiểm tra tài khoản trước khi chạy lại.");
        return value;
    }
    static bool True(Dictionary<string,object> data,string name){return string.Equals(Get(data,name),"true",StringComparison.OrdinalIgnoreCase);}
    static Dictionary<string,object> TikTokData(Reply reply) {
        var result=reply.Data();string code=Get(Object(result,"error"),"code");
        if(code!="ok")throw new IOException("TikTok không chấp nhận yêu cầu"+(Regex.IsMatch(code,@"^[a-z0-9_]{1,64}$")?" ("+code+")":"."));
        return Object(result,"data");
    }
    static void Copy(FileStream file,Stream output,long count,CancellationToken cancel) {
        var buffer=new byte[131072];
        while(count>0) {
            cancel.ThrowIfCancellationRequested();
            int size=file.Read(buffer,0,(int)Math.Min(buffer.Length,count));
            if(size==0)throw new EndOfStreamException("Video đã thay đổi trong lúc tải.");
            output.Write(buffer,0,size);count-=size;
        }
    }
    static string Title(PublishSettings settings,string path) {
        return (settings.Title??"").Replace("{filename}",Path.GetFileNameWithoutExtension(path)).Trim();
    }
    static string Metadata(string value,int limit) {
        value=value??"";int length=Math.Min(value.Length,limit);
        if(length>0&&char.IsHighSurrogate(value[length-1]))length--;
        return value.Substring(0,length);
    }
    internal string Publish(string platform,PublishSettings settings,string path,PublishSecrets.Account account,CancellationToken cancel,Action<string> beforeTikTok=null) {
        settings.Validate(platform);
        if(!File.Exists(path)||new FileInfo(path).Length==0)throw new IOException("Chưa có video đầu vào để đăng.");
        if(!settings.Live)return "Chạy thử · "+AutoFlow.Labels[platform]+" · "+Path.GetFileName(path);
        if(platform=="publish-api")return Custom(settings,path,account==null?null:account.Access,cancel);
        if(account==null||string.IsNullOrWhiteSpace(account.Access)&&string.IsNullOrWhiteSpace(account.Refresh))
            throw new IOException("Chưa lưu thông tin kết nối của "+AutoFlow.Labels[platform]+".");
        if(platform=="youtube")return YouTube(settings,path,account,cancel);
        if(platform=="facebook")return Facebook(settings,path,account.Access,cancel);
        if(platform=="tiktok")return TikTok(settings,path,account.Access,cancel,beforeTikTok);
        throw new ArgumentException("Nền tảng xuất bản chưa được hỗ trợ.");
    }
    internal string YouTubeAccess(PublishSecrets.Account account,CancellationToken cancel) {
        if(string.IsNullOrEmpty(account.Refresh))return account.Access;
        return Required(Message(Target("https://oauth2.googleapis.com/token"),Form("client_id",account.Client,"client_secret",account.ClientSecret,
            "refresh_token",account.Refresh,"grant_type","refresh_token"),cancel,null,"application/x-www-form-urlencoded").Data(),"access_token");
    }
    internal string YouTubeChannel(string access,CancellationToken cancel) {
        var data=Request(Target("https://www.googleapis.com/youtube/v3/channels?part=snippet&mine=true"),"GET",null,0,null,cancel,"Bearer "+access).Data();
        object values;
        var item=data.TryGetValue("items",out values)?(values as System.Collections.IEnumerable??new object[0]).Cast<object>().OfType<Dictionary<string,object>>().FirstOrDefault():null;
        if(item==null)throw new IOException("Tài khoản OAuth chưa có kênh YouTube phù hợp.");
        return Required(item,"id");
    }
    internal PublishSecrets.Account ExchangeYouTube(string client,string secret,string code,string redirect,string verifier,CancellationToken cancel) {
        var data=Message(Target("https://oauth2.googleapis.com/token"),Form("client_id",client,"client_secret",secret,"code",code,
            "redirect_uri",redirect,"code_verifier",verifier,"grant_type","authorization_code"),cancel,null,"application/x-www-form-urlencoded").Data();
        var account=new PublishSecrets.Account{Access=Required(data,"access_token"),Refresh=Get(data,"refresh_token"),Client=client,ClientSecret=secret};
        account.Label=YouTubeChannel(account.Access,cancel);
        return account;
    }
    string YouTube(PublishSettings settings,string path,PublishSecrets.Account account,CancellationToken cancel) {
        string auth="Bearer "+YouTubeAccess(account,cancel);
        if(!string.IsNullOrWhiteSpace(settings.Target) && YouTubeChannel(auth.Substring(7),cancel)!=settings.Target)
            throw new IOException("Token YouTube không khớp kênh đã chọn.");
        var state=new Dictionary<string,object>{{"privacyStatus",settings.Privacy},{"selfDeclaredMadeForKids",!settings.NotForKids}};
        if(!string.IsNullOrWhiteSpace(settings.PublishAt))
            state.Add("publishAt",DateTimeOffset.Parse(settings.PublishAt,CultureInfo.InvariantCulture,DateTimeStyles.AssumeLocal).UtcDateTime.ToString("o"));
        var metadata=new {snippet=new{title=Metadata(Title(settings,path),100),description=Metadata(settings.Description,5000),
            categoryId=settings.Category,tags=(settings.Tags??"").Split(',').Select(tag=>tag.Trim()).Where(tag=>tag.Length>0).ToArray()},status=state};
        using(var file=File.OpenRead(path)) {
            var init=Message(Target("https://www.googleapis.com/upload/youtube/v3/videos?uploadType=resumable&part=snippet,status"),Json.Serialize(metadata),
                cancel,auth,"application/json; charset=utf-8","X-Upload-Content-Length",Number(file.Length),"X-Upload-Content-Type","application/octet-stream");
            var upload=Upload(init.Location,host=>host=="www.googleapis.com"||host.EndsWith(".youtube.com",StringComparison.Ordinal));
            var reply=Request(upload,"PUT","application/octet-stream",file.Length,stream=>Copy(file,stream,file.Length,cancel),cancel,auth);
            return "YouTube nhận video · "+Required(reply.Data(),"id");
        }
    }
    string Facebook(PublishSettings settings,string path,string token,CancellationToken cancel) {
        var endpoint=Target("https://graph.facebook.com/v27.0/"+settings.Target+"/video_reels");
        var start=Message(endpoint,Json.Serialize(new{upload_phase="start",access_token=token}),cancel).Data();
        string id=Required(start,"video_id");
        Uri url=Upload(Required(start,"upload_url"),host=>host=="rupload.facebook.com");
        using(var file=File.OpenRead(path)) {
            var result=Request(url,"POST","application/octet-stream",file.Length,stream=>Copy(file,stream,file.Length,cancel),cancel,
                "OAuth "+token,"offset","0","file_size",Number(file.Length)).Data();
            if(!True(result,"success"))throw new IOException("Facebook chưa xác nhận đã nhận video.");
        }
        var finish=Message(endpoint,Json.Serialize(new{upload_phase="finish",video_id=id,video_state=settings.Privacy,
            title=Metadata(Title(settings,path),255),description=Metadata(settings.Description,5000),access_token=token,is_ai_generated=settings.Generated}),cancel).Data();
        if(!True(finish,"success"))throw new IOException("Facebook chưa xác nhận bước hoàn tất.");
        return "Facebook nhận yêu cầu "+(settings.Privacy=="DRAFT"?"tạo bản nháp":"đăng Reel")+" · "+id;
    }
    internal sealed class Creator {
        internal string User;
        internal string[] Privacy;
        internal bool CommentOff,DuetOff,StitchOff;
        internal int MaximumSeconds;
    }
    internal Creator TikTokCreator(string token,CancellationToken cancel) {
        var data=TikTokData(Message(Target("https://open.tiktokapis.com/v2/post/publish/creator_info/query/"),"{}",cancel,"Bearer "+token));
        object options;int seconds;
        return new Creator{User=Required(data,"creator_username"),Privacy=data.TryGetValue("privacy_level_options",out options)?
            (options as System.Collections.IEnumerable??new object[0]).Cast<object>().OfType<string>().ToArray():new string[0],
            CommentOff=True(data,"comment_disabled"),DuetOff=True(data,"duet_disabled"),StitchOff=True(data,"stitch_disabled"),
            MaximumSeconds=int.TryParse(Get(data,"max_video_post_duration_sec"),out seconds)?seconds:0};
    }
    string TikTok(PublishSettings settings,string path,string token,CancellationToken cancel,Action<string> before) {
        if(before==null)throw new InvalidOperationException("TikTok cần xác nhận clip và quyền xem trong lượt chạy trực tiếp.");
        var creator=TikTokCreator(token,cancel);
        if(creator.User!=settings.Target||!creator.Privacy.Contains(settings.Privacy))throw new IOException("Thông tin hoặc quyền xem TikTok đã đổi. Tải lại cài đặt tài khoản.");
        if(!Path.GetExtension(path).Equals(".mp4",StringComparison.OrdinalIgnoreCase))throw new IOException("Chọn video MP4 cho TikTok.");
        string duration=SpeechProcess.Execute("ffprobe.exe",new[]{"-v","error","-show_entries","format=duration","-of","default=nw=1:nk=1",path},cancel);
        double seconds;
        if(!double.TryParse(duration.Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out seconds)||creator.MaximumSeconds>0&&seconds>creator.MaximumSeconds)
            throw new IOException("Thời lượng vượt giới hạn của tài khoản TikTok.");
        before("@"+creator.User+" · "+settings.Privacy+"\r\n"+Path.GetFileName(path)+"\r\n"+Title(settings,path));
        cancel.ThrowIfCancellationRequested();
        using(var file=File.OpenRead(path)) {
            long unit=16*1024*1024;
            long chunk=file.Length<=64*1024*1024?file.Length:unit;
            long count=file.Length/chunk;
            if(count>1000)throw new IOException("Video quá lớn cho TikTok.");
            var init=TikTokData(Message(Target("https://open.tiktokapis.com/v2/post/publish/video/init/"),Json.Serialize(new{
                post_info=new{title=Metadata(Title(settings,path),2200),privacy_level=settings.Privacy,
                    disable_comment=settings.DisableComment||creator.CommentOff,disable_duet=settings.DisableDuet||creator.DuetOff,
                    disable_stitch=settings.DisableStitch||creator.StitchOff,brand_organic_toggle=settings.Brand,
                    brand_content_toggle=settings.Partnership,is_aigc=settings.Generated},
                source_info=new{source="FILE_UPLOAD",video_size=file.Length,chunk_size=chunk,total_chunk_count=count}
            }),cancel,"Bearer "+token));
            string id=Required(init,"publish_id");
            Uri upload=Upload(Required(init,"upload_url"),host=>host.EndsWith(".tiktokapis.com",StringComparison.Ordinal));
            for(long i=0;i<count;i++) {
                long offset=file.Position, length=i==count-1?file.Length-offset:chunk;
                Request(upload,"PUT","video/mp4",length,stream=>Copy(file,stream,length,cancel),cancel,null,"Content-Range",
                    "bytes "+Number(offset)+"-"+Number(offset+length-1)+"/"+Number(file.Length));
            }
            return "TikTok nhận video để xử lý · "+id;
        }
    }
    string Custom(PublishSettings settings,string path,string token,CancellationToken cancel) {
        var url=Endpoint(settings.Target,true);
        if(url.Scheme!="https"&&!string.IsNullOrEmpty(token))throw new ArgumentException("Chỉ gửi bearer token tới API qua HTTPS.");
        string boundary="rinachi-"+Guid.NewGuid().ToString("N");
        string name=Regex.Replace(Path.GetFileName(path),@"[^0-9A-Za-z_.-]","_");
        byte[] first=Encoding.UTF8.GetBytes("--"+boundary+"\r\nContent-Disposition: form-data; name=\""+settings.Field+
            "\"; filename=\""+name+"\"\r\nContent-Type: application/octet-stream\r\n\r\n");
        byte[] end=Encoding.ASCII.GetBytes("\r\n--"+boundary+"--\r\n");
        using(var file=File.OpenRead(path)) {
            var reply=Request(url,"POST","multipart/form-data; boundary="+boundary,first.Length+file.Length+end.Length,stream=>{
                stream.Write(first,0,first.Length);Copy(file,stream,file.Length,cancel);stream.Write(end,0,end.Length);
            },cancel,string.IsNullOrEmpty(token)?null:"Bearer "+token);
            return "API nhận video · HTTP "+reply.Status;
        }
    }
}
