using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

internal sealed class ComicSettings {
    internal const int DefaultDetection=1536, DefaultInpainting=1024, MaxContext=4000;
    internal readonly bool Local;
    internal readonly string Provider, ReadingOrder, Context;
    internal readonly int DetectionSize, InpaintingSize, FontSize;

    internal ComicSettings() {
        Local=StudioClone.ReadPreference("comic-ai-mode")=="local";
        Provider=StudioClone.ReadPreference(Local?"comic-local-source":"comic-online-source");
        ReadingOrder=StudioClone.ReadPreference("comic-reading-order")=="ltr"?"ltr":"rtl";
        DetectionSize=Size("comic-detection-size",512,2560,DefaultDetection);
        InpaintingSize=Size("comic-inpainting-size",512,2048,DefaultInpainting);
        FontSize=Size("comic-font-size",0,100,0);
        string notes=StudioClone.ReadPreference("comic-context-notes");
        Context=notes.Length<=MaxContext?notes:notes.Substring(0,MaxContext);
    }

    static int Size(string key,int min,int max,int defaultValue) {
        int value;
        return int.TryParse(StudioClone.ReadPreference(key),NumberStyles.Integer,CultureInfo.InvariantCulture,out value)?
            Math.Max(min,Math.Min(max,value)):defaultValue;
    }

    internal string[] Order {get{return AiTranslationRouting.PreferredOrder(Local,Provider);}}
    internal bool NeedsM2m {
        get {
            var order=Order;
            return Local&&order.Contains("m2m100")&&!order.Where(id=>id!="m2m100").Any(id=>AiTranslationRouting.Route(id)!=null);
        }
    }

    internal string[] Translate(string[] source,string language,string target,Func<AiTranslationRoute> localModel,Action<string> log=null) {
        if(source.Length==0)return source;
        return TranslateWithGlossary(source,Context,lines=>{
            if(language==target)return lines;
            var routes=Order.Select(id=>id=="m2m100"?localModel():AiTranslationRouting.Route(id,false,Context))
                .Where(route=>route!=null).ToArray();
            var cues=lines.Select(text=>new SpeechCue{Text=text}).ToArray();
            AiTranslationRouting.Translate(cues,routes,target,target,CancellationToken.None,log);
            return cues.Select(cue=>cue.Text).ToArray();
        });
    }

    static string TermPattern(string value) {
        // Latin words require boundaries. Dictionary entries can also occur inside a CJK sentence.
        return (LatinWordCharacter(value[0])?@"(?<![\p{L}\p{M}\p{Nd}])":"")+
            Regex.Escape(value)+(LatinWordCharacter(value[value.Length-1])?
            @"(?![\p{L}\p{M}\p{Nd}])":"");
    }

    internal static string[] TranslateWithGlossary(string[] lines,string context,Func<string[],string[]> translate) {
        var terms=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string note in context.Split('\n')) {
            int separator=note.IndexOf("=>",StringComparison.Ordinal);
            if(separator<=0)continue;
            string from=note.Substring(0,separator).Trim(),to=note.Substring(separator+2).Trim();
            if(from.Length>0&&to.Length>0)terms[from]=to;
        }
        if(terms.Count==0)return translate(lines);
        var pattern=new Regex(string.Join("|",terms.Keys.OrderByDescending(term=>term.Length).Select(TermPattern)),
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        var excerpts=new List<string>();
        var parts=lines.Select(line=>{
            var chunks=new List<Func<string[],string>>();
            Action<string> addText=text=>{
                if(!text.Any(char.IsLetterOrDigit)){chunks.Add(values=>text);return;}
                int index=excerpts.Count;
                string trimmed=text.Trim();
                int indent=text.Length-text.TrimStart().Length, end=text.TrimEnd().Length;
                excerpts.Add(trimmed);
                chunks.Add(values=>text.Substring(0,indent)+values[index]+text.Substring(end));
            };
            int start=0;
            foreach(Match match in pattern.Matches(line)) {
                addText(line.Substring(start,match.Index-start));
                string replacement=terms[match.Value];
                chunks.Add(values=>replacement);
                start=match.Index+match.Length;
            }
            addText(line.Substring(start));
            return chunks;
        }).ToArray();
        var translated=excerpts.Count==0?new string[0]:translate(excerpts.ToArray());
        return parts.Select(line=>{
            var text=new StringBuilder();
            foreach(var part in line) {
                string value=part(translated);
                if(value.Length>0&&text.Length>0&&LatinWordCharacter(text[text.Length-1])&&LatinWordCharacter(value[0]))
                    text.Append(' ');
                text.Append(value);
            }
            return text.ToString();
        }).ToArray();
    }

    static bool LatinWordCharacter(char value) {
        return (value<0x0250||(value>=0x1e00&&value<=0x1eff))&&char.IsLetterOrDigit(value);
    }
}
