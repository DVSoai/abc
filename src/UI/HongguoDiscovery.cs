using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class StudioClone {
    Panel BuildHongguoDiscovery(Action<string,string> enqueue,Action<string> import,Action<Action> bindFind) {
        var host=new Panel{Dock=DockStyle.Fill,BackColor=Canvas};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(0,1,0,0)};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,57));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
        var filters=Card();
        filters.RowCount=1;filters.ColumnCount=2;filters.Padding=new Padding(8,2,8,2);
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,182));
        var types=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true,Margin=Padding.Empty};
        var typeLabel=Caption("Thể loại",9,false);typeLabel.Margin=new Padding(3,9,9,0);
        types.Controls.Add(typeLabel);
        var typeButtons=new[]{DialogButton("Mạn kịch",96),DialogButton("Phim người thật",128),DialogButton("Phim AI",85)};
        types.Controls.AddRange(typeButtons);
        filters.Controls.Add(types,0,0);
        var topics=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Chủ đề phim",
            BackColor=Toolbar,ForeColor=Ink,Margin=new Padding(0,7,0,0),MaxDropDownItems=12,
            DrawMode=DrawMode.OwnerDrawFixed,FlatStyle=FlatStyle.Flat,ItemHeight=24};
        topics.DrawItem+=(sender,e)=>{
            bool highlight=(e.State&DrawItemState.Selected)!=0;
            using(var background=new SolidBrush(highlight?Color.FromArgb(58,74,103):Toolbar))
                e.Graphics.FillRectangle(background,e.Bounds);
            if(e.Index>=0)TextRenderer.DrawText(e.Graphics,topics.Items[e.Index].ToString(),topics.Font,e.Bounds,Ink,
                 TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        };
        filters.Controls.Add(topics,1,0);
        var gallery=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(11,1,8,1),BackColor=Canvas};
        var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,54));
        var status=Caption("",9,false);status.Dock=DockStyle.Fill;status.AutoEllipsis=true;
        var pager=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};
        var prev=DialogButton("‹ Trang trước",98);var next=DialogButton("Trang sau ›",98);
        var count=Caption("Trang 1",9,false);count.Margin=new Padding(4,10,4,0);
        pager.Controls.AddRange(new Control[]{prev,count,next});
        footer.Controls.Add(status);footer.Controls.Add(pager);
        layout.Controls.Add(filters,0,0);layout.Controls.Add(gallery,0,1);layout.Controls.Add(footer,0,2);host.Controls.Add(layout);

        int kind=0,page=1,generation=0;
        string topic="",query="";
        bool rebuildingTopics=false,loaded=false,loading=false;
        HongguoCatalogPage data=null;
        var all=new HongguoTopic{Slug="",Label="Tất cả chủ đề"};
        topics.Items.Add(all);topics.SelectedIndex=0;
        Action<Control> clear=container=>{while(container.Controls.Count>0)container.Controls[0].Dispose();};
        Action redraw=delegate {
            var results=(data==null?Enumerable.Empty<HongguoSeries>():data.Series)
                .Where(item=>query.Length==0 || item.Title.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0).ToList();
            clear(gallery);
            gallery.AutoScrollPosition=Point.Empty;
            count.Text="Trang "+page+" · "+results.Count+" phim";
            prev.Enabled=page>1&&!loading;
            next.Enabled=data!=null&&data.HasNext&&!loading;
            if(results.Count==0 && data!=null){gallery.Controls.Add(Caption("Không có phim phù hợp.",11,false));return;}
            int token=generation;
            foreach(var series in results) {
                var card=new Panel{Width=134,Height=226,Margin=new Padding(5,3,5,7),BackColor=Canvas,Cursor=Cursors.Hand};
                var image=new PictureBox{Size=new Size(132,183),BackColor=Toolbar,SizeMode=PictureBoxSizeMode.Zoom,Cursor=Cursors.Hand,
                    AccessibleName=series.Title};
                var label=Caption(series.Title,10,true);
                label.AutoSize=false;label.AutoEllipsis=true;label.Bounds=new Rectangle(0,187,134,36);label.Cursor=Cursors.Hand;
                var badge=Caption(series.Episodes+" tập",9,true);
                badge.Location=new Point(6,157);badge.BackColor=Color.FromArgb(19,25,35);badge.Padding=new Padding(4,2,4,2);
                badge.Visible=series.Episodes>0;badge.Cursor=Cursors.Hand;
                image.Controls.Add(badge);
                EventHandler open=async delegate {
                    if(loading)return;
                    loading=true;
                    status.Text="Đang đọc các tập công khai…";
                    try {
                        var episodes=await Task.Run(()=>HongguoCatalog.ReadEpisodes(series));
                        if(!host.IsDisposed && token==generation && host.Visible)
                            ShowHongguoEpisodes(series,episodes,enqueue,import);
                        if(token==generation)status.Text=episodes.Count+" tập có liên kết trên web";
                    }catch(Exception error){if(token==generation)status.Text=error.Message;}
                    finally{if(token==generation)loading=false;}
                };
                card.Click+=open;label.Click+=open;image.Click+=open;badge.Click+=open;
                card.Controls.Add(image);card.Controls.Add(label);gallery.Controls.Add(card);
                Uri cover;
                if(Uri.TryCreate(series.Cover,UriKind.Absolute,out cover))
                    FillCatalogCover(image,cover,()=>!host.IsDisposed&&token==generation,true);
            }
        };
        Action load=null;
        load=async delegate {
            int token=++generation,requestedPage=page,requestedKind=kind;
            string selected=topic;
            loading=true;data=null;
            for(int i=0;i<typeButtons.Length;i++)typeButtons[i].BackColor=i==kind?Color.FromArgb(55,70,101):Toolbar;
            status.Text="Đang đọc danh mục Hongguo…";
            redraw();
            try {
                var result=await Task.Run(()=>HongguoCatalog.Read(requestedKind,selected,requestedPage));
                if(host.IsDisposed||token!=generation)return;
                data=result;
                rebuildingTopics=true;
                try{
                    topics.BeginUpdate();
                    topics.Items.Clear();
                    topics.Items.AddRange(result.Topics.ToArray());
                    topics.SelectedIndex=Math.Max(0,result.Topics.FindIndex(item=>item.Slug==selected));
                }finally{topics.EndUpdate();rebuildingTopics=false;}
                status.Text="Danh mục Hongguo";
            } catch(Exception error){
                if(host.IsDisposed||token!=generation)return;
                status.Text=error.Message;
                var retry=DialogButton("Thử lại",95);
                retry.Click+=delegate{load();};gallery.Controls.Add(retry);
            } finally{
                if(!host.IsDisposed&&token==generation){
                    loading=false;
                    if(data!=null)redraw();
                }
            }
        };
        for(int i=0;i<typeButtons.Length;i++){
            int index=i;
            typeButtons[i].Click+=delegate{
                if(index==kind && data!=null && topic.Length==0 && page==1)return;
                kind=index;topic="";page=1;query="";
                rebuildingTopics=true;topics.Items.Clear();topics.Items.Add(all);topics.SelectedIndex=0;rebuildingTopics=false;
                load();
            };
        }
        topics.SelectedIndexChanged+=delegate{
            var choice=topics.SelectedItem as HongguoTopic;
            if(rebuildingTopics||choice==null||choice.Slug==topic)return;
            page=1;query="";topic=choice.Slug;load();
        };
        prev.Click+=delegate{if(!loading&&page>1){page--;load();}};
        next.Click+=delegate{if(!loading&&data!=null&&data.HasNext){page++;load();}};
        Action startIfVisible=delegate{if(!host.IsDisposed&&host.Visible&&!loaded){loaded=true;load();}};
        host.HandleCreated+=delegate{host.BeginInvoke(startIfVisible);};
        host.VisibleChanged+=delegate{if(host.IsHandleCreated)startIfVisible();};
        bindFind(delegate{
            using(var dialog=StudioDialog("Tìm phim trên trang hiện tại",480,165)){
                var input=new TextBox{Dock=DockStyle.Top,Text=query,AccessibleName="Tên phim Hongguo"};
                var apply=DialogButton("Tìm",85);apply.Dock=DockStyle.Bottom;apply.DialogResult=DialogResult.OK;
                dialog.Controls.Add(input);dialog.Controls.Add(apply);dialog.AcceptButton=apply;
                if(dialog.ShowDialog(this)==DialogResult.OK){query=input.Text.Trim();redraw();}
            }
        });
        return host;
    }

    void ShowHongguoEpisodes(HongguoSeries series,List<HongguoEpisode> episodes,Action<string,string> enqueue,Action<string> import) {
        HongguoEpisode chosen=null;
        string importedPath=null;
        using(var dialog=StudioDialog("Hongguo · "+series.Title,630,445)){
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,Padding=new Padding(14)};
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var summary=Caption(series.Title+" · "+episodes.Count+" tập có liên kết công khai"+Environment.NewLine+
                "Tải bản xem trước từ web hoặc nhập MP4 đã lưu trên máy.",11,true);
            summary.MaximumSize=new Size(565,0);
            var list=new ListBox{Dock=DockStyle.Fill,BackColor=Canvas,ForeColor=Ink,AccessibleName="Các tập Hongguo công khai"};
            list.Items.AddRange(episodes.ToArray());if(list.Items.Count>0)list.SelectedIndex=0;
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};
            var download=DialogButton("Tải bản xem trước",150);
            var importVideo=DialogButton("Nhập MP4 đã tải",135);
            importVideo.Click+=delegate{
                using(var picker=new OpenFileDialog{Title="Chọn MP4 đã tải",Filter="Video MP4|*.mp4",
                    CheckFileExists=true,CheckPathExists=true}) {
                    string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Rinachi Studio-clone","Output","Hongguo");
                    if(Directory.Exists(folder))picker.InitialDirectory=folder;
                    if(picker.ShowDialog(dialog)!=DialogResult.OK)return;
                    importedPath=picker.FileName;
                    dialog.DialogResult=DialogResult.OK;
                }
            };
            var visit=DialogButton("Xem trên Hongguo",146);
            var close=DialogButton("Đóng",70);close.DialogResult=DialogResult.Cancel;
            download.Enabled=episodes.Count>0;
            download.Click+=delegate{
                chosen=list.SelectedItem as HongguoEpisode;
                if(chosen!=null)dialog.DialogResult=DialogResult.OK;
            };
            list.DoubleClick+=delegate{if(download.Enabled)download.PerformClick();};
            visit.Click+=delegate{
                var episode=list.SelectedItem as HongguoEpisode;
                try{Process.Start(new ProcessStartInfo(episode==null?series.Address:episode.Address){UseShellExecute=true});}
                catch(Exception error){MessageBox.Show(dialog,error.Message);}
            };
            actions.Controls.AddRange(new Control[]{download,importVideo,visit,close});
            layout.Controls.Add(summary);layout.Controls.Add(list);layout.Controls.Add(actions);
            dialog.Controls.Add(layout);dialog.CancelButton=close;
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
        }
        if(importedPath!=null)import(importedPath);
        else if(chosen!=null)enqueue(chosen.Address,CatalogFilename(series.Title+" - Tập "+chosen.Number+" - Xem trước","Hongguo"));
    }
}


