using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class ResourcePackage {
    internal readonly string Folder, Name, Source;
    internal readonly long Maximum;
    internal readonly KeyValuePair<string,string>[] Files;
    internal const string InstalledMarker=".rinachi-model";
    const string ArchiveManifest=".rinachi-files";
    readonly Func<string,string> fileSource;
    readonly string archiveHash;
    readonly string archivePrefix;
    bool WritesFileList {get{return archiveHash!=null||this==MangaRuntime||this==LocalPython;}}

    internal ResourcePackage(string folder,string name,string source,long maximum,params KeyValuePair<string,string>[] files)
        :this(folder,name,source,maximum,null,null,null,files) {}

    ResourcePackage(string folder,string name,string source,long maximum,Func<string,string> fileSource,
        string archiveHash,string archivePrefix,params KeyValuePair<string,string>[] files) {
        Folder=folder;Name=name;Source=source;Maximum=maximum;Files=files;this.fileSource=fileSource;
        this.archiveHash=archiveHash;this.archivePrefix=archivePrefix;
    }

    static KeyValuePair<string,string> FileHash(string file,string hash) {return new KeyValuePair<string,string>(file,hash);}
    static ResourcePackage Whisper(string variant,string name,string revision,string config,string weights,long maximum) {
        return new ResourcePackage("whisper-"+variant,name,"https://huggingface.co/Systran/faster-whisper-"+variant+"/resolve/"+revision+"/",maximum,
            FileHash("config.json",config),FileHash("tokenizer.json","fb7b63191e9bb045082c79fd742a3106a12c99513ab30df4a0d47fa6cb6fd0ab"),
            FileHash("vocabulary.txt","34ce3fe1c5041027b3f8d42912270993f986dbc4bb34cf27f951e34a1e453913"),FileHash("model.bin",weights));
    }

    internal static readonly ResourcePackage Base=Whisper("base","Whisper Base","ebe41f70d5b6dfa9166e2c581c45c9c0cfc57b66",
        "56a6d8110d311f19c8f0471e562832c7527f146b567275bfca59fcf7c184da9a","d01c3014881c9c6f3133c182f3d2887eb6ca1c789a7538c5c007196857a0a6a9",150000000);
    internal static readonly ResourcePackage Small=Whisper("small","Whisper Small","536b0662742c02347bc0e980a01041f333bce120",
        "b55496ac7940a7ae47d2c01eab40edfd8701feec1229d9cce3b40014383fb828","3e305921506d8872816023e4c273e75d2419fb89b24da97b4fe7bce14170d671",490000000);
    internal static readonly ResourcePackage Medium=Whisper("medium","Whisper Medium","08e178d48790749d25932bbc082711ddcfdfbc4f",
        "3622a2ddc41ec0e0fd4e68c13c6830f03b90c38d89aaad184de02c8c642cf807","9b45e1009dcc4ab601eff815b61d80e60ce3fd8c74c1a14f4a282258286b51ae",1540000000);
    internal static readonly ResourcePackage Piper=new ResourcePackage("piper-vi","Piper VAIS1000",
        "https://huggingface.co/rhasspy/piper-voices/resolve/7e394cbe8861b97c4b4bccbae60f2ce57dcd916f/vi/vi_VN/vais1000/medium/",65000000,
        FileHash("MODEL_CARD","30ddb0c918c28fea1af865c7b2e0b23b77a938734e5db8e667dc50b3b80e9993"),
        FileHash("vi_VN-vais1000-medium.onnx.json","19240ab1eb13e5eb9c7dd00f9d1de5db08ff88d591c5008cbd24f1a25f51e13a"),
        FileHash("vi_VN-vais1000-medium.onnx","0567643f67b8329a46b3f0b549befc58e1e7e21ef558677768068d23a41d8471"));

    IEnumerable<string> PackageFiles {
        get {
            var files=Files.Select(file=>file.Key);
            return this==VieNeu?files.Concat(new[]{CodecCache+"refs/main"}):files;
        }
    }

    internal bool Ready(string directory) {
        return PackageFiles.All(file=>{
            try{using(var stream=File.OpenRead(Path.Combine(directory,file)))return stream.ReadByte()!=-1;}
            catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
        });
    }

    internal bool HasPartialFiles(string directory) {
        return Files.Any(file=>File.Exists(Path.Combine(directory,file.Key)));
    }

    internal bool ManagedInstall(string models) {
        string directory=Path.Combine(Path.GetFullPath(models),Folder);
        try {
            if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)return false;
            string marker=Path.Combine(directory,InstalledMarker);
            return (File.GetAttributes(marker)&FileAttributes.ReparsePoint)==0 &&
                string.Equals(File.ReadAllText(marker).Trim(),Source,StringComparison.Ordinal);
        } catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }

    internal void Remove(string models) {
        string directory=Path.Combine(Path.GetFullPath(models),Folder);
        if(!ManagedInstall(models))throw new IOException("Chỉ có thể gỡ model do Rinachi Clone cài.");
        var files=PackageFiles.ToArray();
        string manifest=Path.Combine(directory,ArchiveManifest);
        if(WritesFileList&&File.Exists(manifest)) {
            if((File.GetAttributes(manifest)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Danh sách tệp gói là liên kết.");
            files=files.Concat(File.ReadAllLines(manifest)).Concat(new[]{ArchiveManifest}).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        foreach(var file in files) {
            string item=Path.GetFullPath(Path.Combine(directory,file));
            if(Path.IsPathRooted(file)||!item.StartsWith(directory+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Danh sách tệp gói không hợp lệ.");
            while(!string.Equals(item,directory,StringComparison.OrdinalIgnoreCase)) {
                if((File.Exists(item)||Directory.Exists(item)) && (File.GetAttributes(item)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Không thể gỡ model có tệp liên kết.");
                item=Path.GetDirectoryName(item);
            }
        }
        foreach(var file in files) {
            string path=Path.Combine(directory,file);
            if(File.Exists(path))File.Delete(path);
        }
        foreach(var file in files) {
            string parent=Path.GetDirectoryName(Path.GetFullPath(Path.Combine(directory,file)));
            while(!string.Equals(parent,directory,StringComparison.OrdinalIgnoreCase) && Directory.Exists(parent) &&
                !Directory.EnumerateFileSystemEntries(parent).Any()) {
                Directory.Delete(parent);parent=Path.GetDirectoryName(parent);
            }
        }
        File.Delete(Path.Combine(directory,InstalledMarker));
        if(!Directory.EnumerateFileSystemEntries(directory).Any())Directory.Delete(directory);
    }

    internal string Install(string models,CancellationToken token,IProgress<string> progress) {
        string parent=Path.GetFullPath(models);
        Directory.CreateDirectory(parent);
        string target=Path.Combine(parent,Folder);
        if(Ready(target))return Name+" đã có trong thư mục model.";
        string staging=Path.Combine(parent,".tai-"+Folder+"-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        string backup=null;
        try {
            if(this==MangaRuntime) {
                InstallMangaRuntime(staging,token,progress);
            } else if(this==LocalPython) {
                InstallLocalPython(staging,token,progress);
            } else if(archiveHash!=null) {
                string archive=Path.Combine(staging,"download.tar.bz2");
                DownloadVerified(Source,archive,archiveHash,Maximum,token,progress);
                SpeechProcess.Execute(SpeechProcess.StudioPython,new[]{"-I","-B","-X","utf8",
                    Path.Combine(SpeechProcess.ProjectRoot,"editor","resource_archive.py"),archive,staging,
                    archivePrefix,Maximum.ToString(System.Globalization.CultureInfo.InvariantCulture)},token,null);
                File.Delete(archive);
            } else {
                long remaining=Maximum;
                foreach(var file in Files) {
                    string output=Path.Combine(staging,file.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(output));
                    remaining-=DownloadVerified(fileSource==null?Source+file.Key:fileSource(file.Key),output,
                        file.Value,remaining,token,progress);
                }
            }
            token.ThrowIfCancellationRequested();
            if(this==VieNeu) {
                string reference=Path.Combine(staging,CodecCache+"refs/main");
                Directory.CreateDirectory(Path.GetDirectoryName(reference));
                File.WriteAllText(reference,CodecRevision);
            }
            if(!Ready(staging))throw new IOException("Gói chưa chứa đủ các tệp cần thiết.");
            if(WritesFileList)
                File.WriteAllLines(Path.Combine(staging,ArchiveManifest),Directory.EnumerateFiles(staging,"*",SearchOption.AllDirectories)
                    .Select(path=>path.Substring(staging.Length+1)).ToArray());
            if(Directory.Exists(target)) {
                if(Ready(target))return Name+" đã có trong thư mục model.";
                backup=target+"-truoc-khi-cai-"+Guid.NewGuid().ToString("N");
                Directory.Move(target,backup);
            }
            try{File.WriteAllText(Path.Combine(staging,InstalledMarker),Source);Directory.Move(staging,target);}
            catch{if(backup!=null && !Directory.Exists(target))Directory.Move(backup,target);throw;}
            return backup!=null?"Đã cài "+Name+". Bản cũ được lưu tại "+backup:
                "Đã tải và cài "+Name+".";
        } finally {
            if(Directory.Exists(staging))Directory.Delete(staging,true);
        }
    }

    static void InstallLocalPython(string staging,CancellationToken token,IProgress<string> progress) {
        string archive=Path.Combine(staging,"python.zip");
        DownloadVerified(PythonEmbed,archive,"4acbed6dd1c744b0376e3b1cf57ce906f9dc9e95e68824584c8099a63025a3c3",20000000,token,progress);
        string helper=Path.Combine(SpeechProcess.ProjectRoot,"editor","manga_resource_runtime.py");
        SpeechProcess.Execute(SpeechProcess.StudioPython,new[]{"-I","-B","-X","utf8",helper,"unpack-python",staging},token);
        SpeechProcess.Execute(Path.Combine(staging,"python","python.exe"),
            new[]{"-I","-B","-X","utf8",helper,"probe-python",staging},token);
        File.Delete(archive);
    }

    static void InstallMangaRuntime(string staging,CancellationToken token,IProgress<string> progress) {
        string temporary=Path.Combine(Path.GetTempPath(),"rnc-mg-"+Guid.NewGuid().ToString("N").Substring(0,12));
        Directory.CreateDirectory(temporary);
        try {
            PrepareMangaRuntime(staging,temporary,token,progress);
        } finally {
            Directory.Delete(temporary,true);
        }
    }

    static void PrepareMangaRuntime(string staging,string temporary,CancellationToken token,IProgress<string> progress) {
        string source=Path.Combine(staging,"source.zip"), python=Path.Combine(staging,"python.zip");
        string pip=Path.Combine(staging,"pip-25.1.1-py3-none-any.whl");
        string antlr=Path.Combine(staging,"antlr4-python3-runtime-4.9.3.tar.gz");
        Action<ProcessStartInfo> isolate=info=>{
            info.EnvironmentVariables["TEMP"]=temporary;
            info.EnvironmentVariables["TMP"]=temporary;
        };
        DownloadVerified(MangaSource,source,"ddb2fb749acecc990724586e612e4f8f603f1a8fb3fd3aa2909866c0515a5c32",100000000,token,progress);
        DownloadVerified(PythonEmbed,python,"4acbed6dd1c744b0376e3b1cf57ce906f9dc9e95e68824584c8099a63025a3c3",20000000,token,progress);
        DownloadVerified(PipWheel,pip,"2913a38a2abf4ea6b64ab507bd9e967f3b53dc1ede74b01b0931e1ce548751af",4000000,token,progress);
        DownloadVerified("https://files.pythonhosted.org/packages/3e/38/7859ff46355f76f8d19459005ca000b6e7012f2f1ca597746cbcd1fbfe5e/antlr4-python3-runtime-4.9.3.tar.gz",
            antlr,"f224469b4168294902bb1efa80a8bf7855f24c99aef99cbefc1bcd3cce77881b",200000,token,progress);
        SpeechProcess.Execute(SpeechProcess.StudioPython,new[]{"-I","-B","-m","pip","--isolated","wheel",
            "--no-cache-dir","--disable-pip-version-check","--no-deps","--wheel-dir",staging,antlr},token,isolate);
        string antlrWheel=Directory.GetFiles(staging,"antlr4_python3_runtime-4.9.3-*.whl").Single();
        string helper=Path.Combine(SpeechProcess.ProjectRoot,"editor","manga_resource_runtime.py");
        SpeechProcess.Execute(SpeechProcess.StudioPython,new[]{"-I","-B","-X","utf8",helper,"unpack",staging,MangaRevision},token);
        string embedded=Path.Combine(staging,"python","python.exe");
        if(progress!=null)progress.Report("Đang cài thư viện Manga và PyTorch CPU vào thư mục riêng…");
        SpeechProcess.Execute(embedded,new[]{"-I","-B","-X","utf8",helper,"pip",staging,"install",
            "--no-cache-dir","--no-compile","--disable-pip-version-check","--no-warn-script-location","--only-binary=:all:",
            "--target",Path.Combine(staging,"site"),"--retries","2","--timeout","20",
            "-r",Path.Combine(SpeechProcess.ProjectRoot,"editor","manga_cpu_requirements.txt"),
            antlrWheel,"torch==2.6.0+cpu","torchvision==0.21.0+cpu","--extra-index-url","https://download.pytorch.org/whl/cpu"},token,isolate);
        SpeechProcess.Execute(embedded,new[]{"-I","-B","-X","utf8",helper,"probe",staging},token);
        token.ThrowIfCancellationRequested();
        foreach(string archive in new[]{source,python,pip,antlr,antlrWheel})File.Delete(archive);
    }

    static long DownloadVerified(string address,string output,string expected,long maximum,CancellationToken token,IProgress<string> progress) {
        token.ThrowIfCancellationRequested();
        long bytes;
        var request=(HttpWebRequest)WebRequest.Create(address);
        request.Timeout=30000;request.ReadWriteTimeout=30000;request.UserAgent="Rinachi-Studio-clone";
        using(token.Register(request.Abort))
        using(var response=request.GetResponse())
        using(var input=response.GetResponseStream())bytes=Copy(input,output,Path.GetFileName(output),token,progress,maximum);
        if(!Verified(output,expected))throw new IOException("Không xác minh được tệp "+Path.GetFileName(output)+".");
        return bytes;
    }

    static long Copy(Stream input,string output,string name,CancellationToken token,IProgress<string> progress,long maximum) {
        long bytes=0,reported=-1;
        var buffer=new byte[256*1024];
        using(var file=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
            for(int count;(count=input.Read(buffer,0,buffer.Length))>0;) {
                token.ThrowIfCancellationRequested();
                bytes+=count;
                if(bytes>maximum)throw new IOException("Dung lượng tệp model không hợp lệ.");
                file.Write(buffer,0,count);
                long mib=bytes/(1024*1024);
                if(mib==reported)continue;
                reported=mib;
                if(progress!=null)progress.Report("Đang tải "+name+" · "+mib+" MiB");
            }
        }
        return bytes;
    }

    static bool Verified(string path,string expected) {
        if(expected.Length==40) {
            byte[] bytes=File.ReadAllBytes(path);
            byte[] header=System.Text.Encoding.ASCII.GetBytes("blob "+bytes.LongLength.ToString(System.Globalization.CultureInfo.InvariantCulture)+"\0");
            using(var sha=SHA1.Create()) {
                sha.TransformBlock(header,0,header.Length,header,0);
                sha.TransformFinalBlock(bytes,0,bytes.Length);
                return string.Equals(BitConverter.ToString(sha.Hash).Replace("-",""),expected,StringComparison.OrdinalIgnoreCase);
            }
        }
        using(var stream=File.OpenRead(path))using(var sha=SHA256.Create())
            return string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-",""),expected,StringComparison.OrdinalIgnoreCase);
    }
}

partial class StudioClone {
    void ShowResourceDownloads(IWin32Window owner) {ShowResourceStudio(owner,true);}
}
