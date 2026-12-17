using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

internal sealed class AssistantSource {
    internal readonly string Id, Name, KeyVariable, Endpoint, Protocol;
    AssistantSource(string id,string name,string key,string endpoint,string protocol) {
        Id=id;Name=name;KeyVariable=key;Endpoint=endpoint;Protocol=protocol;
    }
    internal static readonly AssistantSource[] Options={
        new AssistantSource("gemini-web","Gemini Web","","https://gemini.google.com/app","web"),
        new AssistantSource("chatgpt-web","ChatGPT Web","","https://chatgpt.com/","web"),
        new AssistantSource("gemini","Gemini API","GEMINI_API_KEY","https://generativelanguage.googleapis.com/v1beta/models/","gemini"),
        new AssistantSource("deepseek","DeepSeek API","DEEPSEEK_API_KEY","https://api.deepseek.com/v1","openai"),
        new AssistantSource("openai","OpenAI","OPENAI_API_KEY","https://api.openai.com/v1","openai"),
        new AssistantSource("claude","Anthropic · Claude","ANTHROPIC_API_KEY","https://api.anthropic.com/v1/messages","claude"),
        new AssistantSource("groq","Groq","GROQ_API_KEY","https://api.groq.com/openai/v1","openai"),
        new AssistantSource("mistral","Mistral AI","MISTRAL_API_KEY","https://api.mistral.ai/v1","openai"),
        new AssistantSource("openrouter","OpenRouter","OPENROUTER_API_KEY","https://openrouter.ai/api/v1","openai"),
        new AssistantSource("compatible","API tương thích OpenAI","RINACHI_AI_API_KEY","","openai"),
        new AssistantSource("lmstudio","LM Studio","LM_STUDIO_API_KEY","http://127.0.0.1:1234/v1","openai"),
        new AssistantSource("ollama","Ollama","OLLAMA_API_KEY","http://127.0.0.1:11434/v1","openai")
    };
    internal static AssistantSource Current {
        get{
            var saved=Find(StudioClone.ReadPreference("assistant-source"));
            return saved??FirstConfigured(StudioClone.ActiveOnlineAiOrder().Select(Find),source=>source.ChatReady);
        }
    }
    internal static AssistantSource Find(string id) {return Options.FirstOrDefault(source=>source.Id==id);}
    internal static AssistantSource FirstConfigured(IEnumerable<AssistantSource> order,Func<AssistantSource,bool> configured) {
        return order.FirstOrDefault(source=>source!=null&&configured(source))??Options.First(configured);
    }
    internal static AssistantSource Gemini {get{return Options.Single(source=>source.Id=="gemini");}}
    internal bool Web {get{return Protocol=="web";}}
    internal bool Local {get{return Id=="lmstudio" || Id=="ollama";}}
    internal bool EditableEndpoint {get{return Local || Id=="compatible";}}
    internal bool RequiresKey {get{return !Web && !Local && Id!="compatible";}}
    internal string ModelKey {get{return Id=="gemini"?"review-model":"assistant-model-"+Id;}}
    internal string EndpointKey {get{return "assistant-"+Id+"-url";}}
    internal string SecretKey {get{return "assistant-key-"+Id;}}
    internal string Model {get{return StudioClone.ReadPreference(ModelKey);}}
    internal string BaseUrl {get{
        string address=EditableEndpoint?StudioClone.ReadPreference(EndpointKey):"";
        return address.Length==0?Endpoint:address;
    }}
    internal string Key {get{
        string saved=DecodeKey(StudioClone.ReadPreference(SecretKey));
        return saved.Length>0?saved:KeyVariable.Length==0?"":Environment.GetEnvironmentVariable(KeyVariable)??"";
    }}
    internal bool Ready {get{return Web || (Model.Length>0 && BaseUrl.Length>0 &&
        (!RequiresKey || !string.IsNullOrWhiteSpace(Key)));}}
    internal bool ChatReady {get{return Ready&&AcceptsChatModel(Model);}}
    static readonly Regex NonChatName=new Regex(
        @"(?:^|[/_.-])(?:m2m100|nllb|embedding[s]?|embed|rerank(?:er)?|whisper|tts|stable-diffusion|flux|parakeet)(?:$|[/_.-])",
        RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
    internal bool AcceptsChatModel(string model) {
        if(Web)return true;
        if(string.IsNullOrWhiteSpace(model)||NonChatName.IsMatch(model))return false;
        string name=model.ToLowerInvariant();
        if(Id=="openai")return !new[]{"embedding","whisper","tts","transcribe","realtime","moderation","dall-e","image",
            "sora","audio","search","deep-research"}.Any(name.Contains)&&
            !new[]{"babbage","davinci","curie","ada","text-"}.Any(prefix=>name.StartsWith(prefix,StringComparison.Ordinal));
        if(Id=="gemini")return !new[]{"embedding","tts","image","audio","live","robotics","computer-use","deep-research"}.Any(name.Contains);
        return true;
    }
    internal static bool Enabled {get{return StudioClone.ReadPreference("assistant-enabled")=="1";}}
    internal static bool Automatic {get{return StudioClone.ReadPreference("assistant-auto")!="0";}}

    internal static string EncodeKey(string key) {
        if(key.Length==0)return "";
        return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key),null,DataProtectionScope.CurrentUser));
    }
    internal static string DecodeKey(string encoded) {
        if(encoded.Length==0)return "";
        try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(encoded),null,DataProtectionScope.CurrentUser));}
        catch(CryptographicException){return "";}catch(FormatException){return "";}
    }

    internal static Uri ValidateUrl(string address) {
        Uri uri;
        if(!Uri.TryCreate(address,UriKind.Absolute,out uri) || (!uri.IsLoopback && uri.Scheme!="https") ||
            (uri.Scheme!="http" && uri.Scheme!="https") || uri.UserInfo.Length>0 || uri.Query.Length>0 || uri.Fragment.Length>0)
            throw new ArgumentException("Nhập URL HTTPS hoặc HTTP trên máy này, không kèm tài khoản, truy vấn hoặc đoạn neo.");
        return uri;
    }
    internal string Reply(string prompt,CancellationToken cancellation) {
        if(!Ready || Web)throw new InvalidOperationException("Thiết lập model và khóa API của "+Name+" trong Cấu hình AI.");
        return Request(Protocol,BaseUrl,Model,Key,prompt,cancellation);
    }

    internal string ReplyToAssistant(string prompt,CancellationToken cancellation) {
        if(!ChatReady)throw new InvalidOperationException("Mở Cấu hình AI để kiểm tra kết nối và chọn model chat cho "+Name+".");
        return Web?AiWebSession.Reply(this,prompt,cancellation):Reply(prompt,cancellation);
    }

    internal static string[] ListModels(string protocol,string url,string key,CancellationToken cancellation) {
        string endpoint=url.TrimEnd('/');
        if(protocol!="gemini") {
            string suffix=protocol=="claude"?"/messages":"/chat/completions";
            if(endpoint.EndsWith(suffix,StringComparison.Ordinal))endpoint=endpoint.Substring(0,endpoint.Length-suffix.Length);
            if(!endpoint.EndsWith("/models",StringComparison.Ordinal))endpoint+="/models";
        }
        var serializer=new JavaScriptSerializer{MaxJsonLength=1024*1024};
        var request=(HttpWebRequest)WebRequest.Create(ValidateUrl(endpoint));
        request.AllowAutoRedirect=false;request.Accept="application/json";request.Timeout=request.ReadWriteTimeout=20000;
        SetAuthentication(request,protocol,key);
        using(cancellation.Register(request.Abort)) {
            cancellation.ThrowIfCancellationRequested();
            try {
                using(var response=request.GetResponse())
                using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)) {
                    var buffer=new char[4096];var json=new StringBuilder();int count;
                    while((count=reader.Read(buffer,0,buffer.Length))>0) {
                        json.Append(buffer,0,count);
                        if(json.Length>serializer.MaxJsonLength)throw new IOException("Danh sách model vượt giới hạn.");
                    }
                    var root=serializer.Deserialize<Dictionary<string,object>>(json.ToString());
                    var rows=Items(Get(root,protocol=="gemini"?"models":"data"));
                    if(protocol=="gemini")rows=rows.Where(row=>{
                        var supported=Get(row,"supportedGenerationMethods") as System.Collections.IEnumerable;
                        return supported==null || supported.Cast<object>().Contains("generateContent");
                    });
                    return rows.Select(row=>Convert.ToString(Get(row,protocol=="gemini"?"name":"id")))
                        .Where(id=>!string.IsNullOrWhiteSpace(id)).Select(id=>id.StartsWith("models/",StringComparison.Ordinal)?id.Substring(7):id)
                        .Distinct(StringComparer.Ordinal).ToArray();
                }
            } catch(WebException error) {
                cancellation.ThrowIfCancellationRequested();
                using(var response=error.Response as HttpWebResponse)
                    if(response!=null)throw new IOException("Nguồn AI trả HTTP "+(int)response.StatusCode+".");
                throw new IOException("Không tải được danh sách model ("+error.Status+").");
            }
        }
    }

    static void SetAuthentication(HttpWebRequest request,string protocol,string key) {
        if(protocol=="gemini")request.Headers["x-goog-api-key"]=key;
        else if(protocol=="claude") {
            request.Headers["x-api-key"]=key;
            request.Headers["anthropic-version"]="2023-06-01";
        } else if(key.Length>0)request.Headers[HttpRequestHeader.Authorization]="Bearer "+key;
    }

    internal static string Request(string protocol,string url,string model,string key,string prompt,CancellationToken cancellation) {
        var serializer=new JavaScriptSerializer{MaxJsonLength=1024*1024};
        string target=url.TrimEnd('/');
        object payload;
        if(protocol=="gemini") {
            if(model.StartsWith("models/",StringComparison.Ordinal))model=model.Substring(7);
            target+="/"+Uri.EscapeDataString(model)+":generateContent";
            payload=new {contents=new[]{new{role="user",parts=new[]{new{text=prompt}}}},
                generationConfig=new{responseMimeType="application/json"}};
        } else if(protocol=="claude") {
            payload=new{model=model,max_tokens=1536,messages=new[]{new{role="user",content=prompt}}};
        } else {
            if(!target.EndsWith("/chat/completions",StringComparison.Ordinal))target+="/chat/completions";
            payload=new{model=model,messages=new[]{new{role="user",content=prompt}},stream=false};
        }
        var request=(HttpWebRequest)WebRequest.Create(ValidateUrl(target));
        request.AllowAutoRedirect=false;
        request.Method="POST";request.ContentType="application/json";request.Accept="application/json";
        request.Timeout=request.ReadWriteTimeout=60000;
        SetAuthentication(request,protocol,key);
        byte[] data=Encoding.UTF8.GetBytes(serializer.Serialize(payload));
        using(cancellation.Register(request.Abort)) {
            cancellation.ThrowIfCancellationRequested();
            try {
                using(var upload=request.GetRequestStream())upload.Write(data,0,data.Length);
                using(var response=(HttpWebResponse)request.GetResponse())
                using(var body=new StreamReader(response.GetResponseStream(),Encoding.UTF8)) {
                    var buffer=new char[4096];var text=new StringBuilder();int count;
                    while((count=body.Read(buffer,0,buffer.Length))>0) {
                        text.Append(buffer,0,count);
                        if(text.Length>serializer.MaxJsonLength)throw new IOException("Phản hồi AI vượt giới hạn.");
                    }
                    return ReadReply(protocol,serializer.Deserialize<Dictionary<string,object>>(text.ToString()));
                }
            } catch(WebException error) {
                cancellation.ThrowIfCancellationRequested();
                using(var response=error.Response as HttpWebResponse) {
                    if(response!=null)throw new IOException("Nguồn AI trả HTTP "+(int)response.StatusCode+". Kiểm tra model và cấu hình.");
                }
                throw new IOException("Không kết nối được nguồn AI ("+error.Status+").");
            }
        }
    }

    static Dictionary<string,object> Object(object value) {return value as Dictionary<string,object>??new Dictionary<string,object>();}
    static object Get(Dictionary<string,object> value,string key) {
        object result;return value!=null && value.TryGetValue(key,out result)?result:null;
    }
    static IEnumerable<Dictionary<string,object>> Items(object value) {
        return (value as System.Collections.IEnumerable??new object[0]).Cast<object>().OfType<Dictionary<string,object>>();
    }
    static string ReadReply(string protocol,Dictionary<string,object> result) {
        string text;
        if(protocol=="gemini") {
            var candidate=Items(Get(result,"candidates")).FirstOrDefault();
            text=candidate==null?"":string.Concat(Items(Get(Object(Get(candidate,"content")),"parts"))
                .Where(part=>!Equals(Get(part,"thought"),true)).Select(part=>Convert.ToString(Get(part,"text"))));
        } else if(protocol=="claude") {
            text=string.Concat(Items(Get(result,"content")).Select(part=>Convert.ToString(Get(part,"text"))));
        } else {
            var choice=Items(Get(result,"choices")).FirstOrDefault();
            text=choice==null?"":Convert.ToString(Get(Object(Get(choice,"message")),"content"));
        }
        if(string.IsNullOrWhiteSpace(text))throw new IOException("Nguồn AI không trả lời bằng văn bản.");
        return text.Trim();
    }
}

