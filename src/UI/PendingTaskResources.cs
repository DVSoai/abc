using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class StudioClone {
    bool EnsureTaskResources(string task,params ResourcePackage[] needed) {
        string root=ModelsDirectory;
        var missing=needed.Where(package=>package!=null&&!package.Ready(Path.Combine(root,package.Folder))).Distinct().ToArray();
        if(missing.Length==0)return true;
        using(var dialog=StudioDialog("Tài nguyên cho tác vụ đang chờ",640,350))
        using(var cancellation=new CancellationTokenSource()) {
            dialog.BackColor=SettingsSurface;
            var stack=SettingsStack();stack.Padding=new Padding(18,12,18,12);
            SettingsAdd(stack,SettingsText("Bạn có muốn cài tài nguyên cần thiết không?",15,true));
            SettingsAdd(stack,SettingsText("Tác vụ đang chờ · "+task,10,true));
            var list=SettingsGroup(stack,"TÀI NGUYÊN CÒN THIẾU");
            foreach(var package in missing)SettingsAdd(list,SettingsText(package.Name,9,true));
            long neededBytes=missing.Sum(package=>package.Maximum);
            var state=SettingsText("Cần tối đa khoảng "+(neededBytes/1000000)+" MB trống. Cài xong sẽ tiếp tục tác vụ.",9,false,true);
            state.MaximumSize=new Size(570,0);SettingsAdd(stack,state);
            var row=SettingsLine();var install=SettingsButton("Cài và tiếp tục",144,true);install.LineIcon="download";
            var cancel=SettingsButton("Hủy tác vụ",112);
            row.Controls.AddRange(new Control[]{install,cancel});SettingsAdd(stack,row);dialog.Controls.Add(stack);
            bool active=false;
            dialog.Shown+=delegate{cancel.Focus();};
            cancel.Click+=delegate {
                if(active)cancellation.Cancel();
                else dialog.DialogResult=DialogResult.Cancel;
            };
            dialog.FormClosing+=(sender,args)=>{
                if(active){cancellation.Cancel();args.Cancel=true;}
            };
            install.Click+=async delegate{
                try {
                    if(new DriveInfo(Path.GetPathRoot(root)).AvailableFreeSpace<neededBytes) {
                        state.Text="Không đủ dung lượng để cài các gói đã chọn.";return;
                    }
                    active=true;install.Enabled=false;cancel.Text="Dừng tải";
                    var progress=new Progress<string>(line=>{if(active)state.Text=line;});
                    await Task.Run(()=>InstallPendingResources(root,missing,cancellation.Token,progress));
                    cancellation.Token.ThrowIfCancellationRequested();
                    active=false;dialog.DialogResult=DialogResult.OK;
                } catch(Exception error) {
                    active=false;
                    if(cancellation.IsCancellationRequested){dialog.DialogResult=DialogResult.Cancel;return;}
                    cancel.Text="Hủy tác vụ";install.Enabled=true;
                    state.Text="Cài tài nguyên thất bại. "+error.Message;
                }
            };
            return dialog.ShowDialog(this)==DialogResult.OK;
        }
    }

    internal static void InstallPendingResources(string root,ResourcePackage[] packages,CancellationToken token,IProgress<string> progress) {
        foreach(var package in packages) {
            token.ThrowIfCancellationRequested();
            if(!package.Ready(Path.Combine(root,package.Folder)))package.Install(root,token,progress);
            if(!package.Ready(Path.Combine(root,package.Folder)))throw new IOException("Chưa đủ tệp "+package.Name+".");
        }
        token.ThrowIfCancellationRequested();
    }
}
