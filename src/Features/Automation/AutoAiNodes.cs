using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

internal sealed class AutoAiOptions {
    public string Source {get;set;}
    public string Target {get;set;}
    public string Folder {get;set;}
    public bool Override {get;set;}
    public string Writer {get;set;}
    public string Engine {get;set;}
    public string Voice {get;set;}
    public string Language {get;set;}
    public int Speed {get;set;}
    public string Style {get;set;}
    public string Tone {get;set;}
    public string Context {get;set;}
    public string Character {get;set;}
    public string Plot {get;set;}
    public string Pace {get;set;}
    public string Genre {get;set;}

    internal static AutoAiOptions Read(string value) {
        var options=string.IsNullOrWhiteSpace(value)?new AutoAiOptions():new JavaScriptSerializer().Deserialize<AutoAiOptions>(value);
        if(options==null)throw new FormatException("Cấu hình khối AI không hợp lệ.");
        options.Source=options.Source??"zh";options.Target=options.Target??"vi";
        return options;
    }
    internal string Serialize(){return new JavaScriptSerializer().Serialize(this);}
    static string Or(string value,string fallback){return string.IsNullOrWhiteSpace(value)?fallback:value.Trim();}
    internal void ResolveReview() {
        Writer=Or(Override?Writer:null,"shared-review");
        string savedEngine=Or(StudioClone.ReadPreference("review-voice-engine"),"capcut-web");
        Engine=Or(Override?Engine:null,savedEngine);
        Voice=Or(Override?Voice:null,Engine==savedEngine?StudioClone.ReadPreference("review-voice-id")??"":"");
        bool localVoice=new[]{"vieneu","chatterbox","piper","kokoro"}.Contains(Engine);
        Language=Or(Override?Language:null,Or(StudioClone.ReadPreference(localVoice?"review-local-language":"review-online-language"),"vi-VN"));
        Style=Or(Override?Style:null,Or(StudioClone.ReadPreference("review-style"),"natural"));
        Tone=Or(Override?Tone:null,"genre");
        Context=Or(Override?Context:null,StudioClone.ReadPreference("review-context")??"");
        Pace=Or(StudioClone.ReadPreference("review-pace"),"normal");
        Genre=StudioClone.ReadPreference("review-genre")??"";
        Character=Character??"";Plot=Plot??"";
        int savedSpeed;
        Speed=Override&&Speed!=0?Math.Max(25,Math.Min(200,Speed)):
            int.TryParse(StudioClone.ReadPreference("review-rate"),out savedSpeed)?Math.Max(50,Math.Min(150,savedSpeed)):100;
        if(Engine=="edge"&&Voice.Length==0&&(Language=="vi"||Language=="vi-VN"))Voice="vi-VN-HoaiMyNeural";
    }
    internal string DirectoryFor(string fallback) {
        return string.IsNullOrWhiteSpace(Folder)?Path.GetFullPath(fallback):Path.GetFullPath(Folder.Trim());
    }
    internal void ValidateTranslation(bool requireModel=true) {
        if(!SpeechDetectionPage.LanguageCodes.Skip(1).Contains(Source)||!SpeechDetectionPage.LanguageCodes.Skip(1).Contains(Target))
            throw new InvalidOperationException("Chọn ngôn ngữ nguồn và ngôn ngữ đích cho Dịch cục bộ.");
        if(requireModel&&Source!=Target&&ModelDirectory()==null)
            throw new InvalidOperationException("Dịch cục bộ: chưa có bộ M2M100 trên máy. Kiểm tra Trung tâm tài nguyên hoặc đường dẫn RINACHI_M2M100_DIR.");
    }
    internal void ValidateReview() {
        if(!new[]{"windows","edge","google","capcut","capcut-web","capcut-direct","vieneu","chatterbox","piper","kokoro"}.Contains(Engine))
            throw new InvalidOperationException("Review phim AI: chọn một nguồn giọng đọc hợp lệ.");
        if(Writer=="gemini" && (string.IsNullOrWhiteSpace(AssistantSource.Gemini.Key)||
            string.IsNullOrWhiteSpace(Or(Environment.GetEnvironmentVariable("RINACHI_REVIEW_GEMINI_MODEL"),StudioClone.ReadPreference("review-model")))))
            throw new InvalidOperationException("Review phim AI: cần khóa GEMINI_API_KEY và tên model Gemini trong Thiết lập chung.");
        if(Engine=="capcut-direct" && string.IsNullOrWhiteSpace(Voice))
            throw new InvalidOperationException("Review phim AI: chọn giọng CapCut trực tiếp.");
        if(Engine=="capcut" && (string.IsNullOrWhiteSpace(Voice)||string.IsNullOrWhiteSpace(StudioClone.ReadPreference("review-capcut-url"))))
            throw new InvalidOperationException("Review phim AI: cần URL dịch vụ và mã giọng CapCut TTS.");
        if((Engine=="edge"||Engine=="google")&&string.IsNullOrWhiteSpace(Voice))
            throw new InvalidOperationException("Review phim AI: hãy nhập mã giọng của nguồn TTS.");
    }
    internal static string ModelDirectory() {
        string explicitPath=Environment.GetEnvironmentVariable("RINACHI_M2M100_DIR");
        if(!string.IsNullOrWhiteSpace(explicitPath))return HasModel(explicitPath)?Path.GetFullPath(explicitPath):null;
        string models=StudioClone.ReadPreference("models-directory");
        string cache=Environment.GetEnvironmentVariable("HF_HUB_CACHE");
        if(string.IsNullOrWhiteSpace(cache)) {
            string home=Environment.GetEnvironmentVariable("HF_HOME");
            cache=Path.Combine(string.IsNullOrWhiteSpace(home)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".cache","huggingface"):home,"hub");
        }
        var paths=new List<string>();
        foreach(string root in new[]{models,StudioClone.ModelsDirectory}.Where(path=>!string.IsNullOrWhiteSpace(path)).Distinct()) {
            paths.Add(root);paths.Add(Path.Combine(root,"m2m100_418M"));paths.Add(Path.Combine(root,"m2m100"));
        }
        string snapshots=Path.Combine(cache,"models--facebook--m2m100_418M","snapshots");
        if(Directory.Exists(snapshots))paths.AddRange(Directory.EnumerateDirectories(snapshots).OrderByDescending(Directory.GetLastWriteTimeUtc));
        string found=paths.FirstOrDefault(HasModel);
        return found==null?null:Path.GetFullPath(found);
    }
    static bool HasModel(string path) {
        if(ResourcePackage.M2m100.Ready(path))return true;
        return File.Exists(Path.Combine(path,"config.json"))&&File.Exists(Path.Combine(path,"sentencepiece.bpe.model"))&&
            File.Exists(Path.Combine(path,"vocab.json"))&&new[]{"pytorch_model.bin","model.safetensors","pytorch_model.bin.index.json","model.safetensors.index.json"}
            .Any(name=>File.Exists(Path.Combine(path,name)));
    }
    internal string[] Translate(string[] rows,CancellationToken cancel) {
        if(Source==Target)return rows;
        string directory=ModelDirectory();
        if(directory==null)throw new InvalidOperationException("Không tìm thấy bộ M2M100 đã cài.");
        string python=Or(Environment.GetEnvironmentVariable("RINACHI_M2M100_PYTHON"),SpeechProcess.StudioPython);
        var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        var translated=json.Deserialize<string[]>(SpeechProcess.Execute(python,
            new[]{"-B","-X","utf8",Path.Combine(SpeechProcess.ProjectRoot,"editor","local_translation.py")},cancel,null,
            json.Serialize(new{texts=rows,directory=directory,source=Source,target=Target})));
        if(translated==null||translated.Length!=rows.Length)throw new IOException("Số đoạn dịch không khớp đầu vào.");
        return translated;
    }
    internal void BuildReview(string video,string captions,string stage,string destination,CancellationToken cancel,Func<string,string> importAudio) {
        var json=new JavaScriptSerializer();
        Func<string,string> run=imported=>SpeechProcess.Execute(SpeechProcess.StudioPython,new[]{"-B","-X","utf8",
            Path.Combine(SpeechProcess.ProjectRoot,"editor","workflow_review.py")},cancel,
            info=>{
                info.EnvironmentVariables["RINACHI_CLONE_EXE"]=System.Windows.Forms.Application.ExecutablePath;
                if(Writer=="gemini")info.EnvironmentVariables["GEMINI_API_KEY"]=AssistantSource.Gemini.Key;
            },
            json.Serialize(new{video=Path.GetFullPath(video),captions=Path.GetFullPath(captions),stage=stage,destination=destination,options=this,imported}));
        if(Engine!="capcut-web"){run(null);return;}
        if(importAudio==null)throw new InvalidOperationException("CapCut Web cần người dùng nhập tệp giọng đọc.");
        string words=run(null).Trim();
        if(words.Length==0)throw new IOException("CapCut Web chưa nhận được lời dẫn để tạo giọng.");
        string audio=importAudio(words);
        cancel.ThrowIfCancellationRequested();
        if(string.IsNullOrEmpty(audio))throw new OperationCanceledException("Đã hủy nhập giọng CapCut Web.");
        run(Path.GetFullPath(audio));
    }
}