internal sealed class AssistantReply {
    internal string Text, Action;
    internal static readonly string[] Actions={"open-auto","open-download","open-library","open-editor"};
    internal static AssistantReply Parse(string raw) {
        string text=raw.Trim();
        if(text.StartsWith("```",StringComparison.Ordinal) && text.EndsWith("```",StringComparison.Ordinal)) {
            int newline=text.IndexOf('\n');
            if(newline>=0)text=text.Substring(newline+1,text.Length-newline-4).Trim();
        }
        try {
            var decoded=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(text);
            object answer,action;
            if(decoded==null || !decoded.TryGetValue("reply",out answer) || !(answer is string))
                return new AssistantReply{Text=raw};
            decoded.TryGetValue("action",out action);
            string id=action as string;
            return new AssistantReply{Text=(string)answer,Action=Actions.Contains(id)?id:null};
        } catch(ArgumentException) {return new AssistantReply{Text=raw};}
          catch(InvalidOperationException) {return new AssistantReply{Text=raw};}
    }
    internal static string BuildPrompt(IEnumerable<string> history,string prompt,bool allowActions) {
        return "Bạn là trợ lý chỉnh video Rinachi. Trả lời bằng tiếng Việt, hỏi khi thiếu thông tin. "+
            "Chỉ trả một đối tượng JSON với hai khóa chuỗi reply, action. "+
            (allowActions?"action có thể trống hoặc là open-auto (mở Auto), open-download (mở Tải video), "+
            "open-library (mở Kho video), open-editor (mở Edit Video). ":"Đặt action là chuỗi trống. ")+
            "Không khẳng định đã tải, chỉnh hay xuất tệp. Các thao tác đó thực hiện trong cửa sổ tương ứng.\n"+
            "Hội thoại gần đây:\n"+string.Join("\n",history)+"\nYêu cầu mới:\n"+prompt;
    }
}
