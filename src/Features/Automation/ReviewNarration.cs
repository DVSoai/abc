using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

internal static class ReviewNarration {
    internal static string WriterMode() {
        string mode=StudioClone.ReadPreference("review-ai-mode");
        if(mode=="online"||mode=="local")return mode;
        return StudioClone.ReadPreference("review-provider")=="local"?"local":"online";
    }

    internal static string PreferredSource() {
        string mode=StudioClone.ReadPreference("review-ai-mode"),source=StudioClone.ReadPreference("review-ai-source");
        if(mode.Length>0||source.Length>0)return source;
        string legacy=StudioClone.ReadPreference("review-provider");
        return legacy=="gemini"?"gemini":legacy=="local"?"extract":"";
    }

    internal static string Write(string mode,string preferred,string prompt,CancellationToken cancel) {
        if(mode!="local"&&mode!="online")throw new ArgumentException("Chế độ viết lời dẫn không hợp lệ.");
        var sources=AiTranslationRouting.PreferredOrder(mode=="local",preferred)
            .Select(id=>AssistantSource.Options.FirstOrDefault(source=>source.Id==id))
            .Where(source=>source!=null&&source.Ready).ToArray();
        var failed=new List<string>();
        foreach(var source in sources){
            cancel.ThrowIfCancellationRequested();
            try {
                string answer=source.Web?AiWebSession.ReplyConfigured(source,new[]{prompt},cancel)[0]:source.Reply(prompt,cancel);
                if(!string.IsNullOrWhiteSpace(answer))return answer;
                failed.Add(source.Name);
            } catch(Exception error) {
                if(!(error is IOException||error is WebException||error is FormatException||
                    error is ArgumentException||error is InvalidOperationException||error is UnauthorizedAccessException||
                    error is System.ComponentModel.Win32Exception))throw;
                cancel.ThrowIfCancellationRequested();
                failed.Add(source.Name);
            }
        }
        throw new IOException(failed.Count==0?"Chưa có nguồn AI viết lời dẫn sẵn sàng trong Cấu hình AI.":
            "Các nguồn AI chưa trả lời dẫn hợp lệ: "+string.Join(", ",failed)+".");
    }

    internal static void Run(string requestPath,string responsePath) {
        var json=new JavaScriptSerializer{MaxJsonLength=2*1024*1024};
        var request=json.Deserialize<Dictionary<string,string>>(File.ReadAllText(requestPath,Encoding.UTF8));
        string result=Write(request["mode"],request["provider"],request["prompt"],CancellationToken.None);
        File.WriteAllText(responsePath,result,new UTF8Encoding(false));
    }
}
