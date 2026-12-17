using System;
using System.IO;
using System.Linq;
using System.Speech.Synthesis;

internal static class SmokeTests {
    internal static int Run(string folder) {
        try {
            var wav=Path.Combine(folder,"voice.wav");
            if(VoiceExport.Reserve(wav,new[]{wav})!=Path.Combine(folder,"voice (2).wav"))throw new Exception("Tên trùng");
            using(var s=new SpeechSynthesizer()) VoiceExport.Speak(new VoiceJob {Text="Testing the voice queue.",Voice=s.GetInstalledVoices().First(v=>v.Enabled).VoiceInfo.Name,Path=wav});
            if(new FileInfo(wav).Length<=44)throw new Exception("Tệp WAV rỗng");
            SubtitlePage.Check("1\n00:00:00,000 --> 00:00:01,500\nXin chào");
            bool rejected=false;
            try{SubtitlePage.Check("1\n00:00:05,000 --> 00:00:01,000\nSai");}catch(FormatException){rejected=true;}
            if(!rejected)throw new Exception("Thời gian đảo ngược");
            MediaPage.ConvertVideo(Path.Combine(folder,"input.mp4"),Path.Combine(folder,"converted.mp4"));
            File.WriteAllText(Path.Combine(folder,"result.txt"),"PASS");return 0;
        } catch(Exception e){File.WriteAllText(Path.Combine(folder,"result.txt"),e.ToString());return 1;}
    }
}
