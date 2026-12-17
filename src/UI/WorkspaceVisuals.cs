using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class StudioShapes {
    [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr handle,string app,string part);
    internal static void ThemeNativeDark(params Control[] controls) {
        if(SystemInformation.HighContrast)return;
        foreach(var control in controls) {
            Action apply=()=>SetWindowTheme(control.Handle,"DarkMode_Explorer",null);
            control.HandleCreated+=delegate{apply();};
            if(control.IsHandleCreated)apply();
        }
    }
    internal static GraphicsPath Round(Rectangle r, int radius) {
        var path = new GraphicsPath();
        int size = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        path.AddArc(r.Left, r.Top, size, size, 180, 90);
        path.AddArc(r.Right - size, r.Top, size, size, 270, 90);
        path.AddArc(r.Right - size, r.Bottom - size, size, size, 0, 90);
        path.AddArc(r.Left, r.Bottom - size, size, size, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class WorkspaceButton : Button {
    internal string Glyph;
    internal string BadgeAsset;
    internal string LineIcon;
    internal bool CleanOutline;
    internal bool IconOnly;
    internal Color BadgeColor = Color.FromArgb(78,95,132);
    bool hover;
    static readonly Dictionary<string, Image> BadgeImages = new Dictionary<string, Image>();

    static Image LoadBadge(string name) {
        Image badge;
        if(BadgeImages.TryGetValue(name,out badge))return badge;
        string bin=AppDomain.CurrentDomain.BaseDirectory;
        string relative=Path.Combine("assets","sidebar-icons",name+".png");
        string file=Path.Combine(bin,relative);
        if(!File.Exists(file))file=Path.GetFullPath(Path.Combine(bin,"..","..",relative));
        if(File.Exists(file)) {
            using(var source=Image.FromFile(file))badge=new Bitmap(source);
        }
        BadgeImages[name]=badge;
        return badge;
    }

    internal WorkspaceButton() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Font = new Font("Segoe UI", 9);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        if (Width < 4 || Height < 4) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var outline = new Rectangle(1, 1, Width - 3, Height - 3);
        using (var shape = StudioShapes.Round(outline, 8))
        using (var brush = new SolidBrush(hover && Enabled ? ControlPaint.Light(BackColor, 0.11f) : BackColor))
        using (var pen = new Pen(Focused ? Color.FromArgb(105,137,192) : FlatAppearance.BorderColor)) {
            e.Graphics.FillPath(brush, shape);
            if (!CleanOutline && (FlatAppearance.BorderSize != 0 || Focused)) e.Graphics.DrawPath(pen, shape);
        }
        int x = IconOnly ? Math.Max(2,(Width-22)/2) : Padding.Left + 3;
        var asset=string.IsNullOrEmpty(BadgeAsset)?null:LoadBadge(BadgeAsset);
        if (!string.IsNullOrEmpty(LineIcon)) {
            if(!IconOnly && TextAlign==ContentAlignment.MiddleCenter)x=Math.Max(x,(Width-TextRenderer.MeasureText(Text,Font).Width-21)/2);
            int size=IconOnly?Math.Min(18,Math.Min(Width-4,Height-4)):18;
            SettingsIcons.DrawAction(e.Graphics,new Rectangle(IconOnly?(Width-size)/2:x,(Height-size)/2,size,size),LineIcon,Enabled?ForeColor:Color.FromArgb(120,133,156));
            x+=22;
        } else if(asset!=null) {
            e.Graphics.DrawImage(asset,new Rectangle(x,(Height-22)/2,22,22));
            x+=29;
        } else if (!string.IsNullOrEmpty(Glyph)) {
            var badge = new Rectangle(x, (Height - 21) / 2, 22, 21);
            using (var path = StudioShapes.Round(badge, 6))
            using (var brush = new SolidBrush(Enabled ? BadgeColor : ControlPaint.Dark(BadgeColor))) {
                e.Graphics.FillPath(brush, path);
            }
            using (var font = new Font("Segoe MDL2 Assets", 10))
                TextRenderer.DrawText(e.Graphics, Glyph, font, badge, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            x += 29;
        }
        if(IconOnly)return;
        var text = new Rectangle(x, 0, Math.Max(1, Width - x - Padding.Right), Height);
        TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        if (TextAlign == ContentAlignment.MiddleCenter && asset==null && string.IsNullOrEmpty(Glyph) && string.IsNullOrEmpty(LineIcon)) flags |= TextFormatFlags.HorizontalCenter;
        TextRenderer.DrawText(e.Graphics, Text, Font, text, Enabled ? ForeColor : Color.FromArgb(120,133,156), flags);
    }
}

internal sealed class WorkspaceCard : TableLayoutPanel {
    internal Color Rim=Color.FromArgb(49,61,80);
    protected override void OnPaintBackground(PaintEventArgs e) {
        e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        if (Width < 4 || Height < 4) return;
        var old = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = StudioShapes.Round(new Rectangle(1, 1, Width - 3, Height - 3), 12))
        using (var brush = new SolidBrush(BackColor))
        using (var border = new Pen(Rim)) {
            e.Graphics.FillPath(brush, path);
            e.Graphics.DrawPath(border, path);
        }
        e.Graphics.SmoothingMode = old;
    }
}
