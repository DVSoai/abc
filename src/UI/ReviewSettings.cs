using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class StudioClone {
    static void SettingsSelect(WorkspaceButton button,bool active) {
        button.BackColor=active?SettingsSelection:SettingsField;
        button.FlatAppearance.BorderColor=active?Color.FromArgb(99,131,182):SettingsBorder;
        button.Invalidate();
    }

    static void SettingsTabs(TableLayoutPanel host,string[] labels,int[] widths,TableLayoutPanel[] views,int initial,bool outlined=false) {
        var row=SettingsLine();
        if(outlined){row.WrapContents=true;row.Margin=new Padding(0,0,0,5);}
        SettingsAdd(host,row);
        var buttons=labels.Select((label,index)=>SettingsButton(label,widths[index])).ToArray();
        if(outlined)foreach(var button in buttons){button.CleanOutline=false;button.FlatAppearance.BorderSize=1;}
        var container=SettingsStack();SettingsAdd(host,container);
        Action<int> select=index=>{
            container.SuspendLayout();container.Controls.Clear();container.RowStyles.Clear();container.RowCount=0;
            SettingsAdd(container,views[index]);container.ResumeLayout(true);
            for(int i=0;i<buttons.Length;i++)SettingsSelect(buttons[i],i==index);
        };
        for(int i=0;i<buttons.Length;i++) {
            int index=i;buttons[i].Click+=delegate{select(index);};row.Controls.Add(buttons[i]);
        }
        host.Disposed+=delegate{foreach(var view in views)if(view.Parent==null && !view.IsDisposed)view.Dispose();};
        select(initial);
    }

    void BuildReviewSettings(TableLayoutPanel root,string[] windows,Form owner,
        Action<int,string,Func<string>,Action> bind,
        Func<int,TableLayoutPanel,string,string,string[],string[],ComboBox> choice,Action refresh,Action<string> report,
        Func<AssistantSource,bool> configured,SettingsNumber[] webCapacity,Action<CheckBox,TextBox> shareCapCut) {
        const int page=ReviewSettingsPage;
        var local=SettingsStack();var online=SettingsStack();var pacing=SettingsStack();var genre=SettingsStack();
        var writer=SettingsStack();var voices=SettingsStack();
        var web=SettingsStack();
        string savedEngine=ReadPreference("review-voice-engine");
        bool hasLocalVoice=TtsModelIds.Contains(savedEngine);
        SettingsTabs(root,new[]{"Cục bộ","Trực tuyến","Nhịp review","Luồng dịch Web","Thể loại & ngữ cảnh"},new[]{78,96,105,130,143},
            new[]{local,online,pacing,web,genre},hasLocalVoice?0:1,true);
        SettingsTabs(online,new[]{"Viết lời dẫn","Giọng đọc"},new[]{101,94},new[]{writer,voices},0,true);
        var writing=SettingsGroup(writer,"AI VIẾT LỜI DẪN");
        BuildReviewWriter(writing,bind,configured,refresh);
        BuildReviewPacing(pacing,web,webCapacity,bind,refresh);
        BuildReviewContext(genre,owner,bind,choice,refresh);

        var sourceMode=SettingsCombo("Nguồn giọng đọc","Trực tuyến","Cục bộ");
        sourceMode.ItemHeight=32;
        SettingsRow(voices,"Nguồn giọng đọc",sourceMode);
        SettingsAdd(voices,SettingsText("Nguồn giọng độc lập với nguồn viết lời dẫn.",9,false,true));
        var providers=SettingsGroup(voices,"GIỌNG ĐỌC REVIEW");
        var active=new RadioButton{Text="Dùng giọng đọc trực tuyến",Checked=true,AutoCheck=false,AutoSize=true,ForeColor=Ink,Margin=new Padding(0,8,0,10)};
        SettingsAdd(providers,active);
        var providerGrid=new TableLayoutPanel{ColumnCount=2,RowCount=2,AutoSize=true,Margin=new Padding(0,0,0,10),BackColor=providers.BackColor};
        providerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));providerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        string[] providerIds={"capcut","edge","google"};
        string[] providerLabels={"CapCut TTS","Microsoft Edge TTS","Google TTS"};
        var tiles=providerLabels.Select(label=>SettingsButton(label)).ToArray();
        for(int i=0;i<tiles.Length;i++) {
            tiles[i].LineIcon="wave";tiles[i].TextAlign=ContentAlignment.MiddleLeft;
            tiles[i].Dock=DockStyle.Fill;tiles[i].Margin=new Padding(0,2,7,4);
            providerGrid.Controls.Add(tiles[i],i%2,i/2);
        }
        SettingsAdd(providers,providerGrid);
        var language=SettingsCombo("Ngôn ngữ lời dẫn","Tiếng Việt");language.ItemHeight=32;
        SettingsRow(providers,"Ngôn ngữ lời dẫn",language);
        var speaker=SettingsCombo("Giọng mặc định");SettingsRow(providers,"Giọng mặc định",speaker);
        speaker.ItemHeight=32;

        var capcut=SettingsGroup(voices,"KẾT NỐI CAPCUT TTS");
        var useService=new SettingsCheck{Text="Dùng URL dịch vụ riêng",AutoSize=true,Height=28,ForeColor=Ink,BackColor=capcut.BackColor,Margin=new Padding(0,5,0,7)};
        var capcutHint=SettingsText("Tạo giọng trực tiếp cần kết nối được cấp quyền cho ứng dụng.",9,false,true);
        SettingsAdd(capcut,capcutHint);
        SettingsAdd(capcut,useService);
        var serviceRow=new TableLayoutPanel{ColumnCount=2,RowCount=1,AutoSize=true,Margin=Padding.Empty,BackColor=capcut.BackColor};
        serviceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));serviceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));
        var service=SettingsInput("URL dịch vụ",ReadPreference("review-capcut-url"),false);
        var load=SettingsButton("Tải danh sách giọng",146);load.Margin=new Padding(6,0,0,0);
        var serviceEdit=new SettingsEditSurface(service){Dock=DockStyle.Fill,Margin=Padding.Empty};
        serviceRow.Controls.Add(serviceEdit,0,0);serviceRow.Controls.Add(load,1,0);SettingsRow(capcut,"URL dịch vụ",serviceRow,85);
        var localMirror=SettingsStack();SettingsAdd(voices,localMirror);
        string existing=ReadPreference("review-voice-engine");
        string savedOnline=ReadPreference("review-online-engine");
        string provider=existing=="edge"||existing=="google"?existing:providerIds.Contains(savedOnline)?savedOnline:"capcut";
        sourceMode.SelectedIndex=hasLocalVoice?1:0;
        useService.Checked=existing=="capcut"||ReadPreference("review-capcut-private")=="1";
        string previousVoice=ReadPreference("review-voice-id");
        var selections=new Dictionary<string,string>();
        var previousOnline=ReadPreference("review-online-voice");
        if(previousOnline.Length==0&&!hasLocalVoice)previousOnline=previousVoice;
        selections[provider]=previousOnline.Split('\t')[0];
        var localVoice=BuildReviewLocalVoice(local,localMirror,sourceMode,windows,bind,refresh);
        var localeIds=new[]{"vi","en","zh"};
        var localeLabels=new[]{"Tiếng Việt","Tiếng Anh","Tiếng Trung"};
        string onlineLocale=ReadPreference("review-online-language");
        var speakers=new List<KeyValuePair<string,string>>();
        var capcutVoices=new List<KeyValuePair<string,string>>();
        var edgeVoices=new List<KeyValuePair<string,string>>(TtsChoices("edge",windows));
        if(provider=="edge"&&previousOnline.EndsWith("Neural")&&!edgeVoices.Any(item=>item.Key==previousOnline))
            edgeVoices.Add(VoiceChoice(previousOnline,previousOnline));
        var fetchEdge=SettingsButton("Tải thêm giọng Edge",166);fetchEdge.LineIcon="download";
        SettingsAdd(providers,fetchEdge);
        string[] cache=previousOnline.Split(new[]{'\t'},2);
        if(provider=="capcut" && cache.Length==2)capcutVoices.Add(new KeyValuePair<string,string>(cache[0],cache[1]));
        bool manualImport = existing == "capcut-web";
        Func<string> engine=delegate {
            if (sourceMode.SelectedIndex==1) return localVoice()[0];
            if (provider!="capcut") return provider;
            if (useService.Checked) return "capcut";
            return manualImport ? "capcut-web" : "capcut-direct";
        };
        Func<string> chosen=()=>speaker.SelectedIndex<0 || speaker.SelectedIndex>=speakers.Count?"":speakers[speaker.SelectedIndex].Key;
        Func<string> onlineVoice=()=>{
            string key=chosen();
            return provider=="capcut" && useService.Checked && key.Length>0?key+"\t"+speakers[speaker.SelectedIndex].Value:key;
        };
        Func<string> voiceValue=()=>sourceMode.SelectedIndex==1?localVoice()[2]:onlineVoice();
        bool syncing=false;
        Action sync=delegate {
            syncing=true;
            bool onlineActive=sourceMode.SelectedIndex==0;
            providers.Visible=onlineActive;localMirror.Visible=!onlineActive;
            capcut.Visible=onlineActive&&provider=="capcut";fetchEdge.Visible=provider=="edge";
            serviceRow.Parent.Visible=useService.Checked;
            load.Enabled=useService.Checked && service.Text.Trim().Length>0;
            capcutHint.Text=useService.Checked?"Chỉ gửi lời dẫn tới dịch vụ bạn cấu hình.":
                manualImport?"Đang nhập audio thủ công. Chọn lại CapCut TTS để chuyển sang trực tiếp.":
                "Tạo giọng trực tiếp cần kết nối được cấp quyền cho ứng dụng.";
            for(int i=0;i<tiles.Length;i++)SettingsSelect(tiles[i],provider==providerIds[i]);
            var entries=provider=="edge"?edgeVoices.ToArray():provider=="google"?TtsChoices("google",windows):
                useService.Checked?capcutVoices.ToArray():CapCutReferenceVoices;
            var indexes=Enumerable.Range(0,3).Where(index=>entries.Any(item=>ReviewVoiceLocale(item)==localeIds[index])).ToArray();
            if(indexes.Length==0)indexes=new[]{0};
            if(!indexes.Any(index=>localeIds[index]==onlineLocale))onlineLocale=localeIds[indexes[0]];
            language.Items.Clear();language.Items.AddRange(indexes.Select(index=>localeLabels[index]).ToArray());
            language.SelectedIndex=Array.FindIndex(indexes,index=>localeIds[index]==onlineLocale);
            speakers.Clear();speakers.AddRange(entries.Where(item=>ReviewVoiceLocale(item)==onlineLocale));
            if(speakers.Count==0)speakers.Add(VoiceChoice("","Tải danh sách giọng CapCut"));
            string selected;selections.TryGetValue(provider,out selected);
            speaker.BeginUpdate();speaker.Items.Clear();speaker.Items.AddRange(speakers.Select(item=>item.Value).ToArray());
            speaker.SelectedIndex=Math.Max(0,speakers.FindIndex(item=>item.Key==selected));speaker.EndUpdate();
            syncing=false;
        };
        sync();
        bind(page,"review-voice-engine",engine,()=>{provider="capcut";sourceMode.SelectedIndex=0;onlineLocale="vi";sync();});
        bind(page,"review-voice-id",voiceValue,()=>{selections.Clear();sync();});
        bind(page,"review-online-engine",()=>provider,()=>{provider="capcut";sync();});
        bind(page,"review-online-voice",onlineVoice,()=>{selections.Clear();sync();});
        bind(page,"review-online-language",()=>onlineLocale,()=>{onlineLocale="vi";sync();});
        bind(page,"review-capcut-private",()=>useService.Checked?"1":"0",()=>{});
        bind(page,"review-capcut-url",()=>service.Text.Trim(),()=>{});
        shareCapCut(useService,service);
        Action update=delegate{sync();refresh();};
        speaker.SelectedIndexChanged+=delegate{if(!syncing){selections[provider]=chosen();refresh();}};
        language.SelectedIndexChanged+=delegate{if(!syncing&&language.SelectedIndex>=0){onlineLocale=localeIds[Array.IndexOf(localeLabels,language.Text)];update();}};
        sourceMode.SelectedIndexChanged+=delegate{update();};useService.CheckedChanged+=delegate{manualImport=false;update();};
        service.TextChanged+=delegate{capcutVoices.Clear();if(useService.Checked)selections.Remove("capcut");update();};
        for(int i=0;i<tiles.Length;i++) {
            int index=i;
            tiles[i].Click+=delegate{provider=providerIds[index];if(provider=="capcut")manualImport=false;update();};
        }
        load.Click+=async delegate {
            try {
                Uri url=CapCutServiceUri(service.Text.Trim());
                load.Enabled=false;report("Đang tải danh sách giọng CapCut…");
                var entries=await Task.Run(()=>FetchCapCutVoices(url,true));
                if(owner.IsDisposed || CapCutServiceUri(service.Text.Trim())!=url || engine()!="capcut")return;
                capcutVoices.Clear();capcutVoices.AddRange(entries);update();
                report("Đã tải "+entries.Length+" giọng CapCut tiếng Việt.");
            } catch(Exception error){if(!owner.IsDisposed)report(error.Message);}
            finally{if(!owner.IsDisposed)load.Enabled=useService.Checked && service.Text.Trim().Length>0;}
        };
        fetchEdge.Click+=async delegate {
            fetchEdge.Enabled=false;
            try {var entries=await Task.Run(()=>FetchEdgeTtsVoices());if(!owner.IsDisposed){edgeVoices.Clear();edgeVoices.AddRange(entries);update();report("Đã tải danh sách giọng Edge.");}}
            catch(Exception error){if(!owner.IsDisposed)report(error.Message);}
            finally{if(!owner.IsDisposed)fetchEdge.Enabled=true;}
        };
    }

    static string ReviewVoiceLocale(KeyValuePair<string,string> voice) {
        var hint=(voice.Key+" "+voice.Value).ToLowerInvariant();
        if(voice.Key=="zh-CN"||hint.Contains("zh-")||hint.Contains("tiếng trung"))return "zh";
        if(voice.Key=="en"||hint.Contains("en-")||hint.Contains("tiếng anh"))return "en";
        return "vi";
    }

    KeyValuePair<string,string>[] FetchCapCutVoices(Uri url,bool ttsCatalog=false) {
        var voices=FetchCapCutVoiceRecords(url,ttsCatalog);
        if(!ttsCatalog)return voices.Select(item=>VoiceChoice(item["id"],item["name"])).ToArray();
        return voices.Select(item=>VoiceChoice(item["id"],item["name"]+" · "+item["language"]))
            .OrderBy(item=>CapCutVoiceOrder(item.Value)).ThenBy(item=>item.Value,StringComparer.OrdinalIgnoreCase)
            .GroupBy(item=>item.Key,StringComparer.Ordinal).Select(group=>group.First()).ToArray();
    }

    Dictionary<string,string>[] FetchCapCutVoiceRecords(Uri url,bool ttsCatalog) {
        string helper=Path.Combine(ProjectFolder,"editor","review_providers.py");
        string python=Path.Combine(ProjectFolder,".venv","Scripts","python.exe");
        if(!File.Exists(python))python="python.exe";
        var start=new ProcessStartInfo(python,"-B -X utf8 \""+helper+"\" \""+url.AbsoluteUri+"\""+(ttsCatalog?" --tts-catalog":"")){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardErrorEncoding=Encoding.UTF8,StandardOutputEncoding=Encoding.UTF8};
        using(var process=Process.Start(start)) {
            process.StandardInput.Close();
            var error=process.StandardError.ReadToEndAsync();string output=process.StandardOutput.ReadToEnd();process.WaitForExit();
            if(process.ExitCode!=0)throw new IOException(error.GetAwaiter().GetResult().Trim());
            return new JavaScriptSerializer().Deserialize<Dictionary<string,string>[]>(output);
        }
    }
}
