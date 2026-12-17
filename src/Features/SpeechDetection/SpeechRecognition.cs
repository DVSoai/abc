using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

internal sealed class SpeechRecognition {
    internal string Source, Target, Model, Language, LanguageTo, LanguageToName;
    internal AiTranslationRoute[] TranslationRoutes;
    internal Action<string> TranslationStatus;
    internal int Width=54;
    internal static int LineWidth {
        get {
            int value;
            return int.TryParse(StudioClone.ReadPreference("stt-line-width"),out value)?Math.Max(20,Math.Min(80,value)):54;
        }
    }
    internal string Run(CancellationToken token) {
        string scratch=SpeechProcess.StageDirectory(Path.GetDirectoryName(Target));
        try {
            string intermediate=Path.Combine(scratch,"result.srt");
            SpeechDetectionPage.Subtitle(Source,intermediate,Language,Model,token,false);
            var rows=SpeechCue.Parse(File.ReadAllText(intermediate));
            if(TranslationRoutes!=null&&rows.Length>0&&Language!=LanguageTo)
                AiTranslationRouting.Translate(rows,TranslationRoutes,LanguageTo,LanguageToName,token,TranslationStatus);
            string plain=SpeechCue.Format(rows,false);
            bool subtitle=Path.GetExtension(Target).Equals(".srt",StringComparison.OrdinalIgnoreCase);
            if(subtitle)
                foreach(var cue in rows)cue.Text=SubtitleProcessing.Wrap(cue.Text,Width);
            string result=Path.Combine(scratch,"publish"+Path.GetExtension(Target));
            File.WriteAllText(result,subtitle?SpeechCue.Format(rows,true):plain,new UTF8Encoding(false));
            token.ThrowIfCancellationRequested();File.Move(result,Target);
            return plain;
        } finally {try{Directory.Delete(scratch,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
