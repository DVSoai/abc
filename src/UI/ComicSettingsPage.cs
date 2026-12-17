using System;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

partial class StudioClone {
    Action BuildComicSettings(TableLayoutPanel root,Action<int,string,Func<string>,Action> bind,
        Func<int,TableLayoutPanel,string,string,string[],string[],ComboBox> choice,
        Func<AssistantSource,bool> configured,Action refresh,Action openResources) {
        const int page=2;
        var saved=new ComicSettings();
        var viewport=(Panel)root.Parent;
        Action<TableLayoutPanel,string> help=(group,message)=>{
            var note=SettingsText(message,9,false,true);
            Action wrap=()=>note.MaximumSize=new System.Drawing.Size(
                Math.Max(220,viewport.ClientSize.Width-viewport.Padding.Horizontal-group.Padding.Horizontal-24),0);
            wrap();viewport.ClientSizeChanged+=delegate{wrap();};
            SettingsAdd(group,note);
        };
        var sources=SettingsGroup(root,"NGUỒN DỊCH TRUYỆN");
        var mode=choice(page,sources,"Chế độ chuyển ngữ","comic-ai-mode",
            new[]{"Trực tuyến","Cục bộ"},new[]{"online","local"});
        mode.ItemHeight=32;
        ((TableLayoutPanel)mode.Parent).ColumnStyles[0].Width=128;
        var online=AssistantSource.Options.Where(source=>!source.Local)
            .Select(source=>new[]{source.Id,source.Name}).Concat(new[]{new[]{AiTranslationRouting.GoogleId,AiTranslationRouting.GoogleName}});
        var local=new[]{new[]{"m2m100","M2M100"}}.Concat(AssistantSource.Options.Where(source=>source.Local)
            .Select(source=>new[]{source.Id,source.Name}));
        string[] keys={"comic-online-source","comic-local-source"};
        var savedProvider=keys.Select(key=>ReadPreference(key)).ToArray();
        var provider=SettingsCombo("Nguồn ưu tiên");
        provider.ItemHeight=32;
        SettingsRow(sources,"Nguồn ưu tiên",provider,128);
        string[] ids=new string[0];
        bool[] available=new bool[0];
        bool rebuilding=false;
        Action sync=delegate {
            rebuilding=true;
            var options=(mode.SelectedIndex==1?local:online).ToArray();
            ids=new[]{AiTranslationRouting.SharedId}.Concat(options.Select(value=>value[0])).ToArray();
            available=ids.Select(id=>id==AiTranslationRouting.SharedId||id=="m2m100"||
                (id==AiTranslationRouting.GoogleId?AiTranslationRouting.GoogleConfigured:
                    AssistantSource.Options.Any(source=>source.Id==id&&configured(source)))).ToArray();
            provider.BeginUpdate();
            provider.Items.Clear();
            provider.Items.Add(AiTranslationRouting.SharedName);
            for(int i=0;i<options.Length;i++)
                provider.Items.Add(options[i][1]+(available[i+1]?"":" · Chưa cấu hình"));
            int index=Array.IndexOf(ids,savedProvider[mode.SelectedIndex]);
            provider.SelectedIndex=index>0&&available[index]?index:0;
            provider.EndUpdate();
            rebuilding=false;
        };
        mode.SelectedIndexChanged+=delegate{sync();refresh();};sync();
        provider.SelectedIndexChanged+=delegate {
            if(rebuilding||provider.SelectedIndex<0)return;
            if(!available[provider.SelectedIndex]){sync();return;}
            savedProvider[mode.SelectedIndex]=ids[provider.SelectedIndex];refresh();
        };
        for(int i=0;i<keys.Length;i++) {
            int index=i;
            bind(page,keys[i],()=>savedProvider[index],()=>{savedProvider[index]="";sync();});
        }
        help(sources,"Trực tuyến dùng nguồn Web/API trong Cấu hình AI. Cục bộ dùng M2M100 hoặc LM Studio/Ollama. Nguồn dịch nhận văn bản OCR và ngữ cảnh. Nhận dạng chữ và phục hồi nền chạy trên máy.");

        var layout=SettingsGroup(root,"DỰNG TRANG VÀ CHẤT LƯỢNG");
        var readingOrder=choice(page,layout,"Thứ tự khung thoại","comic-reading-order",
            new[]{"Phải sang trái · Manga","Trái sang phải · Truyện màu / Webtoon"},new[]{"rtl","ltr"});
        readingOrder.ItemHeight=32;
        ((TableLayoutPanel)readingOrder.Parent).ColumnStyles[0].Width=150;
        Action<string,string,int,int,int,int,int> size=(label,key,minimum,maximum,step,value,initial)=>{
            var input=new SettingsNumber(label,minimum,maximum,step,value,"",minimum==0?"Tự vừa khung thoại":"");
            SettingsRow(layout,label,input,150);
            bind(page,key,()=>input.Value.ToString(CultureInfo.InvariantCulture),()=>input.Value=initial);
            input.ValueChanged+=delegate{refresh();};
        };
        size("Kích thước nhận dạng","comic-detection-size",512,2560,256,saved.DetectionSize,ComicSettings.DefaultDetection);
        size("Kích thước phục hồi nền","comic-inpainting-size",512,2048,256,saved.InpaintingSize,ComicSettings.DefaultInpainting);
        size("Cỡ chữ xuất ban đầu","comic-font-size",0,100,1,saved.FontSize,0);
        help(layout,"Bộ xử lý chạy CPU trong tiến trình riêng. Khi thiếu model truyện, tác vụ sẽ mở Trung tâm tài nguyên. Ảnh gốc, nền sạch và lớp chữ được giữ riêng trong dự án.");

        var context=SettingsGroup(root,"NGỮ CẢNH VÀ THUẬT NGỮ");
        var notes=(SettingsTextBox)SettingsInput("Ngữ cảnh và thuật ngữ",saved.Context,true);
        notes.MaxLength=ComicSettings.MaxContext;
        notes.Hint="Tên nhân vật, cách xưng hô, thuật ngữ và bối cảnh cần giữ nhất quán…";
        var surface=new SettingsEditSurface(notes){Height=122,MinimumSize=new System.Drawing.Size(0,122)};
        SettingsAdd(context,surface);
        bind(page,"comic-context-notes",()=>notes.Text.Trim(),()=>notes.Clear());
        notes.TextChanged+=delegate{refresh();};
        var resources=SettingsButton("Mở tài nguyên dịch truyện",206);resources.LineIcon="download";
        resources.Click+=delegate{openResources();};
        var actions=SettingsLine();actions.BackColor=context.BackColor;
        actions.Controls.Add(resources);SettingsAdd(context,actions);
        return sync;
    }
}
