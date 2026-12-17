using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Speech.Synthesis;
using System.Threading.Tasks;

internal static class VoiceExport {
    internal static string Reserve(string path, IEnumerable<string> pending) {
        var used = new HashSet<string>(pending.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
        string result = path;
        for (int i = 2; File.Exists(result) || used.Contains(Path.GetFullPath(result)); i++)
            result = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + " (" + i + ")" + Path.GetExtension(path));
        return result;
    }

    internal static void Speak(VoiceJob job) {
        if(job.Engine=="edge") {
            SpeakEdge(job);
            return;
        }
        using (var synth = new SpeechSynthesizer()) {
            synth.SelectVoice(job.Voice);
            synth.Rate = job.Rate;
            using (var stream = new FileStream(job.Path, FileMode.CreateNew, FileAccess.Write)) {
                try { synth.SetOutputToWaveStream(stream); synth.Speak(job.Text); synth.SetOutputToNull(); }
                catch { stream.Dispose(); File.Delete(job.Path); throw; }
            }
        }
    }

    static void SpeakEdge(VoiceJob job) {
        string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\.."));
        string helper=Path.Combine(root,"editor","tts_export.py");
        string python=Path.Combine(root,".venv","Scripts","python.exe");
        if(!File.Exists(python))python="python.exe";
        string body=Path.Combine(Path.GetTempPath(),"rinachi-"+Guid.NewGuid().ToString("N")+".txt");
        try {
            File.WriteAllText(body,job.Text);
            var start=new ProcessStartInfo(python,"-X utf8 \""+helper+"\" \""+body+"\" \""+job.Path+"\" "+job.Voice+" "+job.Rate) {
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true,
                StandardErrorEncoding=System.Text.Encoding.UTF8
            };
            using(var process=Process.Start(start)) {
                process.StandardInput.Close();
                string error=process.StandardError.ReadToEnd();process.WaitForExit();
                if(process.ExitCode!=0)throw new IOException(error.Trim());
            }
        } finally {File.Delete(body);}
    }

}
