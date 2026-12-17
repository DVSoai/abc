using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class StudioClone {
    void BuildDubbingContextSettings(TableLayoutPanel root,Action<int,string,Func<string>,Action> bind,
        Func<int,TableLayoutPanel,string,string,string[],string[],ComboBox> choice,Action refresh) {
        const int page=1;
        var group=SettingsGroup(root,"NGÔN NGỮ VÀ LỜI THOẠI");
        choice(page,group,"Ngôn ngữ đích","voiceover-target-language",
            new[]{"Theo ngôn ngữ của giọng đọc"}.Concat(SpeechDetectionPage.LanguageNames.Skip(1)).ToArray(),
            new[]{""}.Concat(SpeechDetectionPage.LanguageCodes.Skip(1)).ToArray());
        var json=new JavaScriptSerializer();
        Dictionary<string,string> profiles;
        try {
            string saved=ReadPreference("voiceover-context-profiles");
            profiles=saved.Length>0?json.Deserialize<Dictionary<string,string>>(saved):null;
        } catch(ArgumentException){profiles=null;}
        catch(InvalidOperationException){profiles=null;}
        profiles=profiles??new Dictionary<string,string>();
        var context=SettingsCombo("Ngữ cảnh");
        string savedContext=ReadPreference("voiceover-context-name");
        Action<string> load=selected=>{
            context.Items.Clear();context.Items.Add("Tự nhận theo lời thoại");
            context.Items.AddRange(profiles.Keys.OrderBy(name=>name,StringComparer.CurrentCulture).ToArray());
            context.SelectedIndex=Math.Max(0,context.Items.IndexOf(selected));
        };
        load(savedContext);
        var buttons=new TableLayoutPanel{AutoSize=true,ColumnCount=2,BackColor=group.BackColor,Margin=Padding.Empty};
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,166));
        context.Dock=DockStyle.Fill;
        var pick=SettingsButton("Hồ sơ ngữ cảnh…",157);pick.LineIcon="list";
        pick.Click+=delegate{context.Focus();context.DroppedDown=true;};
        buttons.Controls.Add(context,0,0);buttons.Controls.Add(pick,1,0);SettingsRow(group,"Ngữ cảnh",buttons,142);
        context.SelectedIndexChanged+=delegate{refresh();};
        bind(page,"voiceover-context-name",()=>context.SelectedIndex<=0?"":context.Text,()=>context.SelectedIndex=0);
        bind(page,"voiceover-context-profiles",()=>json.Serialize(profiles),()=>{});
        choice(page,group,"Phong cách lời thoại","voiceover-dialogue-style",
            new[]{"Giữ phong cách bản gốc","Tự nhiên, dễ nói","Trang trọng","Thân mật"},new[]{"original","natural","formal","casual"});
        choice(page,group,"Mức biên soạn","voiceover-adaptation",
            new[]{"Sát nghĩa · ít biên soạn","Linh hoạt nhưng giữ ý"},new[]{"faithful","flexible"});
        var review=new SettingsCheck{Text="Rà soát lại kịch bản trước khi tạo giọng",Height=28,ForeColor=Ink,
            Checked=ReadPreference("voiceover-story-review")=="1"};
        SettingsAdd(group,review);review.CheckedChanged+=delegate{refresh();};
        bind(page,"voiceover-story-review",()=>review.Checked?"1":"0",()=>review.Checked=false);
        SettingsAdd(group,SettingsText("Rà soát thêm bằng nguồn AI hỗ trợ. Giữ nguyên số câu và mốc phụ đề.",9,false,true));

        var notes=(SettingsTextBox)SettingsInput("Ngữ cảnh dịch lời thoại",ReadPreference("voiceover-context"),true);
        notes.Hint="Bối cảnh và tình huống…\r\nNhân vật, quan hệ và cách xưng hô…\r\nCác chi tiết cần giữ nguyên…";
        notes.MaxLength=ComicSettings.MaxContext;
        var create=SettingsButton("Tạo hồ sơ…",138);create.LineIcon="save";
        create.Click+=delegate {
            using(var dialog=StudioDialog("Hồ sơ ngữ cảnh",510,235)) {
                dialog.BackColor=SettingsSurface;
                var content=SettingsStack();content.Padding=new Padding(16);
                var name=SettingsInput("Tên hồ sơ",context.SelectedIndex>0?context.Text:"",false);name.MaxLength=90;
                SettingsRow(content,"Tên hồ sơ",name,100);
                SettingsAdd(content,SettingsText("Hồ sơ dùng nội dung trong ô ngữ cảnh hiện tại.",9,false,true));
                var row=SettingsLine();var save=SettingsButton("Lưu hồ sơ",127,true);save.LineIcon="save";
                row.Controls.Add(save);SettingsAdd(content,row);dialog.Controls.Add(content);
                save.Enabled=notes.Text.Trim().Length>0&&name.Text.Trim().Length>0;
                name.TextChanged+=delegate{save.Enabled=notes.Text.Trim().Length>0&&name.Text.Trim().Length>0;};
                save.Click+=delegate{
                    string title=name.Text.Trim();
                    profiles[title]=notes.Text.Trim();load(title);refresh();dialog.Close();
                };
                dialog.ShowDialog(root.FindForm());
            }
        };
        var actions=SettingsLine();actions.BackColor=group.BackColor;actions.Controls.Add(create);SettingsAdd(group,actions);
        var noteSurface=new SettingsEditSurface(notes){Height=125};SettingsAdd(group,noteSurface);
        bind(page,"voiceover-context",()=>notes.Text.Trim(),()=>notes.Clear());
        notes.TextChanged+=delegate{refresh();};
        var glossary=(SettingsTextBox)SettingsInput("Thuật ngữ",ReadPreference("voiceover-glossary"),true);
        glossary.Hint="Mỗi dòng một mục, ví dụ nguyên văn => bản dịch";
        glossary.MaxLength=ComicSettings.MaxContext;
        SettingsAdd(group,SettingsText("Thuật ngữ"));
        SettingsAdd(group,new SettingsEditSurface(glossary));
        bind(page,"voiceover-glossary",()=>glossary.Text.Trim(),()=>glossary.Clear());
        glossary.TextChanged+=delegate{refresh();};
        var lyrics=new SettingsCheck{Text="Dịch lời bài hát",Height=28,ForeColor=Ink,Checked=ReadPreference("voiceover-translate-lyrics")=="1"};
        SettingsAdd(group,lyrics);lyrics.CheckedChanged+=delegate{refresh();};
        bind(page,"voiceover-translate-lyrics",()=>lyrics.Checked?"1":"0",()=>lyrics.Checked=false);
        var prompt=(SettingsTextBox)SettingsInput("Hướng dẫn dịch tùy chỉnh",ReadPreference("voiceover-custom-prompt"),true);
        prompt.Hint="Nhập yêu cầu về cách xưng hô, thuật ngữ và cách diễn đạt…";prompt.MaxLength=4800;
        SettingsAdd(group,SettingsText("Hướng dẫn dịch tùy chỉnh"));
        SettingsAdd(group,new SettingsEditSurface(prompt));
        var sample=SettingsButton("Dùng mẫu lời thoại tiếng Việt",221);sample.LineIcon="translate";
        sample.Click+=delegate{prompt.Text="Giữ nguyên người nói, ý và diễn biến. Dùng câu tiếng Việt tự nhiên, giữ tên và cách xưng hô nhất quán.";};
        var promptActions=SettingsLine();promptActions.BackColor=group.BackColor;promptActions.Controls.Add(sample);
        SettingsAdd(group,promptActions);
        bind(page,"voiceover-custom-prompt",()=>prompt.Text.Trim(),()=>prompt.Clear());
        prompt.TextChanged+=delegate{refresh();};
        SettingsRow(group,"Tối đa mỗi lượt API",BindDubbingNumber("Tối đa mỗi lượt API","voiceover-api-batch-size",1,100,70,1,"câu",bind,refresh),142);
    }
}
