using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class StudioClone {
    const int AssistantSettingsPage=7;

    static Action BuildAssistantSettings(TableLayoutPanel page,Func<AssistantSource,bool> configured,
        Func<AssistantSource,string> modelName,Func<IEnumerable<AssistantSource>> sharedSources,
        Action<int,string,Func<string>,Action> bind,Action refresh,Action<bool> openConfiguration) {
        var sources=SettingsGroup(page,"NGUỒN AI CỦA TRỢ LÝ");
        var power=SettingsButton("",87);
        power.AccessibleName="Bật hoặc tắt AI MCP";
        bool enabled=AssistantSource.Enabled;
        Action paintPower=delegate {
            power.Text=enabled?"Bật · ON":"Tắt · OFF";
            power.BackColor=enabled?Color.FromArgb(27,66,64):SettingsField;
            power.ForeColor=enabled?Color.FromArgb(146,234,215):Muted;
            power.Invalidate();
        };
        var powerLine=new TableLayoutPanel{ColumnCount=2,AutoSize=true,BackColor=sources.BackColor,Margin=Padding.Empty};
        powerLine.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        powerLine.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var powerLabel=SettingsText("Trợ lý AI MCP");powerLabel.Anchor=AnchorStyles.Left;
        powerLine.Controls.Add(powerLabel,0,0);powerLine.Controls.Add(power,1,0);
        SettingsAdd(sources,powerLine);
        power.Click+=delegate{enabled=!enabled;paintPower();refresh();};
        bind(AssistantSettingsPage,"assistant-enabled",()=>enabled?"1":"0",()=>{enabled=false;paintPower();});
        paintPower();

        ReviewNote(sources,"Chọn một nguồn từ Cấu hình AI. Trợ lý giữ nguồn này cho mọi yêu cầu cho đến khi bạn đổi.");
        var picker=(SettingsDropDown)SettingsCombo("Nguồn AI");
        var options=AssistantSource.Options;
        picker.ItemAvailable=index=>index>=0&&index<options.Length&&configured(options[index]);
        var model=SettingsText("");
        var warning=new WorkspaceCard{AutoSize=true,ColumnCount=1,BackColor=Color.FromArgb(53,45,32),Padding=new Padding(12,5,8,2),Margin=new Padding(0,0,0,6)};
        var hint=SettingsText("Hãy thiết lập API trong Cấu hình AI để dùng trợ lý ổn định hơn. Phiên bản Web có thể sẽ không ổn định.",9);
        hint.ForeColor=Color.FromArgb(236,194,126);
        warning.SizeChanged+=delegate{hint.MaximumSize=new Size(Math.Max(120,warning.ClientSize.Width-24),0);};
        SettingsAdd(warning,hint);
        var selected=AssistantSource.Find(ReadPreference("assistant-source"));
        Action updateModelWidth=()=>model.MaximumSize=new Size(Math.Max(140,sources.ClientSize.Width-155),0);
        sources.SizeChanged+=delegate{updateModelWidth();};
        var config=SettingsButton("Mở Cấu hình AI",151);config.LineIcon="nodes";
        config.Click+=delegate{openConfiguration(selected.Local);};
        SettingsRow(sources,"Nguồn AI",picker);
        SettingsRow(sources,"Model đang chọn",model);
        var configuration=SettingsLine();configuration.BackColor=sources.BackColor;configuration.Controls.Add(config);
        SettingsAdd(sources,warning);SettingsAdd(sources,configuration);
        bool rebuilding=false;
        Action paintSelection=delegate {
            model.Text=!configured(selected)?"Mở Cấu hình AI để kiểm tra kết nối.":
                selected.Web?"Phiên Web của Rinachi":modelName(selected);
            warning.Visible=selected.Web;
            updateModelWidth();
        };
        Action rebuild=delegate {
            rebuilding=true;
            picker.BeginUpdate();
            try {
                picker.Items.Clear();
                if(selected==null)selected=AssistantSource.FirstConfigured(sharedSources(),configured);
                picker.Items.AddRange(options.Select(source=>source.Name+(configured(source)?"":" · Chưa cấu hình")).ToArray());
                picker.SelectedIndex=Array.IndexOf(options,selected);
            } finally {picker.EndUpdate();rebuilding=false;}
            paintSelection();
        };
        picker.SelectedIndexChanged+=delegate {
            if(rebuilding || picker.SelectedIndex<0)return;
            if(!picker.ItemAvailable(picker.SelectedIndex)){
                rebuilding=true;
                try{picker.SelectedIndex=Array.IndexOf(options,selected);}
                finally{rebuilding=false;}
                return;
            }
            selected=options[picker.SelectedIndex];paintSelection();refresh();
        };
        rebuild();
        bind(AssistantSettingsPage,"assistant-source",()=>selected.Id,()=>{selected=AssistantSource.Options[0];rebuild();});

        var behavior=SettingsGroup(page,"CÁCH TRỢ LÝ LÀM VIỆC");
        var automatic=new SettingsCheck{Text="Tự thực hiện yêu cầu",AutoSize=true,Checked=AssistantSource.Automatic,ForeColor=Ink};
        SettingsAdd(behavior,automatic);
        ReviewNote(behavior,"Bật: trợ lý thực hiện yêu cầu khi đủ thông tin. Tắt: trợ lý hiện khung xác nhận trước các thao tác cần xác nhận. Nút Tự làm trong khung chat sử dụng cùng thiết lập này.");
        bind(AssistantSettingsPage,"assistant-auto",()=>automatic.Checked?"1":"0",()=>automatic.Checked=true);
        automatic.CheckedChanged+=delegate{refresh();};
        return rebuild;
    }
}
