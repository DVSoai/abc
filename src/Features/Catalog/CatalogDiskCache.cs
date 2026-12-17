using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal static class CatalogDiskCache {
    internal const int EntryLimit=512*1024;
    static readonly object Gate=new object();
    static readonly TimeSpan PageLifetime=TimeSpan.FromMinutes(30);
    static readonly Regex CacheName=new Regex(@"^(poster|page|frame)-[a-f0-9]{64}\.cache$",RegexOptions.CultureInvariant);
    internal static string Root {get{return Path.Combine(StudioClone.DownloadStateFolder,"Downloads","cache","catalogue");}}

    static string EntryPath(string kind,string key) {
        using(var sha=SHA256.Create()){
            string hash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-","").ToLowerInvariant();
            string name=kind+"-"+hash+".cache";
            if(!CacheName.IsMatch(name))throw new ArgumentException("Loại bộ nhớ đệm không hợp lệ.");
            return Path.Combine(Root,name);
        }
    }

    static bool HasOrdinaryRoot() {
        for(var parent=new DirectoryInfo(Root);parent!=null;parent=parent.Parent){
            if(parent.Exists&&(parent.Attributes&FileAttributes.ReparsePoint)!=0)return false;
        }
        return true;
    }

    internal static byte[] Read(string kind,string key) {
        lock(Gate){
            try{
                if(!HasOrdinaryRoot())return null;
                var file=new FileInfo(EntryPath(kind,key));
                if(!file.Exists||(file.Attributes&FileAttributes.ReparsePoint)!=0||file.Length>EntryLimit)return null;
                DateTime now=DateTime.UtcNow;
                if(kind=="page"&&now-file.LastWriteTimeUtc>PageLifetime)return null;
                byte[] bytes=File.ReadAllBytes(file.FullName);
                File.SetLastAccessTimeUtc(file.FullName,now);
                return bytes.Length<=EntryLimit?bytes:null;
            }catch(IOException){}
            catch(UnauthorizedAccessException){}
            return null;
        }
    }

    internal static void Write(string kind,string key,byte[] bytes) {
        if(bytes.Length==0||bytes.Length>EntryLimit)return;
        lock(Gate){
            try{
                if(!HasOrdinaryRoot())return;
                Directory.CreateDirectory(Root);
                string destination=EntryPath(kind,key);
                string temp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{
                    File.WriteAllBytes(temp,bytes);
                    if(File.Exists(destination)){
                        if((File.GetAttributes(destination)&FileAttributes.ReparsePoint)!=0)return;
                        File.Replace(temp,destination,null);
                    }else File.Move(temp,destination);
                    File.SetLastAccessTimeUtc(destination,DateTime.UtcNow);
                }finally{File.Delete(temp);}
                Prune();
            }catch(IOException){}
            catch(UnauthorizedAccessException){}
        }
    }

    internal static T FirstPage<T>(string key,Func<T> fetch) where T:class {
        var json=new JavaScriptSerializer();
        byte[] cached=Read("page",key);
        if(cached!=null){
            try{
                T result=json.Deserialize<T>(Encoding.UTF8.GetString(cached));
                if(result!=null)return result;
            }catch(ArgumentException){}
            catch(InvalidOperationException){}
        }
        T fresh=fetch();
        if(fresh!=null){
            try{Write("page",key,Encoding.UTF8.GetBytes(json.Serialize(fresh)));}
            catch(ArgumentException){}
            catch(InvalidOperationException){}
        }
        return fresh;
    }

    internal static void Prune() {
        lock(Gate){
            try{
                if(!HasOrdinaryRoot()||!Directory.Exists(Root))return;
                var files=new DirectoryInfo(Root).EnumerateFiles("*.cache")
                    .Where(file=>CacheName.IsMatch(file.Name)&&(file.Attributes&FileAttributes.ReparsePoint)==0)
                    .OrderBy(file=>file.LastAccessTimeUtc).ThenBy(file=>file.LastWriteTimeUtc).ToArray();
                long total=files.Sum(file=>file.Length);
                long budget=(long)DownloadPreferences.CacheMegabytes*1024*1024;
                foreach(var file in files){
                    if(total<=budget)break;
                    long size=file.Length;
                    file.Delete();
                    total-=size;
                }
            }catch(IOException){}
            catch(UnauthorizedAccessException){}
        }
    }
}
