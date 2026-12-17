using System;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class MediaPage {
    internal static void ConvertVideo(string input,string output,decimal start=0,decimal? end=null) {
        if(start < 0 || (end.HasValue && end.Value <= start))
            throw new ArgumentException("Mốc kết thúc phải sau mốc bắt đầu.");
        string range = start > 0 ? " -ss " + start.ToString(CultureInfo.InvariantCulture) : "";
        if(end.HasValue) range += " -t " + (end.Value-start).ToString(CultureInfo.InvariantCulture);
        if(!File.Exists(input))throw new FileNotFoundException("Không tìm thấy video.",input);
        if(File.Exists(output))throw new IOException("Hãy chọn tên tệp mới.");
        string tmp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output)),Guid.NewGuid()+".mp4");
        try {
            var info=new ProcessStartInfo("ffmpeg.exe","-nostdin -hide_banner -loglevel error -n -i \""+input+"\""+range+" -map 0:v:0 -map 0:a? -c:v libx264 -pix_fmt yuv420p -c:a aac \""+tmp+"\""){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
            using(var process=Process.Start(info)) {
                string error=process.StandardError.ReadToEnd();process.WaitForExit();
                if(process.ExitCode!=0)throw new IOException(error);
            }
            File.Move(tmp,output);
        } finally {if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static TabPage Create() {
        var page=new TabPage("Cắt và xuất video");
        var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,Padding=new Padding(16)};
        var go=new Button{Text="Chọn video và xuất MP4",AutoSize=true};
        var trim=new CheckBox{Text="Cắt theo mốc giây",AutoSize=true};
        var start=new NumericUpDown{Maximum=86400,DecimalPlaces=3,Width=160,AccessibleName="Bắt đầu (giây)",Enabled=false};
        var end=new NumericUpDown{Maximum=86400,DecimalPlaces=3,Width=160,Value=1,AccessibleName="Kết thúc (giây)",Enabled=false};
        trim.CheckedChanged += delegate {start.Enabled=end.Enabled=trim.Checked;};
        var label=new Label{Text="MP4 · H.264 · AAC",AutoSize=true};
        go.Click += async delegate {
            using(var src=new OpenFileDialog{Filter="Video|*.mp4;*.mkv;*.mov;*.avi;*.webm|Tất cả|*.*"})
            using(var dst=new SaveFileDialog{Filter="Video MP4|*.mp4",DefaultExt="mp4"}){
                if(src.ShowDialog()!=DialogResult.OK || dst.ShowDialog()!=DialogResult.OK)return;
                go.Enabled=false;label.Text="Đang chuyển mã…";
                decimal begin=trim.Checked?start.Value:0;
                decimal? finish=trim.Checked?(decimal?)end.Value:null;
                try{await Task.Run(()=>ConvertVideo(src.FileName,dst.FileName,begin,finish));label.Text="Đã lưu "+dst.FileName;}
                catch(Exception e){label.Text=e.Message;}finally{go.Enabled=true;}
            }
        };
        panel.Controls.Add(trim);
        panel.Controls.Add(new Label{Text="Bắt đầu (giây)",AutoSize=true});panel.Controls.Add(start);
        panel.Controls.Add(new Label{Text="Kết thúc (giây)",AutoSize=true});panel.Controls.Add(end);
        panel.Controls.Add(go);panel.Controls.Add(label);page.Controls.Add(panel);return page;
    }
}

