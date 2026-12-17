using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Speech.Synthesis;
using System.Windows.Forms;

partial class StudioClone {
    Form StudioDialog(string title,int width,int height) {
        return new Form{Text=title+" · Rinachi Studio-clone",Size=new Size(width,height),BackColor=Canvas,ForeColor=Ink,
            StartPosition=FormStartPosition.CenterParent,Icon=Icon,Font=Font,MinimizeBox=false};
    }
    static WorkspaceButton DialogButton(string text,int width=115) {
        return (WorkspaceButton)Style(new WorkspaceButton{Text=text,MinimumSize=new Size(width,34)});
    }

    static readonly string[] PaletteNames={"Rinachi mặc định","Xanh đại dương","Than chì","GitHub Dark","GitHub Dimmed","Catppuccin Mocha","Catppuccin Macchiato","Catppuccin Frappé","Tokyo Night","Tokyo Storm","Dracula","Rosé Pine","Nord","One Dark","Tương phản cao"};
    static readonly string[] PaletteBackgrounds={"#161A22","#10232C","#201E1A","#0D1117","#22272E","#1E1E2E","#24273A","#303446","#1A1B26","#24283B","#282A36","#191724","#2E3440","#282C34","#080808"};
    static readonly string[] PaletteAccents={"#99ADD9","#72D8ED","#E7AF78","#58A6FF","#539BF5","#CBA6F7","#A6DA95","#EBA0AC","#7AA2F7","#73DAC9","#BD93F9","#EBBCBA","#88C0D0","#61AFEF","#FFFFFF"};

