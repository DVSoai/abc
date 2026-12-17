using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

internal sealed class AutoSchedule {
    public string Mode{get;set;}
    public bool Enabled{get;set;}
    public int Minutes{get;set;}
    public int MinuteOfDay{get;set;}
    public int Days{get;set;}
    public string At{get;set;}
    public bool SkipProcessed{get;set;}
    internal static AutoSchedule Read(string text) {
        return string.IsNullOrWhiteSpace(text)?new AutoSchedule{Mode="daily",Enabled=true,Minutes=60,MinuteOfDay=540,Days=62,
            At=DateTime.Today.AddDays(1).AddHours(9).ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture),SkipProcessed=true}:
            PublishClient.Json.Deserialize<AutoSchedule>(text)??throwInvalid();
    }
    static AutoSchedule throwInvalid(){throw new ArgumentException("Lịch chạy không hợp lệ.");}
    internal void Validate() {
        if(!new[]{"interval","daily","weekly","once"}.Contains(Mode) || Minutes<1 || Minutes>10080 ||
           MinuteOfDay<0 || MinuteOfDay>=1440 || Days<0 || Days>127 || Mode=="weekly" && Days==0)
            throw new ArgumentException("Kiểm tra kiểu lịch, thời gian và ngày đã chọn.");
    }
    static DateTime Utc(DateTime local,TimeZoneInfo zone) {
        local=DateTime.SpecifyKind(local,DateTimeKind.Unspecified);
        while(zone.IsInvalidTime(local))local=local.AddMinutes(1);
        return TimeZoneInfo.ConvertTimeToUtc(local,zone);
    }
    internal DateTime? Next(DateTime afterUtc,TimeZoneInfo zone) {
        Validate();
        if(!Enabled)return null;
        if(Mode=="interval")return afterUtc.AddMinutes(Minutes);
        if(Mode=="once") {
            DateTime date;
            if(!DateTime.TryParseExact(At,"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out date))
                throw new ArgumentException("Ngày và giờ tùy chọn không hợp lệ.");
            var once=Utc(date,zone);
            return once>afterUtc?once:(DateTime?)null;
        }
        DateTime day=TimeZoneInfo.ConvertTimeFromUtc(afterUtc,zone).Date;
        for(int i=0;i<8;i++,day=day.AddDays(1)) {
            if(Mode=="weekly"&&(Days&(1<<(int)day.DayOfWeek))==0)continue;
            var next=Utc(day.AddMinutes(MinuteOfDay),zone);
            if(next>afterUtc)return next;
        }
        return null;
    }
}

internal sealed class ScheduledFlow {
    public string Id{get;set;}
    public string Name{get;set;}
    public string Workflow{get;set;}
    public string Output{get;set;}
    public string State{get;set;}
    public DateTime? NextUtc{get;set;}
    public AutoSchedule Schedule{get;set;}
    public List<string> Submitted{get;set;}
}

internal sealed class ScheduleBook {
    readonly string path;
    internal readonly List<ScheduledFlow> Plans;
    internal ScheduleBook(string path,bool recover=true) {
        this.path=path;
        Plans=File.Exists(path)?PublishClient.Json.Deserialize<List<ScheduledFlow>>(File.ReadAllText(path))??new List<ScheduledFlow>():new List<ScheduledFlow>();
        if(!recover)return;
        bool recovered=false;
        foreach(var plan in Plans.Where(plan=>plan.State=="Đang chạy")) {
            plan.State="Đã gián đoạn · kiểm tra đầu ra trước khi chạy tiếp";
            plan.Schedule.Enabled=false;
            recovered=true;
        }
        if(recovered)Save();
    }
    internal void Save() {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllText(temporary,PublishClient.Json.Serialize(Plans));
            if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);
        } finally{File.Delete(temporary);}
    }
    internal ScheduledFlow Arm(string name,string flow,string folder,AutoSchedule schedule,DateTime now,TimeZoneInfo zone) {
        var next=schedule.Next(now,zone);
        if(!next.HasValue)throw new ArgumentException("Lịch đang tắt hoặc thời điểm đã qua.");
        if(Plans.Count>=30)throw new InvalidOperationException("Danh sách lịch đã đủ 30 mục. Bỏ bớt lịch cũ.");
        var plan=new ScheduledFlow{Id=Guid.NewGuid().ToString("N"),Name=name,Workflow=flow,Output=folder,Schedule=schedule,
            NextUtc=next,State="Đang chờ",Submitted=new List<string>()};
        Plans.Add(plan);
        try{Save();}catch{Plans.Remove(plan);throw;}
        return plan;
    }
    internal ScheduledFlow Claim(DateTime utc,TimeZoneInfo zone) {
        var plan=Plans.Where(item=>item.NextUtc.HasValue&&item.NextUtc.Value<=utc&&item.Schedule.Enabled).OrderBy(item=>item.NextUtc).FirstOrDefault();
        if(plan==null)return null;
        DateTime? old=plan.NextUtc;string state=plan.State;
        plan.NextUtc=plan.Schedule.Next(utc,zone);
        plan.State="Đang chạy";
        try{Save();}catch{plan.NextUtc=old;plan.State=state;throw;}
        return plan;
    }
    internal void Complete(ScheduledFlow plan,string state) {
        plan.State=state;Save();
    }
    internal bool ReservePublication(ScheduledFlow plan,string key) {
        if(!plan.Schedule.SkipProcessed)return true;
        if(plan.Submitted==null)plan.Submitted=new List<string>();
        if(plan.Submitted.Contains(key))return false;
        if(plan.Submitted.Count>=2000)throw new InvalidOperationException("Lịch đã ghi đủ 2.000 lượt gửi. Tạo lịch mới để tiếp tục.");
        plan.Submitted.Add(key);
        try{Save();}catch{plan.Submitted.Remove(key);throw;}
        return true;
    }
}
