using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class StudioClone {
    void ConfigureScheduleNode(TableLayoutPanel host,FlowNode node,Action<string> commit,Action<string> report) {
        var settings=AutoSchedule.Read(node.Value);
        var enabled=new CheckBox{Text="Bật lịch chạy",Checked=settings.Enabled,ForeColor=Ink,AutoSize=true};
        SettingsAdd(host,enabled);
        string[] modes={"interval","daily","weekly","once"};
        var mode=SettingsCombo("Kiểu lịch","Theo chu kỳ","Mỗi ngày","Ngày trong tuần","Ngày/giờ tùy chọn");
        mode.SelectedIndex=Math.Max(0,Array.IndexOf(modes,settings.Mode));
        SettingsAdd(host,SettingsText("Kiểu lịch"));SettingsAdd(host,mode);
        var frequency=new NumericUpDown{Minimum=1,Maximum=10080,Value=Math.Max(1,Math.Min(10080,settings.Minutes)),AccessibleName="Chu kỳ (phút)",BackColor=SettingsField,ForeColor=Ink};
        var frequencyLabel=SettingsText("Chu kỳ (phút)");SettingsAdd(host,frequencyLabel);SettingsAdd(host,frequency);
        var label=SettingsText("Giờ chạy");
        var time=new DateTimePicker{ShowUpDown=true,Format=DateTimePickerFormat.Custom,CustomFormat="HH:mm",
            Value=DateTime.Today.AddMinutes(Math.Max(0,Math.Min(1439,settings.MinuteOfDay))),AccessibleName="Giờ chạy"};
        SettingsAdd(host,label);SettingsAdd(host,time);
        var days=new CheckedListBox{CheckOnClick=true,BackColor=SettingsField,ForeColor=Ink,BorderStyle=BorderStyle.None,Height=126,AccessibleName="Ngày trong tuần"};
        string[] names={"Chủ nhật","Thứ hai","Thứ ba","Thứ tư","Thứ năm","Thứ sáu","Thứ bảy"};
        for(int i=0;i<names.Length;i++)days.Items.Add(names[i],(settings.Days&(1<<i))!=0);
        SettingsAdd(host,days);
        DateTime at;
        var date=new DateTimePicker{Format=DateTimePickerFormat.Custom,CustomFormat="dd/MM/yyyy HH:mm",AccessibleName="Ngày và giờ tùy chọn"};
        StudioShapes.ThemeNativeDark(frequency,time,date,days);
        if(DateTime.TryParseExact(settings.At,"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out at) &&
            at>=date.MinDate&&at<=date.MaxDate)date.Value=at;
        SettingsAdd(host,date);
        Action sync=delegate {
            frequencyLabel.Visible=frequency.Visible=mode.SelectedIndex==0;
            time.Visible=label.Visible=mode.SelectedIndex==1||mode.SelectedIndex==2;
            days.Visible=mode.SelectedIndex==2;date.Visible=mode.SelectedIndex==3;
        };
        mode.SelectedIndexChanged+=delegate{sync();};sync();
        var skip=new CheckBox{Text="Bỏ qua video đã gửi",Checked=settings.SkipProcessed,ForeColor=Ink,AutoSize=true};
        SettingsAdd(host,skip);
        SettingsAdd(host,SettingsText("Lịch chạy khi Rinachi đang mở. Bật Lịch tự động để thêm quy trình vào hàng đợi.",8,false,true));
        var apply=SettingsButton("Áp dụng lịch",121,true);SettingsAdd(host,apply);
        apply.Click+=delegate {
            try {
                settings.Mode=modes[mode.SelectedIndex];settings.Enabled=enabled.Checked;settings.Minutes=(int)frequency.Value;
                settings.MinuteOfDay=time.Value.Hour*60+time.Value.Minute;
                settings.Days=days.CheckedIndices.Cast<int>().Aggregate(0,(mask,day)=>mask|(1<<day));
                settings.At=date.Value.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture);
                settings.SkipProcessed=skip.Checked;
                settings.Validate();commit(PublishClient.Json.Serialize(settings));
            }catch(Exception error){report(error.Message);}
        };
    }
    void ConfigurePublishNode(TableLayoutPanel host,FlowNode node,Action<string> commit,Action<string> report) {
        var settings=PublishSettings.Read(node);
        string kind=node.Kind;
        bool youtube=kind=="youtube",tiktok=kind=="tiktok",facebook=kind=="facebook";
        Func<string,string,bool,TextBox> field=(label,value,masked)=>{
            var box=SettingsInput(label,value??"",false);box.UseSystemPasswordChar=masked;box.MaxLength=masked?8192:3000;
            SettingsAdd(host,SettingsText(label));SettingsAdd(host,new SettingsEditSurface(box));return box;
        };
        Func<string,bool,CheckBox> check=(label,value)=>{
            var box=new CheckBox{Text=label,Checked=value,AutoSize=true,ForeColor=Ink,Margin=new Padding(0,4,1,2)};
            SettingsAdd(host,box);return box;
        };
        var accountText=SettingsText("",8,false,true);accountText.MaximumSize=new Size(183,0);
        Action status=delegate {
            try {
                var account=PublishSecrets.Read(settings.Scope(node));
                accountText.Text=account==null?"Chưa kết nối":string.IsNullOrEmpty(account.Label)?"Đã lưu thông tin kết nối":account.Label;
            }catch(Exception error){accountText.Text=error.Message;}
        };
        var address=field(youtube?"Kênh YouTube":tiktok?"Tài khoản TikTok":facebook?"Facebook Page ID":"Endpoint upload",settings.Target,false);
        if(youtube||tiktok)address.ReadOnly=true;
        SettingsAdd(host,accountText);status();
        TextBox credential=null,client=null,secret=null;
        WorkspaceButton authorize=null;
        if(youtube) {
            client=field("OAuth Client ID · Desktop","",false);secret=field("Client Secret","",true);
            authorize=SettingsButton("Kết nối YouTube",155);SettingsAdd(host,authorize);
        } else {
            credential=field(tiktok?"TikTok access token":facebook?"Page Access Token":"Bearer token","",true);
            if(tiktok){authorize=SettingsButton("Tải cài đặt tài khoản",183);SettingsAdd(host,authorize);}
        }
        var signOut=SettingsButton("Ngắt kết nối",119);SettingsAdd(host,signOut);
        signOut.Click+=delegate{try{PublishSecrets.Save(settings.Scope(node),null);status();}catch(Exception error){report(error.Message);}};
        TextBox title=null,description=null,tags=null,category=null,date=null,nameField=null;
        ComboBox privacy=null;
        CheckBox comments=null,duet=null,stitch=null,brand=null,partnership=null,generated=null,kids=null;
        var privacyValues=new List<string>();
        if(youtube||tiktok||facebook)title=field(tiktok?"Chú thích video":"Tiêu đề · {filename}",settings.Title,false);
        if(youtube||facebook)description=field("Mô tả",settings.Description,false);
        if(youtube){tags=field("Thẻ YouTube · cách nhau bằng dấu phẩy",settings.Tags,false);category=field("Mã danh mục",settings.Category,false);}
        if(youtube||tiktok||facebook) {
            SettingsAdd(host,SettingsText(tiktok?"Ai có thể xem":"Quyền riêng tư"));
            privacy=SettingsCombo("Quyền riêng tư");
            SettingsAdd(host,privacy);
            var initial=youtube?new[]{"private","unlisted","public"}:facebook?new[]{"DRAFT","PUBLISHED"}:
                string.IsNullOrEmpty(settings.Privacy)?new string[0]:new[]{settings.Privacy};
            privacyValues.AddRange(initial);
            privacy.Items.AddRange(initial.Select(PublishPrivacyName).ToArray());
            privacy.SelectedIndex=initial.Length==0?-1:Math.Max(0,Array.IndexOf(initial,settings.Privacy));
        }
        if(youtube){date=field("Hẹn giờ YouTube · yyyy-MM-dd HH:mm",settings.PublishAt,false);kids=check("Video không dành cho trẻ em",settings.NotForKids);}
        if(tiktok){
            comments=check("Tắt bình luận",settings.DisableComment);duet=check("Tắt Duet",settings.DisableDuet);
            stitch=check("Tắt Stitch",settings.DisableStitch);brand=check("Quảng bá thương hiệu của tôi",settings.Brand);
            partnership=check("Hợp tác thương hiệu",settings.Partnership);
        }
        if(tiktok||facebook)generated=check("Nội dung tạo bằng AI",settings.Generated);
        if(kind=="publish-api") {
            nameField=field("Tên trường tệp",settings.Field,false);
            SettingsAdd(host,SettingsText("POST multipart/form-data. Bearer token chỉ gửi qua HTTPS.",8,false,true));
        }
        if(facebook)SettingsAdd(host,SettingsText("Công khai sẽ đăng Reel lên Trang. Bản nháp dùng để xem lại.",8,false,true));
        if(tiktok)SettingsAdd(host,SettingsText("Khi chạy thật, Rinachi sẽ hiện clip, tài khoản và quyền xem để xác nhận.",8,false,true));
        var live=check("Đăng thật khi chạy",settings.Live);
        SettingsAdd(host,SettingsText("Tắt để chạy thử và xem nhật ký mà không gửi video.",8,false,true));
        var apply=SettingsButton("Lưu cấu hình",132,true);SettingsAdd(host,apply);
        apply.Click+=delegate {
            try {
                var updated=new PublishSettings{Target=address.Text.Trim(),Title=title==null?"":title.Text,Description=description==null?"":description.Text,
                    Tags=tags==null?"":tags.Text,Category=category==null?"22":category.Text.Trim(),
                    Field=nameField==null?"file":nameField.Text.Trim(),PublishAt=date==null?"":date.Text.Trim(),
                    Privacy=privacy==null||privacy.SelectedIndex<0?"":privacyValues[privacy.SelectedIndex],Live=live.Checked,
                    DisableComment=comments!=null&&comments.Checked,DisableDuet=duet!=null&&duet.Checked,DisableStitch=stitch!=null&&stitch.Checked,
                    Brand=brand!=null&&brand.Checked,Partnership=partnership!=null&&partnership.Checked,Generated=generated!=null&&generated.Checked,
                    NotForKids=kids!=null&&kids.Checked};
                updated.Validate(kind);
                if(credential!=null&&!tiktok&&credential.TextLength>0) {
                    if(kind=="publish-api"&&PublishClient.Endpoint(updated.Target,true).Scheme!="https")
                        throw new InvalidOperationException("Bearer token cần endpoint HTTPS.");
                    PublishSecrets.Save(updated.Scope(node),new PublishSecrets.Account{Access=credential.Text.Trim()});credential.Clear();
                }
                settings=updated;status();commit(PublishClient.Json.Serialize(updated));
            } catch(Exception error){report(error.Message);}
        };
        if(authorize!=null)authorize.Click+=async delegate {
            string token=credential==null?"":credential.Text.Trim(),id=client==null?"":client.Text.Trim(),password=secret==null?"":secret.Text;
            using(var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(2))) {
                EventHandler disposed=delegate{timeout.Cancel();};host.Disposed+=disposed;
                authorize.Enabled=false;
                try {
                    if(youtube) {
                        report("Đang chờ cấp quyền trong trình duyệt…");
                        var result=await PublishOAuth.YouTube(id,password,timeout.Token);
                        if(host.IsDisposed)return;
                        settings.Target=address.Text=result.Label;
                        PublishSecrets.Save(settings.Scope(node),result);secret.Clear();
                        commit(PublishClient.Json.Serialize(settings));status();report("Đã kết nối kênh YouTube.");
                    } else {
                        if(token.Length==0) {
                            var saved=PublishSecrets.Read(settings.Scope(node));if(saved!=null)token=saved.Access;
                        }
                        if(string.IsNullOrWhiteSpace(token))throw new ArgumentException("Nhập access token TikTok.");
                        var info=await Task.Run(()=>new PublishClient().TikTokCreator(token,timeout.Token));
                        if(host.IsDisposed)return;
                        settings.Target=address.Text=info.User;settings.Privacy="";
                        PublishSecrets.Save(settings.Scope(node),new PublishSecrets.Account{Access=token,Label="@"+info.User});
                        privacyValues.Clear();privacyValues.AddRange(info.Privacy);privacy.Items.Clear();privacy.Items.AddRange(info.Privacy.Select(PublishPrivacyName).ToArray());
                        privacy.SelectedIndex=-1;
                        if(info.CommentOff)comments.Checked=true;if(info.DuetOff)duet.Checked=true;if(info.StitchOff)stitch.Checked=true;
                        comments.Enabled=!info.CommentOff;duet.Enabled=!info.DuetOff;stitch.Enabled=!info.StitchOff;
                        credential.Clear();status();report("Đã tải quyền của @"+info.User+". Chọn quyền xem rồi lưu cấu hình.");
                    }
                }catch(OperationCanceledException){if(!host.IsDisposed)report("Đã dừng kết nối.");}
                 catch(Exception error){if(!host.IsDisposed)report(error.Message);}
                finally{host.Disposed-=disposed;if(!host.IsDisposed)authorize.Enabled=true;}
            }
        };
    }
    static string PublishPrivacyName(string value) {
        switch(value) {
            case "private":return "Riêng tư";
            case "unlisted":return "Không công khai";
            case "SELF_ONLY":return "Chỉ mình tôi";
            case "DRAFT":return "Bản nháp";
            case "public":case "PUBLIC_TO_EVERYONE":case "PUBLISHED":return "Công khai";
            case "MUTUAL_FOLLOW_FRIENDS":return "Bạn bè theo dõi lẫn nhau";
            case "FOLLOWER_OF_CREATOR":return "Người theo dõi";
            default:return value;
        }
    }
}
