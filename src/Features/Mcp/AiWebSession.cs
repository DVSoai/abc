using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal static class AiWebSession {
    internal const string Gemini="gemini-web", ChatGpt="chatgpt-web";
    static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Rinachi Studio-clone","AI-Web");

    internal static string Profile(string id,string root=null) {
        if(id!=Gemini&&id!=ChatGpt)throw new ArgumentException("Nguồn Web chưa được hỗ trợ.");
        return Path.Combine(root??Root,id);
    }

    internal static string FindBrowser() {
        foreach(var root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)}) {
            if(string.IsNullOrWhiteSpace(root))continue;
            var chrome=Path.Combine(root,@"Google\Chrome\Application\chrome.exe");
            if(File.Exists(chrome))return chrome;
        }
        foreach(var root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)}) {
            if(string.IsNullOrWhiteSpace(root))continue;
            var edge=Path.Combine(root,@"Microsoft\Edge\Application\msedge.exe");
            if(File.Exists(edge))return edge;
        }
        return null;
    }

    internal static void Open(AssistantSource source,int slot=1) {
        if(source==null||!source.Web)throw new ArgumentException("Chọn nguồn Web.");
        string folder=ProfileSlot(source.Id,slot);
        Directory.CreateDirectory(folder);
        using(var browser=Start(BrowserPath(),folder,source.Endpoint,false)){}
    }

    static string ProfileSlot(string id,int slot) {
        if(slot<1||slot>4)throw new ArgumentOutOfRangeException("slot");
        string first=Profile(id);
        return slot==1?first:first+"-"+slot.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    static int WebLimit(string key) {
        int value;
        return int.TryParse(StudioClone.ReadPreference(key),out value)?Math.Max(1,Math.Min(4,value)):4;
    }

    internal static string[] ReplyConfigured(AssistantSource source,string[] prompts,CancellationToken token) {
        var folders=Enumerable.Range(1,WebLimit("voiceover-web-browsers")).Select(slot=>ProfileSlot(source.Id,slot))
            .Where((folder,index)=>index==0||File.Exists(Path.Combine(folder,"Default","Preferences"))).ToArray();
        return ReplyMany(BrowserPath(),folders,new Uri(source.Endpoint),source.Id,prompts,WebLimit("voiceover-web-tabs"),token);
    }

    internal static string[] ReplyMany(string browser,string[] folders,Uri page,string provider,string[] prompts,int tabs,CancellationToken token) {
        if(prompts.Length==0)return new string[0];
        var output=new string[prompts.Length];
        var active=folders.Take(prompts.Length).ToArray();
        if(active.Length==0||tabs<1)throw new ArgumentException("Thiếu hồ sơ hoặc tab dịch Web.");
        var tasks=active.Select((folder,slot)=>Task.Run(()=>{
            int[] indices=Enumerable.Range(0,prompts.Length).Where(i=>i%active.Length==slot).ToArray();
            RunBrowser(browser,folder,token,(main,port,cancel)=>{
                if(indices.Length==1) {
                    main.Call("Page.navigate",new{url=page.AbsoluteUri});
                    output[indices[0]]=SendPrompt(main,page,provider,prompts[indices[0]],cancel);
                    return;
                }
                for(int offset=0;offset<indices.Length;offset+=tabs) {
                    var wave=indices.Skip(offset).Take(tabs).Select(index=>Task.Run(()=>{
                        string targetId="";
                        var address=OpenTarget(port,out targetId);
                        using(var socket=new ClientWebSocket()) {
                            socket.Options.Proxy=null;
                            socket.ConnectAsync(address,cancel).GetAwaiter().GetResult();
                            var tab=new DevToolsTab(socket,cancel);
                            try{
                                tab.Call("Page.navigate",new{url=page.AbsoluteUri});
                                output[index]=SendPrompt(tab,page,provider,prompts[index],cancel);
                            } finally {
                                try {CloseTarget(port,targetId);}catch(WebException){}
                            }
                        }
                    },cancel)).ToArray();
                    Task.WhenAll(wave).GetAwaiter().GetResult();
                }
            });
        },token)).ToArray();
        Task.WhenAll(tasks).GetAwaiter().GetResult();
        return output;
    }

    static string BrowserPath() {
        var browser=FindBrowser();
        if(browser==null)throw new IOException("Cần Chrome hoặc Microsoft Edge để mở phiên AI Web.");
        return browser;
    }

    static Process Start(string browser,string folder,string url,bool background) {
        var args=new List<string>{"--user-data-dir="+folder,"--no-first-run","--no-default-browser-check"};
        if(background)args.AddRange(new[]{"--headless=new","--remote-debugging-port=0","--remote-debugging-address=127.0.0.1"});
        else args.Add("--new-window");
        args.Add(url);
        return Process.Start(new ProcessStartInfo(browser,string.Join(" ",args.Select(SpeechProcess.Quote))){
            UseShellExecute=false,CreateNoWindow=background});
    }

    internal static string Reply(AssistantSource source,string prompt,CancellationToken token) {
        if(source==null||!source.Web)throw new ArgumentException("Chọn nguồn Web.");
        return Reply(BrowserPath(),Profile(source.Id),new Uri(source.Endpoint),source.Id,prompt,token);
    }

    internal static string Reply(string browser,string folder,Uri page,string provider,string prompt,CancellationToken token) {
        return ReplyMany(browser,new[]{folder},page,provider,new[]{prompt},1,token)[0];
    }

    static void RunBrowser(string browser,string folder,CancellationToken token,Action<DevToolsTab,int,CancellationToken> run) {
        Directory.CreateDirectory(folder);
        using(var marker=new FileStream(Path.Combine(folder,"rinachi-request.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)) {
            timeout.CancelAfter(TimeSpan.FromSeconds(480));
            var cancel=timeout.Token;
            string portPath=Path.Combine(folder,"DevToolsActivePort");
            // A stale port file alone never authorizes a connection to another process.
            if(File.Exists(portPath))File.Delete(portPath);
            using(var process=Start(browser,folder,"about:blank",true))
            using(var socket=new ClientWebSocket()) {
                socket.Options.Proxy=null;
                try {
                    int debugPort=0;
                    var address=Wait(cancel,TimeSpan.FromSeconds(12),()=>{
                        if(process.HasExited)throw new IOException("Phiên Web đang mở. Đóng cửa sổ nguồn rồi chạy lại.");
                        int port;
                        if(!File.Exists(portPath)||!int.TryParse(File.ReadLines(portPath).FirstOrDefault(),out port))return null;
                        debugPort=port;
                        return DebugTarget(port);
                    });
                    if(address==null)throw new IOException("Không mở được phiên Web riêng.");
                    socket.ConnectAsync(address,cancel).GetAwaiter().GetResult();
                    run(new DevToolsTab(socket,cancel),debugPort,cancel);
                } catch(OperationCanceledException) {
                    token.ThrowIfCancellationRequested();
                    throw new IOException("Phiên AI Web chờ phản hồi quá lâu.");
                } catch(WebSocketException error) {throw new IOException("Mất kết nối với phiên AI Web.",error);}
                finally {
                    if(socket.State==WebSocketState.Open&&!process.HasExited) {
                        using(var finish=new CancellationTokenSource(TimeSpan.FromSeconds(2))) {
                            try{new DevToolsTab(socket,finish.Token).Call("Browser.close",new{});}catch(Exception){}
                        }
                    }
                    if(!process.WaitForExit(2000)){try{process.Kill();}catch(InvalidOperationException){}}
                }
            }
        }
    }

    static string DebugRequest(int port,string path,string method) {
        var request=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+port+path);
        request.Proxy=null;request.AllowAutoRedirect=false;request.Timeout=request.ReadWriteTimeout=5000;
        request.Method=method;
        if(method=="PUT")request.ContentLength=0;
        using(var response=request.GetResponse())
        using(var input=new StreamReader(response.GetResponseStream()))return input.ReadToEnd();
    }

    static Uri OpenTarget(int port,out string id) {
        var target=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(DebugRequest(port,"/json/new?about:blank","PUT"));
        id=StringValue(target,"id");
        Uri address;
        if(id.Length==0||!Uri.TryCreate(StringValue(target,"webSocketDebuggerUrl"),UriKind.Absolute,out address)||
            !address.IsLoopback||address.Port!=port||address.Scheme!="ws")throw new IOException("Không mở được tab dịch Web.");
        return address;
    }

    static void CloseTarget(int port,string id) {
        if(id.Length>0)DebugRequest(port,"/json/close/"+Uri.EscapeDataString(id),"GET");
    }

    static Uri DebugTarget(int port) {
        var request=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+port+"/json/list");
        request.Proxy=null;request.AllowAutoRedirect=false;request.Timeout=request.ReadWriteTimeout=1500;
        try {
            using(var response=request.GetResponse())
            using(var input=new StreamReader(response.GetResponseStream())) {
                var targets=Objects(new JavaScriptSerializer().DeserializeObject(input.ReadToEnd()));
                var target=targets.FirstOrDefault(item=>StringValue(item,"type")=="page"&&StringValue(item,"url")=="about:blank");
                Uri websocket;
                return target!=null&&Uri.TryCreate(StringValue(target,"webSocketDebuggerUrl"),UriKind.Absolute,out websocket)&&
                    websocket.IsLoopback&&websocket.Port==port&&websocket.Scheme=="ws"?websocket:null;
            }
        } catch(WebException){return null;}
    }

    static string SendPrompt(DevToolsTab tab,Uri page,string provider,string prompt,CancellationToken cancel) {
        var json=new JavaScriptSerializer();
        bool gemini=provider==Gemini;
        string composer=gemini?"rich-textarea [contenteditable=true],.ql-editor[contenteditable=true]":"#prompt-textarea";
        string send=gemini?"button.send-button,button[aria-label='Send message']":"button[data-testid='send-button']";
        string results=gemini?"model-response .markdown,model-response .response-content":"[data-message-author-role='assistant']";
        string stop=gemini?"button.stop-button,button[aria-label='Stop response']":"button[data-testid='stop-button']";
        string origin=page.GetLeftPart(UriPartial.Authority);
        string guard="location.origin==="+json.Serialize(origin);
        string focus="(()=>{if(!("+guard+"))return false;const node=document.querySelector("+json.Serialize(composer)+");"+
            "if(!node||!node.getClientRects().length)return false;node.focus();return document.activeElement===node;})()";
        if(Wait(cancel,TimeSpan.FromSeconds(25),()=>Equals(tab.Eval(focus),true)?"ready":null)==null)
            throw new IOException("Phiên AI Web chưa sẵn sàng. Mở phiên riêng để đăng nhập hoặc xác minh.");
        string read="(()=>{if(!("+guard+"))return null;const nodes=document.querySelectorAll("+json.Serialize(results)+");"+
            "return nodes.length?nodes[nodes.length-1].innerText:null;})()";
        string previous=tab.Eval(read) as string;
        if(!Equals(tab.Eval(focus),true))throw new IOException("Phiên AI Web đã đổi trang.");
        tab.Call("Input.insertText",new{text=prompt});
        string click="(()=>{if(!("+guard+"))return false;const button=document.querySelector("+json.Serialize(send)+");"+
            "if(!button||button.disabled||!button.getClientRects().length)return false;button.click();return true;})()";
        if(Wait(cancel,TimeSpan.FromSeconds(10),()=>Equals(tab.Eval(click),true)?"sent":null)==null)
            throw new IOException("Chưa gửi được câu hỏi trên phiên AI Web.");
        string candidate=null;
        DateTime updated=DateTime.UtcNow;
        var answer=Wait(cancel,TimeSpan.FromSeconds(60),()=>{
            if(!Equals(tab.Eval(guard),true))throw new IOException("Phiên AI Web đã chuyển hướng.");
            string current=tab.Eval(read) as string;
            if(string.IsNullOrWhiteSpace(current)||current==previous)return null;
            if(candidate!=current){candidate=current;updated=DateTime.UtcNow;return null;}
            if(Equals(tab.Eval("!!document.querySelector("+json.Serialize(stop)+")"),true))return null;
            return DateTime.UtcNow-updated>TimeSpan.FromSeconds(2)?candidate:null;
        });
        if(answer==null)throw new IOException("Phiên AI Web chưa trả lời hoàn chỉnh.");
        return answer;
    }

    static T Wait<T>(CancellationToken cancel,TimeSpan wait,Func<T> read) where T:class {
        var clock=Stopwatch.StartNew();
        while(clock.Elapsed<wait) {
            cancel.ThrowIfCancellationRequested();
            T value=read();
            if(value!=null)return value;
            if(cancel.WaitHandle.WaitOne(250))cancel.ThrowIfCancellationRequested();
        }
        return null;
    }

    static string StringValue(Dictionary<string,object> data,string name) {return At(data,name) as string??"";}
    static object At(Dictionary<string,object> data,string name) {
        object value;return data!=null&&data.TryGetValue(name,out value)?value:null;
    }
    static IEnumerable<Dictionary<string,object>> Objects(object value) {
        return (value as System.Collections.IEnumerable??new object[0]).Cast<object>().OfType<Dictionary<string,object>>();
    }

    internal sealed class DevToolsTab {
        readonly ClientWebSocket socket;
        readonly CancellationToken cancel;
        readonly JavaScriptSerializer serializer=new JavaScriptSerializer{MaxJsonLength=2*1024*1024};
        int next;
        internal DevToolsTab(ClientWebSocket socket,CancellationToken cancel){this.socket=socket;this.cancel=cancel;}
        internal object Eval(string expression) {
            var evaluation=Call("Runtime.evaluate",new{expression,returnByValue=true});
            if(At(evaluation,"exceptionDetails")!=null)return null;
            return At(At(evaluation,"result") as Dictionary<string,object>,"value");
        }
        internal Dictionary<string,object> Call(string method,object parameters) {
            var bytes=Encoding.UTF8.GetBytes(serializer.Serialize(new{id=++next,method,@params=parameters}));
            socket.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,cancel).GetAwaiter().GetResult();
            var buffer=new byte[8192];
            while(true) {
                using(var data=new MemoryStream()) {
                    WebSocketReceiveResult chunk;
                    do {
                        chunk=socket.ReceiveAsync(new ArraySegment<byte>(buffer),cancel).GetAwaiter().GetResult();
                        if(chunk.MessageType==WebSocketMessageType.Close)throw new IOException("Phiên AI Web đã đóng.");
                        data.Write(buffer,0,chunk.Count);
                        if(data.Length>serializer.MaxJsonLength)throw new IOException("Phản hồi Web vượt giới hạn.");
                    } while(!chunk.EndOfMessage);
                    var packet=serializer.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(data.ToArray()));
                    if(!Equals(At(packet,"id"),next))continue;
                    if(At(packet,"error")!=null)throw new IOException("Trình duyệt không thực hiện được bước "+method+".");
                    return At(packet,"result") as Dictionary<string,object>;
                }
            }
        }
    }
}
