using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class StudioClone {
    sealed class VieNeuVoiceMetadata {
        public sealed class StyleOption {
            public string id {get;set;}
            public string label {get;set;}
        }
        public StyleOption[] styles {get;set;}
        public string[][] presets {get;set;}
    }

    static KeyValuePair<string,string>[] VieNeuDubbingVoices(string locale) {
        var defaults=new[]{VoiceChoice("","Giọng mặc định của VieNeu")};
        if(locale!="vi")return defaults.Concat(new[]{VoiceChoice("__vieneu_preset__:Adam","Adam")}).ToArray();
        var path=Path.Combine(SpeechProcess.ProjectRoot,"editor","vieneu_voice_catalog.json");
        if(!File.Exists(path))return defaults;
        var metadata=new JavaScriptSerializer().Deserialize<VieNeuVoiceMetadata>(File.ReadAllText(path));
        return defaults.Concat(metadata.styles.Select(item=>VoiceChoice("__vieneu_style__:"+item.id,item.label)))
            .Concat(metadata.presets.Select(item=>VoiceChoice("__vieneu_preset__:"+item[0],item[0]+" · "+item[1]))).ToArray();
    }

    DubbingVoiceSelection BuildDubbingVoiceSettings(TableLayoutPanel localPage,TableLayoutPanel onlinePage,string[] windows,
        Action<int,string,Func<string>,Action> bind,Action refresh,Action<CheckBox,TextBox> shareCapCut) {
        const int page=1;
        var local=SettingsGroup(localPage,"LỒNG TIẾNG");
        var selection=new DubbingVoiceSelection();
        var useLocal=new SettingsCheck{Text="Dùng giọng đọc cục bộ",Height=30,ForeColor=Ink};
        SettingsAdd(local,useLocal);
        SettingsAdd(local,SettingsText("Tạo giọng trên máy. Nguồn AI dịch được chọn độc lập ở Dịch thuật.",9,false,true));
        string[] ids={"vieneu","chatterbox","piper","kokoro"};
        string engine=ReadPreference("voiceover-engine");
        int selected=Math.Max(0,Array.IndexOf(ids,ids.Contains(engine)?engine:ReadPreference("voiceover-local-engine")));
        useLocal.Checked=ids.Contains(engine);

        var tileGrid=new TableLayoutPanel{ColumnCount=2,AutoSize=true,Margin=Padding.Empty,BackColor=local.BackColor};
        tileGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));tileGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        var tiles=ids.Select((id,i)=>SettingsButton(TtsModelLabels[i])).ToArray();
        for(int i=0;i<tiles.Length;i++) {
            tiles[i].Dock=DockStyle.Fill;tiles[i].TextAlign=System.Drawing.ContentAlignment.MiddleLeft;
            tiles[i].LineIcon="wave";tiles[i].Margin=new Padding(0,1,6,5);
            tileGrid.Controls.Add(tiles[i],i%2,i/2);
        }
        SettingsAdd(local,tileGrid);
        var clone=new SettingsCheck{Text="Dùng giọng clone · tùy chọn",Height=29,ForeColor=Ink,
            Checked=ReadPreference("voiceover-reference-enabled")=="1"};
        SettingsAdd(local,clone);
        var language=SettingsCombo("Ngôn ngữ lồng tiếng");var voice=SettingsCombo("Giọng mặc định");
        SettingsRow(local,"Ngôn ngữ lồng tiếng",language,142);SettingsRow(local,"Giọng mặc định",voice,142);
        var reference=SettingsInput("Tệp giọng mẫu",ReadPreference("voiceover-reference"),false);
        var sourceRow=new TableLayoutPanel{ColumnCount=2,AutoSize=true,Margin=Padding.Empty,BackColor=local.BackColor};
        sourceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));sourceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,132));
        sourceRow.Controls.Add(new SettingsEditSurface(reference){Dock=DockStyle.Fill},0,0);
        var browse=SettingsButton("Chọn tệp mẫu",126);browse.LineIcon="folder";
        browse.Click+=delegate {
            using(var dialog=new OpenFileDialog{Filter="Âm thanh|*.wav;*.mp3;*.flac;*.ogg;*.m4a"}) {
                if(dialog.ShowDialog(local.FindForm())==DialogResult.OK)reference.Text=dialog.FileName;
            }
        };
        sourceRow.Controls.Add(browse,1,0);SettingsRow(local,"Tệp giọng mẫu",sourceRow,142);
        var languageMemory=new Dictionary<string,string>{{ids[selected],ReadPreference("voiceover-local-language")}};
        var voiceMemory=new Dictionary<string,string>{{ids[selected],ReadPreference("voiceover-local-voice")}};
        string[] languages=new string[0],voiceIds=new string[0];
        KeyValuePair<string,string>[] localEntries=new KeyValuePair<string,string>[0];
        bool syncing=false;
        Action updateVoices=delegate {
            bool wasSyncing=syncing;syncing=true;
            string id=ids[selected],remembered;
            voiceMemory.TryGetValue(id,out remembered);
            string locale=languages[Math.Max(0,language.SelectedIndex)];
            var options=id=="chatterbox"?new[]{VoiceChoice("","Giọng gốc Chatterbox")}:
                TtsChoices(id,windows).Where(entry=>id!="kokoro"||(locale=="zh")== (entry.Key.StartsWith("z",StringComparison.Ordinal)||
                    new[]{"3","5","14","58","74","102"}.Contains(entry.Key))).ToArray();
            if(id=="vieneu") {
                options=VieNeuDubbingVoices(locale);
                if(!string.IsNullOrEmpty(remembered)&&!remembered.StartsWith("__vieneu_",StringComparison.Ordinal)&&
                    options.Any(item=>item.Key=="__vieneu_preset__:"+remembered))remembered="__vieneu_preset__:"+remembered;
            }
            voiceIds=options.Select(entry=>entry.Key).ToArray();
            localEntries=options;
            voice.Items.Clear();voice.Items.AddRange(options.Select(entry=>entry.Value).ToArray());
            voice.SelectedIndex=Math.Max(0,Array.IndexOf(voiceIds,remembered));
            syncing=wasSyncing;
        };
        Action syncReference=delegate {
            clone.Enabled=ids[selected]=="vieneu"||ids[selected]=="chatterbox";
            sourceRow.Parent.Visible=clone.Enabled&&clone.Checked;
        };
        Action sync=delegate {
            syncing=true;
            string id=ids[selected],locale;
            languageMemory.TryGetValue(id,out locale);
            languages=id=="chatterbox"?TtsChatterboxIds.Where(code=>code!="ar"&&code!="tr").ToArray():
                id=="kokoro"?new[]{"en","zh"}:id=="vieneu"?new[]{"vi","en"}:new[]{"vi"};
            string[] labels=languages.Select(code=>code=="vi"?"Tiếng Việt":code=="en"?"Tiếng Anh":code=="zh"?"Tiếng Trung":
                TtsChatterboxLabels[Array.IndexOf(TtsChatterboxIds,code)]).ToArray();
            language.Items.Clear();language.Items.AddRange(labels);
            language.SelectedIndex=Math.Max(0,Array.IndexOf(languages,locale));
            updateVoices();syncReference();
            for(int i=0;i<tiles.Length;i++)SettingsSelect(tiles[i],i==selected);
            syncing=false;
        };
        for(int i=0;i<tiles.Length;i++){
            int index=i;tiles[i].Click+=delegate{selected=index;sync();refresh();};
        }
        language.SelectedIndexChanged+=delegate{
            if(syncing)return;languageMemory[ids[selected]]=languages[language.SelectedIndex];updateVoices();refresh();
        };
        voice.SelectedIndexChanged+=delegate{if(!syncing){voiceMemory[ids[selected]]=voiceIds[voice.SelectedIndex];refresh();}};
        clone.CheckedChanged+=delegate{syncReference();refresh();};
        useLocal.CheckedChanged+=delegate{refresh();};reference.TextChanged+=delegate{refresh();};
        sync();
        var source=SettingsCombo("Nguồn giọng đọc","Trực tuyến","Cục bộ");
        SettingsRow(onlinePage,"Nguồn giọng đọc",source,142);
        SettingsAdd(onlinePage,SettingsText("Nguồn giọng đọc độc lập với nguồn AI dịch lời thoại.",9,false,true));
        var online=SettingsGroup(onlinePage,"GIỌNG LỒNG TIẾNG TRỰC TUYẾN");
        var mirroredLocal=SettingsGroup(onlinePage,"GIỌNG LỒNG TIẾNG CỤC BỘ");
        var mirroredModel=SettingsCombo("Model cục bộ",TtsModelLabels.Take(ids.Length).ToArray());
        var mirroredLanguage=SettingsCombo("Ngôn ngữ giọng đọc cục bộ");
        var mirroredVoice=SettingsCombo("Giọng cục bộ mặc định");
        SettingsRow(mirroredLocal,"Model cục bộ",mirroredModel,142);
        SettingsRow(mirroredLocal,"Ngôn ngữ giọng đọc",mirroredLanguage,142);
        SettingsRow(mirroredLocal,"Giọng mặc định",mirroredVoice,142);
        var resources=SettingsButton("Mở Tài nguyên",142);
        resources.LineIcon="download";
        resources.Click+=delegate{ShowResourceStudio(onlinePage.FindForm());};
        SettingsAdd(mirroredLocal,resources);
        bool mirroring=false;
        Action mirror=delegate {
            mirroring=true;
            source.SelectedIndex=useLocal.Checked?1:0;
            online.Visible=!useLocal.Checked;
            mirroredLocal.Visible=useLocal.Checked;
            mirroredModel.SelectedIndex=selected;
            CopyDubbingCombo(language,mirroredLanguage);
            CopyDubbingCombo(voice,mirroredVoice);
            mirroring=false;
        };
        Action updateLocalCast=delegate {
            if(!useLocal.Checked)return;
            var code=languages[language.SelectedIndex];
            selection.Update(ids[selected],code,"",localEntries.Where(item=>
                item.Key.StartsWith("__vieneu_preset__:",StringComparison.Ordinal)&&item.Value.Contains(" · "))
                .Select(item=>DubbingVoiceRecord(item.Key,item.Value,code,"",item.Value.Split(new[]{" · "},2,StringSplitOptions.None)[1]))
                .ToArray());
        };
        var onlineVoice=BuildOnlineDubbingVoice(online,engine,useLocal,language,()=>languages,()=>syncing,selection,bind,refresh,shareCapCut);
        source.SelectedIndexChanged+=delegate{if(!mirroring)useLocal.Checked=source.SelectedIndex==1;};
        mirroredModel.SelectedIndexChanged+=delegate {
            if(mirroring||mirroredModel.SelectedIndex<0)return;
            selected=mirroredModel.SelectedIndex;sync();mirror();updateLocalCast();refresh();
        };
        mirroredLanguage.SelectedIndexChanged+=delegate {
            if(!mirroring&&mirroredLanguage.SelectedIndex>=0)language.SelectedIndex=mirroredLanguage.SelectedIndex;
        };
        mirroredVoice.SelectedIndexChanged+=delegate {
            if(!mirroring&&mirroredVoice.SelectedIndex>=0)voice.SelectedIndex=mirroredVoice.SelectedIndex;
        };
        language.SelectedIndexChanged+=delegate{if(!syncing){mirror();updateLocalCast();}};
        voice.SelectedIndexChanged+=delegate{if(!syncing)mirror();};
        foreach(var tile in tiles)tile.Click+=delegate{mirror();updateLocalCast();};
        useLocal.CheckedChanged+=delegate{mirror();updateLocalCast();};
        mirror();
        updateLocalCast();
        bind(page,"voiceover-engine",()=>useLocal.Checked?ids[selected]:onlineVoice(),()=>{useLocal.Checked=false;});
        bind(page,"voiceover-local-engine",()=>ids[selected],()=>{selected=0;languageMemory.Clear();voiceMemory.Clear();sync();mirror();updateLocalCast();});
        bind(page,"voiceover-local-language",()=>languages[language.SelectedIndex],()=>language.SelectedIndex=0);
        bind(page,"voiceover-local-voice",()=>voiceIds[voice.SelectedIndex],()=>voice.SelectedIndex=0);
        bind(page,"voiceover-reference-enabled",()=>clone.Checked&&clone.Enabled?"1":"0",()=>clone.Checked=false);
        bind(page,"voiceover-reference",()=>reference.Text.Trim(),()=>reference.Clear());
        return selection;
    }

    static void CopyDubbingCombo(ComboBox source,ComboBox mirror) {
        mirror.BeginUpdate();
        mirror.Items.Clear();
        mirror.Items.AddRange(source.Items.Cast<object>().ToArray());
        mirror.SelectedIndex=source.SelectedIndex;
        mirror.Enabled=source.Enabled;
        mirror.EndUpdate();
    }

    Func<string> BuildOnlineDubbingVoice(TableLayoutPanel group,string savedEngine,SettingsCheck useLocal,
        ComboBox localLanguage,Func<string[]> localLanguages,Func<bool> localRefreshing,DubbingVoiceSelection selection,
        Action<int,string,Func<string>,Action> bind,Action refresh,Action<CheckBox,TextBox> shareCapCut) {
        const int page=1;
        string[] ids={"capcut","edge","google"};
        int selected=Array.IndexOf(ids,savedEngine);
        bool legacyWindows=savedEngine=="windows";
        var enabled=new SettingsCheck{Text="Dùng giọng đọc trực tuyến",Height=30,ForeColor=Ink,
            AutoCheck=false,Checked=!useLocal.Checked};
        if(selected<0)selected=Math.Max(0,Array.IndexOf(ids,ReadPreference("voiceover-online-engine")));
        SettingsAdd(group,enabled);
        var tiles=SettingsLine();tiles.BackColor=group.BackColor;tiles.WrapContents=true;
        var providers=new[]{"CapCut TTS","Microsoft Edge TTS","Google TTS"}
            .Select(label=>SettingsButton(label,161)).ToArray();
        tiles.Controls.AddRange(providers);SettingsAdd(group,tiles);
        var language=SettingsCombo("Ngôn ngữ lồng tiếng trực tuyến","Tiếng Việt","Tiếng Anh","Tiếng Trung");
        string[] codes={"vi","en","zh"};
        language.SelectedIndex=Math.Max(0,Array.IndexOf(codes,ReadPreference("voiceover-online-language")));
        SettingsRow(group,"Ngôn ngữ lồng tiếng",language,142);
        var voice=SettingsCombo("Giọng mặc định trực tuyến");
        SettingsRow(group,"Giọng mặc định",voice,142);
        var capcut=SettingsGroup(group,"KẾT NỐI CAPCUT TTS");
        var custom=new SettingsCheck{Text="Dùng URL dịch vụ riêng",Height=28,ForeColor=Ink,Checked=ReadPreference("voiceover-capcut-private")=="1"};
        var directNotice=SettingsText("",9,false,true);
        SettingsAdd(capcut,directNotice);
        SettingsAdd(capcut,custom);
        var service=SettingsInput("URL dịch vụ CapCut của Lồng tiếng",ReadPreference("voiceover-capcut-url"),false);
        SettingsRow(capcut,"URL dịch vụ",service,135);
        var actions=SettingsLine();actions.BackColor=group.BackColor;
        var loadCapcut=SettingsButton("Tải danh sách giọng",177);loadCapcut.LineIcon="list";
        var loadEdge=SettingsButton("Tải thêm giọng Edge",177);loadEdge.LineIcon="download";
        actions.Controls.AddRange(new Control[]{loadCapcut,loadEdge});SettingsAdd(group,actions);
        var status=SettingsText("",9,false,true);SettingsAdd(group,status);
        Func<string> capcutUrl=()=> {
            if(custom.Checked)return service.Text.Trim();
            string ttsUrl=ReadPreference("tts-capcut-private")=="1"?ReadPreference("tts-capcut-url").Trim():"";
            if(ttsUrl.Length>0)return ttsUrl;
            string configured=(Environment.GetEnvironmentVariable("RINACHI_CAPCUT_TTS_URL")??"").Trim();
            return configured.Length>0?configured:ReadPreference("review-capcut-url").Trim();
        };
        var metadata=new Dictionary<string,Dictionary<string,string>[]>();
        var serializer=new JavaScriptSerializer();
        string savedAddress=ReadPreference("voiceover-capcut-catalog-url");
        foreach(string id in new[]{"capcut","edge"}) {
            if(id=="capcut"&&savedAddress!=capcutUrl().TrimEnd('/'))continue;
            try {
                var data=ReadPreference("voiceover-online-records-"+id);
                if(data.Length>0)metadata[id]=serializer.Deserialize<Dictionary<string,string>[]>(data);
            } catch(ArgumentException){} catch(InvalidOperationException){}
        }
        var saved=ids.ToDictionary(id=>id,id=>ReadPreference("voiceover-online-voice-"+id));
        var catalogs=new Dictionary<string,KeyValuePair<string,string>[]>();
        foreach(string id in ids) {
            try {
                string data=ReadPreference("voiceover-online-catalog-"+id);
                if(data.Length>0&&(id!="capcut"||savedAddress==capcutUrl().TrimEnd('/')))
                    catalogs[id]=serializer.Deserialize<Dictionary<string,string>>(data).ToArray();
            } catch(ArgumentException){}catch(InvalidOperationException){}
        }
        string[] voiceIds=new[]{""};
        bool updating=false,fetching=false;
        Action update=delegate {
            updating=true;
            string id=ids[selected],code=codes[language.SelectedIndex];
            for(int i=0;i<providers.Length;i++)SettingsSelect(providers[i],i==selected);
            capcut.Visible=id=="capcut";service.Parent.Visible=custom.Checked;directNotice.Visible=!custom.Checked;
            directNotice.Text=capcutUrl().Length==0?
                "CapCut TTS cần URL của dịch vụ được cấp quyền để tải giọng và tạo âm thanh trong clone.":
                "Đang dùng URL CapCut TTS cấu hình cho clone.";
            loadCapcut.Visible=id=="capcut"&&custom.Checked;loadEdge.Visible=id=="edge";
            actions.Visible=id=="edge"||id=="capcut"&&custom.Checked;
            status.Visible=id=="edge"||id=="capcut"&&custom.Checked;
            loadCapcut.Enabled=loadEdge.Enabled=!fetching;
            KeyValuePair<string,string>[] entries;
            if(id=="google")entries=TtsChoices("google",new string[0]).Where(item=>item.Key.Split('-')[0]==code).ToArray();
            else {
                if(!catalogs.TryGetValue(id,out entries))entries=id=="edge"?TtsChoices("edge",new string[0]):new KeyValuePair<string,string>[0];
                entries=entries.Where(item=>item.Value.IndexOf(" · "+code+"-",StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            }
            string placeholder=id=="capcut"&&entries.Length==0?
                (capcutUrl().Length==0?"Chưa cấu hình dịch vụ CapCut TTS":"Tải danh sách giọng CapCut"):
                "Theo mặc định của nguồn";
            voiceIds=new[]{""}.Concat(entries.Select(entry=>entry.Key)).ToArray();
            voice.Items.Clear();voice.Items.Add(placeholder);voice.Items.AddRange(entries.Select(entry=>entry.Value).ToArray());
            voice.SelectedIndex=Math.Max(0,Array.IndexOf(voiceIds,saved[id]));
            updating=false;
            if(!useLocal.Checked) {
                Dictionary<string,string>[] records;
                if(!metadata.TryGetValue(id,out records))records=id=="capcut"&&capcutUrl().Length>0?
                    new Dictionary<string,string>[0]:DubbingKnownVoices(id,code);
                selection.Update(id,code,id=="capcut"?capcutUrl():"",records);
            }
        };
        for(int i=0;i<providers.Length;i++) {
            int index=i;providers[i].Click+=delegate{selected=index;legacyWindows=false;update();refresh();};
        }
        useLocal.CheckedChanged+=delegate {
            enabled.Checked=!useLocal.Checked;
            if(enabled.Checked)legacyWindows=false;
            update();
            refresh();
        };
        voice.SelectedIndexChanged+=delegate{if(!updating&&voice.SelectedIndex>=0){saved[ids[selected]]=voiceIds[voice.SelectedIndex];refresh();}};
        language.SelectedIndexChanged+=delegate {
            update();
            int index=Array.IndexOf(localLanguages(),codes[language.SelectedIndex]);
            if(index>=0&&localLanguage.SelectedIndex!=index)localLanguage.SelectedIndex=index;
            refresh();
        };
        localLanguage.SelectedIndexChanged+=delegate {
            var supported=localLanguages();
            if(localRefreshing()||localLanguage.SelectedIndex<0||localLanguage.SelectedIndex>=supported.Length)return;
            int index=Array.IndexOf(codes,supported[localLanguage.SelectedIndex]);
            if(index>=0&&language.SelectedIndex!=index)language.SelectedIndex=index;
        };
        string effectiveAddress=capcutUrl().TrimEnd('/');
        Action connectionChanged=delegate {
            string address=capcutUrl().TrimEnd('/');
            if(address!=effectiveAddress) {
                saved["capcut"]="";
                catalogs.Remove("capcut");metadata.Remove("capcut");effectiveAddress=address;
            }
            update();refresh();
        };
        custom.CheckedChanged+=delegate{connectionChanged();};
        service.TextChanged+=delegate{connectionChanged();};
        Func<string,Task> load=async id=>{
            string address=id=="capcut"?capcutUrl():"";
            try {
                Uri endpoint=id=="capcut"?CapCutServiceUri(address):null;
                fetching=true;update();status.Text="Đang tải danh sách giọng…";
                var items=await Task.Run(()=>id=="capcut"?FetchCapCutVoiceRecords(endpoint,true):FetchEdgeVoiceRecords());
                if(group.IsDisposed||(id=="capcut"&&address!=capcutUrl()))return;
                metadata[id]=items.GroupBy(item=>item["id"]).Select(g=>g.First()).ToArray();
                catalogs[id]=metadata[id].Select(item=>VoiceChoice(item["id"],item["name"]+" · "+item["language"])).ToArray();
                status.Text="Đã tải "+catalogs[id].Length+" giọng.";
            } catch(Exception error){if(!group.IsDisposed)status.Text=error.Message;}
            finally{fetching=false;if(!group.IsDisposed){update();refresh();}}
        };
        loadCapcut.Click+=async delegate{await load("capcut");};loadEdge.Click+=async delegate{await load("edge");};
        bind(page,"voiceover-online-engine",()=>ids[selected],()=>{selected=0;legacyWindows=false;update();});
        bind(page,"voiceover-online-language",()=>codes[language.SelectedIndex],()=>language.SelectedIndex=0);
        bind(page,"voiceover-capcut-private",()=>custom.Checked?"1":"0",()=>{});
        bind(page,"voiceover-capcut-url",()=>service.Text.Trim(),()=>{});
        shareCapCut(custom,service);
        bind(page,"voiceover-capcut-catalog-url",()=>metadata.ContainsKey("capcut")?capcutUrl().TrimEnd('/'):"",()=>{});
        foreach(string key in new[]{"capcut","edge","google"}) {
            string id=key;
            bind(page,"voiceover-online-voice-"+id,()=>saved[id],()=>{saved[id]="";update();});
            if(id!="google")bind(page,"voiceover-online-catalog-"+id,()=>catalogs.ContainsKey(id)?
                serializer.Serialize(catalogs[id].ToDictionary(item=>item.Key,item=>item.Value)):"",
                ()=>{catalogs.Remove(id);update();});
            if(id!="google")bind(page,"voiceover-online-records-"+id,()=>metadata.ContainsKey(id)?
                serializer.Serialize(metadata[id]):"",()=>{metadata.Remove(id);update();});
        }
        update();
        return ()=>legacyWindows?"windows":ids[selected];
    }
}
