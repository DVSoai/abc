using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal static class SettingsIcons {
    internal static void DrawAction(Graphics canvas,Rectangle bounds,string icon,Color color) {
        var state=canvas.Save();canvas.SmoothingMode=SmoothingMode.AntiAlias;
        canvas.TranslateTransform(bounds.X,bounds.Y);canvas.ScaleTransform(bounds.Width/20f,bounds.Height/20f);
        using(var pen=new Pen(color,1.55f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}) {
            if(icon=="close"){
                canvas.DrawLine(pen,5,5,15,15);canvas.DrawLine(pen,15,5,5,15);
            } else if(icon=="add"){
                canvas.DrawEllipse(pen,2,2,16,16);canvas.DrawLine(pen,5,10,15,10);canvas.DrawLine(pen,10,5,10,15);
            } else if(icon=="image"){
                canvas.DrawRectangle(pen,2,3,16,14);canvas.DrawEllipse(pen,11,5,3,3);
                canvas.DrawLines(pen,new[]{new Point(3,14),new Point(8,9),new Point(15,16)});
            } else if(icon=="subtitle"){
                canvas.DrawRectangle(pen,2,4,16,12);canvas.DrawLine(pen,5,10,15,10);canvas.DrawLine(pen,5,13,11,13);
            } else if(icon=="copy"){
                canvas.DrawRectangle(pen,3,3,10,10);canvas.DrawRectangle(pen,7,7,10,10);
            } else if(icon=="clock"){
                canvas.DrawEllipse(pen,2,2,16,16);canvas.DrawLine(pen,10,5,10,10);canvas.DrawLine(pen,10,10,14,12);
            } else if(icon=="check"){
                canvas.DrawLines(pen,new[]{new Point(3,10),new Point(8,15),new Point(17,5)});
            } else if(icon=="play"){
                canvas.DrawPolygon(pen,new[]{new Point(6,3),new Point(17,10),new Point(6,17)});
            } else if(icon=="reset") {
                canvas.DrawArc(pen,4,4,12,12,210,285);
                canvas.DrawLines(pen,new[]{new Point(3,5),new Point(4,10),new Point(8,8)});
            } else if(icon=="save") {
                canvas.DrawPolygon(pen,new[]{new Point(4,3),new Point(14,3),new Point(17,6),new Point(17,17),new Point(4,17)});
                canvas.DrawRectangle(pen,7,4,6,4);canvas.DrawRectangle(pen,7,12,7,5);
            } else if(icon=="download") {
                canvas.DrawLine(pen,10,3,10,13);
                canvas.DrawLines(pen,new[]{new Point(6,10),new Point(10,14),new Point(14,10)});
                canvas.DrawLines(pen,new[]{new Point(4,13),new Point(4,17),new Point(16,17),new Point(16,13)});
            } else if(icon=="trash") {
                canvas.DrawLine(pen,4,6,16,6);
                canvas.DrawLines(pen,new[]{new Point(8,6),new Point(8,3),new Point(12,3),new Point(12,6)});
                canvas.DrawLines(pen,new[]{new Point(6,6),new Point(7,17),new Point(13,17),new Point(14,6)});
                canvas.DrawLine(pen,10,9,10,14);
            } else if(icon=="wave") {
                int[] levels={4,9,14,8,5};
                for(int i=0;i<levels.Length;i++)canvas.DrawLine(pen,4+i*3,10-levels[i]/2,4+i*3,10+levels[i]/2);
            } else if(icon=="list") {
                canvas.DrawRectangle(pen,4,3,12,14);
                foreach(int y in new[]{7,10,13})canvas.DrawLine(pen,7,y,13,y);
            } else if(icon=="nodes") {
                canvas.DrawLine(pen,7,9,13,5);canvas.DrawLine(pen,7,11,13,15);
                canvas.DrawEllipse(pen,3,8,4,4);canvas.DrawEllipse(pen,13,3,4,4);canvas.DrawEllipse(pen,13,13,4,4);
            } else if(icon=="globe") {
                canvas.DrawEllipse(pen,3,3,14,14);
                canvas.DrawEllipse(pen,7,3,6,14);
                canvas.DrawLine(pen,4,10,16,10);
            } else if(icon=="film") {
                canvas.DrawRectangle(pen,3,5,14,10);
                canvas.DrawLine(pen,6,5,6,15);canvas.DrawLine(pen,14,5,14,15);
                canvas.DrawLines(pen,new[]{new Point(9,8),new Point(12,10),new Point(9,12)});
            } else if(icon=="send") {
                canvas.DrawPolygon(pen,new[]{new Point(3,8),new Point(17,3),new Point(13,17),new Point(9,12)});
                canvas.DrawLine(pen,9,12,17,3);
            } else if(icon=="zoom-in" || icon=="zoom-out") {
                canvas.DrawEllipse(pen,3,3,10,10);
                canvas.DrawLine(pen,12,12,17,17);
                canvas.DrawLine(pen,6,8,10,8);
                if(icon=="zoom-in")canvas.DrawLine(pen,8,6,8,10);
            } else if(icon=="fit") {
                canvas.DrawLines(pen,new[]{new Point(3,7),new Point(3,3),new Point(7,3)});
                canvas.DrawLines(pen,new[]{new Point(13,3),new Point(17,3),new Point(17,7)});
                canvas.DrawLines(pen,new[]{new Point(17,13),new Point(17,17),new Point(13,17)});
                canvas.DrawLines(pen,new[]{new Point(7,17),new Point(3,17),new Point(3,13)});
                canvas.DrawRectangle(pen,7,7,6,6);
            } else if(icon=="panel") {
                canvas.DrawRectangle(pen,3,4,14,12);
                canvas.DrawLine(pen,8,4,8,16);
                canvas.DrawLines(pen,new[]{new Point(13,7),new Point(10,10),new Point(13,13)});
            } else if(icon=="chevron-up"||icon=="chevron-down") {
                int peak=icon=="chevron-up"?7:13,baseY=20-peak;
                canvas.DrawLines(pen,new[]{new Point(5,baseY),new Point(10,peak),new Point(15,baseY)});
            } else if(icon=="up"||icon=="down") {
                canvas.DrawEllipse(pen,3,3,14,14);
                int peak=icon=="up"?6:14,baseY=20-peak;
                canvas.DrawLine(pen,10,peak,10,baseY);
                canvas.DrawLines(pen,new[]{new Point(7,10),new Point(10,peak),new Point(13,10)});
            } else if(icon=="web") {
                canvas.DrawArc(pen,3,8,8,8,36,278);canvas.DrawArc(pen,9,4,8,8,216,278);
                canvas.DrawLine(pen,7,13,13,7);
            } else if(icon=="spark") {
                canvas.DrawPolygon(pen,new[]{new Point(10,2),new Point(12,8),new Point(18,10),new Point(12,12),
                    new Point(10,18),new Point(8,12),new Point(2,10),new Point(8,8)});
            } else if(icon=="server") {
                canvas.DrawRectangle(pen,3,4,14,5);canvas.DrawRectangle(pen,3,11,14,5);
                canvas.DrawLine(pen,6,6,7,6);canvas.DrawLine(pen,6,13,7,13);
            } else if(icon=="translate") {
                canvas.DrawLine(pen,3,11,7,4);canvas.DrawLine(pen,7,4,11,11);canvas.DrawLine(pen,5,8,9,8);
                canvas.DrawLines(pen,new[]{new Point(9,14),new Point(13,11),new Point(16,8)});
                canvas.DrawLines(pen,new[]{new Point(11,9),new Point(14,13),new Point(17,15)});
                canvas.DrawLine(pen,11,8,17,8);
            } else if(icon=="configure") {
                canvas.DrawPolygon(pen,new[]{new Point(8,3),new Point(12,3),new Point(13,5),new Point(16,6),new Point(17,10),
                    new Point(16,14),new Point(13,15),new Point(12,17),new Point(8,17),new Point(7,15),
                    new Point(4,14),new Point(3,10),new Point(4,6),new Point(7,5)});
                canvas.DrawEllipse(pen,7,7,6,6);
            } else {
                canvas.DrawRectangle(pen,3,7,14,9);canvas.DrawLines(pen,new[]{new Point(3,7),new Point(3,5),new Point(9,5),new Point(11,7)});
            }
        }
        canvas.Restore(state);
    }

    internal static void Draw(Graphics canvas, Rectangle bounds, int icon, Color badge) {
        var state=canvas.Save();
        canvas.SmoothingMode=SmoothingMode.AntiAlias;
        using(var background=StudioShapes.Round(bounds,7))
        using(var fill=new SolidBrush(badge))
        using(var rim=new Pen(ControlPaint.Light(badge,0.35f))) {
            canvas.FillPath(fill,background);canvas.DrawPath(rim,background);
        }
        canvas.TranslateTransform(bounds.X,bounds.Y);canvas.ScaleTransform(bounds.Width/24f,bounds.Height/24f);
        using(var pen=new Pen(Color.FromArgb(221,239,250),1.25f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}) {
            Action<int,int,int,int> line=(x,y,X,Y)=>canvas.DrawLine(pen,x,y,X,Y);
            switch(icon) {
                case 0:
                    canvas.DrawRectangle(pen,6,6,12,12);canvas.DrawRectangle(pen,9,9,6,6);
                    foreach(int offset in new[]{9,15}){line(offset,4,offset,6);line(offset,18,offset,20);line(4,offset,6,offset);line(18,offset,20,offset);}
                    break;
                case 1:
                    canvas.DrawArc(pen,5,5,14,15,190,160);canvas.DrawRectangle(pen,5,12,3,6);canvas.DrawRectangle(pen,16,12,3,6);
                    line(18,18,16,20);line(16,20,12,20);break;
                case 2:
                    canvas.DrawLines(pen,new[]{new Point(12,8),new Point(8,6),new Point(4,6),new Point(4,17),new Point(8,17),new Point(12,19),new Point(16,17),new Point(20,17),new Point(20,6),new Point(16,6),new Point(12,8),new Point(12,19)});
                    line(6,10,9,10);line(6,13,9,13);line(15,10,18,10);break;
                case 3:
                    canvas.DrawRectangle(pen,4,6,16,12);line(7,6,7,18);line(17,6,17,18);
                    canvas.DrawPolygon(pen,new[]{new Point(10,9),new Point(14,12),new Point(10,15)});break;
                case 4:
                    canvas.DrawPolygon(pen,new[]{new Point(4,10),new Point(7,10),new Point(11,7),new Point(11,17),new Point(7,14),new Point(4,14)});
                    canvas.DrawArc(pen,9,8,8,8,-55,110);canvas.DrawArc(pen,8,5,13,14,-55,110);break;
                case 5:
                    canvas.DrawRectangle(pen,4,6,16,11);line(7,11,10,11);line(13,11,17,11);line(7,14,17,14);line(8,20,16,20);break;
                case 6:
                    line(12,4,12,15);line(8,12,12,16);line(12,16,16,12);canvas.DrawLines(pen,new[]{new Point(5,14),new Point(5,19),new Point(19,19),new Point(19,14)});break;
                case 8:
                    using(var capsule=StudioShapes.Round(new Rectangle(5,4,6,11),3))canvas.DrawPath(pen,capsule);
                    canvas.DrawArc(pen,3,8,10,10,0,180);line(8,18,8,21);line(5,21,11,21);line(15,7,20,7);line(15,11,20,11);line(15,15,18,15);break;
                default:
                    canvas.DrawEllipse(pen,9,9,6,6);
                    foreach(var p in new[]{new Point(3,3),new Point(17,3),new Point(3,17),new Point(17,17)}) {
                        line(12,12,p.X+2,p.Y+2);canvas.DrawEllipse(pen,p.X,p.Y,4,4);
                    }
                    break;
            }
        }
        canvas.Restore(state);
    }
}