    void ShowPaletteStudio() {
        using(var dialog=StudioDialog("Giao diện",1120,735)) {
            int selected=Array.IndexOf(PaletteNames,ReadPreference("palette-name"));
            if(selected<0)selected=0;
            Color background=PaletteColor("palette-background",PaletteBackgrounds[selected]);
            Color accent=PaletteColor("palette-accent",PaletteAccents[selected]);
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(13),ColumnCount=2,RowCount=3};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,59));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,41));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,56));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,50));
            var header=Caption("Giao diện",20,true);layout.Controls.Add(header,0,0);layout.SetColumnSpan(header,2);
            var choices=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=PanelColor,Padding=new Padding(8),ColumnCount=3,RowCount=5};
            for(int i=0;i<3;i++)choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33.333f));
            for(int i=0;i<5;i++)choices.RowStyles.Add(new RowStyle(SizeType.Percent,20));
            var preview=Card();preview.RowCount=5;
            preview.RowStyles.Add(new RowStyle(SizeType.AutoSize));preview.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            for(int i=0;i<3;i++)preview.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var label=Caption("Xem trước giao diện",13,true);
            var sample=new Panel{Dock=DockStyle.Fill,Margin=new Padding(3,10,3,10)};
            Action draw=delegate{sample.BackColor=background;sample.Invalidate();label.Text=PaletteNames[selected];};
            sample.Paint+=(sender,e)=>{
                using(var shade=new SolidBrush(ControlPaint.Light(background,0.12f)))
                using(var highlight=new SolidBrush(accent)) {
                    e.Graphics.FillRectangle(shade,10,10,Math.Max(10,sample.Width-20),35);
                    e.Graphics.FillRectangle(shade,10,55,Math.Max(12,sample.Width/5),Math.Max(10,sample.Height-70));
                    e.Graphics.FillRectangle(highlight,27,69,Math.Max(12,sample.Width/6),12);
                    e.Graphics.FillRectangle(shade,Math.Max(70,sample.Width/4),55,Math.Max(20,sample.Width*3/4-14),Math.Max(20,sample.Height*2/3-55));
                    e.Graphics.FillRectangle(highlight,Math.Max(70,sample.Width/4),Math.Max(80,sample.Height-62),Math.Max(20,sample.Width/2),8);
                }
            };
            for(int i=0;i<PaletteNames.Length;i++){
                int index=i;
                var button=new WorkspaceButton{Text=PaletteNames[i],Dock=DockStyle.Fill,BackColor=ColorTranslator.FromHtml(PaletteBackgrounds[i]),ForeColor=Ink};
                button.FlatAppearance.BorderColor=ColorTranslator.FromHtml(PaletteAccents[i]);
                button.Click+=delegate{selected=index;background=ColorTranslator.FromHtml(PaletteBackgrounds[index]);accent=ColorTranslator.FromHtml(PaletteAccents[index]);draw();};
                choices.Controls.Add(button);
            }
            var bg=DialogButton("Màu nền");var ac=DialogButton("Màu nhấn");
            bg.Click+=delegate{using(var color=new ColorDialog{Color=background,FullOpen=true})if(color.ShowDialog(dialog)==DialogResult.OK){background=color.Color;draw();}};
            ac.Click+=delegate{using(var color=new ColorDialog{Color=accent,FullOpen=true})if(color.ShowDialog(dialog)==DialogResult.OK){accent=color.Color;draw();}};
            var fontChoice=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList};
            foreach(var font in FontFamily.Families)fontChoice.Items.Add(font.Name);
            string fontName=ReadPreference("palette-font");fontChoice.SelectedItem=fontName.Length==0?"Segoe UI":fontName;
            var colors=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true};colors.Controls.AddRange(new Control[]{bg,ac});
            preview.Controls.Add(label);preview.Controls.Add(sample);preview.Controls.Add(colors);preview.Controls.Add(Caption("Font toàn ứng dụng",10,true));preview.Controls.Add(fontChoice);
            layout.Controls.Add(choices,0,1);layout.Controls.Add(preview,1,1);
            var footer=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};
            var save=(WorkspaceButton)Style(new WorkspaceButton{Text="Lưu giao diện",MinimumSize=new Size(139,37)},true);
            var close=DialogButton("Hủy",71);var reset=DialogButton("Về giao diện mặc định",178);
            reset.Click+=delegate{selected=0;background=Canvas;accent=Accent;fontChoice.SelectedItem="Segoe UI";draw();};
            save.Click+=delegate{
                try{
                    LibraryPage.SaveFolder(Preference("palette-name"),PaletteNames[selected]);
                    LibraryPage.SaveFolder(Preference("palette-background"),ColorTranslator.ToHtml(background));
                    LibraryPage.SaveFolder(Preference("palette-accent"),ColorTranslator.ToHtml(accent));
                    LibraryPage.SaveFolder(Preference("palette-font"),Convert.ToString(fontChoice.SelectedItem));
                    ApplyStudioPalette(this);dialog.Close();
                }catch(Exception e){MessageBox.Show(dialog,e.Message);}
            };
            close.Click+=delegate{dialog.Close();};dialog.CancelButton=close;
            footer.Controls.AddRange(new Control[]{save,close,reset});layout.Controls.Add(footer,0,2);layout.SetColumnSpan(footer,2);
            draw();dialog.Controls.Add(layout);dialog.ShowDialog(this);
        }
    }

    Color PaletteColor(string key,string fallback) {
        try{string value=ReadPreference(key);return ColorTranslator.FromHtml(value.Length>0?value:fallback);}
        catch(ArgumentException){return ColorTranslator.FromHtml(fallback);}
    }

    void ApplyStudioPalette(Control root) {
        string preset=ReadPreference("palette-name");
        if(preset.Length==0)return;
        Color background=PaletteColor("palette-background","#161A22"), accent=PaletteColor("palette-accent","#99ADD9");
        string typeface=ReadPreference("palette-font");
        ApplyPaletteTree(root,background,accent,typeface);
    }
    static void ApplyPaletteTree(Control control,Color background,Color accent,string fontName) {
        var original=control.Tag as Color[];
        if(original==null && control.Tag==null) {
            original=new[]{control.BackColor,control.ForeColor};control.Tag=original;
        }
        if(original!=null) {
            Color from=original[0];
            if(from==Canvas)control.BackColor=background;
            else if(from==PanelColor)control.BackColor=ControlPaint.Light(background,0.05f);
            else if(from==Toolbar)control.BackColor=ControlPaint.Light(background,0.12f);
            else if(from==Accent)control.BackColor=accent;
        }
        if(fontName.Length>0 && control.Font.Name!=fontName && control.Font.Name!="Segoe MDL2 Assets")
            control.Font=new Font(fontName,control.Font.Size,control.Font.Style);
        foreach(Control child in control.Controls)ApplyPaletteTree(child,background,accent,fontName);
    }
}
