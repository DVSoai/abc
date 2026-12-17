using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Speech.Synthesis;
using System.Threading.Tasks;

internal static class Program {
    [STAThread] static int Main(string[] args) {
        System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
        bool graphical = args.Length == 0 || (args.Length == 2 && args[0] == "--open-project");
        if (graphical) {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (sender, eventArgs) => ShowError(eventArgs.Exception);
        }
        try {
            return Run(args);
        } catch (Exception error) {
            if (graphical) ShowError(error);
            else Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    static void ShowError(Exception error) {
        string info = "";
        try {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Rinachi Studio-clone", "Logs");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "errors.log");
            File.AppendAllText(path, DateTimeOffset.Now.ToString("o") + Environment.NewLine + error + Environment.NewLine);
            info = Environment.NewLine + Environment.NewLine + "Nhật ký: " + path;
        } catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        MessageBox.Show(error.Message + info, "Rinachi Studio-clone · Lỗi",
            MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    static int Run(string[] args) {
        if(args.Length==3 && args[0]=="--subtitle-translate") {
            SubtitleProcessing.Run(args[1],args[2]);
            return 0;
        }
        if(args.Length==3 && args[0]=="--timeline-review-write") {
            ReviewNarration.Run(args[1],args[2]);
            return 0;
        }
        if(args.Length==2 && args[0]=="--timeline-dub-translate") {
            DubbingTranslation.Run(args[1]);
            return 0;
        }
        if(args.Length==4 && args[0]=="--manga-ocr") {
            File.WriteAllText(args[3],ComicTranslationPage.ReadMangaPage(Path.GetFullPath(args[1]),Path.GetFullPath(args[2])));
            return 0;
        }
        if(args.Length==8 && args[0]=="--manga-page") {
            var result=ComicTranslationPage.ProcessMangaPage(Path.GetFullPath(args[1]),Path.GetFullPath(args[2]),
                args[3],args[4],args[5]=="-"?null:Path.GetFullPath(args[5]),args[6]=="-"?null:Path.GetFullPath(args[6]));
            File.WriteAllText(args[7],new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(result));
            return 0;
        }
        if(args.Length==1 && args[0]=="--timeline-voices") {
            using(var synth=new SpeechSynthesizer()) {
                var voices=synth.GetInstalledVoices().Where(voice=>voice.Enabled)
                    .Select(voice=>new { name=voice.VoiceInfo.Name, language=voice.VoiceInfo.Culture.Name,
                        gender=voice.VoiceInfo.Gender.ToString().ToLowerInvariant() }).ToArray();
                var json=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(voices);
                var bytes=System.Text.Encoding.UTF8.GetBytes(json);
                using(var output=Console.OpenStandardOutput())output.Write(bytes,0,bytes.Length);
            }
            return 0;
        }
        if(args.Length==5 && args[0]=="--timeline-speak") {
            if(!string.Equals(Path.GetExtension(args[2]),".wav",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Đường dẫn lồng tiếng cần có đuôi WAV.");
            var text=File.ReadAllText(args[1],System.Text.Encoding.UTF8);
            if(string.IsNullOrWhiteSpace(text))throw new ArgumentException("Chưa có văn bản để lồng tiếng.");
            var rate=int.Parse(args[4],System.Globalization.CultureInfo.InvariantCulture);
            if(rate < -10 || rate > 10)throw new ArgumentOutOfRangeException("rate");
            VoiceExport.Speak(new VoiceJob{Text=text,Path=Path.GetFullPath(args[2]),Voice=args[3],Rate=rate});
            return 0;
        }
        if(args.Length==2 && args[0]=="--test") return SmokeTests.Run(args[1]);
        if(args.Length==2 && args[0]=="--install-whisper-base") {
            Console.WriteLine(ResourcePackage.Base.Install(args[1],System.Threading.CancellationToken.None,null));return 0;
        }
        if(args.Length==4 && args[0]=="--stt-srt") {
            SpeechDetectionPage.Subtitle(args[1],args[2],args[3]);return 0;
        }
        if(args.Length==3 && args[0]=="--auto") {
            AutomationPage.Run(args[1], args[2]);
            return 0;
        }
        if(args.Length==3 && args[0]=="--download") {
            VideoDownloadPage.Download(args[1], args[2]);
            return 0;
        }
        if(args.Length==2 && args[0]=="--test-library") return LibraryPage.Test(args[1]);
        if(args.Length>=4 && args[0]=="--manga") {
            MangaDownloadPage.DownloadChapter(args[1], args[2], args.Skip(3).ToArray());
            return 0;
        }
        if(args.Length==5 && args[0]=="--trim") {
            MediaPage.ConvertVideo(args[1],args[2],decimal.Parse(args[3],System.Globalization.CultureInfo.InvariantCulture),
                decimal.Parse(args[4],System.Globalization.CultureInfo.InvariantCulture));
            return 0;
        }
        if(args.Length==2 && args[0]=="--test-mcp") {
            try {
                var client=new McpHttpClient(args[1]);
                if(!client.Connect().Contains("echo"))return 2;
                return client.Call("echo","{\"text\":\"Rinachi MCP probe\"}").Contains("Rinachi MCP probe")?0:3;
            } catch(Exception error) {
                Console.Error.WriteLine(error.Message);
                return 4;
            }
        }
        if(args.Length==2 && args[0]=="--test-update"){
            try {return UpdateCheck.IsNewer(UpdateCheck.Read(args[1]))?0:2;}
            catch {return 3;}
        }
        if(args.Length==4 && args[0]=="--test-comic"){
            File.WriteAllText(args[2],ComicTranslationPage.ReadText(args[1]));
            ComicTranslationPage.Export(args[1],args[3],"Xin chào thế giới truyện tranh");
            return 0;
        }
        if(args.Length==3 && args[0]=="--test-subtitle-editor"){
            var cues=SubtitlePage.Read("1\n00:00:00,100 --> 00:00:00,600\nXin chào\nRinachi");
            cues[0].End=TimeSpan.FromMilliseconds(800);
            var output=SubtitlePage.Write(cues);
            if(SubtitlePage.Read(output)[0].End!=TimeSpan.FromMilliseconds(800))return 2;
            SubtitlePage.Capture(args[1],TimeSpan.FromMilliseconds(120),Path.Combine(args[2],"Khung-hinh.png"));
            File.WriteAllText(Path.Combine(args[2],"Phu-de.srt"),output);
            return 0;
        }
        if(args.Length==3 && args[0]=="--test-video-project"){
            string projectPath=Path.Combine(args[2],"Du-an-mau"+VideoProject.Extension);
            var project=new VideoProject{Name="Dự án mẫu",Source=Path.GetFullPath(args[1]),Trim=true,Start=0.12m,End=0.72m};
            project.Save(projectPath);
            var reloaded=VideoProject.Load(projectPath);
            if(reloaded.Name!=project.Name || reloaded.Source!=project.Source || reloaded.End!=project.End || !reloaded.Trim)return 2;
            reloaded.Export(Path.Combine(args[2],"Du-an-mau.mp4"));
            return 0;
        }
        if(args.Length==2 && args[0]=="--test-media-studio"){
            return StudioClone.StudioItems(args[1],0,"mau",true).Length==1 &&
                StudioClone.StudioItems(args[1],2,"",false).Length==1 ? 0 : 2;
        }
        if(args.Length==5 && args[0]=="--test-catalog-video"){
            var entries=VideoCatalogBackend.Search(args[1],args[2],1);
            var selected=entries.FirstOrDefault(item=>item.Uri.IndexOf(args[3],StringComparison.OrdinalIgnoreCase)>=0);
            if(selected==null)return 2;
            string extension=Path.GetExtension(new Uri(selected.Uri).AbsolutePath);
            VideoDownloadPage.Download(selected.Uri,Path.Combine(args[4],"Video"+extension));
            File.WriteAllText(Path.Combine(args[4],"Nguon.txt"),selected.Title+Environment.NewLine+selected.Uri);
            return 0;
        }
        if(args.Length==4 && args[0]=="--test-manga-catalog-search"){
            var titles=MangaSource.Search(args[1],"",args[2],1);
            File.WriteAllLines(args[3],titles.Select(item=>item.Title+"\t"+item.Detail+"\t"+item.Uri));
            return titles.Count>0?0:2;
        }
        if(args.Length==6 && args[0]=="--test-catalog-manga"){
            var titles=MangaSource.Search(args[1],args[2],args[3],1);
            var title=titles.FirstOrDefault(item=>item.Title.IndexOf(args[3],StringComparison.OrdinalIgnoreCase)>=0);
            if(title==null)return 2;
            var chapter=MangaSource.Chapters(args[1],title).FirstOrDefault(item=>args[4]=="first" ||
                (item.Uri??"").IndexOf(args[4],StringComparison.OrdinalIgnoreCase)>=0);
            if(chapter==null)return 3;
            var pages=MangaSource.Pages(args[1],chapter);
            if(pages.Length==0)return 4;
            MangaDownloadPage.DownloadChapter(args[5],"Chuong-thu",pages,args[1]+Environment.NewLine+chapter.Detail+Environment.NewLine+chapter.Uri);
            File.WriteAllText(Path.Combine(args[5],"Nguon-trang.txt"),string.Join(Environment.NewLine,pages));
            return 0;
        }
        if(args.Length==5 && args[0]=="--test-hongguo-catalog"){
            var page=HongguoCatalog.Read(Int32.Parse(args[1]),args[2],Int32.Parse(args[3]));
            string[] topics=page.Topics.Select(item=>"Chủ đề\t"+item.Slug+"\t"+item.Label).ToArray();
            string[] series=page.Series.Select(item=>"Phim\t"+item.Title+"\t"+item.Episodes+"\t"+item.Address+"\t"+string.Join(" · ",item.Tags)).ToArray();
            var sample=page.Series.FirstOrDefault();
            string[] episodes=sample==null?new string[0]:HongguoCatalog.ReadEpisodes(sample)
                .Select(item=>"Tập\t"+item.Number+"\t"+item.Address).ToArray();
            File.WriteAllLines(args[4],topics.Concat(series).Concat(episodes));
            return sample==null?2:0;
        }
        if(args.Length==4 && args[0]=="--test-platform"){
            var found=PlatformVideo.Lookup(args[1],args[2],1);
            var entry=found.FirstOrDefault();
            if(entry==null)return 2;
            PlatformVideo.Download(entry.Uri,Path.Combine(args[3],"Video.mp4"));
            File.WriteAllText(Path.Combine(args[3],"Nguon.txt"),entry.Title+Environment.NewLine+entry.Uri);
            return 0;
        }
        if(args.Length==4 && args[0]=="--test-platform-search"){
            var found=PlatformVideo.Lookup(args[1],args[2],1);
            File.WriteAllLines(args[3],found.Select(item=>item.Title+"\t"+item.Uri));
            return found.Count>0?0:2;
        }
        Application.EnableVisualStyles();
        var window=new StudioClone();
        if(args.Length==2 && args[0]=="--open-project")
            window.Shown += delegate { window.OpenVideoProject(Path.GetFullPath(args[1]), null); };
        Application.Run(window);
        return 0;
    }
}
















