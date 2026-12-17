using System;
using System.Globalization;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;

partial class StudioClone {
    SettingsNumber[] BuildDubbingSettings(TableLayoutPanel root,string[] voices,Action<int,string,Func<string>,Action> bind,
        Func<int,TableLayoutPanel,string,string,string[],string[],ComboBox> choice,Action refresh,Action openAi,
        Action<CheckBox,TextBox> shareCapCut) {
        const int page=1;
        var translatePage=SettingsStack();var voicePage=SettingsStack();var localVoicePage=SettingsStack();var timingPage=SettingsStack();
        var castPage=SettingsStack();var webPage=SettingsStack();var contextPage=SettingsStack();
        var tabs=SettingsLine();tabs.WrapContents=true;SettingsAdd(root,tabs);
        var subtabs=SettingsLine();SettingsAdd(root,subtabs);
        var body=SettingsStack();SettingsAdd(root,body);
        string[] labels={"Cục bộ","Trực tuyến","Nhịp lồng tiếng","Luồng dịch Web","Dịch thuật, ngữ cảnh","Lồng tiếng giọng nam nữ"};
        string[] icons={"server","globe","wave","web","translate","nodes"};
        int[] widths={91,104,133,136,174,183};
        var main=labels.Select((label,index)=>SettingsButton(label,widths[index])).ToArray();
        var textTab=SettingsButton("Dịch thuật",109);textTab.LineIcon="translate";
        var voiceTab=SettingsButton("Lồng tiếng",112);voiceTab.LineIcon="wave";
        foreach(var tab in main.Concat(new[]{textTab,voiceTab})){
            tab.CleanOutline=false;tab.FlatAppearance.BorderSize=1;
        }
        subtabs.Controls.AddRange(new Control[]{textTab,voiceTab});
        var translation=SettingsGroup(translatePage,"AI DỊCH LỜI THOẠI");
        var mode=choice(page,translation,"Chế độ dịch lời thoại","voiceover-translation",
            new[]{"Giữ nguyên lời thoại","Trực tuyến","Cục bộ"},new[]{"none","online","local"});
        var online=AssistantSource.Options.Where(source=>!source.Local)
            .Select(source=>new[]{source.Id,source.Name}).Concat(new[]{new[]{AiTranslationRouting.GoogleId,AiTranslationRouting.GoogleName}}).ToArray();
        var local=AssistantSource.Options.Where(source=>source.Local)
            .Select(source=>new[]{source.Id,source.Name}).Concat(new[]{new[]{"m2m100","M2M100"}}).ToArray();
        Func<string,string[][],ComboBox> preferred=(key,sources)=>choice(page,translation,"Nguồn AI ưu tiên",key,
            new[]{AiTranslationRouting.SharedName}.Concat(sources.Select(source=>source[1])).ToArray(),
            new[]{AiTranslationRouting.SharedId}.Concat(sources.Select(source=>source[0])).ToArray());
        var preferredOnline=preferred("voiceover-online-source",online);
        var preferredLocal=preferred("voiceover-local-source",local);
        var prioritize=new SettingsCheck{Text="Ưu tiên dịch ngữ cảnh",Height=28,ForeColor=Ink,
            Checked=ReadPreference("voiceover-context-first")=="1"};
        SettingsAdd(translation,prioritize);
        bind(page,"voiceover-context-first",()=>prioritize.Checked?"1":"0",()=>prioritize.Checked=false);
        prioritize.CheckedChanged+=delegate{refresh();};
        int active=TtsModelIds.Take(4).Contains(ReadPreference("voiceover-engine"))?0:1;
        bool showVoice=false;
        Action select=delegate {
            for(int i=0;i<main.Length;i++)SettingsSelect(main[i],i==active);
            subtabs.Visible=active==1;
            SettingsSelect(textTab,!showVoice);SettingsSelect(voiceTab,showVoice);
            var pages=new[]{localVoicePage,showVoice?voicePage:translatePage,timingPage,webPage,contextPage,castPage};
            body.SuspendLayout();body.Controls.Clear();body.RowStyles.Clear();body.RowCount=0;
            SettingsAdd(body,pages[active]);body.ResumeLayout(true);
        };
        for(int i=0;i<main.Length;i++) {
            int index=i;
            main[i].LineIcon=icons[i];tabs.Controls.Add(main[i]);
            main[i].Click+=delegate{
                active=index;
                select();
            };
        }
        textTab.Click+=delegate{showVoice=false;select();};
        voiceTab.Click+=delegate{showVoice=true;select();};
        root.Disposed+=delegate {
            foreach(var view in new[]{translatePage,voicePage,localVoicePage,timingPage,webPage,contextPage,castPage})
                if(view.Parent==null&&!view.IsDisposed)view.Dispose();
        };
        Action syncSource=delegate {
            preferredOnline.Parent.Visible=mode.SelectedIndex==1;
            preferredLocal.Parent.Visible=mode.SelectedIndex==2;
            prioritize.Visible=mode.SelectedIndex==1&&preferredOnline.SelectedIndex!=online.Length||
                mode.SelectedIndex==2&&preferredLocal.SelectedIndex!=local.Length;
        };
        mode.SelectedIndexChanged+=delegate{
            syncSource();
        };syncSource();
        preferredOnline.SelectedIndexChanged+=delegate{syncSource();};
        preferredLocal.SelectedIndexChanged+=delegate{syncSource();};
        var open=SettingsButton("Mở Cấu hình AI",160);open.LineIcon="nodes";
        open.Click+=delegate{openAi();};
        var sourceActions=SettingsLine();sourceActions.BackColor=translation.BackColor;sourceActions.Controls.Add(open);SettingsAdd(translation,sourceActions);
        SettingsAdd(translation,SettingsText("Nguồn dịch và nguồn giọng đọc được chọn riêng. Khi nguồn ưu tiên lỗi, Rinachi thử các nguồn đã cấu hình trong cùng chế độ.",9,false,true));

        var voiceSelection=BuildDubbingVoiceSettings(localVoicePage,voicePage,voices,bind,refresh,shareCapCut);
        BuildDubbingCastSettings(castPage,voiceSelection,bind,refresh);

        var timing=SettingsGroup(timingPage,"NHỊP LỒNG TIẾNG");
        var speed=BindDubbingNumber("Tốc độ đọc","voiceover-speed",50,150,100,5,"%",bind,refresh);
        var gap=BindDubbingNumber("Dùng khoảng trống","voiceover-gap-ms",0,1000,500,25,"ms",bind,refresh);
        var pair=new TableLayoutPanel{ColumnCount=2,RowCount=2,AutoSize=true,Margin=new Padding(0,4,0,8),BackColor=timing.BackColor};
        pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        pair.Controls.Add(SettingsText("Tốc độ đọc"),0,0);pair.Controls.Add(SettingsText("Dùng khoảng trống"),1,0);
        speed.Dock=gap.Dock=DockStyle.Fill;speed.Margin=new Padding(0,0,8,0);gap.Margin=new Padding(0,0,2,0);
        pair.Controls.Add(speed,0,1);pair.Controls.Add(gap,1,1);SettingsAdd(timing,pair);
        SettingsAdd(timing,SettingsText("0 ms giữ khung gốc. Nếu có khoảng trống, Rinachi dùng thêm đến trước câu kế tiếp để giảm tăng tốc.",9,false,true));
        var rhythm=SettingsLine();rhythm.BackColor=timing.BackColor;
        var natural=SettingsButton("Về nhịp tự nhiên",161);natural.LineIcon="reset";
        natural.Click+=delegate{speed.Value=100;gap.Value=500;};
        rhythm.Controls.Add(natural);SettingsAdd(timing,rhythm);

        var session=SettingsGroup(webPage,"SỐ PHIÊN DỊCH WEB");
        var browsers=BindDubbingNumber("Trình duyệt ẩn","voiceover-web-browsers",1,4,4,1,"",bind,refresh);
        var tabsPerBrowser=BindDubbingNumber("Tab mỗi trình duyệt","voiceover-web-tabs",1,4,4,1,"",bind,refresh);
        SettingsRow(session,"Trình duyệt ẩn",browsers,144);SettingsRow(session,"Tab mỗi trình duyệt",tabsPerBrowser,144);
        SettingsRow(session,"Tối đa mỗi lượt Web",BindDubbingNumber("Tối đa mỗi lượt Web","voiceover-web-batch-size",1,100,100,1,"câu",bind,refresh),144);
        SettingsAdd(session,SettingsText("Các phiên Web dùng hồ sơ riêng của clone. Chỉ mở thêm tab khi có yêu cầu.",9,false,true));
        var webActions=SettingsLine();webActions.BackColor=session.BackColor;
        var webReset=SettingsButton("Mặc định 4 × 4",150);webReset.LineIcon="reset";
        webReset.Click+=delegate{browsers.Value=tabsPerBrowser.Value=4;};
        webActions.Controls.Add(webReset);
        var profile=SettingsCombo("Hồ sơ trình duyệt","Hồ sơ 1","Hồ sơ 2","Hồ sơ 3","Hồ sơ 4");
        profile.Width=114;profile.Margin=new Padding(4,4,4,0);webActions.Controls.Add(profile);
        foreach(var source in AssistantSource.Options.Where(item=>item.Web)) {
            var button=SettingsButton(source.Name,144);button.LineIcon="web";
            button.Click+=delegate {
                try{AiWebSession.Open(source,profile.SelectedIndex+1);}
                catch(Exception error){MessageBox.Show(root.FindForm(),error.Message,"Phiên dịch Web");}
            };
            webActions.Controls.Add(button);
        }
        SettingsAdd(session,webActions);
        BuildDubbingContextSettings(contextPage,bind,choice,refresh);
        select();
        return new[]{browsers,tabsPerBrowser};
    }

    static SettingsNumber BindDubbingNumber(string label,string key,int min,int max,int initial,int step,string unit,
        Action<int,string,Func<string>,Action> bind,Action refresh) {
        int saved;
        var control=new SettingsNumber(label,min,max,step,
            int.TryParse(ReadPreference(key),out saved)?Math.Max(min,Math.Min(max,saved)):initial,unit);
        bind(1,key,()=>control.Value.ToString(CultureInfo.InvariantCulture),()=>control.Value=initial);
        control.ValueChanged+=delegate{refresh();};
        return control;
    }
}
