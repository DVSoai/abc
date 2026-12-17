using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class AutomationPage {
    internal static void Run(string source, string outputDirectory) {
        Directory.CreateDirectory(outputDirectory);
        string stem = Path.GetFileNameWithoutExtension(source);
        string staging = Path.Combine(outputDirectory, ".rinachi-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        string video = Path.Combine(staging, stem + ".mp4");
        string transcript = Path.Combine(staging, stem + ".txt");
        bool publishedVideo = false;
        string finalVideo = Path.Combine(outputDirectory, stem + "-auto.mp4");
        string finalTranscript = Path.Combine(outputDirectory, stem + "-auto.txt");
        try {
            MediaPage.ConvertVideo(source, video);
            SpeechDetectionPage.Run(source, transcript, true);
            File.Move(video, finalVideo);
            publishedVideo = true;
            File.Move(transcript, finalTranscript);
        } catch {
            if (publishedVideo) File.Move(finalVideo, video);
            throw;
        } finally {
            File.Delete(video);
            File.Delete(transcript);
            Directory.Delete(staging);
        }
    }

    internal static TabPage Create() {
        var page = new TabPage("Auto");
        var layout = new FlowLayoutPanel {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            Padding = new Padding(18), WrapContents = false
        };
        var description = new Label {
            Text = "Chuyển mã MP4 và chép lời tiếng Việt bằng Whisper Base.", AutoSize = true
        };
        var start = new Button { Text = "Chọn video và chạy", AutoSize = true };
        var status = new Label { AutoSize = true, MaximumSize = new System.Drawing.Size(800, 0) };
        start.Click += async delegate {
            using (var input = new OpenFileDialog { Filter = "Video|*.mp4;*.mkv;*.mov;*.avi;*.webm" })
            using (var output = new FolderBrowserDialog()) {
                if (input.ShowDialog(layout.FindForm()) != DialogResult.OK || output.ShowDialog(layout.FindForm()) != DialogResult.OK) return;
                string source = input.FileName;
                string folder = output.SelectedPath;
                start.Enabled = false;
                status.Text = "Đang chuyển mã và chép lời…";
                try {
                    await Task.Run(() => Run(source, folder));
                    status.Text = "Đã lưu MP4 và TXT vào " + folder;
                } catch (Exception error) {
                    status.Text = error.Message;
                } finally {
                    start.Enabled = true;
                }
            }
        };
        layout.Controls.Add(description);
        layout.Controls.Add(start);
        layout.Controls.Add(status);
        page.Controls.Add(layout);
        return page;
    }
}

