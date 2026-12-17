using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

internal sealed class SpeechCue {
    internal long Start, End;
    internal string Text;
    const string TimePattern=@"\d{2,}:\d{2}:\d{2}[,.]\d{3}";
    static readonly Regex Timing=new Regex("^("+TimePattern+@")\s*-->\s*("+TimePattern+@")(?:\s+.*)?$");
    internal static SpeechCue[] Parse(string input) {
        var rows=new List<SpeechCue>();
        foreach(var block in Regex.Split(input.Trim().Replace("\r\n","\n").Replace('\r','\n'),@"\n[ \t]*\n")) {
            if(string.IsNullOrWhiteSpace(block))continue;
            var lines=block.Split('\n');
            int start;
            int timeRow=int.TryParse(lines[0].Trim('\ufeff',' '),out start)?1:0;
            var match=timeRow<lines.Length?Timing.Match(lines[timeRow].Trim('\ufeff',' ')):Match.Empty;
            if(!match.Success || lines.Length<=timeRow+1)throw new FormatException("Không đọc được mốc thời gian SRT.");
            long begin=ReadTime(match.Groups[1].Value),end=ReadTime(match.Groups[2].Value);
            if(end<=begin)throw new FormatException("Thời điểm kết thúc SRT phải sau thời điểm bắt đầu.");
            rows.Add(new SpeechCue{Start=begin,End=end,Text=string.Join("\n",lines.Skip(timeRow+1)).Trim()});
        }
        return rows.ToArray();
    }
    static long ReadTime(string value) {
        var parts=value.Split(':',',','.');
        int minute=int.Parse(parts[1]),second=int.Parse(parts[2]);
        if(minute>=60 || second>=60)throw new FormatException("Mốc thời gian SRT không hợp lệ.");
        return checked(((long.Parse(parts[0])*60+minute)*60+second)*1000+int.Parse(parts[3]));
    }
    internal static string Stamp(long ms,char separator) {
        return string.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}:{2:00}{3}{4:000}",ms/3600000,ms/60000%60,ms/1000%60,separator,ms%1000);
    }
    internal static string Format(IEnumerable<SpeechCue> cues,bool subtitle) {
        return string.Join(subtitle?"\r\n\r\n":"\r\n",cues.Select((cue,i)=>subtitle?
            (i+1)+"\r\n"+Stamp(cue.Start,',')+" --> "+Stamp(cue.End,',')+"\r\n"+cue.Text.Replace("\n","\r\n"):
            "["+Stamp(cue.Start,'.')+" – "+Stamp(cue.End,'.')+"] "+cue.Text.Replace('\n',' ')));
    }
}

internal static class SpeechProcess {
    internal static string Quote(string value) {
        return "\""+Regex.Replace(value,@"(\\*)""|(\\+)$",match=>match.Groups[1].Success?
            match.Groups[1].Value+match.Groups[1].Value+"\\\"":match.Value+match.Value)+"\"";
    }
    internal static string Execute(string application,IEnumerable<string> arguments,CancellationToken token,
        Action<ProcessStartInfo> configure=null,string input=null,IProgress<string> progress=null) {
        token.ThrowIfCancellationRequested();
        var info=new ProcessStartInfo(application,string.Join(" ",arguments.Select(Quote))){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,
            RedirectStandardInput=true,StandardErrorEncoding=Encoding.UTF8,StandardOutputEncoding=Encoding.UTF8
        };
        if(configure!=null)configure(info);
        using(var process=Process.Start(info))
        using(token.Register(()=>{try{if(!process.HasExited)process.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}})) {
            Task<string> output;
            if(progress==null)output=process.StandardOutput.ReadToEndAsync();
            else {
                process.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){
                    if(e.Data!=null&&e.Data.StartsWith("CapCut · "))progress.Report(e.Data);
                };
                process.BeginOutputReadLine();
                output=Task.FromResult("");
            }
            Task<string> error=process.StandardError.ReadToEndAsync();
            try {
                if(input!=null) {
                    byte[] bytes=Encoding.UTF8.GetBytes(input);
                    process.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
                }
                process.StandardInput.Close();
            }
            catch(IOException){token.ThrowIfCancellationRequested();if(input!=null)throw;}
            process.WaitForExit();Task.WaitAll(output,error);
            token.ThrowIfCancellationRequested();
            if(process.ExitCode!=0)throw new IOException(error.Result.Trim().Length>0?error.Result.Trim():"Không chạy được "+Path.GetFileName(application)+".");
            return output.Result;
        }
    }

    internal static string ProjectRoot {get{return Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\.."));}}
    internal static string StudioPython {
        get {
            var path=Path.Combine(ProjectRoot,@".venv\Scripts\python.exe");
            return File.Exists(path)?path:"python.exe";
        }
    }
    internal static string StageDirectory(string parent) {
        var folder=Path.Combine(parent,".rinachi-speech-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);return folder;
    }
}
