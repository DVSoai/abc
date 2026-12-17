using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;

internal static class PublicCatalogHttp {
    const string UserAgent = "RinachiStudioClone/1.0 (desktop media catalog)";

    internal static string Json(string address,int limit) {
        string file=Path.Combine(Path.GetTempPath(),"rinachi-catalog-"+Guid.NewGuid().ToString("N")+".json");
        try {
            Fetch(address,file,"application/json",false,limit,25);
            if(new FileInfo(file).Length>limit)throw new IOException("Phản hồi danh mục quá lớn.");
            return File.ReadAllText(file);
        } finally {File.Delete(file);}
    }

    internal static string Fetch(string address,string file,string accept,bool redirect,long limit,int timeout,string referer=null) {
        Uri uri;
        if(!Uri.TryCreate(address,UriKind.Absolute,out uri) || uri.Scheme!="https" || uri.UserInfo.Length!=0)
            throw new ArgumentException("Nguồn công khai phải là URL HTTPS.");
        string exe=Path.Combine(Environment.SystemDirectory,"curl.exe");
        string args="--disable --fail --silent --show-error --proto \"=https\" --proto-redir \"=https\" "+
            "--connect-timeout 12 --max-time "+timeout.ToString(CultureInfo.InvariantCulture)+" --user-agent "+Quote(UserAgent)+
            " --header "+Quote("Accept: "+accept)+" --output "+Quote(file)+" --write-out \"%{content_type}\"";
        if(referer!=null)args+=" --referer "+Quote(referer);
        if(redirect)args+=" --location --max-redirs 8";
        if(limit>0)args+=" --max-filesize "+limit.ToString(CultureInfo.InvariantCulture);
        args+=" --url "+Quote(uri.AbsoluteUri);
        using(var proc=Process.Start(new ProcessStartInfo(exe,args){
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true
        })) {
            Task<string> stdout=proc.StandardOutput.ReadToEndAsync();
            Task<string> stderr=proc.StandardError.ReadToEndAsync();
            proc.WaitForExit();
            if(proc.ExitCode!=0)throw new IOException(stderr.GetAwaiter().GetResult().Trim());
            return stdout.GetAwaiter().GetResult().Trim();
        }
    }

    static string Quote(string value) {
        if(value.IndexOf('"')>=0||value.IndexOf('\r')>=0||value.IndexOf('\n')>=0)
            throw new ArgumentException("Đối số không hợp lệ.");
        return "\""+value+"\"";
    }
}
