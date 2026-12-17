using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class StudioClone {
    void ConfigureAiNode(TableLayoutPanel stack,AutoFlow flow,FlowNode node,Action<string> remember,Action redraw,Action<string> announce) {
        var options=AutoAiOptions.Read(node.Value);
        var names=SpeechDetectionPage.LanguageNames.Skip(1).ToArray();
        names[2]="Tiếng Trung (Quan thoại)";
        var codes=SpeechDetectionPage.LanguageCodes.Skip(1).ToArray();
        Action<string> note=value=>{
            var label=SettingsText(value,8,false,true);label.MaximumSize=new Size(190,0);SettingsAdd(stack,label);
        };
        Func<string,string[],string[],string,ComboBox> choice=(label,labels,values,current)=>{
            var combo=SettingsCombo(label,labels);
            combo.SelectedIndex=Math.Max(0,Array.IndexOf(values,current));
            SettingsAdd(stack,SettingsText(label,9,true));SettingsAdd(stack,combo);
            return combo;
        };
        Func<TableLayoutPanel,string,string,bool,TextBox> field=(panel,label,value,multiline)=>{
            var box=new SpeechEditor{Text=value??"",BackColor=SettingsField,AccessibleName=label,MaxLength=multiline?6000:1024};
            box.Multiline=multiline;box.AcceptsReturn=multiline;
            int height=multiline?87:32;
            SettingsAdd(panel,SettingsText(label,9,true));
            SettingsAdd(panel,new SettingsEditSurface(box){Height=height,MinimumSize=new Size(0,height)});
            return box;
        };
        Action read;
        string captionParent=node.SourceFor(FlowPorts.Caption);
        if(node.Kind=="translate-local") {
            var source=choice("Ngôn ngữ gốc",names,codes,options.Source);
            var target=choice("Dịch sang",names,codes,options.Target);
            note("Dịch bằng M2M100 cục bộ. Giữ thời gian từng câu SRT và xuất thêm TXT cho TTS.");
            note(AutoAiOptions.ModelDirectory()==null?"Chưa có model M2M100 trên máy.":"Đã tìm thấy bộ M2M100 trên máy.");
            read=delegate{options.Source=codes[source.SelectedIndex];options.Target=codes[target.SelectedIndex];};
        } else {
            var candidates=flow.Nodes.Where(item=>item!=node&&FlowPorts.Ports(item.Kind,true).Contains(FlowPorts.Caption)).ToArray();
            var captions=choice("Nguồn phụ đề",new[]{"Từ nhánh video hoặc Whisper"}.Concat(candidates.Select(item=>item.SourceLabel+" · "+(flow.Nodes.IndexOf(item)+1))).ToArray(),
                new[]{""}.Concat(candidates.Select(item=>item.Id)).ToArray(),captionParent);
            var custom=new CheckBox{Text="Tùy chỉnh cho khối này",Checked=options.Override,AutoSize=true,ForeColor=Ink};
            SettingsAdd(stack,custom);
            note("Mặc định lấy Thiết lập chung tại lúc bắt đầu chạy. Tùy chỉnh ở đây chỉ áp dụng cho khối này.");
            var overridePanel=SettingsStack();overridePanel.Dock=DockStyle.Top;overridePanel.Visible=custom.Checked;
            SettingsAdd(stack,overridePanel);
            var engines=new[]{"capcut","edge","google","windows","capcut-web","capcut-direct"};
            var voiceLanguages=new[]{"vi-VN","en-US","zh-CN","ja-JP","ko-KR","fr-FR","de-DE","es-ES","th-TH","id-ID","ru-RU"};
            var styles=new[]{"natural","neutral","fast"};
            var tones=new[]{"genre","neutral","dramatic"};
            Func<string,string[],string[],string,ComboBox> option=(label,labels,values,current)=>{
                var combo=SettingsCombo(label,labels);combo.SelectedIndex=Math.Max(0,Array.IndexOf(values,current));
                SettingsAdd(overridePanel,SettingsText(label,9,true));SettingsAdd(overridePanel,combo);return combo;
            };
            var engine=option("Nguồn giọng",new[]{"CapCut TTS","Microsoft Edge TTS","Google TTS","Giọng Windows","CapCut Web · nhập giọng đọc","CapCut TTS · trực tiếp"},
                engines,options.Engine??ReadPreference("review-voice-engine"));
            var language=option("Ngôn ngữ giọng",names,voiceLanguages,options.Language);
            var voice=field(overridePanel,"Giọng / mã giọng",options.Voice,false);
            var voiceHint=SettingsText("Để trống để dùng giọng đã lưu cho nguồn này trong Thiết lập chung.",8,false,true);
            voiceHint.MaximumSize=new Size(190,0);SettingsAdd(overridePanel,voiceHint);
            var speed=new NumericUpDown{Minimum=25,Maximum=200,Value=options.Speed==0?100:Math.Max(25,Math.Min(200,options.Speed)),
                AccessibleName="Tốc độ giọng (%)",BackColor=SettingsField,ForeColor=Ink};
            SettingsAdd(overridePanel,SettingsText("Tốc độ giọng (%)",9,true));SettingsAdd(overridePanel,speed);
            var style=option("Phong cách",new[]{"Tổng hợp · Kể chuyện tự nhiên","Tóm tắt trung tính","Nhịp nhanh"},styles,options.Style??ReadPreference("review-style"));
            var tone=option("Sắc thái",new[]{"Theo thể loại","Trung tính","Kịch tính"},tones,options.Tone);
            var writers=new[]{"local","gemini"};
            var writer=option("Nguồn AI",new[]{"Cục bộ · Tóm tắt trích chọn","Trực tuyến · Gemini"},writers,options.Writer??ReadPreference("review-provider"));
            var context=field(overridePanel,"Ngữ cảnh",options.Context,true);
            custom.CheckedChanged+=delegate{overridePanel.Visible=custom.Checked;};
            var character=field(stack,"Nhân vật chính (tùy chọn)",options.Character,false);
            var plot=field(stack,"Cốt truyện tham khảo (tùy chọn)",options.Plot,true);
            read=delegate {
                captionParent=captions.SelectedIndex>0?candidates[captions.SelectedIndex-1].Id:null;
                options.Override=custom.Checked;options.Engine=engines[engine.SelectedIndex];options.Language=voiceLanguages[language.SelectedIndex];
                options.Voice=voice.Text.Trim();options.Speed=(int)speed.Value;options.Style=styles[style.SelectedIndex];
                options.Tone=tones[tone.SelectedIndex];options.Writer=writers[writer.SelectedIndex];options.Context=context.Text.Trim();
                options.Character=character.Text.Trim();options.Plot=plot.Text.Trim();
            };
        }
        var folder=field(stack,"Thư mục đầu ra (trống: Auto)",options.Folder,false);
        var browse=SettingsButton("Chọn thư mục",133);browse.LineIcon="folder";
        browse.Click+=delegate {
            using(var dialog=new FolderBrowserDialog()) {
                if(Directory.Exists(folder.Text))dialog.SelectedPath=folder.Text;
                if(dialog.ShowDialog(this)==DialogResult.OK)folder.Text=dialog.SelectedPath;
            }
        };
        SettingsAdd(stack,browse);
        var apply=SettingsButton("Áp dụng",110,true);
        apply.Click+=delegate {
            try {
                read();options.Folder=folder.Text.Trim();
                if(options.Folder.Length>0&&!Path.IsPathRooted(options.Folder))throw new ArgumentException("Chọn thư mục đầu ra bằng đường dẫn tuyệt đối.");
                string snapshot=flow.Serialize();
                string serialized=options.Serialize();
                if(captionParent!=node.SourceFor(FlowPorts.Caption)) {
                    if(captionParent==null)node.SetSource(FlowPorts.Caption,null);
                    else flow.ConnectPort(flow.Nodes.First(item=>item.Id==captionParent),FlowPorts.Caption,node,FlowPorts.Caption);
                }
                node.Value=serialized;remember(snapshot);
                redraw();announce("Đã cập nhật "+node.Title+".");
            } catch(Exception error){announce(error.Message);}
        };
        SettingsAdd(stack,apply);
    }

    string ImportCapCutAutoVoice(string narration,string voice=null) {
        string imported=null;
        using(var dialog=StudioDialog("Nhập giọng CapCut Web",760,455)) {
            var panel=Card();panel.RowCount=3;
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute,42));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
            string instruction=string.IsNullOrEmpty(voice)?"Dùng lời dẫn bên dưới để tạo giọng trên CapCut rồi chọn tệp âm thanh đã xuất.":
                "Tìm giọng "+voice+" trong CapCut Web, tạo âm thanh rồi nhập tệp đã xuất.";
            panel.Controls.Add(SettingsText(instruction,9),0,0);
            var script=new SpeechEditor{Text=narration,ReadOnly=true,BackColor=Canvas,AccessibleName="Lời dẫn review"};
            panel.Controls.Add(new SettingsEditSurface(script){Dock=DockStyle.Fill},0,1);
            var copy=SettingsButton("Sao chép lời dẫn",139);copy.LineIcon="list";
            var open=SettingsButton("Mở CapCut Web",134);open.LineIcon="globe";
            var choose=SettingsButton("Nhập audio…",131,true);choose.LineIcon="folder";
            var close=SettingsButton("Dừng lượt",98);close.DialogResult=DialogResult.Cancel;
            copy.Click+=delegate {
                try{Clipboard.SetText(narration);}catch(System.Runtime.InteropServices.ExternalException) {
                    MessageBox.Show(dialog,"Clipboard đang bận. Chọn và sao chép trực tiếp từ ô lời dẫn.");
                }
            };
            open.Click+=delegate {
                try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "https://www.capcut.com/magic-tools/text-to-speech"){UseShellExecute=true});}
                catch(System.ComponentModel.Win32Exception error){MessageBox.Show(dialog,error.Message);}
            };
            choose.Click+=delegate {
                using(var file=new OpenFileDialog{Filter="Âm thanh|*.wav;*.mp3;*.m4a;*.aac;*.ogg;*.flac|Tệp media|*.*",CheckFileExists=true})
                    if(file.ShowDialog(dialog)==DialogResult.OK){imported=file.FileName;dialog.DialogResult=DialogResult.OK;}
            };
            panel.Controls.Add(SpeechActions(PanelColor,copy,open,choose,close),0,2);
            dialog.Controls.Add(panel);dialog.CancelButton=close;dialog.ShowDialog(this);
        }
        return imported;
    }

    void PreviewAutoSubtitle(string path) {
        using(var dialog=StudioDialog("Xem phụ đề",720,510)) {
            var body=Card();body.RowCount=3;
            body.RowStyles.Add(new RowStyle(SizeType.Absolute,38));body.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
            body.Controls.Add(SettingsText(Path.GetFileName(path),11,true),0,0);
            var cues=SpeechCue.Parse(File.ReadAllText(path));
            var text=new SpeechEditor{Dock=DockStyle.Fill,ReadOnly=true,BackColor=Canvas,AccessibleName="Nội dung phụ đề",
                Text=SpeechCue.Format(cues,true)};
            body.Controls.Add(new SettingsEditSurface(text){Dock=DockStyle.Fill},0,1);
            var close=SettingsButton("Đóng",86);close.Click+=delegate{dialog.Close();};
            body.Controls.Add(SpeechActions(PanelColor,close),0,2);dialog.Controls.Add(body);dialog.CancelButton=close;
            dialog.ShowDialog(this);
        }
    }
}