internal sealed class SettingsCheck : CheckBox {
    internal SettingsCheck() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        AutoSize=false;Cursor=Cursors.Hand;
    }
    protected override void OnPaint(PaintEventArgs e) {
        var bg=Parent==null?BackColor:Parent.BackColor;
        e.Graphics.Clear(bg);
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        int y=(Height-14)/2;
        using(var edge=new Pen(Color.FromArgb(101,125,169)))
        using(var fill=new SolidBrush(Checked?Color.FromArgb(68,93,133):Color.FromArgb(24,30,40))) {
            e.Graphics.FillRectangle(fill,1,y,13,13);
            e.Graphics.DrawRectangle(edge,1,y,13,13);
        }
        if(Checked)using(var mark=new Pen(Color.FromArgb(216,228,250),1.5f))
            e.Graphics.DrawLines(mark,new[]{new Point(4,y+7),new Point(7,y+10),new Point(12,y+4)});
        if(Text.Length>0)TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(20,0,Math.Max(1,Width-20),Height),
            ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,ClientRectangle);
    }
}

internal sealed class SettingsNavButton : Button {
    internal int IconIndex;
    internal string Description;
    internal Color Badge;
    internal bool Active;
    bool hover;
    readonly Font titleFont=new Font("Segoe UI",9,FontStyle.Bold);
    readonly Font detailFont=new Font("Segoe UI",8);

