using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

partial class StudioClone {
    void BuildSubtitleSettings(TableLayoutPanel root,Form owner,Action<int,string,Func<string>,Action> bind,
        Func<int,TableLayoutPanel,string,string,string[],string[],ComboBox> choice,Action refresh,Action resources) {
        const int page=5;
        var recognition=SettingsGroup(root,"NHẬN DẠNG LỜI NÓI");
        var status=SettingsText("",9,true,true);
        SettingsAdd(recognition,status);
        var model=(SettingsDropDown)SettingsCombo("Phương thức");
        model.ItemHeight=32;
        SettingsRow(recognition,"Phương thức",model,132);
        var note=SettingsText("",9,false,true);
        SettingsAdd(recognition,note);
        var language=choice(page,recognition,"Ngôn ngữ video","stt-language",
            SpeechDetectionPage.LanguageNames,SpeechDetectionPage.LanguageCodes);
        language.ItemHeight=32;
        ((TableLayoutPanel)language.Parent).ColumnStyles[0].Width=132;
        ReviewNote(recognition,"Dùng cho STT và bước tạo phụ đề gốc khi chưa có layer phụ đề. Base và Medium có thể tải ở Tài nguyên.");
        var open=SettingsButton("Mở Tài nguyên",143);open.LineIcon="download";
        SettingsAdd(recognition,open);

        var translation=SettingsGroup(root,"DỊCH PHỤ ĐỀ");
        var mode=choice(page,translation,"Nguồn dịch phụ đề","subtitle-ai-mode",
            new[]{"Trực tuyến","Cục bộ"},new[]{"online","local"});
        mode.ItemHeight=32;
        ((TableLayoutPanel)mode.Parent).ColumnStyles[0].Width=132;
        ReviewNote(translation,"Lấy nguồn từ tab tương ứng trong Cấu hình AI.");

        var wrapping=SettingsGroup(root,"NGẮT CÂU");
        var slider=new TtsSpeedSlider(20,80){Value=SpeechRecognition.LineWidth,Height=33,AccessibleName="Độ rộng tối đa một dòng",
            Dock=DockStyle.Fill};
        var number=SettingsText(slider.Value.ToString(CultureInfo.InvariantCulture),9,true,true);number.Anchor=AnchorStyles.Right;
        var line=new TableLayoutPanel{ColumnCount=2,AutoSize=true,Margin=Padding.Empty,BackColor=wrapping.BackColor};
        line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));line.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,35));
        line.Controls.Add(slider,0,0);line.Controls.Add(number,1,0);
        SettingsRow(wrapping,"Độ rộng tối đa một dòng",line,180);
        bind(page,"stt-line-width",()=>slider.Value.ToString(CultureInfo.InvariantCulture),()=>slider.Value=54);
        slider.ValueChanged+=delegate{number.Text=slider.Value.ToString(CultureInfo.InvariantCulture);refresh();};

        string[] names={"Whisper Small · đa ngôn ngữ","Whisper Base · nhẹ hơn","Whisper Medium · lớn hơn"};
        var variants=SpeechDetectionPage.ModelVariants;
        string selected=SpeechDetectionPage.PreferredModel;
        bool loading=false;
        bool[] ready=null;
        model.ItemAvailable=index=>ready!=null&&ready[index];
        Action sync=delegate {
            var next=variants.Select(id=>HasWhisperFiles(SpeechDetectionPage.ModelDirectory(id))).ToArray();
            if(ready!=null&&ready.SequenceEqual(next))return;
            ready=next;loading=true;
            model.BeginUpdate();model.Items.Clear();
            for(int i=0;i<variants.Length;i++)model.Items.Add(names[i]+(ready[i]?"":" · Chưa cài"));
            model.Placeholder=ready.Any(value=>value)?"Chọn model đã cài":"Chưa có model · Mở Tài nguyên để cài";
            int index=Array.IndexOf(variants,selected);
            model.SelectedIndex=index>=0&&ready[index]?index:-1;
            model.EndUpdate();model.Invalidate();loading=false;
            note.Text=ready.Any(value=>value)?"Chỉ chọn được model đã cài đầy đủ. Model chưa cài bị khóa.":
                "Chưa có model Whisper sẵn sàng. Mở Tài nguyên để cài model nhận dạng.";
            open.Visible=ready.Any(value=>!value);
            bool applied=model.SelectedIndex>=0&&selected==SpeechDetectionPage.PreferredModel;
            status.Text=applied?"Đang áp dụng":model.SelectedIndex>=0?"Chưa lưu":"";
            status.Visible=status.Text.Length>0;
        };
        sync();
        model.SelectedIndexChanged+=delegate {
            if(loading||model.SelectedIndex<0)return;
            if(!ready[model.SelectedIndex]){
                loading=true;
                int old=Array.IndexOf(variants,selected);
                model.SelectedIndex=old>=0&&ready[old]?old:-1;
                loading=false;
                return;
            }
            selected=variants[model.SelectedIndex];
            status.Text=selected==SpeechDetectionPage.PreferredModel?"Đang áp dụng":"Chưa lưu";status.Visible=true;
            refresh();
        };
        bind(page,"stt-model",()=>selected,()=>{selected="small";ready=null;sync();});
        open.Click+=delegate{resources();sync();};
        var timer=new Timer{Interval=1500};
        timer.Tick+=delegate{if(root.Visible)sync();};
        owner.Shown+=delegate{timer.Start();};owner.Disposed+=delegate{timer.Dispose();};
    }
}
