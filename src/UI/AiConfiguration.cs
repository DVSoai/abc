using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class StudioClone {
    const string OnlineOrderKey="ai-online-order";
    const string LocalOrderKey="ai-local-order";
    static readonly string[] DefaultOnlineAi={"gemini-web","chatgpt-web","google"};
    static readonly string[] DefaultLocalAi={"m2m100"};
    internal static string[] ActiveOnlineAiOrder() {
        return NormalizeAiSources(ReadPreference(OnlineOrderKey),
            AssistantSource.Options.Where(source=>!source.Local).Select(source=>source.Id).Concat(new[]{AiTranslationRouting.GoogleId}),
            DefaultOnlineAi);
    }

    internal static string[] ActiveLocalAiOrder() {
        return NormalizeAiSources(ReadPreference(LocalOrderKey),new[]{"m2m100","lmstudio","ollama"},DefaultLocalAi);
    }

    sealed class AiSourceDraft {
        internal string Model, Endpoint, Key;
    }

    internal static string[] NormalizeAiSources(string csv,IEnumerable<string> known,string[] defaults) {
        var order=csv.Split(',').Where(known.Contains).Distinct().ToArray();
        return order.Length>0?order:defaults;
    }

    void BuildAiConfiguration(TableLayoutPanel page,Form owner,Action<int,string,Func<string>,Action> bind,
        Action refresh,Action<string> report,out Func<AssistantSource,bool> configured,out Func<AssistantSource,string> selectedModel,
        out Func<IEnumerable<AssistantSource>> sharedSources,out TableLayoutPanel local,out Action<bool> selectMode) {
        var drafts=AssistantSource.Options.Where(source=>!source.Web).ToDictionary(source=>source.Id,
            source=>new AiSourceDraft{Model=source.Model,Endpoint=source.BaseUrl,Key=AssistantSource.DecodeKey(ReadPreference(source.SecretKey))});
        string[] onlineIds=AssistantSource.Options.Where(source=>!source.Local).Select(source=>source.Id).Concat(new[]{"google"}).ToArray();
        string[] localIds=new[]{"m2m100","lmstudio","ollama"};
        var onlineOrder=NormalizeAiSources(ReadPreference(OnlineOrderKey),onlineIds,DefaultOnlineAi).ToList();
        var localOrder=NormalizeAiSources(ReadPreference(LocalOrderKey),localIds,DefaultLocalAi).ToList();
        var tabs=SettingsLine();
        var onlineButton=SettingsButton("Trực tuyến",112);
        var localButton=SettingsButton("Cục bộ",92);
        tabs.Controls.AddRange(new Control[]{onlineButton,localButton});SettingsAdd(page,tabs);
        var onlineGroup=SettingsGroup(page,"NGUỒN AI DÙNG CHUNG");
        var localGroup=SettingsGroup(page,"NGUỒN AI DÙNG CHUNG");
        local=localGroup;
        Action<bool> select=offline=>{
            onlineGroup.Visible=!offline;localGroup.Visible=offline;
            SettingsSelect(onlineButton,!offline);SettingsSelect(localButton,offline);
        };
        selectMode=select;
        onlineButton.Click+=delegate{select(false);};localButton.Click+=delegate{select(true);};
        var onlineHelp=SettingsText("Kéo thẻ hoặc dùng Alt + ↑ / ↓ để đổi thứ tự ưu tiên. Mở phiên riêng của nguồn Web để đăng nhập hoặc xác minh.",9,false,true);
        SettingsAdd(onlineGroup,onlineHelp);
        SettingsAdd(localGroup,SettingsText("M2M100 dịch trên máy. Khởi động máy chủ LM Studio hoặc Ollama trước khi kết nối.",9,false,true));
        var onlineRows=AiCardGrid(onlineGroup.BackColor);var localRows=AiCardGrid(localGroup.BackColor);
        SettingsAdd(onlineGroup,onlineRows);SettingsAdd(localGroup,localRows);
        var hints=new ToolTip();page.Disposed+=delegate{hints.Dispose();};

        Func<AssistantSource,string> effectiveKey=source=>{
            var key=drafts[source.Id].Key;
            return key.Length>0?key:Environment.GetEnvironmentVariable(source.KeyVariable)??"";
        };
        Func<AssistantSource,bool> ready=source=>source.Web||(drafts[source.Id].Model.Length>0&&drafts[source.Id].Endpoint.Length>0&&
            (!source.RequiresKey||effectiveKey(source).Length>0));
        configured=ready;
        selectedModel=source=>source.Web?"":drafts[source.Id].Model;
        sharedSources=()=>onlineOrder.Select(AssistantSource.Find);

        Action<TableLayoutPanel,List<string>,string[]> render=null;
        render=(host,order,catalog)=>{
            host.SuspendLayout();
            foreach(Control old in host.Controls.Cast<Control>().ToArray())old.Dispose();
            host.Controls.Clear();host.RowCount=0;host.RowStyles.Clear();
            int cell=0;
            foreach(var id in order.Concat(catalog).Distinct()) {
                string entry=id;
                var source=AssistantSource.Options.FirstOrDefault(item=>item.Id==entry);
                bool enabled=order.Contains(entry);
                var card=new WorkspaceCard{ColumnCount=1,RowCount=2,Height=77,Padding=new Padding(7,5,7,5),
                    Dock=DockStyle.Fill,Margin=new Padding(0,1,7,7),BackColor=enabled?SettingsSelection:SettingsField,AllowDrop=true,
                    Rim=enabled?Color.FromArgb(99,131,182):SettingsBorder};
                card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                card.RowStyles.Add(new RowStyle(SizeType.Percent,100));card.RowStyles.Add(new RowStyle(SizeType.Absolute,24));
                string name=source==null?(entry=="google"?"Google Dịch":"M2M100"):source.Name;
                string description=source==null?(entry=="google"?(AiTranslationRouting.GoogleConfigured?"Google Cloud Translation · có khóa":"Đặt GOOGLE_TRANSLATE_API_KEY để dùng"):
                    AutoAiOptions.ModelDirectory()!=null?"Đã có model dịch":"Chưa có model · mở Tài nguyên"):
                    source.Web?"Hồ sơ trình duyệt riêng · mở để đăng nhập hoặc xác minh":ready(source)?drafts[entry].Model:"Chưa cấu hình";
                var title=SettingsText(name,9,true);
                title.AutoSize=false;title.Dock=DockStyle.Fill;title.TextAlign=ContentAlignment.MiddleLeft;
                title.AutoEllipsis=true;title.Margin=Padding.Empty;
                var top=new TableLayoutPanel{ColumnCount=3,Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=card.BackColor};
                top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,20));top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,30));
                top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                var toggle=new SettingsCheck{Checked=enabled,Size=new Size(17,25),Margin=Padding.Empty,
                    Anchor=AnchorStyles.Left,AccessibleName=(enabled?"Tắt ":"Bật ")+name};
                var badge=new Panel{Size=new Size(25,25),Margin=Padding.Empty,Anchor=AnchorStyles.Left,BackColor=card.BackColor};
                badge.Paint+=(sender,args)=>DrawAiBadge(args.Graphics,entry);
                top.Controls.Add(toggle,0,0);top.Controls.Add(badge,1,0);top.Controls.Add(title,2,0);
                card.Controls.Add(top,0,0);hints.SetToolTip(title,name+" · "+description);
                var footer=new TableLayoutPanel{ColumnCount=4,Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=card.BackColor};
                footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                for(int i=0;i<3;i++)footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,23));
                string kind=source==null?(entry=="google"?"Trực tuyến":"Cục bộ"):source.Local?"Cục bộ":source.Web?"Web":"API";
                var info=SettingsText((enabled?(order.IndexOf(entry)+1).ToString("00")+" · ":"")+kind,8,false,true);
                info.AutoSize=false;info.Dock=DockStyle.Fill;info.AutoEllipsis=true;info.TextAlign=ContentAlignment.MiddleLeft;info.Margin=Padding.Empty;
                footer.Controls.Add(info,0,0);
                Action<int> move=delta=>{
                    int from=order.IndexOf(entry),to=from+delta;
                    if(from<0||to<0||to>=order.Count)return;
                    order.RemoveAt(from);order.Insert(to,entry);render(host,order,catalog);refresh();
                };
                var up=AiCardAction("up","Đưa "+name+" lên",hints);up.Enabled=enabled&&order.IndexOf(entry)>0;
                var down=AiCardAction("down","Đưa "+name+" xuống",hints);down.Enabled=enabled&&order.IndexOf(entry)<order.Count-1;
                up.Click+=delegate{move(-1);};down.Click+=delegate{move(1);};
                toggle.PreviewKeyDown+=(sender,args)=>{if(args.Alt&&(args.KeyCode==Keys.Up||args.KeyCode==Keys.Down))args.IsInputKey=true;};
                toggle.KeyDown+=(sender,args)=>{if(args.Alt&&(args.KeyCode==Keys.Up||args.KeyCode==Keys.Down)){move(args.KeyCode==Keys.Up?-1:1);args.Handled=true;}};
                if(enabled) {
                    Point dragFrom=Point.Empty;
                    title.MouseDown+=(sender,args)=>{if(args.Button==MouseButtons.Left){dragFrom=args.Location;toggle.Focus();}};
                    title.MouseMove+=(sender,args)=>{if(args.Button==MouseButtons.Left&&
                        (Math.Abs(args.X-dragFrom.X)>5||Math.Abs(args.Y-dragFrom.Y)>5))title.DoDragDrop(entry,DragDropEffects.Move);};
                    card.DragEnter+=(sender,args)=>{if(args.Data.GetDataPresent(typeof(string))&&order.Contains((string)args.Data.GetData(typeof(string))))
                        args.Effect=DragDropEffects.Move;};
                    card.DragDrop+=(sender,args)=>{
                        string from=(string)args.Data.GetData(typeof(string));int index=order.IndexOf(entry);
                        if(from==entry||index<0||!order.Remove(from))return;
                        order.Insert(index,from);render(host,order,catalog);refresh();
                    };
                }
                var setup=AiCardAction(source!=null&&source.Web?"web":entry=="m2m100"?"download":"configure",
                    (source!=null&&source.Web?"Mở phiên Web ":entry=="m2m100"?"Mở tài nguyên ":"Cấu hình ")+name,hints);
                Action configure=delegate{
                    if(source==null){if(entry=="m2m100"){ShowResourceStudio(owner);render(host,order,catalog);}return;}
                    if(source.Web){
                        try{
                            AiWebSession.Open(source);
                            report("Đã mở phiên riêng của "+source.Name+". Đóng cửa sổ phiên trước khi chạy tác vụ.");
                        }catch(Exception error){report(error.Message);}
                        return;
                    }
                    var edit=ConnectAiSource(owner,source,drafts[entry]);
                    if(edit==null)return;
                    drafts[entry]=edit;
                    if(!order.Contains(entry))order.Add(entry);
                    render(host,order,catalog);refresh();
                };
                setup.Click+=delegate{configure();};
                toggle.Click+=delegate{
                    if(order.Count==1&&enabled){toggle.Checked=true;report("Giữ ít nhất một nguồn trong nhóm.");return;}
                    if(!enabled&&source!=null&&!ready(source)){toggle.Checked=false;configure();return;}
                    if(enabled)order.Remove(entry);else order.Add(entry);
                    render(host,order,catalog);refresh();
                };
                footer.Controls.Add(up,1,0);footer.Controls.Add(down,2,0);
                if(entry!="google")footer.Controls.Add(setup,3,0);else setup.Dispose();
                card.Controls.Add(footer,0,1);
                int row=cell/host.ColumnCount;
                if(row==host.RowCount){host.RowCount++;host.RowStyles.Add(new RowStyle(SizeType.Absolute,84));}
                host.Controls.Add(card,cell%host.ColumnCount,row);cell++;
            }
            host.ResumeLayout(true);
        };
        bind(0,OnlineOrderKey,()=>string.Join(",",onlineOrder),()=>{
            onlineOrder.Clear();onlineOrder.AddRange(DefaultOnlineAi);render(onlineRows,onlineOrder,onlineIds);
        });
        bind(0,LocalOrderKey,()=>string.Join(",",localOrder),()=>{
            localOrder.Clear();localOrder.AddRange(DefaultLocalAi);render(localRows,localOrder,localIds);
        });
        foreach(var option in AssistantSource.Options.Where(source=>!source.Web)) {
            var source=option;
            bind(0,source.ModelKey,()=>drafts[source.Id].Model,()=>{});
            bind(0,source.SecretKey,()=>drafts[source.Id].Key,()=>{});
            if(source.EditableEndpoint)bind(0,source.EndpointKey,()=>drafts[source.Id].Endpoint,()=>{});
        }
        render(onlineRows,onlineOrder,onlineIds);render(localRows,localOrder,localIds);select(false);
    }

    static TableLayoutPanel AiCardGrid(Color background) {
        var grid=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=4,
            Margin=Padding.Empty,BackColor=background};
        for(int i=0;i<grid.ColumnCount;i++)grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
        return grid;
    }

    static WorkspaceButton AiCardAction(string icon,string label,ToolTip hints) {
        var button=SettingsButton("",22);button.Size=new Size(22,23);button.Dock=DockStyle.Fill;
        button.Margin=Padding.Empty;button.IconOnly=true;button.LineIcon=icon;button.AccessibleName=label;
        hints.SetToolTip(button,label);
        return button;
    }

    static void DrawAiBadge(Graphics canvas,string id) {
        var icons=new[]{ "spark","nodes","translate","server","globe","list","wave","web" };
        int index=id.StartsWith("gemini",StringComparison.Ordinal)?0:id=="google"?2:id=="m2m100"?4:
            id=="chatgpt-web"||id=="openai"?1:id=="lmstudio"||id=="ollama"?3:id=="compatible"||id=="openrouter"?7:
            id=="deepseek"||id=="groq"?6:5;
        var colors=new[]{0x3375da,0x4b917d,0x4a73c0,0x7354bc,0x716da5,0xb57346,0x456795,0x96816b};
        using(var badge=StudioShapes.Round(new Rectangle(0,0,24,24),6))
        using(var fill=new SolidBrush(Color.FromArgb(unchecked((int)0xff000000)|colors[index])))canvas.FillPath(fill,badge);
        SettingsIcons.DrawAction(canvas,new Rectangle(3,3,18,18),icons[index],Color.FromArgb(236,242,252));
    }

    AiSourceDraft ConnectAiSource(Form owner,AssistantSource source,AiSourceDraft current) {
        using(var dialog=StudioDialog("Kết nối AI · "+source.Name,680,401))
        using(var cancel=new CancellationTokenSource()) {
            dialog.BackColor=SettingsSurface;
            var page=SettingsStack();page.Padding=new Padding(17);
            SettingsAdd(page,SettingsText(source.Name,15,true));
            var endpoint=SettingsInput("URL dịch vụ",current.Endpoint,false);endpoint.ReadOnly=!source.EditableEndpoint;
            SettingsRow(page,"URL dịch vụ",endpoint);
            var input=SettingsInput("Khóa API",current.Key,false);input.UseSystemPasswordChar=true;
            SettingsRow(page,"Khóa API",input);
            var keyHint=SettingsText("Có thể dùng biến "+source.KeyVariable+". Khóa nhập tại đây được mã hóa khi lưu.",8,false,true);
            SettingsAdd(page,keyHint);
            var model=SettingsCombo("Model");model.DropDownStyle=ComboBoxStyle.DropDown;model.Text=current.Model;
            SettingsRow(page,"Model",model);
            var state=SettingsText("Kiểm tra kết nối sẽ gửi một câu dịch thử tới nguồn đã chọn.",9,false,true);
            SettingsAdd(page,state);
            var row=SettingsLine();var list=SettingsButton("Tải danh sách model",166);
            var test=SettingsButton("Kiểm tra và dùng nguồn",193,true);var close=SettingsButton("Hủy",77);
            row.Controls.AddRange(new Control[]{list,test,close});SettingsAdd(page,row);
            AiSourceDraft result=null;
            bool active=false;
            Func<bool,Task> run=async load=>{
                try {
                    string address=endpoint.Text.Trim(),secret=input.Text.Trim(),id=model.Text.Trim();
                    AssistantSource.ValidateUrl(address);
                    if(secret.Length==0)secret=Environment.GetEnvironmentVariable(source.KeyVariable)??"";
                    if(source.RequiresKey&&secret.Length==0)throw new ArgumentException("Nhập khóa API hoặc đặt biến "+source.KeyVariable+".");
                    if(!load&&id.Length==0)throw new ArgumentException("Chọn hoặc nhập mã model.");
                    active=true;list.Enabled=test.Enabled=endpoint.Enabled=input.Enabled=model.Enabled=false;
                    state.Text=load?"Đang tải danh sách model…":"Đang kiểm tra và dịch thử…";
                    if(load){
                        var models=await Task.Run(()=>AssistantSource.ListModels(source.Protocol,address,secret,cancel.Token));
                        if(models.Length==0)throw new InvalidOperationException("Nguồn chưa cung cấp model phù hợp.");
                        model.Items.Clear();model.Items.AddRange(models);model.Text=id.Length>0?id:models[0];
                        state.Text="Đã tải "+models.Length+" model.";
                    } else {
                        string reply=await Task.Run(()=>AssistantSource.Request(source.Protocol,address,id,secret,
                            "Translate Hello from English to Vietnamese. Return JSON with a single translation field.",cancel.Token));
                        if(reply.IndexOf("chào",StringComparison.OrdinalIgnoreCase)<0)
                            throw new InvalidOperationException("Model chưa trả kết quả dịch thử hợp lệ.");
                        result=new AiSourceDraft{Endpoint=address,Key=input.Text.Trim(),Model=id};
                        active=false;dialog.DialogResult=DialogResult.OK;
                    }
                } catch(Exception error){if(!cancel.IsCancellationRequested)state.Text=error.Message;}
                finally {
                    active=false;
                    if(cancel.IsCancellationRequested)dialog.DialogResult=DialogResult.Cancel;
                    else list.Enabled=test.Enabled=endpoint.Enabled=input.Enabled=model.Enabled=true;
                }
            };
            list.Click+=async delegate{await run(true);};test.Click+=async delegate{await run(false);};
            close.Click+=delegate{if(active)cancel.Cancel();else dialog.DialogResult=DialogResult.Cancel;};
            dialog.FormClosing+=(sender,args)=>{if(active){cancel.Cancel();args.Cancel=true;}};
            dialog.Controls.Add(page);return dialog.ShowDialog(owner)==DialogResult.OK?result:null;
        }
    }
}
