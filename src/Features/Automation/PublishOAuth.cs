using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

internal static class PublishOAuth {
    static string Base64(byte[] data){return Convert.ToBase64String(data).TrimEnd('=').Replace('+','-').Replace('/','_');}
    static string RandomToken() {
        var bytes=new byte[32];
        using(var random=RandomNumberGenerator.Create())random.GetBytes(bytes);
        return Base64(bytes);
    }
    internal static async Task<PublishSecrets.Account> YouTube(string client,string secret,CancellationToken cancel) {
        if(string.IsNullOrWhiteSpace(client)||string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException("Nhập OAuth Client ID và Client Secret của ứng dụng Desktop.");
        var socket=new TcpListener(IPAddress.Loopback,0);
        socket.Start();
        int port=((IPEndPoint)socket.LocalEndpoint).Port;socket.Stop();
        string redirect="http://127.0.0.1:"+port+"/";
        string state=RandomToken(),verifier=RandomToken(),challenge;
        using(var hash=SHA256.Create())challenge=Base64(hash.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
        using(var receiver=new HttpListener()) {
            receiver.Prefixes.Add(redirect);receiver.Start();
            var uri="https://accounts.google.com/o/oauth2/v2/auth?response_type=code&access_type=offline&prompt=consent"+
                "&client_id="+Uri.EscapeDataString(client)+"&redirect_uri="+Uri.EscapeDataString(redirect)+
                "&scope="+Uri.EscapeDataString("https://www.googleapis.com/auth/youtube.upload https://www.googleapis.com/auth/youtube.readonly")+
                "&state="+state+"&code_challenge="+challenge+"&code_challenge_method=S256";
            Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});
            using(cancel.Register(receiver.Stop)) {
                try {
                    while(true) {
                        cancel.ThrowIfCancellationRequested();
                        var reply=await receiver.GetContextAsync();
                        if(reply.Request.Url.AbsolutePath!="/"||reply.Request.QueryString["state"]!=state) {
                            reply.Response.StatusCode=400;reply.Response.Close();continue;
                        }
                        string code=reply.Request.QueryString["code"];
                        byte[] notice=Encoding.UTF8.GetBytes(string.IsNullOrEmpty(code)?"Chưa cấp quyền cho Rinachi.":"Đã nhận phản hồi. Bạn có thể quay lại Rinachi.");
                        reply.Response.ContentType="text/plain; charset=utf-8";
                        reply.Response.Close(notice,false);
                        if(string.IsNullOrEmpty(code))throw new InvalidOperationException("Bạn chưa cấp quyền YouTube.");
                        return await Task.Run(()=>new PublishClient().ExchangeYouTube(client,secret,code,redirect,verifier,cancel));
                    }
                }catch(HttpListenerException){cancel.ThrowIfCancellationRequested();throw;}
                 catch(ObjectDisposedException){cancel.ThrowIfCancellationRequested();throw;}
            }
        }
    }
}
