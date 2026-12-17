using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class StudioClone {
    void BuildReviewWriter(TableLayoutPanel group,Action<int,string,Func<string>,Action> bind,
        Func<AssistantSource,bool> configured,Action refresh) {
        string legacy=ReadPreference("review-provider");
        string saved=ReadPreference("review-ai-mode");
        var mode=SettingsCombo("Chế độ viết lời dẫn","Trực tuyến","Cục bộ");
        mode.SelectedIndex=saved=="local"||(saved.Length==0&&legacy=="local")?1:0;
        var provider=SettingsCombo("Nguồn AI ưu tiên");
        mode.ItemHeight=provider.ItemHeight=32;
        SettingsRow(group,"Chế độ viết lời dẫn",mode,125);
        SettingsRow(group,"Nguồn AI ưu tiên",provider,125);
        ReviewNote(group,"Kết nối nguồn trong Cấu hình AI. Khi nguồn ưu tiên lỗi, Review phim thử các nguồn dự phòng đã bật.");
        string current=ReviewNarration.PreferredSource();
        string[] ids=null;bool[] ready=null;
        bool loading=false;
        Action update=delegate {
            loading=true;
            var sources=AssistantSource.Options.Where(source=>source.Local==(mode.SelectedIndex==1)).ToArray();
            ids=new[]{""}.Concat(sources.Select(source=>source.Id)).ToArray();
            ready=new[]{true}.Concat(sources.Select(configured)).ToArray();
            var labels=new[]{"Theo thứ tự nguồn của Cấu hình AI"}.Concat(sources.Select((source,index)=>
                source.Name+(ready[index+1]?"":" · Chưa cấu hình"))).ToArray();
            ids=ids.Concat(new[]{"text-only"}).ToArray();
            ready=ready.Concat(new[]{false}).ToArray();
            labels=labels.Concat(new[]{mode.SelectedIndex==1?"M2M100 · Chỉ dịch văn bản":"Google Dịch · Chỉ dịch văn bản"}).ToArray();
            if(mode.SelectedIndex==1) {
                ids=ids.Concat(new[]{"extract"}).ToArray();
                ready=ready.Concat(new[]{true}).ToArray();
                labels=labels.Concat(new[]{"Tóm tắt trích chọn"}).ToArray();
            }
            provider.Items.Clear();provider.Items.AddRange(labels);
            int indexOf=Array.IndexOf(ids,current);
            provider.SelectedIndex=indexOf>0&&ready[indexOf]?indexOf:0;
            loading=false;
        };
        update();
        mode.SelectedIndexChanged+=delegate{update();refresh();};
        provider.Enter+=delegate{update();};
        provider.SelectedIndexChanged+=delegate {
            if(loading||provider.SelectedIndex<0)return;
            if(!ready[provider.SelectedIndex]){update();return;}
            current=ids[provider.SelectedIndex];refresh();
        };
        bind(ReviewSettingsPage,"review-ai-mode",()=>mode.SelectedIndex==1?"local":"online",()=>mode.SelectedIndex=0);
        bind(ReviewSettingsPage,"review-ai-source",()=>provider.SelectedIndex==0?AiTranslationRouting.SharedId:ids[provider.SelectedIndex],
            ()=>{current="";update();});
    }

    static void ReviewNote(TableLayoutPanel group,string message) {
        var note=SettingsText(message,9,false,true);
        note.MaximumSize=new Size(690,0);
        group.SizeChanged+=delegate{note.MaximumSize=new Size(Math.Max(230,group.ClientSize.Width-group.Padding.Horizontal-6),0);};
        SettingsAdd(group,note);
    }

    void BuildReviewPacing(TableLayoutPanel pacing,TableLayoutPanel web,SettingsNumber[] capacity,
        Action<int,string,Func<string>,Action> bind,Action refresh) {
        var group=SettingsGroup(pacing,"NHỊP LỜI DẪN REVIEW");
        Func<string,string,int,int,int,int,string,string,SettingsNumber> number=(label,key,min,max,initial,step,unit,zero)=>{
            int saved;
            var field=new SettingsNumber(label,min,max,step,int.TryParse(ReadPreference(key),out saved)?
                Math.Max(min,Math.Min(max,saved)):initial,unit,zero);
            bind(ReviewSettingsPage,key,()=>field.Value.ToString(CultureInfo.InvariantCulture),()=>field.Value=initial);
            field.ValueChanged+=delegate{refresh();};
            return field;
        };
        var rate=number("Tốc độ đọc","review-rate",50,150,100,1,"%","");
        var gap=number("Dùng khoảng trống","review-gap-ms",0,1000,800,1,"ms","");
        var pause=number("Nhịp nghỉ giữa các đoạn","review-pause-ms",0,3000,350,50,"ms","0 ms · Liền mạch");
        var density=number("Mật độ lời dẫn","review-density",25,100,100,5,"%","");
        var pair=new TableLayoutPanel{ColumnCount=2,AutoSize=true,Margin=Padding.Empty,BackColor=group.BackColor};
        pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        pair.Controls.Add(SettingsText("Tốc độ đọc"),0,0);pair.Controls.Add(SettingsText("Dùng khoảng trống"),1,0);
        rate.Dock=gap.Dock=DockStyle.Fill;rate.Margin=new Padding(0,0,14,7);gap.Margin=new Padding(0,0,0,7);
        pair.Controls.Add(rate,0,1);pair.Controls.Add(gap,1,1);SettingsAdd(group,pair);
        ReviewNote(group,"0 ms giữ nguyên khung của từng đoạn. Có thể dùng thêm khoảng trống đến trước đoạn kế tiếp để giảm tăng tốc.");
        SettingsRow(group,"Nhịp nghỉ giữa các đoạn",pause,155);
        SettingsRow(group,"Mật độ lời dẫn",density,155);
        ReviewNote(group,"70% dành khoảng 30% mỗi đoạn để xem cảnh và nghe tiếng gốc. Mật độ thay đổi lượng lời dẫn.");
        var row=new TableLayoutPanel{ColumnCount=2,AutoSize=true,Margin=Padding.Empty,BackColor=group.BackColor};
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,156));
        var hint=SettingsText("Nhịp tự nhiên · 100% · 800 ms · nghỉ 350 ms",9,false,true);hint.Anchor=AnchorStyles.Left;
        var reset=SettingsButton("Về nhịp tự nhiên",153);reset.LineIcon="reset";
        reset.Click+=delegate{rate.Value=100;gap.Value=800;pause.Value=350;density.Value=100;};
        row.Controls.Add(hint,0,0);row.Controls.Add(reset,1,0);SettingsAdd(group,row);
        var webGroup=SettingsGroup(web,"SỐ PHIÊN DỊCH WEB");
        string[] labels={"Trình duyệt ẩn","Tab mỗi trình duyệt"};
        for(int i=0;i<labels.Length;i++) {
            var shared=capacity[i];
            var mirror=new SettingsNumber(labels[i],1,4,1,shared.Value,"");
            shared.ValueChanged+=delegate{mirror.Value=shared.Value;};
            mirror.ValueChanged+=delegate{shared.Value=mirror.Value;};
            SettingsRow(webGroup,labels[i],mirror,132);
        }
        ReviewNote(webGroup,"Dùng chung cho Lồng tiếng và Review. Mặc định 4 trình duyệt × 4 tab, tối đa 16 yêu cầu. Giảm số phiên nếu muốn dùng ít RAM.");
        var resetWeb=SettingsButton("Mặc định 4 × 4");resetWeb.LineIcon="reset";
        resetWeb.Click+=delegate{foreach(var field in capacity)field.Value=4;};
        SettingsAdd(webGroup,resetWeb);
    }

    Func<string[]> BuildReviewLocalVoice(TableLayoutPanel local,TableLayoutPanel mirror,ComboBox mode,string[] windows,
        Action<int,string,Func<string>,Action> bind,Action refresh) {
        string previous=ReadPreference("review-voice-engine");
        string selected=ReadPreference("review-local-engine");
        var modelIds=TtsModelIds.Take(4).Concat(previous=="windows"?new[]{"windows"}:new string[0]).ToArray();
        if(!modelIds.Contains(selected))selected=modelIds.Contains(previous)?previous:modelIds[0];
        string locale=ReadPreference("review-local-language");
        string voice=ReadPreference("review-local-voice");
        if(voice.Length==0&&previous==selected)voice=ReadPreference("review-voice-id");
        bool clone=ReadPreference("review-reference-enabled")=="1";
        string reference=ReadPreference("review-reference");
        var syncs=new List<Action>();
        bool syncing=false;
        Action sync=delegate{syncing=true;foreach(var update in syncs)update();syncing=false;};
        Action changed=delegate{sync();refresh();};
        foreach(var host in new[]{local,mirror}) {
            var group=SettingsGroup(host,"GIỌNG ĐỌC REVIEW");
            var active=new RadioButton{Text="Dùng giọng đọc cục bộ",AutoCheck=false,AutoSize=true,ForeColor=Ink,Margin=new Padding(0,8,0,9)};
            active.Click+=delegate{mode.SelectedIndex=1;changed();};
            SettingsAdd(group,active);
            var tiles=new TableLayoutPanel{ColumnCount=2,AutoSize=true,BackColor=group.BackColor,Margin=Padding.Empty};
            tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            var buttons=modelIds.Select((id,i)=>SettingsButton(TtsModelLabels[i])).ToArray();
            for(int i=0;i<buttons.Length;i++){
                string id=modelIds[i];var button=buttons[i];
                button.LineIcon="wave";button.TextAlign=ContentAlignment.MiddleLeft;button.Dock=DockStyle.Fill;
                button.Margin=new Padding(0,1,6,5);tiles.Controls.Add(button,i%2,i/2);
                button.Click+=delegate{if(selected!=id){selected=id;voice="";}changed();};
            }
            SettingsAdd(group,tiles);
            var check=new SettingsCheck{Text="Dùng giọng clone · tùy chọn",Height=30,ForeColor=Ink};
            SettingsAdd(group,check);
            var language=SettingsCombo("Ngôn ngữ lời dẫn");var speaker=SettingsCombo("Giọng mặc định");
            language.ItemHeight=speaker.ItemHeight=32;
            SettingsRow(group,"Ngôn ngữ lời dẫn",language,128);SettingsRow(group,"Giọng mặc định",speaker,128);
            var edit=SettingsInput("Tệp giọng mẫu",reference,false);
            var pathRow=new TableLayoutPanel{ColumnCount=2,AutoSize=true,BackColor=group.BackColor,Margin=Padding.Empty};
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,125));
            pathRow.Controls.Add(new SettingsEditSurface(edit){Dock=DockStyle.Fill},0,0);
            var browse=SettingsButton("Chọn tệp mẫu",120);browse.LineIcon="folder";
            pathRow.Controls.Add(browse,1,0);SettingsRow(group,"Tệp giọng mẫu",pathRow,128);
            browse.Click+=delegate{using(var dialog=new OpenFileDialog{Filter="Âm thanh|*.wav;*.mp3;*.flac;*.ogg;*.m4a"})
                if(dialog.ShowDialog(group.FindForm())==DialogResult.OK)edit.Text=dialog.FileName;};
            string[] codes=null;KeyValuePair<string,string>[] entries=null;
            syncs.Add(delegate {
                active.Checked=mode.SelectedIndex==1;
                for(int i=0;i<buttons.Length;i++)SettingsSelect(buttons[i],modelIds[i]==selected);
                check.Enabled=selected=="vieneu"||selected=="chatterbox";check.Checked=clone;
                pathRow.Parent.Visible=check.Enabled&&clone;
                if(edit.Text!=reference)edit.Text=reference;
                codes=selected=="kokoro"?new[]{"en","zh"}:selected=="vieneu"?new[]{"vi","en"}:
                    selected=="chatterbox"?TtsChatterboxIds.Where(code=>code!="ar"&&code!="tr").ToArray():new[]{"vi"};
                if(!codes.Contains(locale))locale=codes[0];
                language.Items.Clear();language.Items.AddRange(codes.Select(code=>code=="vi"?"Tiếng Việt":code=="en"?"Tiếng Anh":
                    code=="zh"?"Tiếng Trung":TtsChatterboxLabels[Array.IndexOf(TtsChatterboxIds,code)]).ToArray());
                language.SelectedIndex=Array.IndexOf(codes,locale);
                entries=selected=="vieneu"?VieNeuDubbingVoices(locale):selected=="chatterbox"?
                    new[]{VoiceChoice(locale,"Giọng gốc Chatterbox")}:TtsChoices(selected,windows)
                        .Where(item=>selected!="kokoro"||(locale=="zh")== (ReviewVoiceLocale(item)=="zh")).ToArray();
                if(entries.Length==0)entries=new[]{VoiceChoice("","Giọng mặc định")};
                speaker.Items.Clear();speaker.Items.AddRange(entries.Select(item=>item.Value).ToArray());
                speaker.SelectedIndex=Math.Max(0,Array.FindIndex(entries,item=>item.Key==voice));
                voice=entries[speaker.SelectedIndex].Key;
            });
            language.SelectedIndexChanged+=delegate{if(!syncing&&language.SelectedIndex>=0){locale=codes[language.SelectedIndex];changed();}};
            speaker.SelectedIndexChanged+=delegate{if(!syncing&&speaker.SelectedIndex>=0){voice=entries[speaker.SelectedIndex].Key;changed();}};
            check.CheckedChanged+=delegate{if(!syncing){clone=check.Checked;changed();}};
            edit.TextChanged+=delegate{if(!syncing){reference=edit.Text;foreach(var update in syncs.Where((_,i)=>i!=(host==local?0:1))) {
                syncing=true;update();syncing=false;
            }refresh();}};
        }
        mode.SelectedIndexChanged+=delegate{sync();};
        sync();
        bind(ReviewSettingsPage,"review-local-engine",()=>selected,()=>{selected="vieneu";changed();});
        bind(ReviewSettingsPage,"review-local-language",()=>locale,()=>{locale="vi";changed();});
        bind(ReviewSettingsPage,"review-local-voice",()=>voice,()=>{voice="";changed();});
        bind(ReviewSettingsPage,"review-reference-enabled",()=>clone?"1":"0",()=>{clone=false;changed();});
        bind(ReviewSettingsPage,"review-reference",()=>reference.Trim(),()=>{reference="";changed();});
        return ()=>new[]{selected,locale,voice};
    }

    sealed class ReviewContextEntry {
        public string id {get;set;}
        public string name {get;set;}
        public string description {get;set;}
        public string notes {get;set;}
    }

    void BuildReviewContext(TableLayoutPanel host,Form owner,Action<int,string,Func<string>,Action> bind,
        Func<int,TableLayoutPanel,string,string,string[],string[],ComboBox> choice,Action refresh) {
        var json=new JavaScriptSerializer();
        var path=Path.Combine(SpeechProcess.ProjectRoot,"editor","review_context_catalog.json");
        var catalog=File.Exists(path)?json.Deserialize<ReviewContextEntry[]>(File.ReadAllText(path)):new[]{
            new ReviewContextEntry{id="chinese_movie_story",name="Review phim Trung Quốc · Kể chuyện tổng hợp",
                description="Kể theo hành động, nguyên nhân và hệ quả.",notes="Kể lại diễn biến có căn cứ từ nguồn."}};
        var names=catalog.OrderBy(entry=>entry.id=="chinese_movie_story"?0:1).ToArray();
        Dictionary<string,ReviewContextEntry> profiles;
        try{profiles=json.Deserialize<Dictionary<string,ReviewContextEntry>>(ReadPreference("review-context-profiles"));}
        catch(ArgumentException){profiles=null;}
        catch(InvalidOperationException){profiles=null;}
        profiles=profiles??new Dictionary<string,ReviewContextEntry>();
        var group=SettingsGroup(host,"THỂ LOẠI, PHONG CÁCH VÀ NGỮ CẢNH");
        var actions=SettingsLine();actions.BackColor=group.BackColor;actions.WrapContents=true;
        var create=SettingsButton("Tạo hồ sơ…",120);create.LineIcon="add";
        var choose=SettingsButton("Hồ sơ ngữ cảnh…",155);choose.LineIcon="list";
        var sample=SettingsButton("Dùng ngữ cảnh mẫu",151);
        actions.Controls.AddRange(new Control[]{create,choose,sample});SettingsAdd(group,actions);
        var category=SettingsCombo("Thể loại",catalog.Select(item=>item.name).ToArray());
        category.ItemHeight=32;
        category.SelectedIndex=Math.Max(0,Array.FindIndex(catalog,item=>item.id==
            (catalog.Any(entry=>entry.id==ReadPreference("review-style"))?ReadPreference("review-style"):names[0].id)));
        SettingsRow(group,"Thể loại",category,83);
        var tone=SettingsCombo("Phong cách","Theo hồ sơ ngữ cảnh");tone.ItemHeight=32;
        SettingsRow(group,"Phong cách",tone,83);
        var description=SettingsText(catalog[category.SelectedIndex].description,9,false,true);
        description.MaximumSize=new Size(680,0);SettingsAdd(group,description);
        var selectedName=SettingsText("",9,false,true);selectedName.Visible=false;SettingsAdd(group,selectedName);
        string initial=ReadPreference("review-context");
        var notes=(SettingsTextBox)SettingsInput("Ngữ cảnh viết review",File.Exists(Preference("review-context"))?
            initial:catalog[category.SelectedIndex].notes,true);
        notes.Hint="Nhập ngữ cảnh review hoặc chọn hồ sơ theo thể loại…";
        notes.MaxLength=16000;notes.ScrollBars=ScrollBars.Vertical;
        SettingsAdd(group,new SettingsEditSurface(notes){Height=240,MinimumSize=new Size(0,165)});
        bind(ReviewSettingsPage,"review-style",()=>catalog[category.SelectedIndex].id,
            ()=>category.SelectedIndex=Array.IndexOf(catalog,names[0]));
        bind(ReviewSettingsPage,"review-context",()=>notes.Text.Trim(),()=>notes.Text=names[0].notes);
        bind(ReviewSettingsPage,"review-context-profiles",()=>json.Serialize(profiles),()=>{});
        category.SelectedIndexChanged+=delegate {
            var entry=catalog[category.SelectedIndex];description.Text=entry.description;
            if(catalog.Any(item=>item.notes==notes.Text))notes.Text=entry.notes;
            selectedName.Visible=false;refresh();
        };
        notes.TextChanged+=delegate{refresh();};
        sample.Click+=delegate{notes.Text=catalog[category.SelectedIndex].notes;selectedName.Visible=false;};
        Action<bool> openProfiles=creating=>{
            var picked=EditReviewProfiles(owner,catalog,profiles,category.SelectedIndex,notes.Text,creating,refresh);
            if(picked==null)return;
            category.SelectedIndex=Math.Max(0,Array.FindIndex(catalog,item=>item.id==picked.id));
            notes.Text=picked.notes;
            selectedName.Text="Hồ sơ · "+picked.name;
            selectedName.Visible=profiles.ContainsKey(picked.name);
            refresh();
        };
        create.Click+=delegate{openProfiles(true);};
        choose.Click+=delegate{openProfiles(false);};
    }

    ReviewContextEntry EditReviewProfiles(Form owner,ReviewContextEntry[] catalog,Dictionary<string,ReviewContextEntry> profiles,
        int initial,string notes,bool creating,Action refresh) {
        using(var dialog=StudioDialog("Hồ sơ ngữ cảnh review",790,540)) {
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,Padding=new Padding(12),BackColor=SettingsSurface};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,60));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,45));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,24));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
            var heading=SettingsText("Hồ sơ ngữ cảnh review",18,true);layout.Controls.Add(heading,0,0);layout.SetColumnSpan(heading,2);
            var left=new TableLayoutPanel{ColumnCount=1,RowCount=2,Dock=DockStyle.Fill,Margin=new Padding(0,0,8,0)};
            left.RowStyles.Add(new RowStyle(SizeType.Absolute,42));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var add=SettingsButton("Tạo hồ sơ");add.LineIcon="add";add.Dock=DockStyle.Fill;
            var list=new ListBox{Dock=DockStyle.Fill,BackColor=SettingsField,ForeColor=Ink,BorderStyle=BorderStyle.None,
                IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=31,AccessibleName="Danh sách hồ sơ"};
            list.DrawItem+=(sender,e)=>{
                if(e.Index<0)return;
                var selected=(e.State&DrawItemState.Selected)!=0;
                using(var brush=new SolidBrush(selected?SettingsSelection:SettingsField))e.Graphics.FillRectangle(brush,e.Bounds);
                var area=Rectangle.Inflate(e.Bounds,-7,0);
                TextRenderer.DrawText(e.Graphics,((ReviewContextEntry)list.Items[e.Index]).name,list.Font,area,Ink,
                    TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
            };
            left.Controls.Add(add,0,0);left.Controls.Add(list,0,1);layout.Controls.Add(left,0,1);
            var right=new TableLayoutPanel{ColumnCount=1,Dock=DockStyle.Fill,Margin=Padding.Empty};
            var name=(SettingsTextBox)SettingsInput("Tên hồ sơ","",false);name.Hint="Nhập tên để lưu hồ sơ riêng";name.MaxLength=90;
            var category=SettingsCombo("Thể loại hồ sơ",catalog.Select(entry=>entry.name).ToArray());
            SettingsRow(right,"Tên hồ sơ",name,68);SettingsRow(right,"Thể loại",category,68);
            SettingsRow(right,"Phong cách",SettingsCombo("Phong cách hồ sơ","Theo hồ sơ ngữ cảnh"),68);
            var edit=(SettingsTextBox)SettingsInput("Nội dung hồ sơ",notes,true);edit.MaxLength=16000;edit.ScrollBars=ScrollBars.Vertical;
            right.RowCount++;
            right.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            right.Controls.Add(new SettingsEditSurface(edit){Dock=DockStyle.Fill},0,3);
            layout.Controls.Add(right,1,1);
            var hint=SettingsText("Bấm Lưu cài đặt trong Thiết lập chung để giữ hồ sơ cho lần sau.",9,false,true);
            layout.Controls.Add(hint,0,2);layout.SetColumnSpan(hint,2);
            var remove=SettingsButton("Xóa hồ sơ",115);remove.LineIcon="trash";layout.Controls.Add(remove,0,3);
            var footer=SettingsLine();footer.FlowDirection=FlowDirection.RightToLeft;footer.Dock=DockStyle.Fill;
            var save=SettingsButton("Lưu và dùng",121,true);save.LineIcon="save";
            var use=SettingsButton("Dùng ngữ cảnh này",155);
            var close=SettingsButton("Hủy",57);close.DialogResult=DialogResult.Cancel;dialog.CancelButton=close;
            footer.Controls.AddRange(new Control[]{save,use,close});layout.Controls.Add(footer,1,3);
            dialog.Controls.Add(layout);
            ReviewContextEntry result=null;
            Action update=delegate{
                save.Enabled=name.Text.Trim().Length>0&&edit.Text.Trim().Length>0;
                use.Enabled=edit.Text.Trim().Length>0;
                var selected=list.SelectedItem as ReviewContextEntry;
                remove.Enabled=selected!=null&&profiles.ContainsKey(selected.name)&&profiles[selected.name]==selected;
            };
            Action reload=delegate{
                list.Items.Clear();list.Items.AddRange(catalog.Concat(profiles.Values.OrderBy(item=>item.name)).Cast<object>().ToArray());
            };
            list.SelectedIndexChanged+=delegate {
                var entry=list.SelectedItem as ReviewContextEntry;
                if(entry!=null){
                    category.SelectedIndex=Math.Max(0,Array.FindIndex(catalog,item=>item.id==entry.id));
                    edit.Text=entry.notes;name.Text=profiles.ContainsKey(entry.name)?entry.name:"";
                }
                update();
            };
            add.Click+=delegate{list.ClearSelected();name.Clear();name.Focus();};
            name.TextChanged+=delegate{update();};edit.TextChanged+=delegate{update();};
            Action<bool> useEntry=keep=>{
                string title=name.Text.Trim();
                var style=catalog[category.SelectedIndex];
                if(keep&&profiles.ContainsKey(title)&&MessageBox.Show(dialog,"Ghi đè hồ sơ này?","Hồ sơ ngữ cảnh",
                    MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                result=new ReviewContextEntry{id=style.id,name=title.Length>0?title:style.name,notes=edit.Text.Trim()};
                if(keep){profiles[title]=result;refresh();}
                dialog.DialogResult=DialogResult.OK;
            };
            use.Click+=delegate{useEntry(false);};save.Click+=delegate{useEntry(true);};
            remove.Click+=delegate{
                var selected=(ReviewContextEntry)list.SelectedItem;
                if(MessageBox.Show(dialog,"Xóa hồ sơ “"+selected.name+"”?","Hồ sơ ngữ cảnh",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                profiles.Remove(selected.name);reload();name.Clear();update();refresh();
            };
            reload();list.SelectedIndex=initial;
            edit.Text=notes;update();
            if(creating){list.ClearSelected();dialog.ActiveControl=name;}
            dialog.ShowDialog(owner);
            return result;
        }
    }
}
