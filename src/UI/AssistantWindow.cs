using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class StudioClone {
    WorkspaceButton assistantButton;
    AssistantWindow assistantWindow;

    void ConfigureAssistant(FlowLayoutPanel tools,Action<string> openPage,Action openLibrary) {
        assistantButton=ToolbarAction("AI MCP","nodes",94,Color.FromArgb(104,84,156));
        assistantButton.Click+=delegate {
            if(assistantWindow==null || assistantWindow.IsDisposed)
                assistantWindow=new AssistantWindow(this,action=>{
                    switch(action) {
                        case "open-auto": openPage("Auto");return "Đã mở Auto. Bạn có thể chọn video để chuyển mã và chép lời.";
                        case "open-download": openPage("Tải video");return "Đã mở Tải video. Bạn có thể dán đường dẫn trong trang này.";
                        case "open-library": openLibrary();return "Đã mở Kho video.";
                        case "open-editor":
                            ShowVideoPage();
                            if(videoEditor==null)return "Đã mở Edit Video. Hãy mở dự án để xem nội dung đang chỉnh.";
                            try {return "Đang mở dự án "+VideoProject.Load(videoEditor.ProjectPath).Name+".";}
                            catch(IOException){return "Đã mở Edit Video.";}
                            catch(FormatException){return "Đã mở Edit Video.";}
                        default: throw new ArgumentException("Thao tác không khả dụng.");
                    }
                });
            assistantWindow.OpenChat();
        };
        tools.Controls.Add(assistantButton);
        RefreshAssistant();
    }

    void RefreshAssistant() {
        if(assistantButton==null)return;
        assistantButton.Enabled=AssistantSource.Enabled;
        assistantButton.AccessibleDescription=assistantButton.Enabled?"Mở trợ lý AI · giao việc bằng prompt":"AI MCP đã tắt. Bật lại trong Thiết lập chung.";
        if(assistantWindow==null || assistantWindow.IsDisposed)return;
        if(!assistantButton.Enabled)assistantWindow.Close();
        else assistantWindow.ReloadPreferences();
    }

    sealed class AssistantWindow : Form {
        internal static readonly string[] Suggestions={"Tạo quy trình","Tải video","Kho video","Chỉnh video"};
        internal static readonly string[] Presets={
            "Mở Auto, tạo node tải video từ YouTube.",
            "Tôi muốn tải video. Mở trang tải và xem lựa chọn có sẵn, rồi hỏi thông tin còn thiếu để tiếp tục.",
            "Mở Kho video và xem các video đã tải.",
            "Mở Edit Video và đọc dự án hiện tại."
        };
        static readonly string[] Actions={"Mở Auto","Mở Tải video","Mở Kho video","Mở Edit Video"};

        readonly StudioClone studio;
        readonly Func<string,string> runAction;
        readonly List<string> history=new List<string>();
        readonly Panel messages, chat, log;
        readonly TableLayoutPanel bubbles;
        readonly TextBox prompt, trace;
        readonly Label sourceLabel, state;
        readonly WorkspaceButton send, stop, fresh;
        readonly CheckBox automatic;
        readonly TableLayoutPanel conversation, suggestions;
        readonly Panel activity;
        readonly WorkspaceCard confirmation;
        readonly Label details, session;
        readonly WorkspaceButton launcher, logButton, configure;
        readonly Queue<string> entries=new Queue<string>();
        string pending, connection;
        int unread;
        CancellationTokenSource running;
        bool refreshing;

        internal AssistantWindow(StudioClone owner,Func<string,string> action) {
            studio=owner;runAction=action;Text="AI MCP · Trợ lý Rinachi";
            ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            var screen=Screen.FromControl(owner).WorkingArea;
            Size=new Size(Math.Min(550,screen.Width-24),Math.Min(800,screen.Height-36));
            MinimumSize=new Size(410,500);
            Location=new Point(screen.Right-Width-8,screen.Top+6);
            Font=new Font("Segoe UI",9);ForeColor=Ink;BackColor=Color.FromArgb(22,26,34);
            launcher=SettingsButton("AI",62);
            launcher.Size=new Size(62,62);
            launcher.BackColor=Color.FromArgb(48,56,93);
            launcher.AccessibleName="Mở lại trợ lý AI";
            launcher.Visible=false;
            launcher.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
            launcher.Location=new Point(owner.ClientSize.Width-80,owner.ClientSize.Height-80);
            launcher.Click+=delegate{OpenChat();};
            owner.Controls.Add(launcher);
            FormClosed+=delegate{launcher.Dispose();};
            SizeChanged+=delegate {
                using(var shape=StudioShapes.Round(ClientRectangle,15)) {
                    var old=Region;Region=new Region(shape);
                    if(old!=null)old.Dispose();
                }
            };

            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,Padding=new Padding(13,13,13,12),
                GrowStyle=TableLayoutPanelGrowStyle.FixedSize,RowCount=4};
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,104));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,46));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var hero=new Panel{Dock=DockStyle.Fill,Padding=new Padding(10),Margin=new Padding(0,0,0,7)};
            hero.Paint+=delegate(object sender,PaintEventArgs e) {
                var bounds=hero.ClientRectangle;bounds.Width--;bounds.Height--;
                using(var gradient=new LinearGradientBrush(hero.ClientRectangle,Color.FromArgb(62,50,102),Color.FromArgb(25,63,72),28))
                using(var path=StudioShapes.Round(bounds,13))e.Graphics.FillPath(gradient,path);
                SettingsIcons.Draw(e.Graphics,new Rectangle(15,30,33,33),7,Color.FromArgb(76,61,118));
            };
            var title=SettingsText("Trợ lý Rinachi",14,true);title.Location=new Point(64,31);title.BackColor=Color.Transparent;
            var eyebrow=SettingsText("RINACHI / AI WORKSPACE",8,true);eyebrow.Location=new Point(65,10);eyebrow.BackColor=Color.Transparent;
            var subtitle=SettingsText("Ý tưởng của bạn. Trợ lý thực hiện.",8,false,true);subtitle.Location=new Point(65,67);subtitle.BackColor=Color.Transparent;
            var hide=SettingsButton("–",31);hide.Height=30;hide.AccessibleName="Ẩn chat";
            var close=SettingsButton("×",31);close.Height=30;close.AccessibleName="Đóng và dừng trợ lý";
            hide.Padding=close.Padding=Padding.Empty;
            Point dragStart=Point.Empty;
            MouseEventHandler beginDrag=delegate(object sender,MouseEventArgs e) {
                if(e.Button!=MouseButtons.Left)return;
                dragStart=new Point(Cursor.Position.X-Left,Cursor.Position.Y-Top);
                ((Control)sender).Capture=true;
            };
            MouseEventHandler move=delegate(object sender,MouseEventArgs e) {
                if(e.Button==MouseButtons.Left && ((Control)sender).Capture)
                    Location=new Point(Cursor.Position.X-dragStart.X,Cursor.Position.Y-dragStart.Y);
            };
            foreach(Control area in new Control[]{hero,title,eyebrow,subtitle}) {
                area.MouseDown+=beginDrag;area.MouseMove+=move;area.MouseUp+=delegate(object sender,MouseEventArgs e){((Control)sender).Capture=false;};
            }
            hero.Resize+=delegate{hide.Location=new Point(hero.Width-77,12);close.Location=new Point(hero.Width-39,12);};
            eyebrow.ForeColor=Color.FromArgb(152,219,226);
            hide.Click+=delegate{Hide();launcher.Show();launcher.BringToFront();};
            close.Click+=delegate {
                if(MessageBox.Show(this,"Bạn có muốn đóng và dừng chức năng AI MCP không?\nCác tác vụ do AI khởi tạo sẽ được yêu cầu dừng.","Đóng trợ lý AI",
                    MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)Close();
            };
            hero.Controls.AddRange(new Control[]{title,eyebrow,subtitle,hide,close});layout.Controls.Add(hero,0,0);

            var band=new WorkspaceCard{Dock=DockStyle.Fill,ColumnCount=3,BackColor=PanelColor,Padding=new Padding(8,0,4,0),Margin=new Padding(0,0,0,5)};
            band.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));band.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            band.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            sourceLabel=SettingsText("",8,true);sourceLabel.AutoSize=false;sourceLabel.AutoEllipsis=true;
            sourceLabel.Dock=DockStyle.Fill;sourceLabel.TextAlign=ContentAlignment.MiddleLeft;
            session=SettingsText("",8,false,true);session.Anchor=AnchorStyles.Left;
            configure=SettingsButton("Cấu hình AI",103);configure.Height=29;
            configure.Click+=delegate{studio.ShowSettingsStudio(AssistantSettingsPage);};
            band.Controls.Add(sourceLabel,0,0);band.Controls.Add(session,1,0);band.Controls.Add(configure,2,0);layout.Controls.Add(band,0,1);

            var tab=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
            var assistantTab=SettingsButton("Trợ lý",74);assistantTab.BackColor=Color.FromArgb(66,60,106);assistantTab.Location=new Point(0,2);
            assistantTab.Click+=delegate{log.Hide();};
            logButton=SettingsButton("Nhật ký",100);logButton.LineIcon="list";logButton.Anchor=AnchorStyles.Right|AnchorStyles.Top;
            var toolsButton=SettingsButton("Công cụ MCP",138);toolsButton.LineIcon="nodes";
            tab.Resize+=delegate{
                logButton.Location=new Point(tab.Width-logButton.Width,2);
                toolsButton.Location=new Point(logButton.Left-toolsButton.Width-4,2);
            };
            toolsButton.Click+=delegate{
                using(var inspector=studio.StudioDialog("Công cụ MCP",940,570)){
                    inspector.Controls.Add(Unwrap(McpPage.Create(value=>LibraryPage.SaveFolder(Preference("mcp-url"),value))));
                    inspector.ShowDialog(this);
                }
            };
            logButton.Click+=delegate{log.Visible=!log.Visible;if(log.Visible)log.BringToFront();};
            tab.Controls.AddRange(new Control[]{assistantTab,toolsButton,logButton});layout.Controls.Add(tab,0,2);

            chat=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
            conversation=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Margin=Padding.Empty};
            conversation.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            foreach(int height in new[]{88,0,0,151})conversation.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
            messages=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Margin=new Padding(2,0,1,4),Padding=new Padding(3,0,7,0)};
            bubbles=SettingsStack();messages.Controls.Add(bubbles);conversation.Controls.Add(messages,0,0);
            suggestions=new TableLayoutPanel{ColumnCount=2,RowCount=2,Dock=DockStyle.Fill,Margin=Padding.Empty};
            suggestions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));suggestions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            for(int i=0;i<Suggestions.Length;i++) {
                int index=i;
                var item=SettingsButton(Suggestions[i]);item.Dock=DockStyle.Fill;item.TextAlign=ContentAlignment.MiddleLeft;
                item.LineIcon=new[]{"nodes","download","folder","film"}[i];
                item.Click+=delegate{prompt.Text=Presets[index];prompt.SelectionStart=prompt.TextLength;prompt.Focus();};
                suggestions.Controls.Add(item,i%2,i/2);
            }
            conversation.Controls.Add(suggestions,0,1);
            activity=new Panel{Dock=DockStyle.Fill,Visible=false,BackColor=Color.FromArgb(32,44,54)};
            var processing=SettingsText("Rinachi đang xử lý…",9);
            processing.Location=new Point(10,5);processing.ForeColor=Color.FromArgb(149,213,216);
            activity.Controls.Add(processing);
            activity.Controls.Add(new ProgressBar{Dock=DockStyle.Bottom,Height=4,Style=ProgressBarStyle.Marquee});
            conversation.Controls.Add(activity,0,2);
            confirmation=new WorkspaceCard{Dock=DockStyle.Fill,ColumnCount=1,Visible=false,Padding=new Padding(10,4,10,3),
                BackColor=Color.FromArgb(40,40,60),Rim=Color.FromArgb(142,120,180)};
            SettingsAdd(confirmation,SettingsText("Xác nhận trước khi thực hiện",10,true));
            details=SettingsText("");SettingsAdd(confirmation,details);
            SettingsAdd(confirmation,SettingsText("Chỉ thực hiện các bước bên trên. Bước phát sinh sẽ hỏi lại.",8,false,true));
            var choices=SettingsLine();choices.BackColor=confirmation.BackColor;
            var decline=SettingsButton("Hủy thao tác",116);
            var accept=SettingsButton("Đồng ý thực hiện",155,true);
            decline.Click+=delegate{Resolve(false);};
            accept.Click+=delegate{Resolve(true);};
            choices.Controls.AddRange(new Control[]{decline,accept});SettingsAdd(confirmation,choices);
            conversation.Controls.Add(confirmation,0,3);

            var composer=new WorkspaceCard{Dock=DockStyle.Fill,BackColor=PanelColor,Padding=new Padding(9,6,9,3),Margin=new Padding(0,4,0,0),ColumnCount=1,RowCount=3};
            composer.RowStyles.Add(new RowStyle(SizeType.Percent,100));composer.RowStyles.Add(new RowStyle(SizeType.Absolute,41));composer.RowStyles.Add(new RowStyle(SizeType.Absolute,20));
            prompt=SettingsInput("Bạn muốn Rinachi làm gì?","",true);prompt.MaxLength=32000;prompt.ScrollBars=ScrollBars.None;
            prompt.KeyDown+=delegate(object sender,KeyEventArgs key){
                if(key.KeyCode==Keys.Enter && !key.Shift){key.SuppressKeyPress=true;send.PerformClick();}
            };
            var promptSurface=new SettingsEditSurface(prompt){Dock=DockStyle.Fill,Margin=Padding.Empty,MinimumSize=new Size(0,45)};
            var placeholder=SettingsText("Bạn muốn Rinachi làm gì?\nNhập yêu cầu hoặc dán đường dẫn video…",9,false,true);
            placeholder.Location=new Point(11,8);placeholder.BackColor=SettingsField;
            placeholder.Click+=delegate{prompt.Focus();};
            prompt.TextChanged+=delegate{placeholder.Visible=prompt.TextLength==0;};
            promptSurface.Controls.Add(placeholder);placeholder.BringToFront();
            composer.Controls.Add(promptSurface,0,0);
            var commands=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=1,Margin=Padding.Empty,BackColor=PanelColor};
            for(int i=0;i<5;i++)commands.ColumnStyles.Add(new ColumnStyle(i==2?SizeType.Percent:SizeType.AutoSize,i==2?100:0));
            fresh=SettingsButton("Cuộc mới",106);fresh.LineIcon="reset";fresh.Height=34;fresh.Click+=delegate{NewChat();};
            automatic=new CheckBox{Appearance=Appearance.Button,FlatStyle=FlatStyle.Flat,AutoSize=false,
                Width=113,Height=32,Margin=new Padding(3,4,0,0),TextAlign=ContentAlignment.MiddleCenter,AccessibleName="Tự thực hiện yêu cầu"};
            automatic.FlatAppearance.BorderSize=0;
            automatic.CheckedChanged+=delegate {
                PaintAutomatic();
                if(refreshing)return;
                try{LibraryPage.SaveFolder(Preference("assistant-auto"),automatic.Checked?"1":"0");}
                catch(Exception error){ReloadPreferences();Append("Rinachi AI",error.Message);}
            };
            stop=SettingsButton("Dừng",70);stop.Height=34;stop.Click+=delegate{Stop();};
            send=SettingsButton("Gửi",72,true);send.LineIcon="send";send.Height=34;send.Click+=async delegate{await SendPrompt();};
            commands.Controls.Add(fresh,0,0);commands.Controls.Add(automatic,1,0);
            commands.Controls.Add(stop,3,0);commands.Controls.Add(send,4,0);
            composer.Controls.Add(commands,0,1);
            var shortcut=SettingsText("Enter để gửi · Shift + Enter để xuống dòng",8,false,true);shortcut.Margin=Padding.Empty;composer.Controls.Add(shortcut,0,2);
            send.BackColor=Color.FromArgb(99,91,171);send.ForeColor=Color.White;
            stop.BackColor=Color.FromArgb(56,46,65);stop.ForeColor=Color.FromArgb(241,194,208);
            conversation.Controls.Add(composer,0,4);chat.Controls.Add(conversation);

            log=new Panel{Visible=false,BackColor=PanelColor,Padding=new Padding(12),Width=375,Anchor=AnchorStyles.Left|AnchorStyles.Top};
            var logLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4};
            logLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));logLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            logLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,38));logLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,29));
            logLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));logLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,25));
            logLayout.Controls.Add(SettingsText("Nhật ký hoạt động",11,true),0,0);
            var closeLog=SettingsButton("×",35);closeLog.Height=30;closeLog.Padding=Padding.Empty;closeLog.AccessibleName="Đóng Nhật ký";
            closeLog.Click+=delegate{log.Hide();};logLayout.Controls.Add(closeLog,1,0);
            state=SettingsText("Sẵn sàng",9);logLayout.Controls.Add(state,0,1);logLayout.SetColumnSpan(state,2);
            trace=SettingsInput("Nhật ký hoạt động","",true);trace.ReadOnly=true;trace.ScrollBars=ScrollBars.Vertical;
            StudioShapes.ThemeNativeDark(trace,messages);
            state.ForeColor=Color.FromArgb(155,218,224);
            log.BackColor=Color.FromArgb(28,36,52);
            log.VisibleChanged+=delegate{SettingsSelect(logButton,log.Visible);};
            var traceSurface=new SettingsEditSurface(trace){Dock=DockStyle.Fill};
            logLayout.Controls.Add(traceSurface,0,2);logLayout.SetColumnSpan(traceSurface,2);
            var logTip=SettingsText("Có thể xem nhật ký khi AI đang chạy.",8,false,true);
            logLayout.Controls.Add(logTip,0,3);logLayout.SetColumnSpan(logTip,2);
            log.Controls.Add(logLayout);chat.Controls.Add(log);log.BringToFront();
            chat.Resize+=delegate{
                int width=Math.Min(400,Math.Max(200,chat.Width-32));
                log.SetBounds(chat.Width-width,0,width,chat.Height);
            };
            layout.Controls.Add(chat,0,3);Controls.Add(layout);
            FormClosing+=delegate{pending=null;if(running!=null)running.Cancel();};
            using(var silhouette=StudioShapes.Round(ClientRectangle,15))Region=new Region(silhouette);
            ReloadPreferences();NewChat();
        }

        internal void OpenChat() {
            launcher.Hide();unread=0;launcher.Text="AI";launcher.AccessibleDescription="Mở lại trợ lý AI";
            if(!Visible)Show(studio);
            Activate();prompt.Focus();
        }
        void UpdateJob() {
            bool busy=running!=null||pending!=null;
            send.Enabled=fresh.Enabled=automatic.Enabled=configure.Enabled=!busy;
            stop.Enabled=busy&&!(running!=null&&running.IsCancellationRequested);
            activity.Visible=running!=null&&pending==null;
            confirmation.Visible=pending!=null;
            conversation.RowStyles[2].Height=running!=null&&pending==null?40:0;
            conversation.RowStyles[3].Height=pending!=null?155:0;
            session.Text=pending!=null?"Chờ xác nhận":running!=null?"Đang trả lời…":
                AssistantSource.Current.ChatReady?"Dùng chung Cấu hình AI":"Chưa kết nối";
        }
        internal void ReloadPreferences() {
            var source=AssistantSource.Current;
            string next=source.Id+"\n"+source.BaseUrl+"\n"+source.Model;
            if(connection!=null&&connection!=next){
                Stop();history.Clear();
                Log("Đã đổi nguồn hoặc model AI.");
            }
            connection=next;
            sourceLabel.Text=source.Name+" · "+(source.Web?"Phiên Web":source.ChatReady?source.Model:"Chưa cấu hình");
            refreshing=true;automatic.Checked=AssistantSource.Automatic;refreshing=false;PaintAutomatic();
            UpdateJob();
        }
        void PaintAutomatic() {
            automatic.Text=automatic.Checked?"Tự làm: Bật":"Tự làm: Tắt";
            automatic.BackColor=automatic.Checked?Color.FromArgb(34,67,63):SettingsField;automatic.ForeColor=Ink;
            automatic.FlatAppearance.CheckedBackColor=automatic.BackColor;
            automatic.FlatAppearance.MouseOverBackColor=ControlPaint.Light(automatic.BackColor,0.13f);
        }
        void Log(string text) {
            state.Text=text;
            entries.Enqueue(DateTime.Now.ToString("HH:mm:ss")+"  "+text.Replace('\r',' ').Replace('\n',' '));
            if(entries.Count>500)entries.Dequeue();
            trace.Lines=entries.ToArray();trace.SelectionStart=trace.TextLength;trace.ScrollToCaret();
        }
        void Append(string author,string text,Control action=null) {
            bool user=author=="Bạn";
            if(!user&&launcher.Visible){
                unread++;launcher.Text="AI "+(unread>99?"99+":unread.ToString());
                launcher.AccessibleDescription=unread+" tin chưa đọc";
            }
            var bubble=new WorkspaceCard{AutoSize=true,ColumnCount=1,Padding=new Padding(10,5,10,4),
                BackColor=user?Color.FromArgb(63,66,110):Color.FromArgb(35,43,55),
                Margin=new Padding(user?62:2,3,user?2:34,7)};
            var label=SettingsText(text,10);
            label.MaximumSize=new Size(Math.Max(160,messages.Width-120),0);
            var heading=SettingsLine();heading.BackColor=bubble.BackColor;
            var avatar=SettingsText(user?"B":"AI",8,true);
            avatar.AutoSize=false;avatar.Size=new Size(24,22);avatar.TextAlign=ContentAlignment.MiddleCenter;
            avatar.BackColor=user?Color.FromArgb(91,75,135):Color.FromArgb(37,69,76);
            var sender=SettingsText(author,8,true);sender.ForeColor=Color.FromArgb(199,193,238);
            sender.Margin=new Padding(7,6,9,0);
            heading.Controls.AddRange(new Control[]{avatar,sender,SettingsText(DateTime.Now.ToString("HH:mm"),8,false,true)});
            SettingsAdd(bubble,heading);
            SettingsAdd(bubble,label);
            if(action!=null)SettingsAdd(bubble,action);
            SettingsAdd(bubbles,bubble);messages.ScrollControlIntoView(bubble);
        }
        void NewChat() {
            if(running!=null||pending!=null)return;
            history.Clear();prompt.Clear();trace.Clear();entries.Clear();
            suggestions.Show();conversation.RowStyles[1].Height=88;
            while(bubbles.Controls.Count>0)bubbles.Controls[0].Dispose();
            bubbles.RowStyles.Clear();bubbles.RowCount=0;
            Append("Rinachi AI","Xin chào! Bạn muốn tôi giúp việc gì trong Rinachi? Nguồn AI được lấy từ Cấu hình AI.");
            state.Text="Sẵn sàng";UpdateJob();prompt.Focus();
        }
        void Stop() {
            if(pending!=null){Resolve(false);return;}
            if(running==null || running.IsCancellationRequested)return;
            running.Cancel();stop.Enabled=false;Log("Đang dừng…");
        }
        void Remember(string who,string text) {
            history.Add(who+": "+text.Substring(0,Math.Min(text.Length,1600)));
            if(history.Count>12)history.RemoveAt(0);
        }
        async Task SendPrompt() {
            var input=prompt.Text.Trim();
            if(input.Length==0 || running!=null || pending!=null || !AssistantSource.Enabled)return;
            if(input.Length>16000){Append("Rinachi AI","Yêu cầu tối đa 16.000 ký tự mỗi lượt.");return;}
            suggestions.Hide();conversation.RowStyles[1].Height=0;
            var source=AssistantSource.Current;
            var request=AssistantReply.BuildPrompt(history,input,true);
            prompt.Clear();Append("Bạn",input);Remember("Bạn",input);
            string normalized=Regex.Replace(input.ToLowerInvariant().Normalize(NormalizationForm.FormD),@"\p{Mn}","").Replace('đ','d');
            normalized=Regex.Replace(normalized,@"\s+"," ");
            if(source.Web&&Regex.IsMatch(normalized,@"^(hi|chao ban|hello|hey|xin chao ban|chao|chao rinachi|xin chao)[.!?]*$")){
                Append("Rinachi AI","Chào bạn! Bạn muốn mình giúp gì trong Rinachi?");
                return;
            }
            const string downloaded=@"(?:danh sach )?(?:cac )?video da tai";
            if(Regex.IsMatch(normalized,@"^(?:hay |giup toi )?(?:mo kho video(?: va xem "+downloaded+
                @")?|xem (?:kho video|"+downloaded+@"))(?: giup toi| nhe| di)?[.!]*$")){
                Execute("open-library");return;
            }
            if(!source.ChatReady) {
                var setup=SettingsButton("Thiết lập AI",125);
                setup.Click+=delegate{studio.ShowSettingsStudio(AssistantSettingsPage);};
                Append("Rinachi AI","Mở Cấu hình AI để kiểm tra kết nối và chọn model chat cho "+source.Name+".",setup);
                Log("Nguồn AI chưa cấu hình");return;
            }
            var job=new CancellationTokenSource();running=job;
            UpdateJob();
            Log("Đang chờ "+source.Name+"…");
            try {
                var reply=await Task.Run(()=>source.ReplyToAssistant(request,job.Token));
                if(!IsDisposed && !job.IsCancellationRequested && AssistantSource.Enabled && source==AssistantSource.Current)
                    HandleReply(AssistantReply.Parse(reply));
            } catch(OperationCanceledException) {
                if(!IsDisposed)Log("Đã dừng.");
            } catch(Exception error) {
                if(!IsDisposed){
                    Append("Rinachi AI",error.Message+(source.Web?" Nếu cần đăng nhập hoặc xác minh, hãy mở phiên riêng của nguồn trong Cấu hình AI.":""));
                    Log("Yêu cầu chưa hoàn thành.");
                }
            } finally {
                running=null;job.Dispose();
                if(!IsDisposed)UpdateJob();
            }
        }
        void HandleReply(AssistantReply reply) {
            var id=reply.Action;
            if(!string.IsNullOrWhiteSpace(reply.Text))Remember("Rinachi AI",reply.Text);
            if(id==null){Append("Rinachi AI",reply.Text);Log("Đã nhận câu trả lời.");return;}
            int index=Array.IndexOf(AssistantReply.Actions,id);
            if(automatic.Checked) {
                Append("Rinachi AI",reply.Text);Execute(id);
                return;
            }
            pending=id;details.Text=Actions[index];UpdateJob();
            Append("Rinachi AI",reply.Text);
            Log("Đang chờ xác nhận.");
        }
        void Resolve(bool accepted) {
            if(pending==null)return;
            string action=pending;pending=null;UpdateJob();
            if(accepted)Execute(action);
            else {
                Append("Rinachi AI","Đã hủy. Chưa thực hiện các thao tác đang chờ xác nhận.");
                Log("Đã hủy thao tác.");
            }
        }
        void Execute(string id) {
            if(!AssistantSource.Enabled)return;
            try{string result=runAction(id);Remember("Rinachi AI",result);Append("Rinachi AI",result);Log(result);}
            catch(Exception error){Append("Rinachi AI",error.Message);Log("Thao tác chưa hoàn thành.");}
        }
    }
}
