using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

internal static class SubtitleProcessing {
    internal static string Mode {get{return StudioClone.ReadPreference("subtitle-ai-mode")=="local"?"local":"online";}}

    internal static AiTranslationRoute[] Routes(string mode,string source,string target,string selected) {
        bool local=mode=="local";
        string[] ids=string.IsNullOrEmpty(selected)||selected==AiTranslationRouting.SharedId?
            AiTranslationRouting.PreferredOrder(local,""):new[]{selected};
        return ids.Select(id=>{
            if(id!="m2m100")return AiTranslationRouting.Route(id);
            if(source.Length==0||AutoAiOptions.ModelDirectory()==null)return null;
            return new AiTranslationRoute{Name="M2M100",Translate=(lines,code,name,token)=>
                new AutoAiOptions{Source=source,Target=target}.Translate(lines,token)};
        }).Where(route=>route!=null).ToArray();
    }

    internal static bool CanOfferM2m(string mode,string selected) {
        return mode=="local"&&(selected=="m2m100"||
            (string.IsNullOrEmpty(selected)||selected==AiTranslationRouting.SharedId)&&StudioClone.ActiveLocalAiOrder().Contains("m2m100"));
    }

    internal static string MissingSource(string mode,string language) {
        return mode=="local"&&language.Length==0?
            "Chọn ngôn ngữ nguồn khi dùng M2M100, hoặc cấu hình LM Studio/Ollama.":
            "Chưa có nguồn dịch phù hợp. Kiểm tra Cấu hình AI và Tài nguyên.";
    }

    internal static string Wrap(string text,int limit) {
        var lines=new List<string>();
        foreach(string paragraph in text.Replace("\r\n","\n").Replace('\r','\n').Split('\n')) {
            var line=new StringBuilder();
            int length=0;
            foreach(string word in paragraph.Split((char[])null,StringSplitOptions.RemoveEmptyEntries)) {
                int[] points=StringInfo.ParseCombiningCharacters(word);
                if(length>0&&length+points.Length+1>limit) {
                    lines.Add(line.ToString());line.Clear();length=0;
                }
                for(int offset=0;offset<points.Length;offset+=limit) {
                    int count=Math.Min(limit,points.Length-offset);
                    int end=offset+count==points.Length?word.Length:points[offset+count];
                    if(length>0){line.Append(' ');length++;}
                    line.Append(word,points[offset],end-points[offset]);length+=count;
                    if(offset+count<points.Length){lines.Add(line.ToString());line.Clear();length=0;}
                }
            }
            if(length>0)lines.Add(line.ToString());
        }
        return string.Join("\n",lines);
    }

    internal sealed class Request {
        public string Source {get;set;}
        public string Target {get;set;}
        public string Mode {get;set;}
        public string[] Lines {get;set;}
    }

    internal static void Run(string path,string output) {
        var json=new JavaScriptSerializer{MaxJsonLength=4*1024*1024};
        if(new FileInfo(path).Length>json.MaxJsonLength)throw new ArgumentException("Danh sách phụ đề quá lớn.");
        var request=json.Deserialize<Request>(File.ReadAllText(path,Encoding.UTF8));
        string source=request.Source??"",target=request.Target??"";
        if(!SpeechDetectionPage.LanguageCodes.Contains(source)||target.Length==0||
            !SpeechDetectionPage.LanguageCodes.Contains(target)||request.Lines==null||request.Lines.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Ngôn ngữ hoặc nội dung phụ đề không hợp lệ.");
        string mode=request.Mode=="local"||request.Mode=="online"?request.Mode:Mode;
        var cues=request.Lines.Select(line=>new SpeechCue{Text=line}).ToArray();
        if(source!=target&&cues.Length>0) {
            var routes=Routes(mode,source,target,"");
            if(routes.Length==0)throw new IOException(MissingSource(mode,source));
            AiTranslationRouting.Translate(cues,routes,target,
                SpeechDetectionPage.LanguageNames[Array.IndexOf(SpeechDetectionPage.LanguageCodes,target)],CancellationToken.None);
        }
        File.WriteAllText(output,json.Serialize(cues.Select(cue=>cue.Text).ToArray()),new UTF8Encoding(false));
    }
}
