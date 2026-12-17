using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Speech.Synthesis;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;

internal sealed class FlowNode {
    public string Id{get;set;}
    public string Parent{get;set;}
    public string CaptionParent{get;set;}
    public string ParentFrom{get;set;}
    public string ParentTo{get;set;}
    public Dictionary<string,string> Inputs{get;set;}
    public string Kind{get;set;}
    public string Value{get;set;}
    public int X{get;set;}
    public int Y{get;set;}
    internal string Title{get{return AutoFlow.Labels[Kind];}}
    internal string SourceLabel {
        get {
            return new[]{"video","library","srt","audio","project","current-project"}.Contains(Kind)&&File.Exists(Value)?
                Title+" · "+Path.GetFileName(Value):Title;
        }
    }
    internal string SourceFor(string port) {
        string id;
        return Inputs!=null&&Inputs.TryGetValue(port,out id)?id:null;
    }
    internal void SetSource(string port,string id) {
        if(Inputs==null)Inputs=new Dictionary<string,string>();
        if(id==null)Inputs.Remove(port);else Inputs[port]=id;
        if(Inputs.Count==0)Inputs=null;
    }
}
internal sealed class FlowConnection {
    internal readonly FlowNode Source,Target;
    internal readonly string From,To;
    internal readonly bool IsParent;
    internal FlowConnection(FlowNode source,string from,FlowNode target,string to,bool parent) {
        Source=source;From=from;Target=target;To=to;IsParent=parent;
    }
    internal bool SameAs(FlowConnection other) {
        return other!=null&&Source==other.Source&&Target==other.Target&&From==other.From&&To==other.To&&IsParent==other.IsParent;
    }
}
internal sealed class AutoFlow {
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=1048576};
    internal static readonly Dictionary<string,string> Labels=new Dictionary<string,string>{
        {"start","Bắt đầu"},{"schedule","Lịch chạy"},{"video","Video đầu vào"},{"folder","Thư mục video"},{"text","Soạn văn bản"},{"srt","SRT / TXT đầu vào"},
        {"audio","Âm thanh đầu vào"},{"convert","Chuyển mã video"},{"stt","STT · Tạo phụ đề"},{"tts","TTS · Tạo giọng"},
        {"save","Lưu tệp đầu ra"},{"edit","Tạo dự án Edit"},{"done","Hoàn tất"},{"note","Ghi chú"},
        {"library","Lấy từ Kho video"},{"current-project","Dự án đang mở"},{"project","Dự án Edit đầu vào"},{"episodes","Chọn bộ và tập"},
        {"open-edit","Đưa vào Edit"},{"render","Kết xuất dự án Edit"},{"download-urls","Tải nhiều video"},{"download-episodes","Tải tập đã chọn"},
        {"translate","Dịch bằng nguồn AI"},{"translate-srt","Dịch SRT đa ngôn ngữ"},{"translate-local","Dịch cục bộ"},
        {"review-ai","Review phim AI"},{"dub","Lồng tiếng phim"},{"condition","Điều kiện"},
        {"youtube","Đăng YouTube"},{"tiktok","Đăng TikTok"},{"facebook","Đăng Facebook"},{"publish-api","Đăng qua API"}
    };
    internal static bool IsTrigger(string kind){return kind=="start"||kind=="schedule";}
    internal readonly List<FlowNode> Nodes=new List<FlowNode>();
    internal FlowNode Add(string kind,string parent=null) {
        var node=new FlowNode{Id=Guid.NewGuid().ToString("N"),Kind=kind,Parent=kind=="note"?null:parent,Value="",
            X=22+(Nodes.Count%3)*250,Y=23+(Nodes.Count/3)*196};
        Nodes.Add(node);return node;
    }
    internal string Serialize(){return Json.Serialize(Nodes);}
    internal static AutoFlow Read(string value) {
        var result=new AutoFlow();
        var parsed=Json.Deserialize<List<FlowNode>>(value);
        if(parsed==null || parsed.Count>60 || parsed.Any(node=>node==null || string.IsNullOrWhiteSpace(node.Id) ||
            !Labels.ContainsKey(node.Kind??"") || node.X<0 || node.X>10000 || node.Y<0 || node.Y>10000))
            throw new FormatException("Sơ đồ Auto không hợp lệ.");
        if(parsed.Select(node=>node.Id).Distinct().Count()!=parsed.Count)throw new FormatException("Sơ đồ có mã node trùng.");
        var notes=parsed.Where(node=>node.Kind=="note").ToDictionary(node=>node.Id);
        foreach(var node in parsed.Where(node=>node.Kind!="note")) {
            var visited=new HashSet<string>();FlowNode previous;
            while(node.Parent!=null&&notes.TryGetValue(node.Parent,out previous)) {
                if(!visited.Add(previous.Id))throw new FormatException("Sơ đồ có vòng lặp trong liên kết ghi chú.");
                node.Parent=previous.Parent;
            }
        }
        foreach(var note in notes.Values){note.Parent=null;note.CaptionParent=null;note.Inputs=null;}
        var known=parsed.ToDictionary(node=>node.Id);
        foreach(var node in parsed) {
            FlowNode parent;
            if(node.Parent==null||!known.TryGetValue(node.Parent,out parent)||FlowPorts.Bit(node.ParentFrom)!=0||
                !FlowPorts.Matches(node.ParentFrom,node.ParentTo)||!FlowPorts.Ports(parent.Kind,true).Contains(node.ParentFrom)||
                !FlowPorts.Ports(node.Kind,false).Contains(node.ParentTo))node.ParentFrom=node.ParentTo=null;
            if(node.Kind=="review-ai"&&!string.IsNullOrEmpty(node.CaptionParent)&&node.SourceFor(FlowPorts.Caption)==null)
                node.SetSource(FlowPorts.Caption,node.CaptionParent);
            node.CaptionParent=null;
            foreach(var wire in node.Inputs??new Dictionary<string,string>()) {
                FlowNode source;
                if(string.IsNullOrEmpty(wire.Value)||wire.Value==node.Id||!known.TryGetValue(wire.Value,out source)||
                    !IsDataPortPair(source,wire.Key,node,wire.Key))throw new FormatException("Sơ đồ chứa dây nối sai cổng hoặc mất node.");
            }
        }
        result.Nodes.AddRange(parsed);return result;
    }
    static bool IsDataPortPair(FlowNode source,string from,FlowNode target,string to) {
        return FlowPorts.Bit(from)!=0&&FlowPorts.Matches(from,to)&&FlowPorts.Ports(source.Kind,true).Contains(from)&&
            FlowPorts.Ports(target.Kind,false).Contains(to);
    }
    internal FlowNode[] Ordered() {
        var ready=new List<FlowNode>();
        var remaining=Nodes.Where(node=>node.Kind!="note").ToList();
        while(remaining.Count>0) {
            var next=remaining.FirstOrDefault(node=>(string.IsNullOrEmpty(node.Parent)||ready.Any(parent=>parent.Id==node.Parent))&&
                (node.Inputs==null||node.Inputs.Values.All(id=>ready.Any(parent=>parent.Id==id))));
            if(next==null)throw new InvalidOperationException("Sơ đồ có vòng lặp hoặc liên kết đến node đã mất.");
            ready.Add(next);remaining.Remove(next);
        }
        return ready.ToArray();
    }
    internal void Connect(FlowNode source,FlowNode target) {
        ConnectParent(source,target,null,null);
    }
    void ConnectParent(FlowNode source,FlowNode target,string from,string to) {
        if(source==null || target==null || IsTrigger(target.Kind) || source.Kind=="done" || source.Kind=="note" || target.Kind=="note")
            throw new InvalidOperationException("Không thể nối cặp node này.");
        var old=target.Parent;target.Parent=source.Id;
        try{Ordered();}catch{target.Parent=old;throw;}
        target.ParentFrom=from;target.ParentTo=to;
    }
    internal void Remove(FlowNode node) {
        foreach(var child in Nodes.Where(item=>item.Parent==node.Id)) {
            child.Parent=node.Parent;child.ParentFrom=child.ParentTo=null;
        }
        foreach(var child in Nodes.Where(item=>item.Inputs!=null))
            foreach(var port in child.Inputs.Where(wire=>wire.Value==node.Id).Select(wire=>wire.Key).ToArray())child.SetSource(port,null);
        Nodes.Remove(node);
    }
    internal void ConnectPort(FlowNode source,string from,FlowNode target,string to) {
        if(source==target)throw new InvalidOperationException("Không thể nối một node với chính nó.");
        if(!Nodes.Contains(source)||!Nodes.Contains(target))throw new InvalidOperationException("Node đã bị xóa.");
        if(FlowPorts.Bit(from)==0&&FlowPorts.Matches(from,to)&&FlowPorts.Ports(source.Kind,true).Contains(from)&&
            FlowPorts.Ports(target.Kind,false).Contains(to)) {
            ConnectParent(source,target,from,to);return;
        }
        if(!IsDataPortPair(source,from,target,to))
            throw new InvalidOperationException("Không thể nối cổng "+from+" vào cổng "+to+". Hãy nối hai cổng cùng loại.");
        var previous=target.SourceFor(to);
        var previousParent=target.Parent;
        var inherited=Nodes.FirstOrDefault(node=>node.Id==previousParent);
        if(inherited!=null&&FlowPorts.LegacyPort(inherited,target)==to&&FlowPorts.Ports(inherited.Kind,false).Contains(FlowPorts.Input)&&
            (inherited.Parent==null||Nodes.Any(node=>node.Id==inherited.Parent&&IsTrigger(node.Kind))))target.Parent=null;
        target.SetSource(to,source.Id);
        try{Ordered();}catch{target.Parent=previousParent;target.SetSource(to,previous);throw;}
        if(target.Parent==null)target.ParentFrom=target.ParentTo=null;
    }
    internal IEnumerable<FlowConnection> Connections() {
        var nodes=Nodes.ToDictionary(node=>node.Id);
        foreach(var target in Nodes) {
            FlowNode source;
            if(target.Parent!=null&&nodes.TryGetValue(target.Parent,out source)) {
                var outlets=FlowPorts.Ports(source.Kind,true);var inlets=FlowPorts.Ports(target.Kind,false);
                if(outlets.Length>0&&inlets.Length>0) {
                    string shared=FlowPorts.LegacyPort(source,target);
                    bool occupied=shared!=null&&target.SourceFor(shared)!=null;
                    string entry=target.ParentTo??(!occupied?shared:null)??inlets.FirstOrDefault(port=>FlowPorts.Bit(port)==0);
                    if(entry!=null)yield return new FlowConnection(source,target.ParentFrom??shared??outlets[0],target,entry,true);
                    else if(!occupied)yield return new FlowConnection(source,shared??outlets[0],target,inlets[0],true);
                }
            }
            if(target.Inputs!=null)foreach(var pair in target.Inputs)
                if(nodes.TryGetValue(pair.Value,out source))
                    yield return new FlowConnection(source,pair.Key,target,pair.Key,false);
        }
    }
    internal void Disconnect(FlowConnection connection) {
        if(!Connections().Any(link=>link.SameAs(connection)))throw new InvalidOperationException("Dây này đã thay đổi.");
        RemoveInput(connection);
    }
    static void RemoveInput(FlowConnection connection) {
        var target=connection.Target;
        if(connection.IsParent)target.Parent=target.ParentFrom=target.ParentTo=null;
        else target.SetSource(connection.To,null);
    }
    sealed class InputState {
        readonly FlowNode node;
        readonly string parent,from,to;
        readonly Dictionary<string,string> inputs;
        internal InputState(FlowNode node) {
            this.node=node;parent=node.Parent;from=node.ParentFrom;to=node.ParentTo;
            inputs=node.Inputs==null?null:new Dictionary<string,string>(node.Inputs);
        }
        internal void Restore() {
            node.Parent=parent;node.ParentFrom=from;node.ParentTo=to;node.Inputs=inputs;
        }
    }
    internal void MoveConnection(FlowConnection connection,FlowNode source,string from,FlowNode target,string to) {
        if(connection.Source==source&&connection.From==from&&connection.Target==target&&connection.To==to)return;
        var oldInput=new InputState(connection.Target);
        var newInput=target==connection.Target?null:new InputState(target);
        var occupied=Connections().LastOrDefault(link=>link.Target==target&&link.To==to&&!link.SameAs(connection));
        Disconnect(connection);
        try {
            if(occupied!=null)RemoveInput(occupied);
            ConnectPort(source,from,target,to);
        }
        catch {
            oldInput.Restore();if(newInput!=null)newInput.Restore();
            throw;
        }
    }
    internal FlowNode[] Validate() {
        Dictionary<string,AutoAiOptions> settings;
        return Validate(out settings);
    }
    internal bool RequiresCapCutWeb() {
        return Nodes.Where(node=>node.Kind=="review-ai").Any(node=>{
            var options=AutoAiOptions.Read(node.Value);options.ResolveReview();return options.Engine=="capcut-web";
        });
    }
    internal ResourcePackage[] MissingResources() {
        var packages=new HashSet<ResourcePackage>();
        Dictionary<string,AutoAiOptions> settings;
        Validate(out settings,packages);
        return packages.ToArray();
    }
    static void RequireWhisper(FlowNode node,HashSet<ResourcePackage> missing) {
        string variant=SpeechDetectionPage.PreferredModel;
        if(StudioClone.HasWhisperFiles(SpeechDetectionPage.ModelDirectory(variant)))return;
        if(missing==null)Require(false,node,"chưa có model Whisper đã chọn. Mở Trung tâm tài nguyên để kiểm tra.");
        else missing.Add(ResourcePackage.WhisperVariant(variant));
    }
    FlowNode[] Validate(out Dictionary<string,AutoAiOptions> settings,HashSet<ResourcePackage> missing=null) {
        settings=new Dictionary<string,AutoAiOptions>();
        var order=Ordered();
        if(order.Length==0 || order.Count(node=>IsTrigger(node.Kind))!=1)
            throw new InvalidOperationException("Quy trình cần đúng một node Bắt đầu hoặc Lịch chạy.");
        var types=new Dictionary<string,int>();
        foreach(var node in order) {
            int input=0;
            if(node.Parent!=null)types.TryGetValue(node.Parent,out input);
            if(!IsTrigger(node.Kind)&&node.Parent==null&&node.Inputs==null)
                throw new InvalidOperationException(node.Title+": chưa nối đầu vào.");
            if(node.Inputs!=null)foreach(var wire in node.Inputs) {
                int bit=FlowPorts.Bit(wire.Key);
                Require((types[wire.Value]&bit)!=0,node,"node nguồn không có đầu ra "+wire.Key+" với cấu hình hiện tại.");
                input|=bit;
            }
            string value=node.Value??"";
            switch(node.Kind) {
                case "schedule": AutoSchedule.Read(value).Validate();break;
                case "video": Require(File.Exists(value),node,"chưa chọn video.");input|=1;break;
                case "library": Require(File.Exists(value),node,"chưa chọn tệp từ Kho video.");input|=1;break;
                case "episodes": Require(EpisodeFiles(value).Length>0,node,"chưa chọn các tập đã có trên máy.");input|=1;break;
                case "current-project":case "project":
                    Require(File.Exists(value)&&Path.GetExtension(value).Equals(VideoProject.Extension,StringComparison.OrdinalIgnoreCase),node,"chưa chọn dự án Edit.");
                    VideoProject.Load(value);input|=16;break;
                case "render": Require((input&16)!=0,node,"cần dự án Edit đầu vào.");input|=1;break;
                case "download-urls":case "download-episodes": Links(value);input|=1;break;
                case "folder": Require(MediaFiles(value).Length>0,node,"thư mục chưa có video.");input|=1;break;
                case "audio": Require(File.Exists(value),node,"chưa chọn âm thanh.");input|=2;break;
                case "srt":
                    Require(File.Exists(value),node,"chưa chọn SRT hoặc TXT.");
                    input|=Path.GetExtension(value).Equals(".srt",StringComparison.OrdinalIgnoreCase)?4:8;break;
                case "text": Require(!string.IsNullOrWhiteSpace(value),node,"chưa nhập văn bản.");input|=8;break;
                case "convert": Require((input&1)!=0,node,"cần đầu vào video.");break;
                case "stt":
                    Require((input&3)!=0,node,"cần video hoặc âm thanh.");
                    RequireWhisper(node,missing);
                    input|=4;break;
                case "tts": Require((input&12)!=0,node,"cần văn bản hoặc SRT.");input|=2;break;
                case "translate":case "translate-srt":
                    Require((input&(node.Kind=="translate-srt"?4:12))!=0,node,"cần văn bản hoặc SRT.");
                    Translation(value);break;
                case "translate-local":
                    Require((input&12)!=0,node,"cần văn bản hoặc SRT.");
                    var local=AutoAiOptions.Read(value);local.ValidateTranslation(missing==null);settings.Add(node.Id,local);
                    if(missing!=null&&local.Source!=local.Target&&AutoAiOptions.ModelDirectory()==null)missing.Add(ResourcePackage.M2m100);
                    input|=8;break;
                case "review-ai":
                    Require((input&1)!=0,node,"cần video đầu vào.");
                    if((input&4)==0)RequireWhisper(node,missing);
                    var review=AutoAiOptions.Read(value);review.ResolveReview();review.ValidateReview();settings.Add(node.Id,review);
                    input|=30;break;
                case "dub":
                    Require((input&1)!=0,node,"cần video đầu vào.");
                    if((input&4)==0)RequireWhisper(node,missing);
                    input|=2;break;
                case "condition":
                    Require(new[]{"video","srt","audio","project","text"}.Contains(value),node,"chọn loại tệp cần kiểm tra.");break;
                case "save": Require(input!=0,node,"cần một tệp đầu vào.");break;
                case "edit": Require((input&1)!=0,node,"cần video để tạo dự án.");input|=16;break;
                case "open-edit":Require((input&17)!=0,node,"cần video hoặc dự án Edit.");input|=16;break;
                case "youtube":case "tiktok":case "facebook":case "publish-api":
                    Require((input&1)!=0,node,"cần đầu vào video.");
                    var publishing=PublishSettings.Read(node);
                    publishing.Validate(node.Kind);
                    if(publishing.Live&&node.Kind!="publish-api")Require(PublishSecrets.Read(publishing.Scope(node))!=null,node,"chưa kết nối tài khoản.");
                    break;
            }
            types[node.Id]=input;
        }
        return order;
    }
    static void Require(bool test,FlowNode node,string detail){if(!test)throw new InvalidOperationException(node.Title+": "+detail);}
    static string[] MediaFiles(string directory) {
        return Directory.Exists(directory)?Directory.EnumerateFiles(directory).Where(file=>
            new[]{".mp4",".mkv",".mov",".avi",".webm",".m4v"}.Contains(Path.GetExtension(file).ToLowerInvariant())).OrderBy(file=>file).ToArray():new string[0];
    }
    sealed class Entry {
        internal string Video,Audio,Caption,Text,Project,OriginVideo,InputError;
        internal object Key=new object();
        internal Entry Copy(){return (Entry)MemberwiseClone();}
        internal string Artifact(string port) {
            switch(port){
                case FlowPorts.Video:return Video;
                case FlowPorts.Audio:return Audio;
                case FlowPorts.Caption:return Caption;
                case FlowPorts.Project:return Project;
                default:return Text;
            }
        }
        internal void SetArtifact(string port,string value) {
            switch(port){
                case FlowPorts.Video:Video=value;break;
                case FlowPorts.Audio:Audio=value;break;
                case FlowPorts.Caption:Caption=value;break;
                case FlowPorts.Project:Project=value;break;
                default:Text=value;break;
            }
        }
    }
    static List<Entry> InputsFor(FlowNode node,Dictionary<string,List<Entry>> data) {
        var inherited=node.Parent==null?null:data[node.Parent];
        if(node.Inputs==null)return inherited==null?new List<Entry>{new Entry()}:inherited.Select(item=>item.Copy()).ToList();
        if(inherited!=null&&inherited.Count==0)return new List<Entry>();
        var ports=FlowPorts.Data.Where(port=>node.SourceFor(port)!=null).ToArray();
        var streams=ports.ToDictionary(port=>port,port=>data[node.SourceFor(port)]
            .Where(item=>!string.IsNullOrWhiteSpace(item.Artifact(port))).ToArray());
        if(node.Kind=="done"||node.Kind=="save") {
            var items=new List<Entry>();
            if(inherited!=null)items.AddRange(inherited.Select(item=>item.Copy()));
            foreach(string port in ports)
                foreach(var source in streams[port]) {
                    var row=new Entry{Key=source.Key,OriginVideo=source.OriginVideo};
                    row.SetArtifact(port,source.Artifact(port));items.Add(row);
                }
            return items;
        }
        string primary=ports[0];
        bool keepInherited=inherited!=null&&inherited.Any(item=>FlowPorts.Data.Any(port=>item.Artifact(port)!=null));
        var driver=keepInherited ? (IEnumerable<Entry>)inherited : streams[primary];
        return driver.Select(origin=>{
            var row=keepInherited?origin.Copy():new Entry{Key=origin.Key,OriginVideo=origin.OriginVideo};
            foreach(string port in ports) {
                var candidates=streams[port];
                var match=!keepInherited&&port==primary?origin:MatchInput(origin,port,candidates);
                if(match==null) {
                    row.InputError=node.Title+": không ghép được duy nhất dữ liệu "+port+" từ nhánh đã nối.";
                    break;
                }
                row.SetArtifact(port,match.Artifact(port));
                if(port==FlowPorts.Video)row.OriginVideo=match.OriginVideo??match.Video;
            }
            return row;
        }).ToList();
    }
    static Entry MatchInput(Entry origin,string port,Entry[] candidates) {
        var linked=candidates.Where(item=>item.Key==origin.Key).ToArray();
        if(linked.Length==0&&!string.IsNullOrEmpty(origin.OriginVideo)) {
            string name=Path.GetFileNameWithoutExtension(origin.OriginVideo);
            linked=candidates.Where(item=>string.Equals(item.OriginVideo,origin.OriginVideo,StringComparison.OrdinalIgnoreCase)||
                (port!=FlowPorts.Words&&item.OriginVideo==null&&
                 string.Equals(Path.GetFileNameWithoutExtension(item.Artifact(port)),name,StringComparison.OrdinalIgnoreCase))).ToArray();
        }
        if(linked.Length==1)return linked[0];
        if(linked.Length==0&&candidates.Length==1&&(origin.OriginVideo==null||candidates[0].OriginVideo==null))return candidates[0];
        return null;
    }
    internal static AutoFlow Template(params string[] kinds) {
        var flow=new AutoFlow();string parent=null;
        foreach(var kind in kinds)parent=flow.Add(kind,parent).Id;
        return flow;
    }
    internal void Run(string folder,CancellationToken cancel,Action<string> record,Action<string> output,Action boundary,
        Action<string> tiktokConsent=null,Func<string,bool> reservePublication=null,
        Action<AutoStepProgress> progress=null,bool continueOnError=false,int retries=0,Func<string,string> capcutImport=null) {
        Dictionary<string,AutoAiOptions> settings;
        var order=Validate(out settings);
        if(capcutImport==null&&settings.Values.Any(options=>options.Engine=="capcut-web"))
            throw new InvalidOperationException("CapCut Web cần nhập tệp giọng đọc trong lượt chạy thủ công.");
        var data=new Dictionary<string,List<Entry>>();
        int failures=0;
        foreach(var node in order) {
            cancel.ThrowIfCancellationRequested();
            var values=InputsFor(node,data);
            record("Đang chạy · "+node.Title);
            if(values.Count>0 && (node.Kind=="folder"||node.Kind=="episodes"))
                values=(node.Kind=="folder"?MediaFiles(node.Value):EpisodeFiles(node.Value)).Select(path=>new Entry{Video=path,OriginVideo=path}).ToList();
            if(node.Kind=="condition") {
                values=values.Where(item=>node.Value=="video"?File.Exists(item.Video):node.Value=="srt"?File.Exists(item.Caption):
                    node.Value=="audio"?File.Exists(item.Audio):node.Value=="project"?File.Exists(item.Project):!string.IsNullOrWhiteSpace(item.Text)).ToList();
                record("Điều kiện · còn "+values.Count+" mục đạt.");
            }
            if(node.Kind=="download-urls"||node.Kind=="download-episodes") {
                if(values.Count>0) {
                    var downloads=new List<Entry>();
                    string[] links=Links(node.Value);
                    for(int number=0;number<links.Length;number++) {
                        string url=links[number];
                        string name=(node.Kind=="download-episodes"?"tap-":"video-")+(number+1)+".mp4";
                        string file=NewFile(folder,name);
                        if(RunStep(node,number+1,name,0,cancel,progress,continueOnError,record,delegate {
                            Publish(file,cancel,path=>VideoDownloadPage.Download(url,path));
                            output(file);
                        },ref failures))downloads.Add(new Entry{Video=file,OriginVideo=file});
                    }
                    values=downloads;
                }
                data[node.Id]=values;record("Kết thúc bước · "+node.Title);boundary();
                continue;
            }
            int index=0;
            var completed=new List<Entry>();
            foreach(var item in values) {
                cancel.ThrowIfCancellationRequested();
                index++;
                string stem=item.Video!=null?Path.GetFileNameWithoutExtension(item.Video):item.Audio!=null?
                    Path.GetFileNameWithoutExtension(item.Audio):"rinachi-"+index;
                string name=Path.GetFileName(item.Video??item.Audio??item.Caption??item.Project??"");
                if(name.Length==0&&new[]{"video","library","audio","srt","current-project","project"}.Contains(node.Kind))name=Path.GetFileName(node.Value);
                string inputDetail=node.Kind=="review-ai"?"Phụ đề: "+(File.Exists(item.Caption)?Path.GetFileName(item.Caption):"Whisper"):
                    node.Kind=="render"&&File.Exists(item.Project)?"Dự án: "+Path.GetFileName(item.Project):"";
                int itemRetries=new[]{"convert","stt","tts","render"}.Contains(node.Kind)?Math.Max(0,Math.Min(3,retries)):0;
                Action step=delegate {
                if(item.InputError!=null)throw new InvalidOperationException(item.InputError);
                switch(node.Kind) {
                    case "video":case "library":item.Video=item.OriginVideo=node.Value;item.Key=new object();break;
                    case "current-project":case "project":item.Project=node.Value;item.Key=new object();break;
                    case "audio":item.Audio=node.Value;item.Key=new object();break;
                    case "srt":if(Path.GetExtension(node.Value).Equals(".srt",StringComparison.OrdinalIgnoreCase))item.Caption=node.Value;else item.Text=File.ReadAllText(node.Value);item.Key=new object();break;
                    case "text":item.Text=node.Value;item.Key=new object();break;
                    case "convert":
                        string videoOut=NewFile(folder,stem+"-mp4.mp4");
                        bool hasExternalAudio=node.SourceFor(FlowPorts.Audio)!=null;
                        var ffmpeg=new List<string>{"-nostdin","-v","error","-n","-i",item.Video};
                        if(hasExternalAudio)ffmpeg.AddRange(new[]{"-i",item.Audio});
                        ffmpeg.AddRange(new[]{"-map","0:v:0","-map",hasExternalAudio?"1:a:0":"0:a?","-c:v","libx264","-pix_fmt","yuv420p","-c:a","aac"});
                        if(hasExternalAudio)ffmpeg.AddRange(new[]{"-af","apad","-shortest"});
                        Publish(videoOut,cancel,path=>SpeechProcess.Execute("ffmpeg.exe",ffmpeg.Concat(new[]{path}),cancel));
                        item.Video=videoOut;output(videoOut);break;
                    case "stt":
                        string subtitle=NewFile(folder,stem+".srt");
                        Publish(subtitle,cancel,path=>SpeechDetectionPage.Subtitle(item.Audio??item.Video,path,StudioClone.ReadPreference("stt-language"),
                            SpeechDetectionPage.PreferredModel,cancel));
                        item.Caption=subtitle;output(subtitle);break;
                    case "tts":
                        string speech=NewFile(folder,stem+"-voice.wav");
                        WorkflowVoice(item.Text,UseCaption(node)?item.Caption:null,speech,cancel);
                        item.Audio=speech;output(speech);break;
                    case "edit":case "open-edit":
                        if(node.Kind=="open-edit"&&File.Exists(item.Project)){output(item.Project);break;}
                        string project=NewFile(folder,stem+VideoProject.Extension);
                        CreateProject(project,item.Video,item.Caption,item.Audio,cancel);
                        item.Project=project;output(project);break;
                    case "render":
                        string rendered=NewFile(folder,Path.GetFileNameWithoutExtension(item.Project)+"-render.mp4");
                        Publish(rendered,cancel,path=>SpeechProcess.Execute(SpeechProcess.StudioPython,new[]{"-X","utf8",
                            Path.Combine(SpeechProcess.ProjectRoot,"editor","workflow_project.py"),"--render",item.Project,path},cancel));
                        item.Video=rendered;output(rendered);break;
                    case "translate-local":
                        var local=settings[node.Id];
                        var cues=UseCaption(node)&&File.Exists(item.Caption)?SpeechCue.Parse(File.ReadAllText(item.Caption)):null;
                        var lines=cues==null?new[]{item.Text}:cues.Select(cue=>cue.Text).ToArray();
                        if(lines.Length==0||lines.All(string.IsNullOrWhiteSpace))throw new InvalidOperationException("Dịch cục bộ: đầu vào không có văn bản.");
                        var result=local.Translate(lines,cancel);
                        string localFolder=local.DirectoryFor(folder);
                        Directory.CreateDirectory(localFolder);
                        string textOut=NewFile(localFolder,stem+"-"+local.Target+".txt");
                        string captionOut=cues==null?null:NewFile(localFolder,stem+"-"+local.Target+".srt");
                        item.Text=string.Join(Environment.NewLine,result);
                        if(cues!=null)for(int cue=0;cue<cues.Length;cue++)cues[cue].Text=result[cue];
                        bool textWritten=false;
                        try {
                            Publish(textOut,cancel,path=>File.WriteAllText(path,item.Text));
                            textWritten=true;
                            if(captionOut!=null)Publish(captionOut,cancel,path=>File.WriteAllText(path,SpeechCue.Format(cues,true)));
                        } catch {
                            if(textWritten)File.Delete(textOut);
                            throw;
                        }
                        if(captionOut!=null){item.Caption=captionOut;output(captionOut);}
                        output(textOut);break;
                    case "review-ai":
                        var review=settings[node.Id];
                        string sourceCaption=item.Caption;
                        string reviewFolder=review.DirectoryFor(folder);
                        Directory.CreateDirectory(reviewFolder);
                        string destination=Path.Combine(reviewFolder,stem+"-Review-"+Guid.NewGuid().ToString("N").Substring(0,10));
                        string staging=SpeechProcess.StageDirectory(reviewFolder);
                        try {
                            if(!File.Exists(sourceCaption)) {
                                sourceCaption=Path.Combine(staging,"Nguon.srt");
                                SpeechDetectionPage.Subtitle(item.Video,sourceCaption,StudioClone.ReadPreference("stt-language"),
                                    SpeechDetectionPage.PreferredModel,cancel);
                            }
                            review.BuildReview(item.Video,sourceCaption,staging,destination,cancel,capcutImport);
                            cancel.ThrowIfCancellationRequested();
                            Directory.Move(staging,destination);
                        } finally {if(Directory.Exists(staging))Directory.Delete(staging,true);}
                        item.Project=Path.Combine(destination,"Review-phim.rncclone");
                        item.Audio=Path.Combine(destination,"Review-phim.wav");
                        item.Caption=Path.Combine(destination,"Review-phim.srt");
                        string narration=Path.Combine(destination,"Loi-dan.txt");
                        item.Text=File.ReadAllText(narration);
                        foreach(string artifact in new[]{item.Project,item.Audio,item.Caption,narration})output(artifact);
                        break;
                    case "translate":case "translate-srt":
                        var translation=Translation(node.Value);
                        string captionInput=UseCaption(node)?item.Caption:null;
                        var rows=captionInput!=null?SpeechCue.Parse(File.ReadAllText(captionInput)):
                            new[]{new SpeechCue{Start=0,End=1000,Text=item.Text}};
                        AiTranslationRouting.Translate(rows,translation.Item1,translation.Item2,translation.Item3,cancel,record);
                        string translated=NewFile(folder,stem+"-"+translation.Item2+(captionInput==null?".txt":".srt"));
                        if(captionInput==null)item.Text=rows[0].Text;
                        Publish(translated,cancel,path=>File.WriteAllText(path,captionInput==null?item.Text:SpeechCue.Format(rows,true)));
                        if(captionInput!=null)item.Caption=translated;
                        output(translated);break;
                    case "dub":
                        if(item.Caption==null) {
                            string captions=NewFile(folder,stem+"-dub.srt");
                            Publish(captions,cancel,path=>SpeechDetectionPage.Subtitle(item.Video,path,StudioClone.ReadPreference("stt-language"),
                                SpeechDetectionPage.PreferredModel,cancel));item.Caption=captions;output(captions);
                        }
                        string audio=NewFile(folder,stem+"-dub.wav");WorkflowVoice(null,item.Caption,audio,cancel);item.Audio=audio;output(audio);
                        string dubbed=NewFile(folder,stem+"-dub.mp4");
                        Publish(dubbed,cancel,path=>SpeechProcess.Execute("ffmpeg.exe",new[]{"-nostdin","-v","error","-n","-i",item.Video,"-i",audio,
                            "-map","0:v:0","-map","1:a:0","-c:v","libx264","-pix_fmt","yuv420p","-c:a","aac","-af","apad","-shortest",path},cancel));
                        item.Video=dubbed;output(dubbed);break;
                    case "save":
                        foreach(var artifact in new[]{item.Video,item.Caption,item.Audio,item.Project}.Where(File.Exists).Distinct())
                            if(!string.Equals(Path.GetDirectoryName(artifact),folder,StringComparison.OrdinalIgnoreCase)) {
                                string copy=NewFile(folder,Path.GetFileName(artifact));
                                Publish(copy,cancel,path=>{
                                    using(var reader=File.OpenRead(artifact))using(var writer=File.Create(path)) {
                                        var buffer=new byte[131072];int bytes;
                                        while((bytes=reader.Read(buffer,0,buffer.Length))>0){cancel.ThrowIfCancellationRequested();writer.Write(buffer,0,bytes);}
                                    }
                                });output(copy);
                            }
                        if(!string.IsNullOrWhiteSpace(item.Text)) {
                            string txt=NewFile(folder,stem+".txt");
                            Publish(txt,cancel,path=>File.WriteAllText(path,item.Text));output(txt);
                        }
                        break;
                    case "youtube":case "tiktok":case "facebook":case "publish-api":
                        var publishing=PublishSettings.Read(node);
                        var account=publishing.Live?PublishSecrets.Read(publishing.Scope(node)):null;
                        if(publishing.Live&&reservePublication!=null&&!reservePublication(PublicationKey(node,item.Video,cancel))) {
                            record("Bỏ qua · "+node.Title+" · đã có lượt gửi cho video này.");break;
                        }
                        record(new PublishClient().Publish(node.Kind,publishing,item.Video,account,cancel,tiktokConsent));break;
                }
                };
                if(RunStep(node,index,name,itemRetries,cancel,progress,continueOnError,record,step,ref failures,inputDetail))completed.Add(item);
            }
            data[node.Id]=completed;record("Kết thúc bước · "+node.Title);boundary();
        }
        if(failures>0)throw new IOException(failures+" mục gặp lỗi. Xem Tiến độ từng tập để biết chi tiết.");
    }
    static bool UseCaption(FlowNode node) {
        return node.SourceFor(FlowPorts.Words)==null||node.SourceFor(FlowPorts.Caption)!=null;
    }
    static bool RunStep(FlowNode node,int index,string name,int retries,CancellationToken cancel,Action<AutoStepProgress> progress,
        bool continueOnError,Action<string> record,Action work,ref int failures,string detail="") {
        if(progress!=null)progress(new AutoStepProgress(node.Id,index,name,node.Title,"Đang chạy",detail));
        for(int attempt=0;;attempt++) {
            cancel.ThrowIfCancellationRequested();
            try {
                work();
                if(progress!=null)progress(new AutoStepProgress(node.Id,index,name,node.Title,"Hoàn tất",detail));
                return true;
            }catch(OperationCanceledException) {
                if(progress!=null)progress(new AutoStepProgress(node.Id,index,name,node.Title,"Đã dừng",""));
                throw;
            }catch(Exception error) {
                if(cancel.IsCancellationRequested) {
                    if(progress!=null)progress(new AutoStepProgress(node.Id,index,name,node.Title,"Đã dừng",""));
                    cancel.ThrowIfCancellationRequested();
                }
                if(attempt<retries) {
                    if(progress!=null)progress(new AutoStepProgress(node.Id,index,name,node.Title,"Thử lại",error.Message));
                    continue;
                }
                failures++;
                if(progress!=null)progress(new AutoStepProgress(node.Id,index,name,node.Title,"Lỗi",error.Message));
                if(!continueOnError)throw;
                record(node.Title+" · "+error.Message);return false;
            }
        }
    }
    static string[] EpisodeFiles(string value) {
        var paths=(value??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(paths.Length>100||paths.Any(path=>!File.Exists(path)))throw new ArgumentException("Chọn tối đa 100 tập đã có trên máy.");
        return paths;
    }
    static string[] Links(string text) {
        string[] urls=(text??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(url=>url.Trim())
            .Where(url=>url.Length>0).Distinct().ToArray();
        if(urls.Length==0||urls.Length>100||urls.Any(url=>{
            Uri uri;return !Uri.TryCreate(url,UriKind.Absolute,out uri)||uri.Scheme!="https"||uri.UserInfo.Length>0;
        }))throw new ArgumentException("Nhập 1–100 liên kết HTTPS trực tiếp tới tệp video, mỗi dòng một liên kết.");
        return urls;
    }
    static Tuple<AiTranslationRoute[],string,string> Translation(string value) {
        string[] parts=(value??"").Split('|');
        int index=parts.Length==2?Array.IndexOf(SpeechDetectionPage.LanguageCodes,parts[1]):-1;
        if(index<1)throw new ArgumentException("Chọn ngôn ngữ đích.");
        var single=AiTranslationRouting.Route(parts[0]);
        var routes=parts[0]==AiTranslationRouting.SharedId?AiTranslationRouting.ConfiguredRoutes():
            single==null?new AiTranslationRoute[0]:new[]{single};
        if(routes.Length==0)throw new ArgumentException("Chọn nguồn dịch đã thiết lập trong Cấu hình AI.");
        return Tuple.Create(routes,parts[1],SpeechDetectionPage.LanguageNames[index]);
    }
    static string PublicationKey(FlowNode node,string path,CancellationToken cancel) {
        using(var file=File.OpenRead(path))using(var hash=SHA256.Create()) {
            var bytes=new byte[128*1024];int read;
            while((read=file.Read(bytes,0,bytes.Length))>0) {
                cancel.ThrowIfCancellationRequested();hash.TransformBlock(bytes,0,read,bytes,0);
            }
            hash.TransformFinalBlock(new byte[0],0,0);
            return node.Id+"-"+BitConverter.ToString(hash.Hash).Replace("-","");
        }
    }
    static string NewFile(string folder,string name){return VoiceExport.Reserve(Path.Combine(folder,name),new string[0]);}
    static void Publish(string output,CancellationToken cancel,Action<string> write) {
        string dir=SpeechProcess.StageDirectory(Path.GetDirectoryName(output));
        try {
            string temp=Path.Combine(dir,Path.GetFileName(output));
            write(temp);cancel.ThrowIfCancellationRequested();File.Move(temp,output);
        } finally {Directory.Delete(dir,true);}
    }
    internal static void WorkflowVoice(string text,string subtitle,string output,CancellationToken cancel) {
        string voice;
        using(var synth=new SpeechSynthesizer()) {
            var voices=synth.GetInstalledVoices().Where(v=>v.Enabled).Select(v=>v.VoiceInfo.Name).ToArray();
            voice=voices.FirstOrDefault(v=>v==StudioClone.ReadPreference("voice-name"))??voices.FirstOrDefault();
        }
        if(voice==null)throw new InvalidOperationException("Không có giọng đọc Windows đã cài.");
        VoiceWorkbench.Export(new VoiceJob{Text=text,Cues=subtitle==null?null:SpeechCue.Parse(File.ReadAllText(subtitle)),Voice=voice,Path=output},cancel);
    }
    internal static void CreateProject(string output,string video,string subtitle,string audio,CancellationToken cancel) {
        string worker=Path.Combine(SpeechProcess.ProjectRoot,"editor","workflow_project.py");
        SpeechProcess.Execute(SpeechProcess.StudioPython,new[]{"-X","utf8",worker,output,video,subtitle??"",audio??""},cancel);
    }
}
