using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyVersion("1.0.0.0")]

internal sealed class ReleaseManifest {
    public string version {get;set;}
    public string notes {get;set;}
}

internal static class UpdateCheck {
    internal static ReleaseManifest Read(string feed) {
        Uri address;
        if(!Uri.TryCreate(feed, UriKind.Absolute, out address) ||
            (address.Scheme!="https" && !(address.Scheme=="http" && address.IsLoopback)) ||
            address.UserInfo.Length>0)
            throw new ArgumentException("Nhập địa chỉ HTTPS của danh mục phát hành.");
        var request=(HttpWebRequest)WebRequest.Create(address);
        request.AllowAutoRedirect=false;
        request.Timeout=request.ReadWriteTimeout=15000;
        request.Accept="application/json";
        using(var response=(HttpWebResponse)request.GetResponse())
        using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)) {
            var buffer=new char[16385];
            int length=reader.ReadBlock(buffer,0,buffer.Length);
            if(length==buffer.Length)throw new IOException("Danh mục phát hành quá lớn.");
            var data=new JavaScriptSerializer().Deserialize<ReleaseManifest>(new string(buffer,0,length));
            Version found;
            if(data==null || !Version.TryParse(data.version,out found))
                throw new IOException("Danh mục thiếu số phiên bản hợp lệ.");
            return data;
        }
    }

    internal static Version Current { get { return typeof(UpdateCheck).Assembly.GetName().Version; } }

    internal static bool IsNewer(ReleaseManifest release) {
        var candidate=new Version(release.version);
        return new Version(candidate.Major,candidate.Minor,Math.Max(0,candidate.Build),Math.Max(0,candidate.Revision)) > Current;
    }

    internal static void Show(Form owner) {
        using(var dialog=new Form{Text="Cập nhật · Rinachi Studio-clone",Width=660,Height=360,
            StartPosition=FormStartPosition.CenterParent}) {
            var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(15),RowCount=5,ColumnCount=1};
            for(int i=0;i<4;i++)panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var url=new TextBox{Dock=DockStyle.Top,AccessibleName="URL danh mục bản phát hành"};
            var check=new Button{Text="Kiểm tra bản mới",AutoSize=true};
            var status=new Label{Text="Bản đang chạy "+Current,AutoSize=true};
            var notes=new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical};
            check.Click+=async delegate{
                string feed=url.Text.Trim();
                check.Enabled=false;notes.Clear();status.Text="Đang kiểm tra…";
                try{
                    var release=await Task.Run(()=>Read(feed));
                    status.Text=IsNewer(release)?"Có bản mới "+release.version:"Bản đang chạy đã cập nhật";
                    notes.Text=release.notes ?? "";
                }catch(Exception error){status.Text=error.Message;}
                finally{check.Enabled=true;}
            };
            panel.Controls.Add(new Label{Text="URL danh mục bản phát hành",AutoSize=true});
            panel.Controls.Add(url);panel.Controls.Add(check);panel.Controls.Add(status);panel.Controls.Add(notes);
            dialog.Controls.Add(panel);dialog.ShowDialog(owner);
        }
    }
}
