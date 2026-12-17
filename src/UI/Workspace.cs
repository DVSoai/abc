using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;

partial class StudioClone {
    static readonly Color Canvas=Color.FromArgb(22,26,34), PanelColor=Color.FromArgb(29,35,45),
        Toolbar=Color.FromArgb(37,46,61), Ink=Color.FromArgb(225,232,248), Muted=Color.FromArgb(153,170,199),
        Accent=Color.FromArgb(159,179,225);
    Panel body;
    Label sectionTitle;
    RowStyle sectionRow;
    Control voiceView;
    Button currentNav;
    Control currentPage;
    Control videoProjectHome;
    Button videoNavigation;
    static Label Caption(string text,int size,bool bold) {
        return new Label{Text=text,AutoSize=true,ForeColor=bold?Ink:Muted,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),Margin=new Padding(0,5,0,8)};
    }
    static Button Style(Button b,bool primary=false) {
        b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderColor=Color.FromArgb(60,73,93);
        b.BackColor=primary?Accent:Toolbar;b.ForeColor=primary?Canvas:Ink;
        b.AutoSize=true;b.Padding=new Padding(8,3,8,3);b.Cursor=Cursors.Hand;return b;
    }
    static TableLayoutPanel Card() {
        return new WorkspaceCard{Dock=DockStyle.Fill,ColumnCount=1,BackColor=PanelColor,Padding=new Padding(16),Margin=new Padding(5)};
    }
    static WorkspaceButton ToolbarAction(string label,string icon,int width,Color? tint=null) {
        var button=(WorkspaceButton)Style(new WorkspaceButton{Text=label,LineIcon=icon,TextAlign=ContentAlignment.MiddleLeft});
        button.AutoSize=false;
        var textWidth=TextRenderer.MeasureText(label,button.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width;
        button.Size=new Size(Math.Max(width,textWidth+43),30);
        button.Margin=new Padding(3,0,3,0);
        button.Padding=new Padding(5,0,5,0);
        if(tint.HasValue) {
            button.BackColor=ControlPaint.Dark(tint.Value,0.5f);
            button.FlatAppearance.BorderColor=tint.Value;
        }
        return button;
    }
    void BuildWorkspace(){
        BackColor=Canvas;ForeColor=Ink;
        string icon=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"app-icon.ico");
        if(File.Exists(icon)) Icon=new Icon(icon);
        var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,Margin=Padding.Empty,Padding=Padding.Empty};
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute,36));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,39));
        sectionRow=new RowStyle(SizeType.Absolute,38);shell.RowStyles.Add(sectionRow);shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var titlebar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,BackColor=PanelColor,Margin=Padding.Empty};
        titlebar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        titlebar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        var brand=new FlowLayoutPanel{Dock=DockStyle.Fill,BackColor=PanelColor,Margin=Padding.Empty,Padding=new Padding(12,3,0,0)};
        var titleTools=new FlowLayoutPanel{Dock=DockStyle.Fill,BackColor=PanelColor,Margin=Padding.Empty,
            Padding=new Padding(0,3,7,0),FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
        string brandPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","workspace-brand.png");
        if(!File.Exists(brandPath))brandPath=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","..","assets","workspace-brand.png"));
        var badge=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,Size=new Size(24,24)};
        if(File.Exists(brandPath)) {
            using(var loaded=Image.FromFile(brandPath))badge.Image=new Bitmap(loaded);
            badge.Disposed+=delegate{badge.Image.Dispose();};
            brand.Controls.Add(badge);
        } else badge.Dispose();
        brand.Controls.Add(Caption("Rinachi Studio-clone",11,true));
        titlebar.Controls.Add(brand,0,0);titlebar.Controls.Add(titleTools,1,0);
        shell.Controls.Add(titlebar,0,0);shell.SetColumnSpan(titlebar,2);
        var toolbarLayout=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Toolbar,Margin=Padding.Empty,ColumnCount=2,RowCount=1};
        toolbarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));
        toolbarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,60));
        var strip=new FlowLayoutPanel{Dock=DockStyle.Fill,BackColor=Toolbar,Margin=Padding.Empty,Padding=new Padding(2,4,0,0),WrapContents=false};
        var tools=new FlowLayoutPanel{Dock=DockStyle.Fill,BackColor=Toolbar,Margin=Padding.Empty,Padding=new Padding(0,4,7,0),FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
        toolbarLayout.Controls.Add(strip,0,0);toolbarLayout.Controls.Add(tools,1,0);
        shell.Controls.Add(toolbarLayout,0,1);shell.SetColumnSpan(toolbarLayout,2);
        var sidebar=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=PanelColor,ColumnCount=1,RowCount=3,Margin=Padding.Empty};
        sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var navigationTitle=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
        var navHeading=Caption("CHỨC NĂNG",9,true);
        navHeading.Location=new Point(7,12);
        var fold=ToolbarAction("","panel",33);
        fold.AccessibleName="Thu gọn thanh chức năng";
        fold.Location=new Point(145,5);
        navigationTitle.Controls.Add(navHeading);
        navigationTitle.Controls.Add(fold);
        sidebar.Controls.Add(navigationTitle,0,0);
        var nav=new FlowLayoutPanel{Dock=DockStyle.Fill,BackColor=PanelColor,FlowDirection=FlowDirection.TopDown,
            WrapContents=false,Padding=new Padding(4,0,2,0),Margin=Padding.Empty,AutoScroll=true};
        var system=new FlowLayoutPanel{Dock=DockStyle.Fill,BackColor=PanelColor,FlowDirection=FlowDirection.TopDown,
            WrapContents=false,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(4,0,2,8),Margin=Padding.Empty};
        StudioShapes.ThemeNativeDark(nav);
        sidebar.Controls.Add(nav,0,1);
        sidebar.Controls.Add(system,0,2);
        shell.Controls.Add(sidebar,0,2);shell.SetRowSpan(sidebar,2);
        sectionTitle=Caption("TTS",11,true);
        var section=new Panel{Dock=DockStyle.Fill,BackColor=PanelColor,Margin=Padding.Empty,Padding=new Padding(14,2,0,0)};
        section.Controls.Add(sectionTitle);shell.Controls.Add(section,1,2);
        body=new Panel{Dock=DockStyle.Fill,BackColor=Canvas,Padding=new Padding(13)};shell.Controls.Add(body,1,3);
        voiceView=VoicePage();
        var comicPanel=BuildProjectsView(true);var mangaDownloadPanel=BuildMangaWorkspace();var downloadPanel=BuildDownloadWorkbench();var autoPanel=AutomationStudio();var vadPanel=SpeechToTextPage();var subPanel=SubtitleStudio();var mediaPanel=BuildVideoProjectCards();
        var fast=Style(new WorkspaceButton{Text="Fast Edit",Glyph="\uE945",BadgeColor=Color.FromArgb(113,87,48),
            TextAlign=ContentAlignment.MiddleLeft});
        fast.AutoSize=false;fast.Size=new Size(159,36);fast.BackColor=PanelColor;fast.FlatAppearance.BorderSize=0;
        fast.Click+=delegate{ShowVideoPage();if(videoEditor==null && createQuickVideo!=null)createQuickVideo();};
        nav.Controls.Add(fast);
        int index=0;
        string[] glyphs={"\uE786","\uE8F1","\uE896","\uE7B8","\uE767","\uE720","\uE8BD","\uE8FB","\uE9E9"};
        string[] icons={"video-edit","comic-translation","download","manga-download","tts","stt","captions","automation","voice-clone"};
        Color[] badges={Color.FromArgb(115,81,151),Color.FromArgb(39,103,81),Color.FromArgb(49,88,144),Color.FromArgb(42,105,112),
            Color.FromArgb(135,88,45),Color.FromArgb(35,91,120),Color.FromArgb(81,87,115),Color.FromArgb(119,64,117),Color.FromArgb(77,75,135)};
        foreach(string entry in new[]{"Edit Video","Dịch truyện","Tải video","Tải manga","TTS","STT","Phụ đề","Auto","Giọng clone"}){
            Control view=entry=="Dịch truyện"?comicPanel:entry=="Tải manga"?mangaDownloadPanel:entry=="Tải video"?downloadPanel:entry=="Auto"?autoPanel:entry=="STT"?vadPanel:entry=="TTS"?voiceView:entry=="Phụ đề"?subPanel:entry=="Edit Video"?mediaPanel:null;
            var button=Style(new WorkspaceButton{Text=entry,TextAlign=ContentAlignment.MiddleLeft,Glyph=glyphs[index],
                BadgeAsset=icons[index],BadgeColor=badges[index++]});
            button.AutoSize=false;button.Width=158;button.Height=37;button.FlatAppearance.BorderSize=0;button.BackColor=PanelColor;
            if(view==null){button.Enabled=false;button.AccessibleDescription="Chưa hỗ trợ trong bản clone";}
            else if(entry=="Edit Video"){
                videoProjectHome=view;
                videoNavigation=button;
                button.Click+=delegate{ShowVideoPage();};
            }
            else {button.Click+=delegate{ShowPage(view,button);};}
            nav.Controls.Add(button);if(entry=="Edit Video")ShowVideoPage();
        }
        var mediaLibrary = Unwrap(LibraryPage.Create(false));
        var mangaLibrary = Unwrap(LibraryPage.Create(true));
        var kho = ToolbarAction("Kho","folder",65,Color.FromArgb(58,109,160));
        var manga = ToolbarAction("Kho manga","list",101,Color.FromArgb(55,132,133));
        kho.Click += delegate { ShowMediaStudio(()=>ShowPage(downloadPanel,FindNavigation(nav,"Tải video"))); };
        manga.Click += delegate { ShowPage(mangaDownloadPanel,FindNavigation(nav,"Tải manga"));ShowMangaLibrary(); };
        strip.Controls.Add(kho);
        strip.Controls.Add(manga);
        ConfigureAssistant(titleTools, label=>FindNavigation(nav,label).PerformClick(),()=>kho.PerformClick());
        AddSystemControls(tools, system);
        bool collapsed=false;
        fold.Click+=delegate{
            collapsed=!collapsed;
            shell.ColumnStyles[0].Width=collapsed?57:190;
            navHeading.Visible=!collapsed;
            fold.Left=collapsed?9:145;
            fold.AccessibleName=collapsed?"Mở rộng thanh chức năng":"Thu gọn thanh chức năng";
            foreach(Control item in nav.Controls)if(item is WorkspaceButton) {
                ((WorkspaceButton)item).IconOnly=collapsed;
                item.Width=collapsed?37:158;
                item.Invalidate();
            }
            foreach(Control item in system.Controls) {
                var command=item as WorkspaceButton;
                if(command==null){item.Visible=!collapsed;continue;}
                command.IconOnly=collapsed;
                command.Width=collapsed?37:169;
                command.Invalidate();
            }
        };
        Controls.Add(shell);
        AddPreferences(titleTools,tools);
    }
    static Button FindNavigation(FlowLayoutPanel nav,string label){
        foreach(Control child in nav.Controls)if(child is Button && child.Text==label)return (Button)child;
        throw new InvalidOperationException("Không tìm thấy mục "+label);
    }
    static Panel Unwrap(TabPage page){
        var panel=new Panel{Dock=DockStyle.Fill,BackColor=PanelColor,ForeColor=Ink};
        while(page.Controls.Count>0)panel.Controls.Add(page.Controls[0]);
        foreach(Control c in panel.Controls) PaintControl(c);
        return panel;
    }
    static void PaintControl(Control c){
        if(c is Button)Style((Button)c);
        else {c.ForeColor=Ink;c.BackColor=c is TextBox?Canvas:PanelColor;}
        foreach(Control child in c.Controls)PaintControl(child);
    }
    void ShowPage(Control view,Button nav){
        if(currentNav!=null)currentNav.BackColor=PanelColor;
        nav.BackColor=Color.FromArgb(48,59,78);currentNav=nav;sectionTitle.Text=nav.Text;
        bool projectHome=nav.Text=="Edit Video" || nav.Text=="Tải video";
        sectionRow.Height=projectHome?0:38;
        sectionTitle.Parent.Visible=!projectHome;
        bool embedded=videoEditor!=null && view==videoEditor.Surface;
        if(videoEditor!=null && !embedded)videoEditor.SetActive(false);
        if(currentPage!=null && currentPage!=view){
            currentPage.Hide();
            if(videoEditor==null || currentPage!=videoEditor.Surface)body.Controls.Remove(currentPage);
        }
        body.Padding=embedded ? Padding.Empty : new Padding(13);
        if(view.Parent!=body)body.Controls.Add(view);
        currentPage=view;
        view.Dock=DockStyle.Fill;
        view.Show();
        view.BringToFront();
        if(embedded)videoEditor.SetActive(true);
        ApplyContrast(view, ReadPreference("appearance") == "contrast");
        ApplyStudioPalette(view);
    }
    void ShowVideoPage() {
        ShowPage(videoEditor==null ? videoProjectHome : videoEditor.Surface, videoNavigation);
    }
}



