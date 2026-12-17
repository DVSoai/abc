using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

partial class StudioClone {
    internal Control CapCutVoicePageForTest(){return VoicePage();}
    internal void CapCutSettingsForTest(){ShowSettingsStudio(4);}
    internal string[] CapCutIdsForTest(){return TtsChoices("capcut-web",new string[0]).Select(row=>row.Key).ToArray();}
}

static class CheckCapCutCatalogUi {
    static Control[] Controls(Control root){
        return root.Controls.Cast<Control>().SelectMany(child=>new[]{child}.Concat(Controls(child))).ToArray();
    }
    static T Find<T>(Control root,string value) where T:Control {
        return Controls(root).OfType<T>().First(c=>c.Visible&&(c.AccessibleName==value||c.Text==value));
    }
    static void Check(bool pass,string name){
        if(!pass)throw new InvalidOperationException(name);
        Console.WriteLine("PASS "+name);
    }
    [STAThread]
    static int Main(string[] args) {
        Application.EnableVisualStyles();
        if(args.Length==3)return CheckService(args[0],args[1],args[2]);
        var expected=File.ReadAllLines(args[0]).Select(line=>line.Split('\t')).ToArray();
        string[] labels=expected.Select(row=>row[1]).ToArray();
        using(var app=new StudioClone()) {
            Check(app.CapCutIdsForTest().SequenceEqual(expected.Select(row=>row[0])),"all 21 IDs in original display order");
            using(var host=new Form{Width=1160,Height=760}) {
                var page=app.CapCutVoicePageForTest();
                page.Dock=DockStyle.Fill;
                host.Controls.Add(page);
                host.Show();
                Application.DoEvents();
                var voices=Find<ComboBox>(host,"Giọng đọc");
                Check(voices.Items.Cast<string>().SequenceEqual(labels),"workbench shows all 21 labels in order");
                Check(voices.SelectedIndex==1,"workbench restores legacy Vietnamese label");
                var load=Find<Button>(host,"Tải giọng");
                voices.SelectedIndex=0;
                typeof(ComboBox).GetMethod("OnSelectionChangeCommitted",BindingFlags.Instance|BindingFlags.NonPublic)
                    .Invoke(voices,new object[]{EventArgs.Empty});
                Check(StudioClone.ReadPreference("tts-voice-capcut-web")=="BV074_streaming","workbench saves the selected ID");
                load.PerformClick();
                Check(voices.SelectedIndex==0&&voices.Items.Cast<string>().SequenceEqual(labels),"loading keeps Cô Gái Hoạt Ngôn selected");
                voices.SelectedIndex=1;
                typeof(ComboBox).GetMethod("OnSelectionChangeCommitted",BindingFlags.Instance|BindingFlags.NonPublic)
                    .Invoke(voices,new object[]{EventArgs.Empty});
                load.PerformClick();
                Check(voices.SelectedIndex==0&&voices.Items.Count==21&&StudioClone.ReadPreference("tts-voice-capcut-web")=="BV075_streaming","manual reload resets display and preserves saved preference");
                Find<Label>(host,"Đã nạp 21 giọng đọc.");
                var play=Find<Button>(host,"Nghe thử câu mẫu");
                play.PerformClick();
                var until=DateTime.UtcNow.AddSeconds(12);
                while(play.Text=="Dừng nghe thử"&&DateTime.UtcNow<until){Application.DoEvents();Thread.Sleep(15);}
                Check(Controls(host).OfType<Label>().Any(label=>label.Text.Contains("Chưa có kết nối CapCut")), "empty URL: explicit unavailable, no file picker");
                host.Close();
            }
            int errors=0;
            using(var timer=new System.Windows.Forms.Timer{Interval=100}) {
                timer.Tick+=delegate {
                    var settings=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text.Contains("Thiết lập chung"));
                    if(settings==null)return;
                    timer.Stop();
                    try{
                        var voice=Find<ComboBox>(settings,"Giọng mặc định trực tuyến");
                        Check(voice.Items.Cast<string>().SequenceEqual(labels),"settings shares the ordered catalog");
                        Find<Button>(settings,"Tải danh sách giọng").PerformClick();
                        Check(voice.SelectedIndex==1,"settings reload keeps the legacy male selection");
                        voice.SelectedIndex=0;
                        Find<Button>(settings,"Lưu cài đặt").PerformClick();
                        Check(StudioClone.ReadPreference("tts-voice-capcut-web")=="BV074_streaming","settings saves the selected female ID");
                    } catch(Exception e){errors++;Console.WriteLine(e);}
                    finally{settings.Close();}
                };
                timer.Start();
                app.CapCutSettingsForTest();
            }
            return errors;
        }
    }

    static int CheckService(string url,string directory,string sentence) {
        using(var app=new StudioClone())
        using(var host=new Form{Width=1160,Height=760}) {
            var page=app.CapCutVoicePageForTest();
            page.Dock=DockStyle.Fill;
            host.Controls.Add(page);
            host.Show();
            Application.DoEvents();
            var load=Find<Button>(host,"Tải giọng");
            var choices=Find<ComboBox>(host,"Giọng đọc");
            Check(choices.Items.Count==0,"private URL waits for its own catalog");
            load.PerformClick();
            var deadline=DateTime.UtcNow.AddSeconds(15);
            while(!load.Enabled&&DateTime.UtcNow<deadline){Application.DoEvents();Thread.Sleep(10);}
            Check(choices.Items.Cast<string>().SequenceEqual(new[]{"Cô Gái Hoạt Ngôn · vi-VN","Thanh Niên Tự Tin · vi-VN"}),
                "private catalog displayed in reference order; absent voices not invented");
            var commit=typeof(ComboBox).GetMethod("OnSelectionChangeCommitted",BindingFlags.Instance|BindingFlags.NonPublic);
            for(int i=0;i<2;i++){
                choices.SelectedIndex=i;
                commit.Invoke(choices,new object[]{EventArgs.Empty});
                string id=StudioClone.ReadPreference("tts-voice-capcut");
                Check(id==(i==0?"mock-female":"mock-male"),"saved actual service ID "+id);
                var listen=Find<Button>(host,"Nghe thử câu mẫu");
                listen.PerformClick();
                deadline=DateTime.UtcNow.AddSeconds(15);
                while(listen.Text=="Dừng nghe thử"&&DateTime.UtcNow<deadline){Application.DoEvents();Thread.Sleep(10);}
                Check(listen.Enabled&&listen.Text=="Nghe thử câu mẫu","preview request completed for "+id);
                VoiceWorkbench.Export(new VoiceJob{Engine="capcut",Service=url,Voice=id,Text=sentence,
                    Path=Path.Combine(directory,id+"-mock.wav")},CancellationToken.None);
            }
            host.Close();
        }
        return 0;
    }
}
