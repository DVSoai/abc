using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

internal static class DubbingTranslation {
    internal sealed class Request {
        public string Mode {get;set;}
        public string Source {get;set;}
        public string Target {get;set;}
        public string[] Lines {get;set;}
        public bool Cast {get;set;}
    }

    internal static AiTranslationRoute[] Routes(string mode,string source,string target,bool detectSpeaker,bool revise=false,string[] original=null) {
        bool local=mode=="local";
        string preferred=StudioClone.ReadPreference(local?"voiceover-local-source":"voiceover-online-source");
        string context=Context(original);
        return AiTranslationRouting.PreferredOrder(local,preferred).Select(id=>{
            if(revise&&(id=="m2m100"||id==AiTranslationRouting.GoogleId))return null;
            if(id!="m2m100")return AiTranslationRouting.Route(id,detectSpeaker,context,revise);
            if(source.Length==0||AutoAiOptions.ModelDirectory()==null)return null;
            return new AiTranslationRoute{Name="M2M100",Translate=(rows,lang,name,token)=>
                new AutoAiOptions{Source=source,Target=target}.Translate(rows,token)};
        }).Where(route=>route!=null).ToArray();
    }

    static string Context(string[] original) {
        string notes=StudioClone.ReadPreference("voiceover-context");
        string glossary=StudioClone.ReadPreference("voiceover-glossary");
        string instructions=StudioClone.ReadPreference("voiceover-custom-prompt");
        string profile=StudioClone.ReadPreference("voiceover-context-name"),profileNotes="";
        if(profile.Length>0) {
            try {
                var data=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(StudioClone.ReadPreference("voiceover-context-profiles"));
                if(data!=null)data.TryGetValue(profile,out profileNotes);
            } catch(ArgumentException){}catch(InvalidOperationException){}
        }
        string style=StudioClone.ReadPreference("voiceover-dialogue-style"),adapt=StudioClone.ReadPreference("voiceover-adaptation");
        string manner=style=="natural"?"Tự nhiên, dễ nói":style=="formal"?"Trang trọng":style=="casual"?"Thân mật":"Giữ phong cách bản gốc";
        string adaptation=adapt=="flexible"?"Diễn đạt linh hoạt nhưng giữ ý":"Sát nghĩa, ít biên soạn";
        string priority="";
        if(original!=null&&StudioClone.ReadPreference("voiceover-context-first")=="1") {
            string synopsis=string.Join(" ",original.Take(12));
            if(synopsis.Length>2400)synopsis=synopsis.Substring(0,2400);
            priority="Ưu tiên dùng mạch thoại để xác định nhân vật, cách xưng hô và quan hệ trước khi diễn đạt. "+
                "Chỉ dịch các câu được giao, không đoán thêm tình tiết. Đây là lời thoại tham chiếu: "+synopsis;
        }
        return string.Join("\n",new[]{"Phong cách: "+manner+". "+adaptation+".",priority,profileNotes,notes,glossary,instructions}
            .Where(item=>!string.IsNullOrWhiteSpace(item)).Distinct());
    }

    internal static void Run(string path) {
        var json=new JavaScriptSerializer{MaxJsonLength=4*1024*1024};
        if(new FileInfo(path).Length>json.MaxJsonLength)throw new ArgumentException("Danh sách lời thoại quá lớn.");
        var job=json.Deserialize<Request>(File.ReadAllText(path,Encoding.UTF8));
        if(job==null||job.Lines==null||job.Lines.Length==0||job.Lines.Any(string.IsNullOrWhiteSpace)||
            (job.Mode!="online"&&job.Mode!="local"))throw new ArgumentException("Thiếu nguồn dịch hoặc lời thoại.");
        string source=(job.Source??"").Split('-')[0],target=(job.Target??"").Split('-')[0];
        if(target.Length==0)throw new ArgumentException("Chọn ngôn ngữ giọng đọc.");
        var cues=job.Lines.Select(line=>new SpeechCue{Text=line}).ToArray();
        var log=new List<string>();
        var active=StudioClone.ReadPreference("voiceover-translate-lyrics")=="1"?cues:
            cues.Where(cue=>!cue.Text.TrimStart().StartsWith("♪",StringComparison.Ordinal)&&
                !cue.Text.TrimStart().StartsWith("♫",StringComparison.Ordinal)).ToArray();
        string[] originals=active.Select(cue=>cue.Text).ToArray();
        int webSize=BatchSize("voiceover-web-batch-size",100),apiSize=BatchSize("voiceover-api-batch-size",70);
        if(source!=target&&active.Length>0) {
            var routes=Routes(job.Mode,source,target,job.Cast,false,originals);
            if(routes.Length==0&&job.Mode=="local")
                throw new IOException("Cấu hình LM Studio/Ollama hoặc chọn ngôn ngữ nguồn và dùng bộ M2M100 đã cài.");
            AiTranslationRouting.TranslateWebBatches(active,routes,target,target,CancellationToken.None,log.Add,webSize,apiSize);
            if(StudioClone.ReadPreference("voiceover-story-review")=="1") {
                var revisers=Routes(job.Mode,source,target,false,true,originals);
                if(revisers.Length>0) {
                    var draft=active.Select((cue,i)=>new SpeechCue{Text=json.Serialize(new{original=originals[i],draft=cue.Text})}).ToArray();
                    try {
                        AiTranslationRouting.TranslateWebBatches(draft,revisers,target,target,CancellationToken.None,log.Add,webSize,apiSize);
                        for(int i=0;i<active.Length;i++)active[i].Text=draft[i].Text;
                        log.Add("Đã rà soát lời thoại trước khi tạo giọng.");
                    } catch(IOException){log.Add("Nguồn AI chưa rà soát được. Dùng bản dịch nháp.");}
                }
            }
        }
        byte[] bytes=Encoding.UTF8.GetBytes(json.Serialize(new{lines=cues.Select(cue=>cue.Text),messages=log}));
        using(var output=Console.OpenStandardOutput())output.Write(bytes,0,bytes.Length);
    }

    static int BatchSize(string key,int defaults) {
        int value;
        return int.TryParse(StudioClone.ReadPreference(key),out value)?Math.Max(1,Math.Min(100,value)):defaults;
    }
}
