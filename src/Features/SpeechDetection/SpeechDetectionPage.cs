using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class SpeechDetectionPage {
    internal static readonly string[] LanguageNames={"Tự nhận dạng","Tiếng Việt","Tiếng Anh","Tiếng Trung","Tiếng Nhật","Tiếng Hàn","Tiếng Pháp","Tiếng Đức","Tiếng Tây Ban Nha","Tiếng Thái","Tiếng Indonesia","Tiếng Nga"};
    internal static readonly string[] LanguageCodes={"","vi","en","zh","ja","ko","fr","de","es","th","id","ru"};
    internal static readonly string[] ModelVariants={"small","base","medium"};

    internal static string PreferredModel {
        get {
            string variant=StudioClone.ReadPreference("stt-model");
            return variant=="base" || variant=="medium"?variant:"small";
        }
    }
    internal static string ModelDirectory(string variant) {
        if(variant=="base" || variant=="small" || variant=="medium")
            return Path.Combine(StudioClone.ModelsDirectory,"whisper-"+variant);
        throw new ArgumentException("Model Whisper chưa được hỗ trợ.");
    }

    internal static void Subtitle(string source,string target,string language){
        Subtitle(source,target,language,PreferredModel,System.Threading.CancellationToken.None);
    }

    internal static void Subtitle(string source,string target,string language,string variant,System.Threading.CancellationToken token,bool wrap=true) {
        if(language=="auto")language="";
        if(Array.IndexOf(LanguageCodes,language)<0)throw new ArgumentException("Ngôn ngữ STT chưa được hỗ trợ.");
        string root=SpeechProcess.ProjectRoot;
        string ai=Path.Combine(root,"AI");
        string worker=Path.Combine(root,"editor","review_transcribe.py");
        string directory=ModelDirectory(variant);
        if(!StudioClone.HasWhisperFiles(directory))
            throw new FileNotFoundException("Chưa có model Whisper "+variant+". Kiểm tra mục Tài nguyên.");
        SpeechProcess.Execute(Path.Combine(ai,@"runtime\python\python.exe"),
            new[]{"-I","-B","-X","utf8",worker,"--srt",ai,source,target,language},token,
            info=>{info.EnvironmentVariables["RINACHI_WHISPER_DIR"]=directory;info.EnvironmentVariables["RINACHI_WHISPER_VARIANT"]=variant;});
        if(wrap) {
            var rows=SpeechCue.Parse(File.ReadAllText(target));
            int width=SpeechRecognition.LineWidth;
            foreach(var row in rows)row.Text=SubtitleProcessing.Wrap(row.Text,width);
            token.ThrowIfCancellationRequested();
            File.WriteAllText(target,SpeechCue.Format(rows,true),new UTF8Encoding(false));
        }
    }
    internal static void Run(string source,string target,bool whisper=false) {
        string ai=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\..\AI"));
        string python=Path.Combine(ai,@"runtime\python\python.exe");
        var info=new ProcessStartInfo(python,"-I -B \""+Path.Combine(ai,whisper?"whisper_transcribe.py":"detect_speech.py")+"\" \""+source+"\" \""+target+"\"") {
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardError=true
        };
        if(whisper)info.EnvironmentVariables["RINACHI_WHISPER_DIR"]=ModelDirectory("base");
        using(var process=Process.Start(info)) {
            string error=process.StandardError.ReadToEnd();process.WaitForExit();
            if(process.ExitCode!=0)throw new IOException(error.Trim());
        }
    }
}

