using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class StudioClone {
    Control SubtitleStudio() {
        var rows=new List<SpeechCue>();var back=new Stack<SpeechCue[]>();var forward=new Stack<SpeechCue[]>();
        long cursor=0;string media=null;long duration=0;bool editing=false,screenBusy=false,working=false;
        var player=new SpeechPlayback();
        var view=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=3,BackColor=Canvas};
        view.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,57));view.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,43));
        view.RowStyles.Add(new RowStyle(SizeType.Absolute,57));view.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        view.RowStyles.Add(new RowStyle(SizeType.Absolute,166));
        var titleBar=new TableLayoutPanel{ColumnCount=2,RowCount=1,Dock=DockStyle.Fill,BackColor=PanelColor,Padding=new Padding(10,5,8,3)};
        titleBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));titleBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,590));
        titleBar.Controls.Add(SettingsText("Biên tập phụ đề",16,true),0,0);
        var fresh=SettingsButton("Tạo mới",76);var import=SettingsButton("Nhập SRT",88);var script=SettingsButton("Dán kịch bản",111);
        var language=SettingsCombo("Ngôn ngữ video",SpeechDetectionPage.LanguageNames);
        language.Width=140;
        language.SelectedIndex=Math.Max(0,Array.IndexOf(SpeechDetectionPage.LanguageCodes,ReadPreference("stt-language")));
        view.VisibleChanged+=delegate{
            if(view.Visible)language.SelectedIndex=Math.Max(0,Array.IndexOf(SpeechDetectionPage.LanguageCodes,ReadPreference("stt-language")));
        };
        var auto=SettingsButton("Tự tạo phụ đề",117,true);auto.Enabled=false;
        var topActions=SpeechActions(PanelColor,fresh,import,script,language,auto);topActions.WrapContents=false;
        titleBar.Controls.Add(topActions,1,0);view.Controls.Add(titleBar,0,0);view.SetColumnSpan(titleBar,2);

        var previewCard=Card();previewCard.Padding=new Padding(8);previewCard.RowCount=4;
        previewCard.RowStyles.Add(new RowStyle(SizeType.Absolute,48));previewCard.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        previewCard.RowStyles.Add(new RowStyle(SizeType.Absolute,36));previewCard.RowStyles.Add(new RowStyle(SizeType.Absolute,31));
        var reference=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,BackColor=SettingsField,Padding=new Padding(7,2,5,0)};
        reference.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));reference.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var mediaName=SettingsText("Chưa mở media",10,true);mediaName.AutoEllipsis=true;mediaName.Dock=DockStyle.Fill;
        var browse=SettingsButton("Mở media",104);browse.LineIcon="folder";
        reference.Controls.Add(mediaName,0,0);reference.Controls.Add(browse,1,0);previewCard.Controls.Add(reference,0,0);
        var image=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(17,22,32),AccessibleName="Xem trước phụ đề"};
        previewCard.Controls.Add(image,0,1);
        var play=SettingsButton("Phát",78);play.Enabled=false;play.Height=32;
        var seekText=SettingsText("00:00:00.000 / 00:00:00.000",9,false,true);
        var previewActions=SpeechActions(previewCard.BackColor,play,seekText);previewCard.Controls.Add(previewActions,0,2);
        var status=SettingsText("Chọn video hoặc âm thanh tham chiếu.",8,false,true);
        status.AutoSize=false;status.Dock=DockStyle.Fill;status.AutoEllipsis=true;previewCard.Controls.Add(status,0,3);view.Controls.Add(previewCard,0,1);

        var right=Card();right.Padding=new Padding(9);right.RowCount=3;
        right.RowStyles.Add(new RowStyle(SizeType.Absolute,39));right.RowStyles.Add(new RowStyle(SizeType.Percent,100));right.RowStyles.Add(new RowStyle(SizeType.Absolute,46));
        var segments=SettingsButton("Đoạn phụ đề",110);var styling=SettingsButton("Kiểu chữ",94);
        right.Controls.Add(SpeechActions(right.BackColor,segments,styling),0,0);
        var tabs=new Panel{Dock=DockStyle.Fill};
        var cues=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,Margin=Padding.Empty};
        cues.RowStyles.Add(new RowStyle(SizeType.Percent,64));cues.RowStyles.Add(new RowStyle(SizeType.Absolute,40));cues.RowStyles.Add(new RowStyle(SizeType.Percent,36));
        var list=new ListView{Dock=DockStyle.Fill,View=View.Details,HideSelection=false,MultiSelect=false,FullRowSelect=true,
            ForeColor=Ink,BackColor=Canvas,BorderStyle=BorderStyle.None,OwnerDraw=true,AccessibleName="Danh sách đoạn phụ đề"};
        list.DrawColumnHeader+=(sender,args)=>{
            using(var fill=new SolidBrush(SettingsField))args.Graphics.FillRectangle(fill,args.Bounds);
            TextRenderer.DrawText(args.Graphics,args.Header.Text,list.Font,args.Bounds,Ink,
                TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        };
        list.DrawSubItem+=(sender,args)=>{
            using(var fill=new SolidBrush(args.Item.Selected?SettingsSelection:Canvas))args.Graphics.FillRectangle(fill,args.Bounds);
            TextRenderer.DrawText(args.Graphics,args.SubItem.Text,list.Font,args.Bounds,Ink,
                TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        };
        list.Columns.Add("Bắt đầu",102);list.Columns.Add("Kết thúc",102);list.Columns.Add("Nội dung",242);
        list.Resize+=delegate{list.Columns[2].Width=Math.Max(80,list.Width-212);};cues.Controls.Add(list,0,0);
        var from=SettingsInput("Vào","00:00:00.000",false);var to=SettingsInput("Ra","00:00:02.000",false);
        var stampRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=1};
        stampRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,34));stampRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        stampRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,30));stampRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        stampRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,89));
        var apply=SettingsButton("Áp dụng",85);
        stampRow.Controls.Add(SettingsText("Vào"),0,0);stampRow.Controls.Add(new SettingsEditSurface(from){Dock=DockStyle.Fill},1,0);
        stampRow.Controls.Add(SettingsText("Ra"),2,0);stampRow.Controls.Add(new SettingsEditSurface(to){Dock=DockStyle.Fill},3,0);stampRow.Controls.Add(apply,4,0);
        cues.Controls.Add(stampRow,0,1);
        var words=new SpeechEditor{BackColor=Canvas,AccessibleName="Nội dung đoạn đang chọn"};
        cues.Controls.Add(new SettingsEditSurface(words){Dock=DockStyle.Fill,MinimumSize=new Size(0,38)},0,2);
        tabs.Controls.Add(cues);

        var appearanceScroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Visible=false};
        var appearance=SettingsStack();appearance.BackColor=right.BackColor;appearanceScroll.Controls.Add(appearance);tabs.Controls.Add(appearanceScroll);
        var family=SettingsCombo("Phông chữ","Arial","Segoe UI","Tahoma","Verdana","Courier New");SettingsRow(appearance,"Phông chữ",family);
        var size=new NumericUpDown{Minimum=20,Maximum=144,Value=64,ForeColor=Ink,BackColor=SettingsField};SettingsRow(appearance,"Cỡ chữ",size);
        var offset=new NumericUpDown{Minimum=0,Maximum=300,Value=58,ForeColor=Ink,BackColor=SettingsField};SettingsRow(appearance,"Cách mép",offset);
        var thickness=new NumericUpDown{Minimum=0,Maximum=14,Value=4,ForeColor=Ink,BackColor=SettingsField};SettingsRow(appearance,"Độ dày viền",thickness);
        var align=SettingsCombo("Vị trí","Dưới giữa","Trên giữa","Giữa khung");SettingsRow(appearance,"Vị trí",align);
        var bold=new CheckBox{Text="In đậm",Checked=true,AutoSize=true,ForeColor=Ink};SettingsAdd(appearance,bold);
        Color ink=Color.White,outline=Color.Black;
        var color=SettingsButton("Màu chữ",95);var border=SettingsButton("Màu viền",99);
        foreach(var button in new[]{color,border})button.Click+=delegate{
            using(var dialog=new ColorDialog{Color=button==color?ink:outline})if(dialog.ShowDialog(this)==DialogResult.OK){
                if(button==color)ink=dialog.Color;else outline=dialog.Color;image.Invalidate();
            }
        };
        SettingsAdd(appearance,SpeechActions(appearance.BackColor,color,border));
        SettingsAdd(appearance,SettingsText("Xuất ASS để giữ kiểu chữ.",8,false,true));
        foreach(var value in new[]{size,offset,thickness})value.ValueChanged+=delegate{image.Invalidate();};
        family.SelectedIndexChanged+=delegate{image.Invalidate();};align.SelectedIndexChanged+=delegate{image.Invalidate();};bold.CheckedChanged+=delegate{image.Invalidate();};
        Action<bool> showStyle=value=>{cues.Visible=!value;appearanceScroll.Visible=value;SettingsSelect(segments,!value);SettingsSelect(styling,value);};
        segments.Click+=delegate{showStyle(false);};styling.Click+=delegate{showStyle(true);};showStyle(false);
        right.Controls.Add(tabs,0,1);
        var export=SettingsButton("Xuất phụ đề",145);var voice=SettingsButton("Xuất kèm giọng đọc",179,true);
        right.Controls.Add(SpeechActions(right.BackColor,export,voice),0,2);view.Controls.Add(right,1,1);

        var lower=Card();lower.Padding=new Padding(9,7,9,6);lower.RowCount=2;
        lower.RowStyles.Add(new RowStyle(SizeType.Absolute,44));lower.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var add=SettingsButton("+ Thêm đoạn",105,true);var split=SettingsButton("Tách",63);var remove=SettingsButton("Xóa đoạn",83);
        var shift=SettingsButton("Dời tất cả",86);var undo=SettingsButton("Hoàn tác",81);var redo=SettingsButton("Làm lại",72);
        var snap=new CheckBox{Text="Bám 100 ms",Checked=true,AutoSize=true,ForeColor=Ink,Margin=new Padding(14,10,0,0)};
        var zoom=new TrackBar{Minimum=35,Maximum=200,Value=75,TickStyle=TickStyle.None,Width=91,Height=35,AutoSize=false,AccessibleName="Thu phóng phụ đề"};
        lower.Controls.Add(SpeechActions(lower.BackColor,SettingsText("Timeline"),add,split,remove,shift,undo,redo,snap,zoom),0,0);
        var timelineScroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Canvas};
        var timeline=new SubtitleCanvas{Location=Point.Empty,Height=80};
        timelineScroll.Controls.Add(timeline);lower.Controls.Add(timelineScroll,0,1);view.Controls.Add(lower,0,2);view.SetColumnSpan(lower,2);

        int index=-1;
        Action updatePlayhead=delegate {
            timeline.Set(rows,index,cursor,zoom.Value,Math.Max(duration,rows.Count==0?0:rows.Max(row=>row.End)),timelineScroll.ClientSize.Width);
            seekText.Text=SpeechCue.Stamp(cursor,'.')+" / "+SpeechCue.Stamp(Math.Max(duration,rows.Count==0?0:rows.Max(row=>row.End)),'.');
            image.Invalidate();
        };
        Action refresh=delegate {
            editing=true;
            list.BeginUpdate();list.Items.Clear();
            for(int i=0;i<rows.Count;i++) {
                var row=rows[i];
                var cell=new ListViewItem(new[]{SpeechCue.Stamp(row.Start,'.'),SpeechCue.Stamp(row.End,'.'),row.Text.Replace('\n',' ')});
                list.Items.Add(cell);if(i==index)cell.Selected=true;
            }
            list.EndUpdate();editing=false;
            apply.Enabled=remove.Enabled=split.Enabled=index>=0;
            undo.Enabled=back.Count>0;redo.Enabled=forward.Count>0;
            export.Enabled=voice.Enabled=rows.Count>0&&!working;
            updatePlayhead();
        };
        Func<SpeechCue[]> copy=()=>rows.Select(row=>new SpeechCue{Start=row.Start,End=row.End,Text=row.Text}).ToArray();
        Action remember=delegate{back.Push(copy());forward.Clear();};
        Action<int> edit=i=>{
            if(i<0||i>=rows.Count){index=-1;words.Clear();return;}
            index=i;var row=rows[index];from.Text=SpeechCue.Stamp(row.Start,'.');to.Text=SpeechCue.Stamp(row.End,'.');words.Text=row.Text;
        };
        Action<long> seek=position=>{
            cursor=position;if(player.Duration>0)player.Seek((int)Math.Min(player.Duration-1,cursor));
            refresh();
        };
        Func<long,Task> grab=async when=>{
            if(screenBusy || string.IsNullOrEmpty(media) || !view.Visible ||
                !new[]{".mp4",".mkv",".mov",".avi",".webm",".m4v"}.Contains(Path.GetExtension(media).ToLowerInvariant()))return;
            string source=media;screenBusy=true;
            string path=Path.Combine(Path.GetTempPath(),"rinachi-sub-"+Guid.NewGuid().ToString("N")+".png");
            try {
                await Task.Run(()=>SubtitlePage.Capture(source,TimeSpan.FromMilliseconds(when),path));
                if(!view.IsDisposed&&source==media){using(var frame=Image.FromFile(path)){var old=image.Image;image.Image=new Bitmap(frame);if(old!=null)old.Dispose();}}
            }catch(IOException){}finally{screenBusy=false;File.Delete(path);}
        };
        list.SelectedIndexChanged+=async delegate {
            if(editing||list.SelectedIndices.Count==0)return;
            edit(list.SelectedIndices[0]);seek(rows[index].Start);await grab(cursor);
        };
        timeline.Seek+=async position=>{
            cursor=snap.Checked?(long)Math.Round(position/100.0)*100:position;
            edit(rows.FindIndex(row=>row.Start<=cursor&&row.End>cursor));seek(cursor);await grab(cursor);
        };
        zoom.ValueChanged+=delegate{refresh();};timelineScroll.Resize+=delegate{refresh();};
        image.Paint+=(sender,e)=>{
            string text=string.Join(" ",rows.Where(row=>row.Start<=cursor&&cursor<row.End).Select(row=>row.Text));
            if(text.Length==0){if(image.Image==null)TextRenderer.DrawText(e.Graphics,"Xem trước phụ đề",Font,image.ClientRectangle,Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);return;}
            var frame=image.ClientRectangle;
            if(image.Image!=null) {
                var factor=Math.Min((double)frame.Width/image.Image.Width,(double)frame.Height/image.Image.Height);
                int w=(int)(image.Image.Width*factor),h=(int)(image.Image.Height*factor);
                frame=new Rectangle((frame.Width-w)/2,(frame.Height-h)/2,w,h);
            }
            float em=Math.Max(10,(float)size.Value*frame.Height/1080);
            float margin=(float)offset.Value*frame.Height/1080;
            using(var font=new FontFamily(Convert.ToString(family.SelectedItem)))
            using(var path=new GraphicsPath())
            using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=align.SelectedIndex==0?StringAlignment.Far:align.SelectedIndex==1?StringAlignment.Near:StringAlignment.Center}) {
                path.AddString(text,font,bold.Checked?(int)FontStyle.Bold:(int)FontStyle.Regular,em,
                    new RectangleF(frame.X+6,frame.Y+margin,Math.Max(1,frame.Width-12),Math.Max(1,frame.Height-2*margin)),format);
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                if(thickness.Value>0)using(var pen=new Pen(outline,Math.Max(1,(float)thickness.Value*em/30)){LineJoin=LineJoin.Round})e.Graphics.DrawPath(pen,path);
                using(var brush=new SolidBrush(ink))e.Graphics.FillPath(brush,path);
            }
        };
        add.Click+=delegate{remember();rows.Add(new SpeechCue{Start=cursor,End=cursor+2000,Text="Phụ đề mới"});edit(rows.Count-1);refresh();words.Focus();};
        remove.Click+=delegate{if(index<0)return;remember();rows.RemoveAt(index);edit(Math.Min(index,rows.Count-1));refresh();};
        apply.Click+=delegate {
            try {
                if(index<0)return;
                var edited=SpeechCue.Parse(from.Text+" --> "+to.Text+"\n"+words.Text).Single();
                if(edited.Text.Length==0)throw new FormatException("Đoạn phụ đề cần có nội dung.");
                remember();rows[index]=edited;seek(edited.Start);
            }catch(Exception error){status.Text=error.Message;}
        };
        split.Click+=delegate {
            int current=rows.FindIndex(row=>row.Start<cursor&&cursor<row.End);
            if(current<0){status.Text="Đặt đầu phát bên trong đoạn muốn tách.";return;}
            remember();var before=rows[current];rows.Insert(current+1,new SpeechCue{Start=cursor,End=before.End,Text=before.Text});before.End=cursor;
            edit(current+1);refresh();
        };
        shift.Click+=delegate {
            if(rows.Count==0)return;
            using(var dialog=StudioDialog("Dời tất cả",390,172)) {
                var stack=SettingsStack();stack.Padding=new Padding(12);
                var amount=new NumericUpDown{Minimum=-7200,Maximum=7200,DecimalPlaces=3,Increment=.1m,AccessibleName="Số giây dịch chuyển"};
                SettingsRow(stack,"Dời thêm (giây)",amount);var ok=SettingsButton("Áp dụng",110,true);ok.Click+=delegate{dialog.DialogResult=DialogResult.OK;};
                SettingsAdd(stack,ok);dialog.Controls.Add(stack);
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                long delta=(long)(amount.Value*1000);
                if(rows.Any(row=>row.Start+delta<0)){status.Text="Các đoạn phải bắt đầu từ 0 trở đi.";return;}
                remember();foreach(var row in rows){row.Start+=delta;row.End+=delta;}edit(index);refresh();
            }
        };
        Action<Stack<SpeechCue[]>,Stack<SpeechCue[]>> restore=(source,target)=>{
            if(source.Count==0)return;target.Push(copy());rows.Clear();rows.AddRange(source.Pop());edit(Math.Min(index,rows.Count-1));refresh();
        };
        undo.Click+=delegate{restore(back,forward);};redo.Click+=delegate{restore(forward,back);};
        fresh.Click+=delegate {
            if(rows.Count>0&&MessageBox.Show(this,"Tạo danh sách phụ đề trống?","Biên tập phụ đề",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            remember();rows.Clear();edit(-1);seek(0);
        };
        import.Click+=delegate {
            using(var file=new OpenFileDialog{Filter="Phụ đề SRT|*.srt"})if(file.ShowDialog(this)==DialogResult.OK)try {
                var imported=SpeechCue.Parse(File.ReadAllText(file.FileName));remember();rows.Clear();rows.AddRange(imported);
                edit(rows.Count>0?0:-1);refresh();status.Text="Đã nhập "+rows.Count+" đoạn.";
            }catch(Exception error){status.Text=error.Message;}
        };
        script.Click+=delegate {
            using(var dialog=StudioDialog("Dán kịch bản",480,360)) {
                var content=new SpeechEditor{Dock=DockStyle.Fill,BackColor=Canvas,AccessibleName="Mỗi dòng là một đoạn"};
                var button=SettingsButton("Thêm các dòng",137,true);button.Dock=DockStyle.Bottom;button.Click+=delegate{dialog.DialogResult=DialogResult.OK;};
                dialog.Controls.Add(content);dialog.Controls.Add(button);
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                remember();long at=Math.Max(cursor,rows.Count==0?0:rows.Max(row=>row.End));
                foreach(var line in content.Lines.Where(value=>!string.IsNullOrWhiteSpace(value))) {
                    rows.Add(new SpeechCue{Start=at,End=at+2000,Text=line.Trim()});at+=2000;
                }
                edit(rows.Count-1);refresh();
            }
        };
        browse.Click+=async delegate {
            using(var file=new OpenFileDialog{Filter="Media tham chiếu|*.mp4;*.mkv;*.mov;*.avi;*.webm;*.wav;*.mp3;*.m4a;*.flac"}) {
                if(file.ShowDialog(this)!=DialogResult.OK)return;
                player.Close();media=file.FileName;mediaName.Text=Path.GetFileName(media);cursor=0;duration=0;
                var old=image.Image;image.Image=null;if(old!=null)old.Dispose();
                play.Enabled=auto.Enabled=true;play.Text="Phát";status.Text="Media tham chiếu để canh mốc phụ đề.";refresh();await grab(0);
            }
        };
        play.Click+=async delegate {
            play.Enabled=false;
            try {
                if(player.Duration==0){await player.OpenAsync(media);duration=player.Duration;player.Seek((int)Math.Min(cursor,duration-1));}
                player.Toggle();play.Text=player.Playing?"Tạm dừng":"Phát";refresh();
            }catch(OperationCanceledException){}catch(Exception error){status.Text=error.Message;}
            finally{if(!view.IsDisposed)play.Enabled=media!=null;}
        };
        usingTimer(view,player,async delegate {
            if(!player.Playing)return;
            try {
                cursor=player.Position;if(cursor>=player.Duration-20){player.Playing=false;play.Text="Phát";}
                updatePlayhead();await grab(cursor);
            }catch(IOException error){status.Text=error.Message;player.Close();play.Text="Phát";}
        });
        auto.Click+=async delegate {
            if(working||media==null)return;
            if(rows.Count>0&&MessageBox.Show(this,"Thay các đoạn hiện tại bằng kết quả Whisper?","Tự tạo phụ đề",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            string variant=SpeechDetectionPage.PreferredModel;
            if(!EnsureTaskResources("Tự tạo phụ đề",ResourcePackage.WhisperVariant(variant))) {
                status.Text="Đã hủy tự tạo phụ đề.";return;
            }
            var temp=Path.Combine(Path.GetTempPath(),"rinachi-generated-"+Guid.NewGuid().ToString("N")+".srt");
            string source=media;string lang=SpeechDetectionPage.LanguageCodes[language.SelectedIndex];
            auto.Enabled=browse.Enabled=false;working=true;status.Text="Đang nhận dạng bằng Whisper…";
            try {
                await Task.Run(()=>SpeechDetectionPage.Subtitle(source,temp,lang,variant,System.Threading.CancellationToken.None));
                var recognized=SpeechCue.Parse(File.ReadAllText(temp));
                remember();rows.Clear();rows.AddRange(recognized);edit(rows.Count>0?0:-1);status.Text="Đã nhận dạng "+rows.Count+" đoạn.";
            }catch(Exception error){status.Text=error.Message;}finally{File.Delete(temp);working=false;auto.Enabled=browse.Enabled=true;refresh();}
        };
        Action<bool> save=async withVoice=>{
            if(rows.Count==0||working)return;
            using(var file=new SaveFileDialog{Filter="Phụ đề SRT|*.srt|Phụ đề ASS giữ kiểu chữ|*.ass",DefaultExt="srt",FileName="phu-de.srt"}) {
                if(file.ShowDialog(this)!=DialogResult.OK)return;
                string path=file.FileName;
                string wav=Path.ChangeExtension(path,".wav");
                if(File.Exists(path)||withVoice&&File.Exists(wav)){status.Text="Chọn tên tệp mới.";return;}
                var data=copy().OrderBy(row=>row.Start).ToArray();
                string caption=Path.GetExtension(path).Equals(".ass",StringComparison.OrdinalIgnoreCase)?
                    Ass(data,Convert.ToString(family.SelectedItem),(int)size.Value,ink,outline,(int)thickness.Value,(int)offset.Value,align.SelectedIndex,bold.Checked):
                    SpeechCue.Format(data,true);
                working=true;refresh();
                try {
                    await Task.Run(()=>{
                        string folder=SpeechProcess.StageDirectory(Path.GetDirectoryName(path));
                        try {
                            string staged=Path.Combine(folder,"cues.srt");
                            if(withVoice) {
                                File.WriteAllText(staged,SpeechCue.Format(data,true),new UTF8Encoding(false));
                                AutoFlow.WorkflowVoice(null,staged,Path.Combine(folder,"audio.wav"),CancellationToken.None);
                            }
                            string output=Path.Combine(folder,"out"+Path.GetExtension(path));
                            File.WriteAllText(output,caption,new UTF8Encoding(false));File.Move(output,path);
                            try{if(withVoice)File.Move(Path.Combine(folder,"audio.wav"),wav);}
                            catch{File.Delete(path);throw;}
                        } finally {Directory.Delete(folder,true);}
                    });status.Text="Đã lưu "+path+(withVoice?" và WAV.":"");
                }catch(Exception error){status.Text=error.Message;}finally{working=false;refresh();}
            }
        };
        export.Click+=delegate{save(false);};voice.Click+=delegate{save(true);};
        view.Disposed+=delegate{if(image.Image!=null)image.Image.Dispose();};
        refresh();return view;
    }
    static void usingTimer(Control owner,SpeechPlayback playback,Action tick) {
        var timer=new System.Windows.Forms.Timer{Interval=330};
        timer.Tick+=delegate{tick();};timer.Start();
        owner.VisibleChanged+=delegate{timer.Enabled=owner.Visible;if(!owner.Visible)playback.Close();};
        owner.Disposed+=delegate{timer.Dispose();playback.Dispose();};
    }
    static string Ass(IEnumerable<SpeechCue> rows,string font,int size,Color color,Color border,int stroke,int margin,int align,bool bold) {
        Func<Color,string> hex=c=>"&H00"+c.B.ToString("X2")+c.G.ToString("X2")+c.R.ToString("X2");
        Func<long,string> stamp=ms=>SpeechCue.Stamp(ms,'.').Substring(0,SpeechCue.Stamp(ms,'.').Length-1);
        return "[Script Info]\r\nScriptType: v4.00+\r\nPlayResX: 1920\r\nPlayResY: 1080\r\n\r\n[V4+ Styles]\r\n"+
            "Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding\r\n"+
            "Style: Default,"+font+","+size+","+hex(color)+","+hex(color)+","+hex(border)+",&H00000000,"+(bold?-1:0)+",0,0,0,100,100,0,0,1,"+stroke+",0,"+
            new[]{2,8,5}[align]+",20,20,"+margin+",1\r\n\r\n[Events]\r\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\r\n"+
            string.Join("\r\n",rows.Select(row=>"Dialogue: 0,"+stamp(row.Start)+","+stamp(row.End)+",Default,,0,0,0,,"+
                row.Text.Replace("{","｛").Replace("}","｝").Replace("\n","\\N")));
    }

    sealed class SubtitleCanvas : Panel {
        List<SpeechCue> rows;
        int active, zoom;
        long cursor;
        internal event Action<long> Seek;
        internal SubtitleCanvas(){DoubleBuffered=true;BackColor=Canvas;AccessibleName="Timeline phụ đề";ResizeRedraw=true;}
        internal void Set(List<SpeechCue> cues,int selected,long at,int px,long duration,int available) {
            rows=cues;active=selected;cursor=at;zoom=px;Width=(int)Math.Min(7000000,Math.Max(available-4,(Math.Max(14000,duration+1000)/1000.0)*zoom));Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);if(rows==null)return;
            using(var fill=new SolidBrush(SettingsField))e.Graphics.FillRectangle(fill,e.ClipRectangle.X,0,e.ClipRectangle.Width,25);
            using(var line=new Pen(SettingsBorder))for(int sec=Math.Max(0,e.ClipRectangle.Left/zoom);sec*zoom<e.ClipRectangle.Right;sec++) {
                int x=sec*zoom;e.Graphics.DrawLine(line,x,23,x,Height);
                TextRenderer.DrawText(e.Graphics,SpeechCue.Stamp(sec*1000L,'.').Substring(0,8),Font,new Point(x+4,5),Muted);
            }
            for(int i=0;i<rows.Count;i++) {
                var row=rows[i];int x=(int)(row.Start*zoom/1000);int width=Math.Max(4,(int)((row.End-row.Start)*zoom/1000));
                var box=new Rectangle(x+1,31,width-1,36);if(!box.IntersectsWith(e.ClipRectangle))continue;
                using(var shape=StudioShapes.Round(box,6))using(var fill=new SolidBrush(i==active?Color.FromArgb(119,85,155):Color.FromArgb(68,56,106)))e.Graphics.FillPath(fill,shape);
                TextRenderer.DrawText(e.Graphics,row.Text,Font,box,Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
            }
            int head=(int)(cursor*zoom/1000);using(var playhead=new Pen(Accent,2))e.Graphics.DrawLine(playhead,head,0,head,Height);
        }
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(Seek!=null&&zoom>0)Seek(1000L*e.X/zoom);}
    }
}
