using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

partial class StudioClone {
    static readonly string[] TtsModelIds={"vieneu","chatterbox","piper","kokoro","windows"};
    static readonly string[] TtsModelLabels={"VieNeu-TTS v3 Turbo","Chatterbox đa ngôn ngữ","Piper · tiếng Việt",
        "Kokoro v1.1 INT8 · tiếng Anh và Trung","Windows · giọng hệ thống"};
    static readonly string[] TtsChatterboxIds={"en","zh","ja","ko","fr","de","es","it","pt","ru","ar","hi","th"};
    static readonly string[] TtsChatterboxLabels={"English","中文","日本語","한국어","Français","Deutsch","Español",
        "Italiano","Português","Русский","العربية","हिन्दी","ไทย"};
    static readonly KeyValuePair<string,string>[] CapCutReferenceVoices=LoadCapCutReferenceVoices();

    static KeyValuePair<string,string>[] LoadCapCutReferenceVoices() {
        using(var stream=typeof(StudioClone).Assembly.GetManifestResourceStream("CapCutVoiceCatalog.json"))
        using(var reader=new StreamReader(stream)) {
            return new JavaScriptSerializer().Deserialize<Dictionary<string,string>[]>(reader.ReadToEnd())
                .Select(voice=>VoiceChoice(voice["id"],voice["label"])).ToArray();
        }
    }