    internal SettingsNavButton() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        Cursor=Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
    protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Parent.BackColor);
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        if(Active || hover || Focused) {
            using(var path=StudioShapes.Round(new Rectangle(1,1,Width-3,Height-3),10))
            using(var fill=new SolidBrush(Active?Color.FromArgb(39,53,76):Color.FromArgb(30,39,53)))
            using(var pen=new Pen(Active||Focused?Color.FromArgb(91,121,170):Color.FromArgb(58,70,90))) {
                e.Graphics.FillPath(fill,path);e.Graphics.DrawPath(pen,path);
            }
        }
        SettingsIcons.Draw(e.Graphics,new Rectangle(11,(Height-28)/2,28,28),IconIndex,Badge);
        var flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(e.Graphics,Text,titleFont,new Rectangle(49,10,Width-53,23),Color.FromArgb(230,236,251),flags);
        TextRenderer.DrawText(e.Graphics,Description,detailFont,new Rectangle(49,33,Width-53,18),Color.FromArgb(150,167,192),flags);
    }
    protected override void Dispose(bool disposing){if(disposing){titleFont.Dispose();detailFont.Dispose();}base.Dispose(disposing);}
}

internal sealed class SettingsDropDown : ComboBox {
    internal string Placeholder="";
    internal Func<int,bool> ItemAvailable;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr GetWindowDC(IntPtr window);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern int ReleaseDC(IntPtr window,IntPtr dc);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool ValidateRect(IntPtr window,IntPtr rect);
    protected override void OnSizeChanged(EventArgs e) {
        base.OnSizeChanged(e);
        if(DropDownStyle!=ComboBoxStyle.DropDownList||Width<6||Height<6)return;
        var old=Region;
        using(var shape=StudioShapes.Round(new Rectangle(1,1,Width-2,Height-2),8))Region=new Region(shape);
        if(old!=null)old.Dispose();
    }
    protected override CreateParams CreateParams {
        get {
            var parameters=base.CreateParams;
            if(DropDownStyle==ComboBoxStyle.DropDownList) {
                parameters.Style&=~0x00800000;
                parameters.ExStyle&=~0x00000200;
            }
            return parameters;
        }
    }
    protected override void WndProc(ref Message message) {
        const int nonClientPaint=0x0085;
        const int paint=0x000F,print=0x0317,printClient=0x0318;
        if((message.Msg!=paint&&message.Msg!=print&&message.Msg!=printClient&&message.Msg!=nonClientPaint)||!IsHandleCreated||
            DropDownStyle!=ComboBoxStyle.DropDownList||Width<30||Height<10) {
            base.WndProc(ref message);return;
        }
        if(message.Msg==paint)ValidateRect(Handle,IntPtr.Zero);
        bool own=message.Msg==paint||message.Msg==nonClientPaint;
        IntPtr dc=own?GetWindowDC(Handle):message.WParam;
        if(dc==IntPtr.Zero)return;
        try {using(var graphics=Graphics.FromHdc(dc)) {
            graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var background=new SolidBrush(Parent==null?BackColor:Parent.BackColor))
                graphics.FillRectangle(background,new Rectangle(0,0,Width,Height));
            using(var shape=StudioShapes.Round(new Rectangle(1,1,Width-3,Height-3),8))
            using(var fill=new SolidBrush(BackColor))
            using(var rim=new Pen(Focused?Color.FromArgb(96,124,170):Color.FromArgb(55,67,87))) {
                graphics.FillPath(fill,shape);
                graphics.DrawPath(rim,shape);
            }
            var text=new Rectangle(9,0,Width-33,Height);
            Color color=Enabled&&SelectedIndex>=0?ForeColor:Color.FromArgb(150,167,192);
            TextRenderer.DrawText(graphics,SelectedIndex<0?Placeholder:Text,Font,text,color,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            int x=Width-14,y=Height/2;
            using(var arrow=new Pen(color,1.2f))graphics.DrawLines(arrow,new[]{new Point(x-3,y-2),new Point(x,y+1),new Point(x+3,y-2)});
        }} finally {if(own)ReleaseDC(Handle,dc);}
    }
    protected override void OnKeyDown(KeyEventArgs e) {
        if(ItemAvailable!=null&&!DroppedDown&&(e.KeyCode==Keys.Up||e.KeyCode==Keys.Down)) {
            int step=e.KeyCode==Keys.Up?-1:1;
            int first=SelectedIndex<0&&step<0?Items.Count-1:SelectedIndex+step;
            for(int index=first;index>=0&&index<Items.Count;index+=step)
                if(ItemAvailable(index)){SelectedIndex=index;break;}
            e.SuppressKeyPress=true;
            return;
        }
        base.OnKeyDown(e);
    }
}

