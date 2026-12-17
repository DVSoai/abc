using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class StudioClone {
    void BuildTtsSettings(TableLayoutPanel root,string[] windows,Form owner,
        Action<int,string,Func<string>,Action> bind,Action refresh,Action<string> report,Action<CheckBox,TextBox> shareCapCut) {
        const int page=4;
        var localPage=SettingsStack();var onlinePage=SettingsStack();var speedPage=SettingsStack();
        string savedEngine=ReadPreference("tts-engine");
        bool offline=savedEngine=="windows"||savedEngine=="local";
        string model=ReadPreference("tts-local-model");
        int localIndex=Math.Max(0,Array.IndexOf(TtsModelIds,model.Length==0&&offline?"windows":model));
        string[] providerIds={"capcut","edge","google"};
        int provider=Math.Max(0,Array.IndexOf(providerIds,offline?ReadPreference("tts-online-provider"):savedEngine));
        SettingsTabs(root,new[]{"Cục bộ","Trực tuyến","Tốc độ đọc"},new[]{82,100,115},
            new[]{localPage,onlinePage,speedPage},offline?0:1,true);

        var local=SettingsGroup(localPage,"NGÔN NGỮ VÀ GIỌNG ĐỌC");
        var online=SettingsGroup(onlinePage,"NGÔN NGỮ VÀ GIỌNG ĐỌC");
        var useLocal=new TtsSourceRadio{Text="Dùng TTS cục bộ",Checked=offline};
        var useOnline=new TtsSourceRadio{Text="Dùng TTS trực tuyến",Checked=!offline};
        var localState=TtsSourceStatus(local,useLocal);
        var onlineState=TtsSourceStatus(online,useOnline);
        var localTiles=TtsSettingTiles(local,TtsModelLabels.Take(localIndex==4?5:4).ToArray());
        var onlineTiles=TtsSettingTiles(online,new[]{"CapCut TTS","Microsoft Edge TTS","Google TTS"});
        var reference=new SettingsCheck{Text="Dùng giọng clone · tùy chọn",Dock=DockStyle.Fill,Height=32,ForeColor=Ink,
            Checked=ReadPreference("tts-use-reference")=="1"};
        var manage=SettingsButton("Hồ sơ giọng…",127);manage.LineIcon="wave";
        var referenceLine=TtsTrailingControl(local,reference,manage,130);
        SettingsAdd(local,referenceLine);
        var cloneControls=SettingsStack();cloneControls.BackColor=local.BackColor;
        var cloneModel=SettingsCombo("Model clone",TtsModelLabels.Take(2).ToArray());
        cloneModel.ItemHeight=32;cloneModel.SelectedIndex=ReadPreference("tts-clone-model")=="chatterbox"?1:0;
        var cloneLanguage=SettingsCombo("Ngôn ngữ giọng clone");cloneLanguage.ItemHeight=32;
        var clonePair=new TableLayoutPanel{ColumnCount=2,AutoSize=true,Margin=Padding.Empty,BackColor=local.BackColor};
        clonePair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,60));clonePair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));
        clonePair.Controls.Add(SettingsText("Model clone"),0,0);clonePair.Controls.Add(SettingsText("Ngôn ngữ"),1,0);
        cloneModel.Dock=cloneLanguage.Dock=DockStyle.Fill;
        clonePair.Controls.Add(cloneModel,0,1);clonePair.Controls.Add(cloneLanguage,1,1);SettingsAdd(cloneControls,clonePair);
        SettingsAdd(local,cloneControls);
        string cloneLocale=ReadPreference("tts-clone-language");
        if(cloneLocale.Length==0)cloneLocale="vi";
        string profileId=ReadPreference("tts-clone-profile");
        var profiles=ReadTtsVoiceProfiles();
        var serializer=new JavaScriptSerializer();
        string legacySample=ReadPreference("tts-reference");
        var localVoice=SettingsCombo("Giọng mặc định cục bộ");
        localVoice.ItemHeight=32;
        SettingsRow(local,"Giọng mặc định",localVoice,148);
        var modelHint=SettingsText("",9,false,true);SettingsAdd(local,modelHint);
        var language=SettingsCombo("Ngôn ngữ Chatterbox",TtsChatterboxLabels);
        language.ItemHeight=32;language.SelectedIndex=Math.Max(0,Array.IndexOf(TtsChatterboxIds,ReadPreference("tts-chatter-language")));
        SettingsRow(local,"Ngôn ngữ Chatterbox",language,148);
        var onlineVoice=SettingsCombo("Giọng mặc định trực tuyến");
        onlineVoice.ItemHeight=32;onlineVoice.Dock=DockStyle.Fill;
        var loadEdge=SettingsButton("Tải thêm giọng Edge",166);loadEdge.LineIcon="download";
        var voiceLine=TtsTrailingControl(online,onlineVoice,loadEdge,170);
        SettingsRow(online,"Giọng mặc định",voiceLine,148);

        var capcut=SettingsGroup(onlinePage,"Kết nối CapCut TTS");
        var serviceSwitch=new SettingsCheck{Text="Dùng URL dịch vụ riêng",AutoSize=true,Height=31,ForeColor=Ink,
            Checked=ReadPreference("tts-capcut-private")=="1"||(ReadPreference("tts-capcut-private")==""&&TtsCapCutUrl().Length>0)};
        var capcutHint=SettingsText("Dùng CapCut Web rồi nhập âm thanh đã xuất.",9,false,true);
        SettingsAdd(capcut,capcutHint);SettingsAdd(capcut,serviceSwitch);
        var service=SettingsInput("URL dịch vụ",ReadPreference("tts-capcut-url"),false);
        if(service.Text.Length==0&&serviceSwitch.Checked)service.Text=TtsCapCutUrl();
        var loadVoice=SettingsButton("Tải danh sách giọng",164);loadVoice.LineIcon="download";
        var serviceRow=TtsTrailingControl(capcut,new SettingsEditSurface(service){Dock=DockStyle.Fill},loadVoice,170);
        SettingsRow(capcut,"URL dịch vụ",serviceRow,87);
        var loadReference=SettingsButton("Tải danh sách giọng",166);loadReference.LineIcon="list";
        var referenceActions=SettingsLine();referenceActions.BackColor=capcut.BackColor;referenceActions.Controls.Add(loadReference);
        SettingsAdd(capcut,referenceActions);
        var catalogs=new Dictionary<string,KeyValuePair<string,string>[]>();
        foreach(var id in new[]{"edge","capcut"}) {
            var stored=TtsSavedOnlineCatalog(id,service.Text.Trim());
            if(stored.Length>0)catalogs[id]=stored;
        }
        string catalogService=service.Text.Trim().TrimEnd('/');
        var selected=new Dictionary<string,string>();
        foreach(string id in TtsModelIds.Concat(providerIds).Concat(new[]{"capcut-web"}))
            selected[id]=ReadPreference(id=="windows"?"voice-name":"tts-voice-"+id);
        Func<string> onlineCatalog=()=>providerIds[provider]=="capcut"&&!serviceSwitch.Checked?"capcut-web":providerIds[provider];
        KeyValuePair<string,string>[] localChoices=null,onlineChoices=null;
        bool updating=false,fetching=false,priorCloneOffline=offline;
        Func<string> cloneEngine=()=>TtsModelIds[cloneModel.SelectedIndex];
        Action sync=delegate {
            updating=true;
            for(int i=0;i<localTiles.Length;i++)SettingsSelect(localTiles[i],i==localIndex);
            for(int i=0;i<onlineTiles.Length;i++)SettingsSelect(onlineTiles[i],i==provider);
            useLocal.Checked=offline;useOnline.Checked=!offline;
            string applied=ReadPreference("tts-engine");
            bool initialOffline=applied=="windows"||applied=="local";
            localState.Text=initialOffline?(offline?"Đang áp dụng":"Đổi khi lưu"):(offline?"Chưa lưu":"");
            onlineState.Text=!initialOffline?(!offline?"Đang áp dụng":"Đổi khi lưu"):(!offline?"Chưa lưu":"");
            string modelId=TtsModelIds[localIndex],providerId=providerIds[provider];
            bool cloning=reference.Checked&&offline;
            cloneControls.Visible=manage.Visible=cloning;
            var codes=TtsCloneLanguages(cloneEngine());
            if(!codes.Contains(cloneLocale))cloneLocale=codes[0];
            cloneLanguage.Items.Clear();cloneLanguage.Items.AddRange(codes.Select(TtsLanguageLabel).ToArray());
            cloneLanguage.SelectedIndex=Array.IndexOf(codes,cloneLocale);
            language.Enabled=!cloning&&modelId=="chatterbox";
            modelHint.Text=cloning?"Dùng hồ sơ giọng riêng của clone.":modelId=="windows"?"Dùng giọng đã cài trong Windows.":
                "Chỉ dùng model đã có trong Tài nguyên.";
            capcut.Visible=providerId=="capcut";serviceRow.Parent.Visible=serviceSwitch.Checked;
            referenceActions.Visible=!serviceSwitch.Checked;
            capcutHint.Text=serviceSwitch.Checked?"Kết nối trực tiếp qua URL dịch vụ. Tải danh sách để xác minh giọng có trên dịch vụ.":
                "Danh sách tham chiếu gồm 19 giọng Việt và 2 giọng Anh. Tạo audio trong CapCut Web rồi nhập tệp đã xuất.";
            loadVoice.Enabled=!fetching&&service.Text.Trim().Length>0;
            loadEdge.Visible=providerId=="edge";voiceLine.ColumnStyles[1].Width=loadEdge.Visible?170:0;
            loadEdge.Enabled=!fetching;
            localChoices=cloning?new[]{VoiceChoice("",legacySample.Length>0?"Giọng mẫu đã lưu":"Chọn hồ sơ giọng clone")}
                .Concat(profiles.Where(item=>item.Model==cloneEngine()&&item.Language==cloneLocale)
                    .Select(item=>VoiceChoice(item.Id,item.Name))).ToArray():TtsLocalChoices(modelId,windows);
            string catalogId=onlineCatalog();
            var available=catalogs.ContainsKey(catalogId)?catalogs[catalogId]:TtsChoices(catalogId,windows);
            if(available.Length==0)available=new[]{VoiceChoice("","Tải danh sách giọng từ dịch vụ")};
            if(catalogId!="capcut"&&catalogId!="capcut-web"&&selected[catalogId].Length>0&&!available.Any(v=>v.Key==selected[catalogId]))
                available=available.Concat(new[]{VoiceChoice(selected[catalogId],selected[catalogId])}).ToArray();
            onlineChoices=available;
            localVoice.Items.Clear();localVoice.Items.AddRange(localChoices.Select(v=>v.Value).ToArray());
            localVoice.SelectedIndex=localChoices.Length==0?-1:Math.Max(0,Array.FindIndex(localChoices,
                v=>v.Key==(cloning?profileId:TtsLocalVoiceIndexId(modelId,selected[modelId]))));
            onlineVoice.Items.Clear();onlineVoice.Items.AddRange(onlineChoices.Select(v=>v.Value).ToArray());
            onlineVoice.SelectedIndex=TtsVoiceIndex(catalogId,onlineChoices,selected[catalogId]);
            updating=false;
        };
        Action update=delegate{sync();refresh();};
        foreach(var item in localTiles.Select((button,i)=>new{button,i}))
            item.button.Click+=delegate{localIndex=item.i;reference.Checked=false;update();};
        foreach(var item in onlineTiles.Select((button,i)=>new{button,i}))
            item.button.Click+=delegate{provider=item.i;update();};
        useLocal.Click+=delegate{offline=true;update();};useOnline.Click+=delegate{offline=false;update();};
        reference.CheckedChanged+=delegate{
            if(updating)return;
            if(reference.Checked){priorCloneOffline=offline;offline=true;}else offline=priorCloneOffline;
            update();
        };
        cloneModel.SelectedIndexChanged+=delegate{if(!updating){profileId="";update();}};
        cloneLanguage.SelectedIndexChanged+=delegate{
            if(!updating&&cloneLanguage.SelectedIndex>=0){cloneLocale=TtsCloneLanguages(cloneEngine())[cloneLanguage.SelectedIndex];profileId="";update();}
        };
        manage.Click+=delegate{
            var chosen=EditTtsVoiceProfile(owner,profiles,cloneEngine(),cloneLocale,legacySample);
            if(chosen!=null)profileId=chosen.Id;
            else if(!profiles.Any(item=>item.Id==profileId))profileId="";
            update();
        };
        language.SelectedIndexChanged+=delegate{refresh();};
        serviceSwitch.CheckedChanged+=delegate{update();};
        service.TextChanged+=delegate{
            string address=service.Text.Trim().TrimEnd('/');
            if(address!=catalogService){catalogs.Remove("capcut");selected["capcut"]="";catalogService=address;}
            update();
        };
        localVoice.SelectedIndexChanged+=delegate{if(!updating&&localVoice.SelectedIndex>=0) {
            if(reference.Checked&&offline)profileId=localChoices[localVoice.SelectedIndex].Key;
            else selected[TtsModelIds[localIndex]]=localChoices[localVoice.SelectedIndex].Key;
            refresh();
        }};
        onlineVoice.SelectedIndexChanged+=delegate{if(!updating&&onlineVoice.SelectedIndex>=0) {
            selected[onlineCatalog()]=onlineChoices[onlineVoice.SelectedIndex].Key;refresh();
        }};
        Func<string,Task> load=async id=>{
            try {
                Uri url=id=="capcut"?CapCutServiceUri(service.Text.Trim()):null;
                fetching=true;sync();report("Đang tải danh sách giọng…");
                var voices=await Task.Run(()=>id=="edge"?FetchEdgeTtsVoices():FetchCapCutVoices(url,true));
                if(owner.IsDisposed||(url!=null&&(!serviceSwitch.Checked||url!=CapCutServiceUri(service.Text.Trim()))))return;
                catalogs[id]=voices;update();report(id=="capcut"?CapCutCatalogStatus(voices):"Đã nạp "+voices.Length+" giọng.");
            }catch(Exception error){if(!owner.IsDisposed)report(error.Message);}
            finally{fetching=false;if(!owner.IsDisposed)sync();}
        };
        loadVoice.Click+=async delegate{await load("capcut");};
        loadEdge.Click+=async delegate{if(ConfirmTtsEdgeUse(owner))await load("edge");};
        loadReference.Click+=delegate{sync();report(CapCutReferenceStatus());};
        bind(page,"tts-engine",()=>offline?"windows":providerIds[provider],()=>{offline=false;priorCloneOffline=false;provider=0;sync();});
        bind(page,"tts-local-model",()=>TtsModelIds[localIndex],()=>{localIndex=0;sync();});
        bind(page,"tts-online-provider",()=>providerIds[provider],()=>{provider=0;sync();});
        bind(page,"tts-use-reference",()=>reference.Checked?"1":"0",()=>reference.Checked=false);
        bind(page,"tts-clone-model",cloneEngine,()=>cloneModel.SelectedIndex=0);
        bind(page,"tts-clone-language",()=>cloneLocale,()=>{cloneLocale="vi";sync();});
        bind(page,"tts-clone-profile",()=>profileId,()=>{profileId="";sync();});
        bind(page,"tts-voice-profiles",()=>serializer.Serialize(profiles),()=>{});
        bind(page,"tts-chatter-language",()=>TtsChatterboxIds[language.SelectedIndex],()=>language.SelectedIndex=0);
        bind(page,"tts-capcut-private",()=>serviceSwitch.Checked?"1":"0",()=>{});
        bind(page,"tts-capcut-url",()=>service.Text.Trim(),()=>{});
        shareCapCut(serviceSwitch,service);
        bind(page,"tts-capcut-catalog-url",()=>catalogs.ContainsKey("capcut")?catalogService:"",()=>{});
        foreach(string id in new[]{"capcut","edge"}) {
            string catalogId=id;
            bind(page,"tts-catalog-"+id,()=>catalogs.ContainsKey(catalogId)?SerializeTtsCatalog(catalogs[catalogId]):"",
                ()=>{catalogs.Remove(catalogId);sync();});
        }
        foreach(string item in selected.Keys.ToArray()) {
            string id=item;
            bind(page,id=="windows"?"voice-name":"tts-voice-"+id,()=>selected[id],()=>{selected[id]="";sync();});
        }
        var speed=SettingsGroup(speedPage,"TỐC ĐỘ ĐỌC VĂN BẢN");
        var bar=new TtsSpeedSlider{Value=Math.Min(150,TtsSpeed()),Height=32,AccessibleName="Tốc độ đọc TTS"};
        var percent=SettingsText(bar.Value+"%",9,true,true);
        var speedLine=new TableLayoutPanel{ColumnCount=2,RowCount=1,AutoSize=true,BackColor=speed.BackColor};
        speedLine.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));speedLine.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.Dock=DockStyle.Fill;speedLine.Controls.Add(bar,0,0);speedLine.Controls.Add(percent,1,0);
        SettingsRow(speed,"Tốc độ đọc TTS",speedLine,180);
        bind(page,"tts-speed",()=>bar.Value.ToString(),()=>bar.Value=100);
        bar.ValueChanged+=delegate{percent.Text=bar.Value+"%";refresh();};
        sync();
    }

    static TableLayoutPanel TtsTrailingControl(TableLayoutPanel host,Control main,Control side,int width) {
        var row=new TableLayoutPanel{ColumnCount=2,AutoSize=true,Margin=Padding.Empty,BackColor=host.BackColor};
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));
        side.Margin=new Padding(5,0,0,0);row.Controls.Add(main,0,0);row.Controls.Add(side,1,0);return row;
    }

    static Label TtsSourceStatus(TableLayoutPanel host,RadioButton select) {
        var state=SettingsText("",9,true,true);state.Anchor=AnchorStyles.Right;
        state.ForeColor=Color.FromArgb(113,205,174);
        var row=TtsTrailingControl(host,select,state,111);
        row.Margin=new Padding(0,5,0,10);SettingsAdd(host,row);return state;
    }

    sealed class TtsSourceRadio : RadioButton {
        internal TtsSourceRadio() {
            Dock=DockStyle.Fill;Height=28;AutoCheck=false;ForeColor=Ink;
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            CheckedChanged+=delegate{Invalidate();};
        }
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(Parent==null?BackColor:Parent.BackColor);
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int y=(Height-13)/2;
            using(var edge=new Pen(Checked?Color.FromArgb(146,174,220):SettingsBorder))e.Graphics.DrawEllipse(edge,1,y,12,12);
            if(Checked)using(var fill=new SolidBrush(Color.FromArgb(169,191,225)))e.Graphics.FillEllipse(fill,4,y+3,6,6);
            TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(20,0,Math.Max(1,Width-20),Height),ForeColor,
                TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(0,1,Width-2,Height-2));
        }
    }

    bool ConfirmTtsEdgeUse(Form owner) {
        const string key="tts-edge-accepted-2026-05-20";
        if(ReadPreference(key)=="1")return true;
        using(var dialog=StudioDialog("Trước khi dùng Edge TTS",540,265)) {
            var group=SettingsStack();group.Padding=new Padding(16);dialog.Controls.Add(group);
            SettingsAdd(group,SettingsText("Trước khi dùng Edge TTS",15,true));
            var note=SettingsText("Văn bản sẽ được gửi đến Microsoft Edge TTS khi tạo âm thanh. Tiếp tục khi bạn đồng ý gửi nội dung.",9,false,true);
            note.MaximumSize=new Size(480,0);SettingsAdd(group,note);
            var check=new SettingsCheck{Text="Tôi đồng ý sử dụng Edge TTS",Height=33,ForeColor=Ink};
            SettingsAdd(group,check);
            var actions=SettingsLine();
            var read=SettingsButton("Xem điều khoản",132);read.LineIcon="web";
            read.Click+=delegate{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://edge-tts.com/vi/terms/"){UseShellExecute=true});};
            var accept=SettingsButton("Tiếp tục",100,true);accept.DialogResult=DialogResult.OK;accept.Enabled=false;
            var cancel=SettingsButton("Hủy",70);cancel.DialogResult=DialogResult.Cancel;
            check.CheckedChanged+=delegate{accept.Enabled=check.Checked;};
            actions.Controls.AddRange(new Control[]{read,accept,cancel});SettingsAdd(group,actions);
            dialog.CancelButton=cancel;
            if(dialog.ShowDialog(owner)!=DialogResult.OK||!check.Checked)return false;
        }
        LibraryPage.SaveFolder(Preference(key),"1");
        return true;
    }

    sealed class TtsSpeedSlider : Control {
        const int Inset=10;
        readonly int minimum,maximum,step;
        int value;
        internal event EventHandler ValueChanged;
        internal TtsSpeedSlider(int minimum=50,int maximum=150,int step=1) {
            this.minimum=minimum;this.maximum=maximum;this.step=step;value=(minimum+maximum)/2;
            DoubleBuffered=true;TabStop=true;AccessibleRole=AccessibleRole.Slider;
            SetStyle(ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);
        }
        internal int Value {
            get{return value;}
            set {
                int next=Math.Min(maximum,Math.Max(minimum,value));
                if(next==this.value)return;
                this.value=next;Invalidate();
                if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);
            }
        }
        int TrackWidth {get{return Math.Max(1,Width-2*Inset);}}
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(Parent==null?BackColor:Parent.BackColor);
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int x=Inset+TrackWidth*(Value-minimum)/(maximum-minimum),y=Height/2;
            using(var track=new Pen(Color.FromArgb(48,57,73),4))
            using(var fill=new Pen(Color.FromArgb(159,178,220),4))
            using(var thumb=new SolidBrush(Color.FromArgb(159,178,220))) {
                e.Graphics.DrawLine(track,Inset,y,Inset+TrackWidth,y);
                e.Graphics.DrawLine(fill,Inset,y,x,y);
                e.Graphics.FillEllipse(thumb,x-6,y-6,12,12);
            }
            if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(1,2,Width-2,Height-4));
        }
        void MoveTo(int x){Value=minimum+(int)Math.Round((maximum-minimum)*(x-Inset)/(double)TrackWidth/step)*step;}
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);if(e.Button==MouseButtons.Left){Focus();Capture=true;MoveTo(e.X);}
        }
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(Capture)MoveTo(e.X);}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(e.Button==MouseButtons.Left)Capture=false;}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override bool IsInputKey(Keys key) {
            return new[]{Keys.Left,Keys.Right,Keys.Home,Keys.End}.Contains(key&Keys.KeyCode)||base.IsInputKey(key);
        }
        protected override void OnKeyDown(KeyEventArgs e) {
            switch(e.KeyCode) {
                case Keys.Left:Value-=step;break;
                case Keys.Right:Value+=step;break;
                case Keys.Home:Value=minimum;break;
                case Keys.End:Value=maximum;break;
                default:base.OnKeyDown(e);return;
            }
            e.Handled=true;
        }
    }

    static WorkspaceButton[] TtsSettingTiles(TableLayoutPanel host,string[] names) {
        var tiles=new TableLayoutPanel{ColumnCount=2,AutoSize=true,Margin=new Padding(0,1,0,7),BackColor=host.BackColor};
        tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        var buttons=names.Select(text=>SettingsButton(text)).ToArray();
        for(int index=0;index<buttons.Length;index++) {
            buttons[index].Dock=DockStyle.Fill;buttons[index].LineIcon="wave";
            buttons[index].CleanOutline=false;buttons[index].FlatAppearance.BorderSize=1;buttons[index].Margin=new Padding(0,1,7,6);
            buttons[index].TextAlign=ContentAlignment.MiddleLeft;
            tiles.Controls.Add(buttons[index],index%2,index/2);
        }
        SettingsAdd(host,tiles);return buttons;
    }
}
