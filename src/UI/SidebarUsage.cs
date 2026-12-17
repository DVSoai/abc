using System;
using System.Diagnostics;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class SidebarUsage : Control {
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus {
        internal uint Length, Load;
        internal ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile,
            TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }
    [DllImport("kernel32.dll")]
    static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("kernel32.dll")]
    static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    readonly Timer timer=new Timer{Interval=1250};
    readonly Stopwatch elapsed=Stopwatch.StartNew();
    long idleBefore, totalBefore, receivedBefore, sentBefore;
    int? cpu, ram;
    string network="—";
    bool haveNetwork;

    internal SidebarUsage() {
        Size=new Size(172,73);
        AccessibleName="Mức sử dụng hệ thống";
        Font=new Font("Segoe UI",8);
        SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        timer.Tick+=delegate{if(Visible)Sample();};
        Sample();
        timer.Start();
    }

    void Sample() {
        long idle,kernel,user;
        if(GetSystemTimes(out idle,out kernel,out user)) {
            long total=kernel+user, ticks=total-totalBefore;
            if(totalBefore>0 && ticks>0)cpu=Bounded(100.0*(ticks-idle+idleBefore)/ticks);
            totalBefore=total;idleBefore=idle;
        }
        var memory=new MemoryStatus{Length=(uint)Marshal.SizeOf(typeof(MemoryStatus))};
        if(GlobalMemoryStatusEx(ref memory))ram=Bounded(memory.Load);
        try {
            long received=0,sent=0;
            foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces()) {
                if(adapter.OperationalStatus!=OperationalStatus.Up || adapter.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
                var traffic=adapter.GetIPStatistics();
                received+=traffic.BytesReceived;sent+=traffic.BytesSent;
            }
            double seconds=elapsed.Elapsed.TotalSeconds;
            if(haveNetwork && seconds>0)
                network=string.Format("↓{0:0.0} ↑{1:0.0} KB/s",Math.Max(0,received-receivedBefore)/(1024*seconds),
                    Math.Max(0,sent-sentBefore)/(1024*seconds));
            receivedBefore=received;sentBefore=sent;haveNetwork=true;
        } catch(NetworkInformationException) {
            network="—";haveNetwork=false;
        }
        elapsed.Restart();
        AccessibleDescription=string.Format("CPU {0}, GPU chưa có số đo, RAM {1}, mạng {2}",Value(cpu),Value(ram),network);
        Invalidate();
    }

    static int Bounded(double value){return (int)Math.Round(Math.Max(0,Math.Min(100,value)));}
    static string Value(int? value){return value.HasValue?value.Value+"%":"—";}

    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Parent==null?BackColor:Parent.BackColor);
        DrawMeter(e.Graphics,"CPU",cpu,Color.FromArgb(242,196,111),0);
        DrawMeter(e.Graphics,"GPU",null,Color.FromArgb(179,159,235),18);
        DrawMeter(e.Graphics,"RAM",ram,Color.FromArgb(104,203,210),36);
        var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
        TextRenderer.DrawText(e.Graphics,"NET",Font,new Rectangle(0,54,36,18),Color.FromArgb(165,183,207),flags);
        TextRenderer.DrawText(e.Graphics,network,Font,new Rectangle(37,54,Width-37,18),Color.FromArgb(222,232,250),flags|TextFormatFlags.Right);
    }

    void DrawMeter(Graphics graphics,string label,int? value,Color color,int y) {
        var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
        TextRenderer.DrawText(graphics,label,Font,new Rectangle(0,y,34,18),Color.FromArgb(165,183,207),flags);
        var bar=new Rectangle(34,y+4,Math.Max(4,Width-76),10);
        using(var track=new SolidBrush(Color.FromArgb(46,56,73)))graphics.FillRectangle(track,bar);
        if(value.GetValueOrDefault()>0) {
            bar.Width=Math.Max(2,bar.Width*value.Value/100);
            using(var progress=new SolidBrush(color))graphics.FillRectangle(progress,bar);
        }
        TextRenderer.DrawText(graphics,Value(value),Font,new Rectangle(Width-39,y,39,18),color,flags|TextFormatFlags.Right);
    }

    protected override void Dispose(bool disposing) {
        if(disposing)timer.Dispose();
        base.Dispose(disposing);
    }
}