    string TtsCapCutUrl() {
        string mode=ReadPreference("tts-capcut-private");
        if(mode=="0")return "";
        if(mode=="1")return ReadPreference("tts-capcut-url").Trim();
        string service=(Environment.GetEnvironmentVariable("RINACHI_CAPCUT_TTS_URL")??"").Trim();
        return service.Length>0?service:ReadPreference("review-capcut-url").Trim();
    }
    static int CapCutVoiceOrder(string label) {
        int position=Array.FindIndex(CapCutReferenceVoices,voice=>string.Equals(voice.Value,label,StringComparison.OrdinalIgnoreCase));
        return position<0?CapCutReferenceVoices.Length:position;
    }
    static int TtsVoiceIndex(string source,KeyValuePair<string,string>[] choices,string value) {
        int index=Array.FindIndex(choices,item=>item.Key==value);
        if(index<0&&source=="capcut-web")index=Array.FindIndex(choices,item=>item.Value==value);
        return Math.Max(0,index);
    }
    static string CapCutReferenceStatus() {
        return "Đã nạp "+CapCutReferenceVoices.Length+" giọng CapCut tham chiếu.";
    }
    static string CapCutCatalogStatus(KeyValuePair<string,string>[] voices) {
        int matched=voices.Select(voice=>CapCutVoiceOrder(voice.Value)).Distinct()
            .Count(position=>position<CapCutReferenceVoices.Length);
        return "Đã nạp "+voices.Length+" giọng từ dịch vụ · khớp "+matched+"/"+CapCutReferenceVoices.Length+" giọng bản gốc.";
    }
    static int TtsSpeed() {
        int value;
        if(int.TryParse(ReadPreference("tts-speed"),out value))return Math.Min(150,Math.Max(50,value));
        return int.TryParse(ReadPreference("voice-rate"),out value)?Math.Min(150,Math.Max(50,100+8*value)):100;
    }
    static KeyValuePair<string,string>[] TtsLocalChoices(string engine,string[] windows) {
        if(engine=="vieneu")return new[]{VoiceChoice("","Tự chọn theo model"),VoiceChoice("__vieneu_random__","Giọng ngẫu nhiên")}
            .Concat(VieNeuDubbingVoices("vi").Where(item=>item.Key.Length>0)).ToArray();
        if(engine=="chatterbox")return new[]{VoiceChoice("","Tự chọn theo model"),
            VoiceChoice("__chatterbox_random__","Giọng ngẫu nhiên")};
        return TtsChoices(engine,windows);
    }
    static string TtsLocalVoiceIndexId(string engine,string value) {
        if(engine=="vieneu"&&!string.IsNullOrEmpty(value)&&!value.StartsWith("__",StringComparison.Ordinal))
            return "__vieneu_preset__:"+value;
        return value;
    }
    static KeyValuePair<string,string>[] TtsSavedOnlineCatalog(string engine,string endpoint) {
        if(engine!="capcut"&&engine!="edge")return new KeyValuePair<string,string>[0];
        if(engine=="capcut"&&(string.IsNullOrWhiteSpace(endpoint)||endpoint.TrimEnd('/')!=ReadPreference("tts-capcut-catalog-url")))
            return new KeyValuePair<string,string>[0];
        try {
            var entries=new JavaScriptSerializer().Deserialize<string[][]>(ReadPreference("tts-catalog-"+engine))??new string[0][];
            return entries.Where(item=>item!=null&&item.Length==2&&!string.IsNullOrWhiteSpace(item[0]))
                .Select(item=>VoiceChoice(item[0],item[1])).ToArray();
        } catch(ArgumentException){return new KeyValuePair<string,string>[0];}
        catch(InvalidOperationException){return new KeyValuePair<string,string>[0];}
    }
    static string SerializeTtsCatalog(IEnumerable<KeyValuePair<string,string>> entries) {
        return new JavaScriptSerializer().Serialize(entries.Select(item=>new[]{item.Key,item.Value}).ToArray());
    }
    static string TtsModelDirectory(string model) {
        return Path.Combine(ModelsDirectory,model=="piper"?"piper-vi":model);
    }
    static bool TtsModelPresent(string model) {
        string dir=TtsModelDirectory(model);
        var package=ResourcePackage.VoiceModel(model);
        if(package!=null&&package.Ready(dir))return true;
        if(model=="vieneu")return new[]{dir,Path.Combine(dir,"onnx_int8"),Path.Combine(dir,"onnx_update")}
            .Any(path=>new[]{"vieneu_prefill.onnx","vieneu_decode_step.onnx","vieneu_acoustic_cached.onnx"}
                .All(file=>File.Exists(Path.Combine(path,file))));
        if(model=="chatterbox")return new[]{"ve.pt","s3gen.pt","grapheme_mtl_merged_expanded_v1.json"}
            .All(file=>File.Exists(Path.Combine(dir,file)))&&Directory.EnumerateFiles(dir,"*.safetensors").Any();
        if(model=="kokoro")return new[]{"kokoro-v1.1-zh.int8.onnx","voices-v1.1-zh.bin"}.All(file=>File.Exists(Path.Combine(dir,file)));
        if(model=="piper")return File.Exists(Path.Combine(dir,"vi_VN-vais1000-medium.onnx"))&&
            File.Exists(Path.Combine(dir,"vi_VN-vais1000-medium.onnx.json"));
        return model=="windows";
    }
    static KeyValuePair<string,string>[] TtsChoices(string engine,string[] windows) {
        switch(engine) {
            case "capcut-web":return CapCutReferenceVoices;
            case "edge":return new[]{VoiceChoice("vi-VN-HoaiMyNeural","Hoài My · vi-VN"),VoiceChoice("vi-VN-NamMinhNeural","Nam Minh · vi-VN")};
            case "google":return new[]{VoiceChoice("vi","Google · Tiếng Việt"),VoiceChoice("en","Google · Tiếng Anh"),VoiceChoice("zh-CN","Google · Tiếng Trung")};
            case "vieneu":return new[]{"Trúc Ly","Ái Hân","Mỹ Duyên","Mai Anh","Xuân Tiên","Adam","Đức Trí","Hữu Quân","Anh Khôi","Minh Quân","Mạnh Dũng"}
                .Select(name=>VoiceChoice(name,name)).ToArray();
            case "chatterbox":return new[]{VoiceChoice("","Tự chọn theo model")};
            case "piper":return new[]{VoiceChoice("vi_VN-vais1000-medium","VAIS1000 · vi-VN")};
            case "kokoro":
                return ResourcePackage.Kokoro.Ready(TtsModelDirectory("kokoro"))||!TtsModelPresent("kokoro")?
                    new[]{VoiceChoice("0","Maple · tiếng Anh"),VoiceChoice("1","Sol · tiếng Anh"),VoiceChoice("2","Vale · tiếng Anh"),
                          VoiceChoice("3","ZF 001 · tiếng Trung"),VoiceChoice("5","ZF 003 · tiếng Trung"),VoiceChoice("14","ZF 021 · tiếng Trung"),
                          VoiceChoice("58","ZM 009 · tiếng Trung"),VoiceChoice("74","ZM 037 · tiếng Trung"),VoiceChoice("102","ZM 100 · tiếng Trung")}:
                    new[]{VoiceChoice("af_heart","Heart · tiếng Anh"),VoiceChoice("am_michael","Michael · tiếng Anh"),VoiceChoice("zf_001","Giọng nữ 001 · tiếng Trung")};
            case "windows":return windows.Select(name=>VoiceChoice(name,name)).ToArray();
            default:return new KeyValuePair<string,string>[0];
        }
    }
    static KeyValuePair<string,string>[] FetchEdgeTtsVoices() {
        return FetchEdgeVoiceRecords().Select(item=>VoiceChoice(item["id"],item["name"]+" · "+item["language"])).ToArray();
    }
    static Dictionary<string,string>[] FetchEdgeVoiceRecords() {
        var json=SpeechProcess.Execute(SpeechProcess.StudioPython,new[]{"-B","-X","utf8",
            Path.Combine(SpeechProcess.ProjectRoot,"editor","studio_tts.py"),"--edge-voices"},CancellationToken.None);
        return new JavaScriptSerializer().Deserialize<Dictionary<string,string>[]>(json);
    }
}
