using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class SubtitleCue {
    internal TimeSpan Start;
    internal TimeSpan End;
    internal string Text;
}

internal static class SubtitlePage {
    static readonly Regex Stamp = new Regex(@"^(\d{2,}):([0-5]\d):([0-5]\d),(\d{3})$");
    static TimeSpan ParseTime(string value) {
        var match=Stamp.Match(value.Trim());
        int hours;
        if(!match.Success || !int.TryParse(match.Groups[1].Value,out hours) || hours>9999)
            throw new FormatException("Dùng mốc thời gian dạng 00:00:00,000.");
        return TimeSpan.FromHours(hours)+TimeSpan.FromMinutes(int.Parse(match.Groups[2].Value))
            +TimeSpan.FromSeconds(int.Parse(match.Groups[3].Value))+TimeSpan.FromMilliseconds(int.Parse(match.Groups[4].Value));
    }
    static string Format(TimeSpan time) {
        return string.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}:{2:00},{3:000}",
            (long)time.TotalHours,time.Minutes,time.Seconds,time.Milliseconds);
    }
    internal static List<SubtitleCue> Read(string text) {
        var cues=new List<SubtitleCue>();
        if (string.IsNullOrWhiteSpace(text)) return cues;
        foreach(string block in Regex.Split(text.Trim().Replace("\r\n","\n").Replace('\r','\n'),@"\n[ \t]*\n")) {
            string[] lines=block.Split('\n');
            int index;
            if(lines.Length<3 || !int.TryParse(lines[0].Trim(),out index) || index<1)
                throw new FormatException("Mỗi đoạn cần có số thứ tự, thời gian và lời thoại.");
            string[] timing=lines[1].Split(new[]{"-->"},StringSplitOptions.None);
            if(timing.Length!=2)throw new FormatException("Thiếu mốc thời gian ở đoạn "+index);
            cues.Add(CreateCue(ParseTime(timing[0]),ParseTime(timing[1]),string.Join("\n",lines.Skip(2))));
        }
        return cues;
    }
    static SubtitleCue CreateCue(TimeSpan begin,TimeSpan end,string text) {
        if(begin<TimeSpan.Zero || end<=begin)throw new FormatException("Mốc kết thúc phải sau mốc bắt đầu.");
        if(string.IsNullOrWhiteSpace(text))throw new FormatException("Đoạn phụ đề cần có lời thoại.");
        return new SubtitleCue{Start=begin,End=end,Text=text.Trim()};
    }
    internal static void Check(string text) {
        if(Read(text).Count==0)throw new FormatException("Tệp phụ đề rỗng.");
    }
    internal static string Write(IEnumerable<SubtitleCue> cues) {
        return string.Join("\r\n\r\n",cues.OrderBy(c=>c.Start).Select((cue,index)=>(index+1)+"\r\n"
            +Format(cue.Start)+" --> "+Format(cue.End)+"\r\n"+cue.Text.Replace("\r\n","\n").Replace("\n","\r\n")))+"\r\n";
    }
    internal static void Capture(string video,TimeSpan time,string path) {
        var process=new ProcessStartInfo("ffmpeg.exe","-nostdin -loglevel error -n -ss "+
            time.TotalSeconds.ToString("0.000",CultureInfo.InvariantCulture)+" -i \""+video+
            "\" -frames:v 1 -vf scale=960:-2 -update 1 \""+path+"\"") {
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardError=true
        };
        using(var active=Process.Start(process)) {
            string error=active.StandardError.ReadToEnd();active.WaitForExit();
            if(active.ExitCode!=0 || !File.Exists(path))
                throw new IOException(string.IsNullOrWhiteSpace(error)?"Không có khung hình ở mốc này.":error.Trim());
        }
    }

    internal static TabPage Create() {
        var page=new TabPage("Biên tập phụ đề");
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,Padding=new Padding(12)};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,82));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var header=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};
        var videoButton=new Button{Text="Mở media",AutoSize=true};
        var import=new Button{Text="Nhập SRT",AutoSize=true};
        var export=new Button{Text="Xuất phụ đề",AutoSize=true};
        var peek=new Button{Text="Xem khung hình",AutoSize=true,Enabled=false};
        header.Controls.AddRange(new Control[]{videoButton,import,export,peek});
        layout.Controls.Add(header,0,0);layout.SetColumnSpan(header,2);

        var previewBox=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(5)};
        previewBox.RowStyles.Add(new RowStyle(SizeType.Percent,100));previewBox.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
        var preview=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(15,20,30)};
        var caption=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,AutoEllipsis=true};
        previewBox.Controls.Add(preview);previewBox.Controls.Add(caption);layout.Controls.Add(previewBox,0,1);

        var edit=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(5)};
        edit.RowStyles.Add(new RowStyle(SizeType.Percent,70));edit.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        edit.RowStyles.Add(new RowStyle(SizeType.Percent,30));edit.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var list=new ListBox{Dock=DockStyle.Fill};
        var timeRow=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};
        var begin=new TextBox{Text="00:00:00,000",Width=128,AccessibleName="Bắt đầu"};
        var end=new TextBox{Text="00:00:02,000",Width=128,AccessibleName="Kết thúc"};
        timeRow.Controls.AddRange(new Control[]{new Label{Text="Vào",AutoSize=true},begin,
            new Label{Text="Ra",AutoSize=true},end});
        var words=new TextBox{Dock=DockStyle.Fill,Multiline=true,ScrollBars=ScrollBars.Vertical,AccessibleName="Lời thoại"};
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};
        var add=new Button{Text="Thêm đoạn",AutoSize=true};
        var apply=new Button{Text="Áp dụng",AutoSize=true};
        var remove=new Button{Text="Xóa đoạn",AutoSize=true};
        actions.Controls.AddRange(new Control[]{add,apply,remove});
        edit.Controls.Add(list);edit.Controls.Add(timeRow);edit.Controls.Add(words);edit.Controls.Add(actions);layout.Controls.Add(edit,1,1);

        var timeline=new Panel{Dock=DockStyle.Fill,BackColor=Color.FromArgb(22,26,34),Margin=new Padding(5)};
        layout.Controls.Add(timeline,0,2);layout.SetColumnSpan(timeline,2);
        var status=new Label{AutoSize=true,Text="Chọn video tham chiếu hoặc nhập một tệp SRT."};
        layout.Controls.Add(status,0,3);layout.SetColumnSpan(status,2);page.Controls.Add(layout);
        var cues=new List<SubtitleCue>();
        string video=null;
        TimeSpan playhead=TimeSpan.Zero;
        Func<double> span=()=>Math.Max(5,cues.Count==0?5:Math.Ceiling(cues.Max(c=>c.End.TotalSeconds)));
        Action readCaption=delegate{
            caption.Text=string.Join("  ",cues.Where(c=>c.Start<=playhead && c.End>playhead).Select(c=>c.Text));
            timeline.Invalidate();
        };
        Action<int> refresh=selected=>{
            list.BeginUpdate();
            list.Items.Clear();
            foreach(var cue in cues)list.Items.Add(Format(cue.Start)+"  "+cue.Text.Replace('\n',' '));
            list.SelectedIndex=selected;
            list.EndUpdate();readCaption();
        };
        list.SelectedIndexChanged+=delegate{
            int selected=list.SelectedIndex;
            if(selected<0 || selected>=cues.Count)return;
            var cue=cues[selected];
            begin.Text=Format(cue.Start);end.Text=Format(cue.End);words.Text=cue.Text;
            playhead=cue.Start;readCaption();
        };
        Func<SubtitleCue> edited=()=>CreateCue(ParseTime(begin.Text),ParseTime(end.Text),words.Text);
        add.Click+=delegate{try{cues.Add(edited());refresh(cues.Count-1);}catch(Exception e){status.Text=e.Message;}};
        apply.Click+=delegate{
            int selected=list.SelectedIndex;if(selected<0)return;
            try{cues[selected]=edited();refresh(selected);}catch(Exception e){status.Text=e.Message;}
        };
        remove.Click+=delegate{int selected=list.SelectedIndex;if(selected<0)return;cues.RemoveAt(selected);refresh(-1);};
        timeline.Paint+=(sender,e)=>{
            double seconds=span();
            using(var track=new SolidBrush(Color.FromArgb(88,117,170)))
            using(var white=new SolidBrush(Color.Gainsboro))
            using(var head=new Pen(Color.FromArgb(233,165,88),2)) {
                for(int step=0;step<=5;step++) {
                    int x=(timeline.ClientSize.Width-1)*step/5;
                    e.Graphics.DrawString((seconds*step/5).ToString("0.#")+" s",page.Font,white,Math.Min(x,Math.Max(0,timeline.Width-38)),4);
                }
                foreach(var cue in cues){
                    float x=(float)(timeline.Width*cue.Start.TotalSeconds/seconds);
                    float width=Math.Max(2,(float)(timeline.Width*(cue.End-cue.Start).TotalSeconds/seconds));
                    e.Graphics.FillRectangle(track,x,34,width-1,34);
                }
                float cursor=(float)(Math.Min(seconds,playhead.TotalSeconds)*timeline.Width/seconds);
                e.Graphics.DrawLine(head,cursor,22,cursor,timeline.Height);
            }
        };
        timeline.MouseClick+=(sender,e)=>{
            playhead=TimeSpan.FromSeconds(Math.Max(0,Math.Min(1,(double)e.X/Math.Max(1,timeline.Width)))*span());
            status.Text="Mốc xem trước "+Format(playhead);readCaption();
        };
        videoButton.Click+=delegate{
            using(var d=new OpenFileDialog{Filter="Video|*.mp4;*.mkv;*.mov;*.avi;*.webm"})if(d.ShowDialog(layout.FindForm())==DialogResult.OK){
                video=d.FileName;status.Text=video;peek.Enabled=true;
            }
        };
        import.Click+=delegate{
            using(var d=new OpenFileDialog{Filter="Phụ đề|*.srt"})if(d.ShowDialog(layout.FindForm())==DialogResult.OK){
                try{var loaded=Read(File.ReadAllText(d.FileName));cues.Clear();cues.AddRange(loaded);refresh(cues.Count>0?0:-1);}
                catch(Exception e){status.Text=e.Message;}
            }
        };
        export.Click+=delegate{
            if(cues.Count==0){status.Text="Chưa có đoạn phụ đề.";return;}
            using(var d=new SaveFileDialog{Filter="Phụ đề|*.srt",DefaultExt="srt"})if(d.ShowDialog(layout.FindForm())==DialogResult.OK){
                try{File.WriteAllText(d.FileName,Write(cues),new UTF8Encoding(true));status.Text="Đã lưu "+d.FileName;}
                catch(Exception e){status.Text=e.Message;}
            }
        };
        peek.Click+=async delegate{
            string path=Path.Combine(Path.GetTempPath(),"rinachi-frame-"+Guid.NewGuid().ToString("N")+".png");
            string input=video;TimeSpan time=playhead;peek.Enabled=videoButton.Enabled=false;
            try{
                await Task.Run(()=>Capture(input,time,path));
                using(var bitmap=Image.FromFile(path)){
                    var old=preview.Image;preview.Image=new Bitmap(bitmap);
                    if(old!=null)old.Dispose();
                }
                status.Text="Khung hình tại "+Format(time);
            }catch(Exception e){status.Text=e.Message;}
            finally{File.Delete(path);peek.Enabled=videoButton.Enabled=true;}
        };
        return page;
    }
}

