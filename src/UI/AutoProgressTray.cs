using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class StudioClone {
    sealed class AutoProgressTray : TableLayoutPanel {
        readonly WorkspaceButton[] tabs;
        readonly Panel[] pages;
        readonly ListView progress, plans, history;
        readonly Dictionary<string,ListViewItem> progressRows=new Dictionary<string,ListViewItem>();
        ScheduleBook book;
        readonly Func<bool> canManageSchedule;
        readonly Func<bool> isRunning;
        readonly WorkspaceButton openPlan, removePlan, stopPlan, openOutput, openRoute;
        readonly CheckBox skip, nextItem;
        readonly Label scheduleNote;
        readonly ComboBox retries;
        bool refreshing;
        string planFingerprint;
        int active;
        internal event Action CloseRequested;
        internal event Action<ScheduledFlow> OpenRequested;
        internal event Action<string> Error;

        internal AutoProgressTray(ScheduleBook book,string scheduleError,Func<bool> isRunning,Func<bool> canManageSchedule,
            Func<string,int,int,Form> createDialog) {
            this.book=book;this.isRunning=isRunning;this.canManageSchedule=canManageSchedule;
            Dock=DockStyle.Fill;BackColor=Canvas;Margin=new Padding(0,3,0,0);Padding=Padding.Empty;
            ColumnCount=1;RowCount=2;AccessibleName="Tiến độ và lịch sử Auto";Visible=false;
            RowStyles.Add(new RowStyle(SizeType.Absolute,37));RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=Canvas};
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,112));
            var tabBar=new FlowLayoutPanel{Dock=DockStyle.Fill,BackColor=Canvas,WrapContents=false,Margin=Padding.Empty,Padding=Padding.Empty};
            string[] labels={"Tiến độ từng tập","Hàng đợi và lịch chạy","Lịch sử và thanh toán"};
            int[] widths={127,153,156};
            tabs=labels.Select((name,index)=>{
                var button=SettingsButton(name,widths[index]);
                button.Height=33;button.Padding=new Padding(3,0,3,0);button.Margin=new Padding(0,0,2,0);button.AccessibleRole=AccessibleRole.PageTab;
                return button;
            }).ToArray();
            tabBar.Controls.AddRange(tabs);
            var close=SettingsButton("Đóng bảng",108);close.LineIcon="list";close.Height=32;close.Padding=new Padding(2);
            close.Click+=delegate{if(CloseRequested!=null)CloseRequested();};
            header.Controls.Add(tabBar,0,0);header.Controls.Add(close,1,0);Controls.Add(header,0,0);

            var body=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
            progress=Table(new[]{"Tệp/tập","Bước","Trạng thái","Chi tiết"},new[]{.24,.21,.14,.41});
            plans=Table(new[]{"Quy trình","Loại","Lần tiếp theo","Trạng thái"},new[]{.28,.18,.21,.33});
            history=Table(new[]{"Thời gian","Quy trình","Trạng thái","Tệp/tập","Credit đã trả"},new[]{.19,.29,.30,.09,.13});
            openPlan=TrayButton("Mở sơ đồ đã chọn",147,"folder");
            removePlan=TrayButton("Bỏ mục đã chọn",137,"trash");
            stopPlan=TrayButton("Tắt lịch",77);
            skip=new CheckBox{Text="Bỏ qua phần đã xử lý",AutoSize=true,ForeColor=Ink,Margin=new Padding(7,9,6,0)};
            nextItem=new CheckBox{Text="Tiếp tục các tập khác khi lỗi",Checked=ReadPreference("auto-continue-errors")!="0",
                AutoSize=true,ForeColor=Ink,Margin=new Padding(7,9,3,0)};
            retries=SettingsCombo("Số lần thử lại","0","1","2","3");retries.Width=53;retries.Margin=new Padding(1,4,1,0);
            int limit;
            if(int.TryParse(ReadPreference("auto-local-retries"),out limit))retries.SelectedIndex=Math.Max(0,Math.Min(3,limit));
            var retryLabel=SettingsText("Thử lại",8,false,true);retryLabel.Margin=new Padding(7,9,1,0);
            var help=new ToolTip();help.SetToolTip(retries,"Số lần thử lại cho bước chuyển mã, STT, TTS hoặc kết xuất. Bước đăng video không tự thử lại.");
            Disposed+=delegate{help.Dispose();};
            nextItem.CheckedChanged+=delegate{SavePreferenceValue("auto-continue-errors",nextItem.Checked?"1":"0");};
            retries.SelectedIndexChanged+=delegate{SavePreferenceValue("auto-local-retries",retries.SelectedIndex.ToString());};
            var queueActions=Row(openPlan,removePlan,stopPlan,skip,nextItem,retryLabel,retries);
            scheduleNote=SettingsText(scheduleError??"",8,false,true);
            scheduleNote.MaximumSize=new Size(330,0);scheduleNote.Visible=!string.IsNullOrEmpty(scheduleError);
            queueActions.Controls.Add(scheduleNote);

            var reload=TrayButton("Làm mới",105,"reset");
            openOutput=TrayButton("Mở thư mục lượt chạy",172,"folder");openOutput.Enabled=false;
            openRoute=TrayButton("Xem luồng đã chạy",156,"nodes");openRoute.Enabled=false;
            var credit=SettingsText("Lịch sử cục bộ · chưa liên kết số dư",8,false,true);credit.Margin=new Padding(11,9,0,0);
            reload.Click+=delegate{ReloadHistory();};
            history.SelectedIndexChanged+=delegate{UpdateHistoryActions();};
            openRoute.Click+=delegate {
                var row=Selected<AutoRunRecord>(history);
                if(row==null||string.IsNullOrWhiteSpace(row.Route))return;
                using(var dialog=createDialog("Luồng đã chạy",820,500)) {
                    var panel=Card();panel.RowCount=3;
                    panel.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
                    panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                    panel.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
                    panel.Controls.Add(SettingsText(row.Name+" · "+row.Status,11,true),0,0);
                    var text=new SpeechEditor{Dock=DockStyle.Fill,ReadOnly=true,BackColor=Canvas,AccessibleName="Kết nối của lượt chạy",Text=row.Route};
                    panel.Controls.Add(new SettingsEditSurface(text){Dock=DockStyle.Fill},0,1);
                    var closeDialog=SettingsButton("Đóng",87);closeDialog.Click+=delegate{dialog.Close();};
                    panel.Controls.Add(SpeechActions(PanelColor,closeDialog),0,2);dialog.Controls.Add(panel);dialog.CancelButton=closeDialog;
                    dialog.ShowDialog(this);
                }
            };
            openOutput.Click+=delegate{
                var row=Selected<AutoRunRecord>(history);
                if(row==null||!Directory.Exists(row.Output))return;
                try{Process.Start(new ProcessStartInfo(row.Output){UseShellExecute=true});}catch(Exception error){Report(error);}
            };

            pages=new[]{CardFor(progress),CardFor(plans,queueActions),CardFor(history,Row(reload,openOutput,openRoute,credit))};
            foreach(var page in pages)body.Controls.Add(page);
            for(int i=0;i<tabs.Length;i++){int index=i;tabs[i].Click+=delegate{SelectTab(index);};}
            Controls.Add(body,0,1);
            plans.SelectedIndexChanged+=delegate{UpdatePlanActions();};
            openPlan.Click+=delegate{
                var item=Selected<ScheduledFlow>(plans);
                if(item!=null&&OpenRequested!=null)OpenRequested(item);
            };
            stopPlan.Click+=delegate{
                var item=Selected<ScheduledFlow>(plans);if(item==null||item.State=="Đang chạy")return;
                bool was=item.Schedule.Enabled;string old=item.State;
                item.Schedule.Enabled=false;item.State="Đã tắt";
                try{book.Save();}catch(Exception error){item.Schedule.Enabled=was;item.State=old;Report(error);}
                RefreshPlans();
            };
            removePlan.Click+=delegate{
                var item=Selected<ScheduledFlow>(plans);if(item==null||item.State=="Đang chạy")return;
                int index=book.Plans.IndexOf(item);if(index<0)return;
                book.Plans.RemoveAt(index);
                try{book.Save();}catch(Exception error){book.Plans.Insert(index,item);Report(error);}
                RefreshPlans();
            };
            skip.CheckedChanged+=delegate {
                var item=Selected<ScheduledFlow>(plans);
                if(refreshing||item==null||item.State=="Đang chạy")return;
                bool was=item.Schedule.SkipProcessed;item.Schedule.SkipProcessed=skip.Checked;
                try{book.Save();}catch(Exception error){item.Schedule.SkipProcessed=was;Report(error);}
                UpdatePlanActions();
            };
            SelectTab(0);
        }

        internal bool ContinueOnError{get{return nextItem.Checked;}}
        internal int RetryCount{get{return retries.SelectedIndex;}}
        internal void SetScheduleBook(ScheduleBook replacement) {
            book=replacement;planFingerprint=null;scheduleNote.Hide();RefreshPlans();
        }
        void SavePreferenceValue(string key,string value) {
            try{LibraryPage.SaveFolder(Preference(key),value);}catch(Exception error){Report(error);}
        }
        void Report(Exception error){if(Error!=null)Error(error.Message);}
        static T Selected<T>(ListView list) where T:class {
            return list.SelectedItems.Count==0?null:list.SelectedItems[0].Tag as T;
        }
        internal void SelectTab(int index) {
            active=index;
            for(int i=0;i<tabs.Length;i++){
                var button=tabs[i];
                button.BackColor=i==index?SettingsSelection:PanelColor;
                button.ForeColor=i==index?Ink:Muted;
                button.CleanOutline=false;button.FlatAppearance.BorderColor=i==index?Color.FromArgb(88,117,160):SettingsBorder;
                button.FlatAppearance.BorderSize=1;button.Invalidate();pages[i].Visible=i==index;
            }
            pages[index].BringToFront();
            if(index==1)RefreshPlans();
            if(index==2)ReloadHistory();
        }

        internal void StartProgress() {
            progressRows.Clear();
            progress.Items.Clear();
            RefreshPlans();
        }
        internal void Record(AutoStepProgress step) {
            ListViewItem row;
            string[] cells={step.File,step.Step,step.Status,step.Detail};
            if(!progressRows.TryGetValue(step.Key,out row)) {
                if(progressRows.Count>=3000) {
                    progressRows.Remove((string)progress.Items[0].Tag);progress.Items.RemoveAt(0);
                }
                    row=new ListViewItem(cells){Tag=step.Key,ToolTipText=step.Detail};
                progressRows.Add(step.Key,row);progress.Items.Add(row);
                if(Visible&&active==0)row.EnsureVisible();
            } else {
                for(int i=0;i<cells.Length;i++)row.SubItems[i].Text=cells[i];
                row.ToolTipText=step.Detail;
            }
        }

        internal void RefreshPlans() {
            if(book==null){UpdatePlanActions();return;}
            var chosen=Selected<ScheduledFlow>(plans);
            var next=string.Join("|",book.Plans.Select(plan=>plan.Id+":"+plan.State+":"+plan.Schedule.Enabled+":"+plan.NextUtc));
            if(next!=planFingerprint) {
                planFingerprint=next;refreshing=true;plans.BeginUpdate();
                try {
                    plans.Items.Clear();
                    foreach(var plan in book.Plans) {
                        var due=plan.Schedule.Enabled&&plan.NextUtc.HasValue?plan.NextUtc.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm"):"—";
                        var row=new ListViewItem(new[]{plan.Name,ScheduleModeName(plan.Schedule.Mode),due,plan.State}){Tag=plan};
                        plans.Items.Add(row);if(plan==chosen)row.Selected=true;
                    }
                }finally{plans.EndUpdate();refreshing=false;}
            }
            UpdatePlanActions();
        }
        void UpdatePlanActions() {
            if(refreshing)return;
            var item=Selected<ScheduledFlow>(plans);
            bool allowed=book!=null&&item!=null&&item.State!="Đang chạy";
            openPlan.Enabled=allowed&&!isRunning();
            bool editable=allowed&&canManageSchedule();
            stopPlan.Enabled=editable&&item.Schedule.Enabled;
            skip.Enabled=removePlan.Enabled=editable;
            refreshing=true;skip.Checked=item!=null&&item.Schedule.SkipProcessed;refreshing=false;
        }
        internal void ReloadHistory() {
            try {
                var rows=AutoRunRecord.Load();
                var selected=Selected<AutoRunRecord>(history);
                history.BeginUpdate();
                try {
                    history.Items.Clear();
                    foreach(var run in rows) {
                        var item=new ListViewItem(new[]{run.StartedUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),run.Name,run.Status,
                            run.Files.ToString(),"—"}){Tag=run};
                        history.Items.Add(item);if(selected!=null&&run.Id==selected.Id)item.Selected=true;
                    }
                    UpdateHistoryActions();
                }finally{history.EndUpdate();}
            }catch(Exception error){Report(error);}
        }
        void UpdateHistoryActions() {
            var run=Selected<AutoRunRecord>(history);
            openOutput.Enabled=run!=null&&Directory.Exists(run.Output);
            openRoute.Enabled=run!=null&&!string.IsNullOrWhiteSpace(run.Route);
        }
        static WorkspaceButton TrayButton(string text,int width,string icon=null) {
            var button=SettingsButton(text,width);button.LineIcon=icon;button.Height=32;button.Padding=new Padding(2);
            return button;
        }
        static FlowLayoutPanel Row(params Control[] controls) {
            var row=new FlowLayoutPanel{Dock=DockStyle.Fill,BackColor=PanelColor,WrapContents=true,AutoScroll=true,Margin=Padding.Empty,Padding=Padding.Empty};
            StudioShapes.ThemeNativeDark(row);row.Controls.AddRange(controls);return row;
        }
        static Panel CardFor(ListView table,Control footer=null) {
            var page=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Canvas};
            var frame=new WorkspaceCard{Dock=DockStyle.Fill,ColumnCount=1,RowCount=footer==null?2:3,BackColor=PanelColor,
                Margin=Padding.Empty,Padding=new Padding(8,7,8,6)};
            frame.RowStyles.Add(new RowStyle(SizeType.Absolute,27));
            frame.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var heading=new Panel{Dock=DockStyle.Fill,BackColor=SettingsField,Margin=Padding.Empty,AccessibleName="Tiêu đề bảng"};
            heading.Paint+=(sender,args)=>{
                int x=0;
                foreach(ColumnHeader column in table.Columns) {
                    DrawCell(args.Graphics,column.Text,table.Font,new Rectangle(x,0,column.Width,heading.Height),Muted);
                    x+=column.Width;
                }
            };
            table.Resize+=delegate{heading.Invalidate();};
            frame.Controls.Add(heading,0,0);
            frame.Controls.Add(table,0,1);
            if(footer!=null) {
                frame.RowStyles.Add(new RowStyle(SizeType.Absolute,38));frame.Controls.Add(footer,0,2);
            }
            page.Controls.Add(frame);return page;
        }
        static ListView Table(string[] names,double[] shares) {
            var list=new ListView{Dock=DockStyle.Fill,View=View.Details,BackColor=PanelColor,ForeColor=Ink,FullRowSelect=true,MultiSelect=false,
                OwnerDraw=true,GridLines=false,BorderStyle=BorderStyle.None,HideSelection=false,Margin=Padding.Empty,
                HeaderStyle=ColumnHeaderStyle.None,ShowItemToolTips=true,Font=new Font("Segoe UI",9)};
            StudioShapes.ThemeNativeDark(list);
            var heights=new ImageList{ImageSize=new Size(1,26)};list.SmallImageList=heights;
            list.Disposed+=delegate{heights.Dispose();};
            for(int i=0;i<names.Length;i++)list.Columns.Add(names[i],100);
            list.Resize+=delegate {
                int width=Math.Max(310,list.ClientSize.Width-21);
                for(int i=0;i<shares.Length;i++)list.Columns[i].Width=Math.Max(27,(int)(width*shares[i]));
            };
            list.DrawSubItem+=(sender,args)=>{
                var background=args.Item.Selected?SettingsSelection:args.ItemIndex%2==0?PanelColor:Color.FromArgb(24,30,39);
                using(var fill=new SolidBrush(background))args.Graphics.FillRectangle(fill,args.Bounds);
                Color text=Ink;
                if(args.SubItem.Text=="Hoàn tất")text=Color.FromArgb(143,216,185);
                else if(args.SubItem.Text=="Lỗi"||args.SubItem.Text.StartsWith("Lỗi ·",StringComparison.Ordinal))text=Color.FromArgb(236,156,157);
                else if(args.SubItem.Text=="Đang chạy"||args.SubItem.Text=="Thử lại")text=Color.FromArgb(233,197,136);
                DrawCell(args.Graphics,args.SubItem.Text,list.Font,args.Bounds,text);
            };
            return list;
        }
        static void DrawCell(Graphics canvas,string text,Font font,Rectangle bounds,Color color) {
            bounds.Inflate(-7,0);
            if(bounds.Width>0)TextRenderer.DrawText(canvas,text,font,bounds,color,
                TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
        }
    }
}
