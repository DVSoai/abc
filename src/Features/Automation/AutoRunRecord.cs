using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

internal sealed class AutoStepProgress {
    internal readonly string Key,File,Step,Status,Detail;
    internal AutoStepProgress(string node,int index,string file,string step,string status,string detail) {
        Key=node+":"+index;
        File=string.IsNullOrEmpty(file)?"—":file;
        Step=step;Status=status;Detail=detail;
    }
}
internal sealed class AutoRunRecord {
    public string Id{get;set;}
    public string Name{get;set;}
    public DateTime StartedUtc{get;set;}
    public string Output{get;set;}
    public string Status{get;set;}
    public int Files{get;set;}
    public string Route{get;set;}
    internal static string DescribeRoute(AutoFlow flow) {
        var lines=new List<string>();
        int chars=0;
        foreach(var wire in flow.Connections()) {
            string line=wire.Source.SourceLabel+" ["+wire.From+"] → "+wire.Target.Title+" ["+wire.To+"]";
            chars+=line.Length+2;
            if(chars>10000){lines.Add("…");break;}
            lines.Add(line);
        }
        return string.Join(Environment.NewLine,lines);
    }
    static string Folder {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rinachi Studio-clone","AutoRuns");}}
    internal void Save() {
        Directory.CreateDirectory(Folder);
        string final=Path.Combine(Folder,Id+".json");
        string temp=final+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllText(temp,PublishClient.Json.Serialize(this));
            if(File.Exists(final))File.Replace(temp,final,null);else File.Move(temp,final);
        }finally{File.Delete(temp);}
    }
    internal static List<AutoRunRecord> Load() {
        var rows=new List<AutoRunRecord>();
        if(!Directory.Exists(Folder))return rows;
        foreach(var file in Directory.EnumerateFiles(Folder,"*.json").OrderByDescending(File.GetLastWriteTimeUtc).Take(300))try {
            if(new FileInfo(file).Length>65536)continue;
            var row=PublishClient.Json.Deserialize<AutoRunRecord>(File.ReadAllText(file));
            if(row!=null)rows.Add(row);
        }catch(IOException){}catch(ArgumentException){}catch(InvalidOperationException){}
        return rows.OrderByDescending(row=>row.StartedUtc).ToList();
    }
}