internal sealed class SettingsTextBox : TextBox {
    internal string Hint="";
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr horizontal,IntPtr vertical);

    protected override void WndProc(ref Message message) {
        if(message.Msg==0x020a&&Multiline&&Lines.Length>0) {
            int delta=unchecked((short)((message.WParam.ToInt64()>>16)&0xffff));
            SendMessage(Handle,0x00b6,IntPtr.Zero,new IntPtr(-delta/40));
            return;
        }
        base.WndProc(ref message);
        if((message.Msg!=0x000f&&message.Msg!=0x0318)||Hint.Length==0||TextLength>0||Focused||
            (message.Msg==0x0318&&message.WParam==IntPtr.Zero))return;
        using(var canvas=message.Msg==0x000f?Graphics.FromHwnd(Handle):Graphics.FromHdc(message.WParam))
            TextRenderer.DrawText(canvas,Hint,Font,ClientRectangle,Color.FromArgb(124,143,169),
                TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
    }
}

internal sealed class SettingsEditSurface : Panel {
    readonly TextBox field;
    internal SettingsEditSurface(TextBox text) {
        field=text;BackColor=text.BackColor;Padding=new Padding(11,7,11,7);
        Height=text.Multiline?105:37;MinimumSize=new Size(0,Height);
        SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        text.BorderStyle=BorderStyle.None;text.Dock=DockStyle.Fill;text.Margin=Padding.Empty;
        Controls.Add(text);
        Click+=delegate{text.Focus();};
        text.GotFocus+=delegate{Invalidate();};text.LostFocus+=delegate{Invalidate();};
    }
    protected override void OnPaintBackground(PaintEventArgs e) {
        using(var background=new SolidBrush(Parent==null?BackColor:Parent.BackColor))
            e.Graphics.FillRectangle(background,ClientRectangle);
        if(Width<5 || Height<5)return;
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using(var shape=StudioShapes.Round(new Rectangle(1,1,Width-3,Height-3),8))
        using(var fill=new SolidBrush(field.Enabled?BackColor:Color.FromArgb(30,37,47)))
        using(var rim=new Pen(field.Focused?Color.FromArgb(96,124,170):Color.FromArgb(55,67,87))) {
            e.Graphics.FillPath(fill,shape);e.Graphics.DrawPath(rim,shape);
        }
    }
}

internal sealed class SettingsStatus : Control {
    bool changed;

    internal SettingsStatus() {
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        Font=new Font("Segoe UI",8.5f,FontStyle.Bold);AccessibleRole=AccessibleRole.StatusBar;
    }

    internal void SetChanged(bool value) {
        changed=value;Text=value?"Có thay đổi chưa lưu":"Đã lưu thiết lập";
        Size=new Size(TextRenderer.MeasureText(Text,Font).Width+19,25);Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using(var shape=StudioShapes.Round(new Rectangle(1,1,Width-3,Height-3),7))
        using(var fill=new SolidBrush(changed?Color.FromArgb(53,43,33):Color.FromArgb(26,49,45)))
        using(var pen=new Pen(changed?Color.FromArgb(127,95,52):Color.FromArgb(51,94,82))) {
            e.Graphics.FillPath(fill,shape);e.Graphics.DrawPath(pen,shape);
        }
        TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,changed?Color.FromArgb(229,185,126):Color.FromArgb(130,216,189),
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
    }
}
