using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Speech.Synthesis;
using System.Threading;
using System.Web.Script.Serialization;

internal sealed class VoiceTuning {
    internal int Speed=100, Gain=100, Pitch, Bass, Treble, Echo, Compression;
    internal bool Normalize;
    internal VoiceTuning Copy(){return (VoiceTuning)MemberwiseClone();}
    static string Number(double value){return value.ToString("0.######",CultureInfo.InvariantCulture);}
    internal string Filters() {
        var filters=new List<string>{"aresample=24000","aformat=channel_layouts=mono"};
        double pitch=Math.Pow(2,Pitch/12.0);
        if(Pitch!=0){filters.Add("asetrate="+Math.Round(24000*pitch));filters.Add("aresample=24000");}
        double speed=Speed/100.0/pitch;
        while(speed<.5){filters.Add("atempo=0.5");speed*=2;}
        while(speed>2){filters.Add("atempo=2");speed/=2;}
        if(Math.Abs(speed-1)>.00001)filters.Add("atempo="+Number(speed));
        if(Bass!=0)filters.Add("bass=g="+Bass);
        if(Treble!=0)filters.Add("treble=g="+Treble);
        if(Compression>0)filters.Add("acompressor=threshold=0.125:ratio="+Number(1+Compression*.3));
        if(Echo>0)filters.Add("aecho=0.8:0.9:85:"+Number(Echo*.006));
        if(Normalize)filters.Add("loudnorm=I=-18:TP=-1.5:LRA=11");
        if(Gain!=100)filters.Add("volume="+Number(Gain/100.0));
        return string.Join(",",filters);
    }
}

internal static class VoiceWorkbench {
    internal static void Export(VoiceJob job,CancellationToken token) {
        if(!string.IsNullOrWhiteSpace(job.ReferenceAudio)&&!File.Exists(job.ReferenceAudio))
            throw new FileNotFoundException("Chọn một tệp giọng mẫu có trên máy.");
        if(job.Cues!=null && (job.Cues.Length==0 || job.Cues.Length>120 || job.Cues.Max(cue=>cue.End)>7200000))
            throw new ArgumentException("SRT cần có 1–120 đoạn và kết thúc trong 2 giờ. Có thể chia tệp SRT dài thành nhiều phần.");
        string folder=SpeechProcess.StageDirectory(Path.GetDirectoryName(job.Path));
        try {
            string result=Path.Combine(folder,"result"+Path.GetExtension(job.Path));
            var inputs=new List<string>{"-nostdin","-v","error","-n"};
            string filter=(job.Tuning??new VoiceTuning()).Filters();
            if(job.Cues==null) {
                string take=Synthesize(job,job.Text,folder,0,token);
                inputs.AddRange(new[]{"-i",take,"-af",filter});
            } else {
                var mixes=new List<string>();
                var streams=new List<string>();
                for(int i=0;i<job.Cues.Length;i++) {
                    var cue=job.Cues[i];
                    inputs.AddRange(new[]{"-i",Synthesize(job,cue.Text,folder,i,token)});
                    string label="[a"+i+"]";
                    mixes.Add("["+i+":a]"+filter+",atrim=end_sample="+((cue.End-cue.Start)*24)+",adelay="+cue.Start+label);
                    streams.Add(label);
                }
                long duration=job.Cues.Max(cue=>cue.End);
                mixes.Add(string.Concat(streams)+"amix=inputs="+streams.Count+":normalize=0,alimiter=limit=0.98:level=0:latency=1,apad=whole_len="+(duration*24)+"[out]");
                string graph=Path.Combine(folder,"filters.txt");File.WriteAllText(graph,string.Join(";",mixes));
                inputs.AddRange(new[]{"-filter_complex_script",graph,"-map","[out]"});
            }
            inputs.AddRange(new[]{"-ar","24000","-ac","1","-c:a",
                Path.GetExtension(job.Path).Equals(".mp3",StringComparison.OrdinalIgnoreCase)?"libmp3lame":"pcm_s16le",result});
            SpeechProcess.Execute("ffmpeg.exe",inputs,token);
            if(job.Engine=="capcut")
                SpeechProcess.Execute("ffmpeg.exe",new[]{"-nostdin","-v","error","-xerror","-i",result,"-map","0:a:0","-f","null","-"},token);
            token.ThrowIfCancellationRequested();
            if(job.ReplaceConfirmed&&File.Exists(job.Path))File.Replace(result,job.Path,null);
            else File.Move(result,job.Path);
        } finally {try{Directory.Delete(folder,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }

    static string Synthesize(VoiceJob job,string text,string folder,int index,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(job.Engine=="capcut-web") {
            if(job.Cues!=null||!File.Exists(job.ImportedAudio))
                throw new InvalidOperationException("CapCut Web cần một tệp âm thanh cho nội dung văn bản thường.");
            return job.ImportedAudio;
        }
        if(string.IsNullOrWhiteSpace(text))throw new ArgumentException("Đoạn cần đọc đang trống.");
        bool mp3=job.Engine=="edge"||(job.Engine=="google"&&new[]{"vi","en","zh-CN"}.Contains(job.Voice));
        string raw=Path.Combine(folder,"take"+index+(mp3?".mp3":".wav"));
        if(job.Engine=="windows") {
            using(var synth=new SpeechSynthesizer()) {
                synth.SelectVoice(job.Voice);synth.SetOutputToWaveFile(raw);
                using(var ended=new ManualResetEventSlim()) {
                    Exception synthesisError=null;
                    synth.SpeakCompleted+=delegate(object sender,SpeakCompletedEventArgs e){synthesisError=e.Error;ended.Set();};
                    synth.SpeakAsync(text);
                    using(token.Register(synth.SpeakAsyncCancelAll))ended.Wait();
                    token.ThrowIfCancellationRequested();
                    if(synthesisError!=null)throw new IOException("Giọng Windows không tạo được âm thanh.",synthesisError);
                }
                synth.SetOutputToNull();
            }
        } else if(job.Engine=="piper") {
            string path=Path.Combine(StudioClone.ModelsDirectory,"piper-vi","vi_VN-vais1000-medium.onnx");
            if(!File.Exists(path)||!File.Exists(path+".json"))throw new FileNotFoundException("Thiếu giọng Piper VAIS1000 trong Tài nguyên.");
            SpeechProcess.Execute("piper.exe",new[]{"--model",path,"--output_file",raw},token,input:text+Environment.NewLine);
        } else {
            string data=new JavaScriptSerializer().Serialize(new{engine=job.Engine,voice=job.Voice,text=text,target=raw,
                service=job.Service,reference=job.ReferenceAudio,randomVoice=job.RandomVoice});
            SpeechProcess.Execute(SpeechProcess.StudioPython,new[]{"-X","utf8",Path.Combine(SpeechProcess.ProjectRoot,"editor","studio_tts.py")},token,input:data,progress:job.Engine=="capcut"?job.Progress:null);
        }
        if(!File.Exists(raw) || new FileInfo(raw).Length<45)throw new IOException("Nguồn giọng không tạo ra âm thanh.");
        return raw;
    }
}
