using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class StudioClone {
    sealed class SpeechQueue : IDisposable {
        internal sealed class Item {
            internal string Name, State="Đang chờ", Details;
            internal Func<CancellationToken,string> Work;
            public override string ToString(){return State+"   ·   "+Name+(Details==null?"":"   ·   "+Details);}
        }
        readonly List<Item> items=new List<Item>();
        CancellationTokenSource running;
        internal bool Busy {get{return running!=null;}}
        internal event Action Changed;
        internal int Count {get{return items.Count(item=>item.State!="Hoàn tất");}}
        internal bool Full {get{return Count>=5;}}
        void Refresh(){if(Changed!=null)Changed();}
        internal void Add(Item item) {
            if(Full)throw new InvalidOperationException("Hàng đợi đã đủ 5 mục.");
            items.Add(item);Refresh();
        }
        internal async Task Execute(Item direct=null) {
            if(Busy)return;
            var job=new CancellationTokenSource();running=job;Refresh();
            try {
                var work=direct==null?items.Where(x=>x.State=="Đang chờ" || x.State=="Lỗi").ToArray():new[]{direct};
                foreach(var item in work) {
                    if(job.IsCancellationRequested)break;
                    item.State="Đang xử lý";item.Details=null;Refresh();
                    try {
                        item.Details=await Task.Run(()=>item.Work(job.Token));
                        item.State="Hoàn tất";
                    } catch(OperationCanceledException){item.State="Đang chờ";item.Details="Đã dừng";}
                      catch(Exception error){item.State="Lỗi";item.Details=error.Message;}
                    Refresh();
                }
            } finally {running=null;job.Dispose();Refresh();}
        }
        internal void Stop(){if(running!=null)running.Cancel();}
        public void Dispose(){Stop();}

        internal void Open(StudioClone owner,string type) {
            using(var dialog=owner.StudioDialog("Hàng đợi "+type,820,650)) {
                var panel=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=4,ColumnCount=1,Padding=new Padding(20),BackColor=Canvas};
                panel.RowStyles.Add(new RowStyle(SizeType.Absolute,44));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,31));
                panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
                var title=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
                title.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));title.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                var position=SettingsText("");title.Controls.Add(SettingsText("Hàng đợi "+type,17,true),0,0);title.Controls.Add(position,1,0);
                panel.Controls.Add(title,0,0);
                panel.Controls.Add(SettingsText("Mỗi mục giữ nội dung và thiết lập riêng khi được thêm.",9,false,true),0,1);
                var list=new ListBox{Dock=DockStyle.Fill,BackColor=Canvas,ForeColor=Ink,BorderStyle=BorderStyle.None,
                    Font=new Font("Segoe UI",10),IntegralHeight=false,HorizontalScrollbar=true,AccessibleName="Danh sách hàng đợi "+type};
                var center=new Panel{Dock=DockStyle.Fill};
                var empty=new Label{Text="Hàng đợi đang trống\r\nThêm một tác vụ từ trang làm việc để bắt đầu.",ForeColor=Muted,
                    Dock=DockStyle.Top,Height=44,TextAlign=ContentAlignment.TopCenter};
                center.Controls.Add(list);center.Controls.Add(empty);panel.Controls.Add(center,0,2);
                var actions=SettingsLine();actions.FlowDirection=FlowDirection.RightToLeft;actions.Dock=DockStyle.Fill;actions.BackColor=Canvas;
                var close=SettingsButton("Đóng",72);var start=SettingsButton("Chạy hàng đợi",130,true);
                var stop=SettingsButton("Dừng",78);var remove=SettingsButton("Bỏ mục",88);var clear=SettingsButton("Xóa hàng đợi",119);
                actions.Controls.AddRange(new Control[]{close,start,stop,remove,clear});panel.Controls.Add(actions,0,3);
                Action show=delegate {
                    var selected=list.SelectedItem;
                    list.BeginUpdate();list.Items.Clear();list.Items.AddRange(items.ToArray());
                    if(selected!=null)list.SelectedItem=selected;
                    list.EndUpdate();position.Text=Count+" / 5 vị trí";empty.Visible=items.Count==0;list.Visible=!empty.Visible;
                    start.Enabled=!Busy && Count>0;stop.Enabled=Busy;clear.Enabled=!Busy && items.Count>0;
                    remove.Enabled=!Busy && list.SelectedIndex>=0;
                };
                list.SelectedIndexChanged+=delegate{remove.Enabled=!Busy && list.SelectedIndex>=0;};
                start.Click+=async delegate{await Execute();};stop.Click+=delegate{Stop();};
                remove.Click+=delegate {if(!Busy && list.SelectedItem is Item){items.Remove((Item)list.SelectedItem);Refresh();}};
                clear.Click+=delegate {
                    if(!Busy && MessageBox.Show(dialog,"Xóa các mục trong hàng đợi? Các tệp đã tạo vẫn được giữ.",
                        "Hàng đợi "+type,MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes){items.Clear();Refresh();}
                };
                close.Click+=delegate{dialog.Close();};
                dialog.CancelButton=close;dialog.Controls.Add(panel);Changed+=show;show();
                try{dialog.ShowDialog(owner);}finally{Changed-=show;}
            }
        }
    }

    static TableLayoutPanel SpeechLayout(float left) {
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=2,BackColor=Canvas};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,left));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100-left));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,73));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        return layout;
    }
    static WorkspaceButton SpeechHeading(TableLayoutPanel layout,string name,string detail,int icon,Color badge,SpeechQueue queue,Action open) {
        var header=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Canvas};
        header.Paint+=delegate(object sender,PaintEventArgs e){SettingsIcons.Draw(e.Graphics,new Rectangle(8,13,34,34),icon,badge);};
        var title=SettingsText(name,19,true);title.Location=new Point(55,6);header.Controls.Add(title);
        var description=SettingsText(detail,9,false,true);description.Location=new Point(56,39);header.Controls.Add(description);
        var button=SettingsButton("",139);button.LineIcon="list";button.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        header.Resize+=delegate{button.Location=new Point(Math.Max(5,header.Width-button.Width-8),10);};
        Action refresh=()=>button.Text="Hàng đợi  "+queue.Count+" / 5";
        queue.Changed+=refresh;refresh();button.Click+=delegate{open();};header.Controls.Add(button);button.BringToFront();
        layout.Controls.Add(header,0,0);layout.SetColumnSpan(header,2);return button;
    }

    static FlowLayoutPanel SpeechActions(Color background,params Control[] controls) {
        var buttons=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=true,BackColor=background,Margin=Padding.Empty};
        buttons.Controls.AddRange(controls);return buttons;
    }
}

internal sealed class SpeechEditor : TextBox {
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Auto)]
    static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
    internal SpeechEditor() {
        Multiline=true;ScrollBars=ScrollBars.None;BorderStyle=BorderStyle.None;
        ForeColor=Color.FromArgb(225,232,248);
    }
    protected override void WndProc(ref Message message) {
        if(message.Msg==0x020A) {
            short delta=unchecked((short)(message.WParam.ToInt64()>>16));
            SendMessage(Handle,0x00B6,IntPtr.Zero,new IntPtr(-delta/40));
            return;
        }
        base.WndProc(ref message);
    }
}
