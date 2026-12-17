using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class StudioClone {
    internal sealed class TtsVoiceProfile {
        public string Id {get;set;}
        public string Name {get;set;}
        public string Model {get;set;}
        public string Language {get;set;}
        public string Audio {get;set;}
    }

    static List<TtsVoiceProfile> ReadTtsVoiceProfiles() {
        try {
            return (new JavaScriptSerializer().Deserialize<List<TtsVoiceProfile>>(ReadPreference("tts-voice-profiles"))??
                new List<TtsVoiceProfile>()).Where(item=>item!=null&&item.Id!=null&&!string.IsNullOrWhiteSpace(item.Name)
                && (item.Model=="vieneu"||item.Model=="chatterbox")&&item.Audio!=null).ToList();
        } catch(ArgumentException){return new List<TtsVoiceProfile>();}
        catch(InvalidOperationException){return new List<TtsVoiceProfile>();}
    }

    static string[] TtsCloneLanguages(string model) {
        return model=="vieneu"?new[]{"vi","en"}:TtsChatterboxIds;
    }

    static string TtsLanguageLabel(string id) {
        if(id=="vi")return "Tiếng Việt";
        if(id=="en")return "Tiếng Anh";
        int index=Array.IndexOf(TtsChatterboxIds,id);
        return index<0?id:TtsChatterboxLabels[index];
    }

    static void BrowseTtsAudio(Form owner,TextBox target) {
        using(var file=new OpenFileDialog{Filter="Âm thanh|*.wav;*.mp3;*.flac;*.ogg;*.m4a",CheckFileExists=true})
            if(file.ShowDialog(owner)==DialogResult.OK)target.Text=file.FileName;
    }

    TtsVoiceProfile EditTtsVoiceProfile(Form owner,List<TtsVoiceProfile> profiles,string model,string language,string sample) {
        using(var dialog=StudioDialog("Hồ sơ giọng clone",650,395)) {
            var layout=SettingsStack();layout.Padding=new Padding(16);dialog.Controls.Add(layout);
            SettingsAdd(layout,SettingsText("Hồ sơ giọng clone",15,true));
            var group=SettingsGroup(layout,"GIỌNG MẪU CỦA CLONE");
            var select=SettingsCombo("Hồ sơ giọng");select.ItemHeight=32;
            SettingsRow(group,"Hồ sơ",select,98);
            var name=SettingsInput("Tên hồ sơ","",false);name.MaxLength=90;
            var path=SettingsInput("Tệp giọng mẫu",sample,false);
            SettingsRow(group,"Tên hồ sơ",name,98);SettingsRow(group,"Tệp giọng mẫu",path,98);
            var scope=SettingsText(TtsModelLabels[Array.IndexOf(TtsModelIds,model)]+" · "+TtsLanguageLabel(language),9,false,true);
            SettingsAdd(group,scope);
            var row=SettingsLine();row.WrapContents=true;row.BackColor=group.BackColor;
            var browse=SettingsButton("Chọn tệp",98);browse.LineIcon="folder";
            var remove=SettingsButton("Xóa hồ sơ",109);remove.LineIcon="trash";
            var save=SettingsButton("Lưu và dùng",118,true);save.LineIcon="save";
            var cancel=SettingsButton("Hủy",65);cancel.DialogResult=DialogResult.Cancel;dialog.CancelButton=cancel;
            row.Controls.AddRange(new Control[]{browse,remove,save,cancel});SettingsAdd(group,row);
            var shown=new List<TtsVoiceProfile>();
            Action load=delegate{
                shown=profiles.Where(profile=>profile.Model==model&&profile.Language==language).ToList();
                select.Items.Clear();select.Items.Add("Tạo hồ sơ mới");
                select.Items.AddRange(shown.Select(profile=>profile.Name).ToArray());select.SelectedIndex=0;
            };
            Action allow=delegate{save.Enabled=name.Text.Trim().Length>0&&File.Exists(path.Text.Trim());remove.Enabled=select.SelectedIndex>0;};
            select.SelectedIndexChanged+=delegate{
                var profile=select.SelectedIndex>0?shown[select.SelectedIndex-1]:null;
                name.Text=profile==null?"":profile.Name;path.Text=profile==null?sample:profile.Audio;allow();
            };
            name.TextChanged+=delegate{allow();};path.TextChanged+=delegate{allow();};
            browse.Click+=delegate{BrowseTtsAudio(dialog,path);};
            TtsVoiceProfile result=null;
            remove.Click+=delegate{
                if(MessageBox.Show(dialog,"Xóa hồ sơ này?","Hồ sơ giọng clone",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                profiles.Remove(shown[select.SelectedIndex-1]);load();
            };
            save.Click+=delegate{
                if(!File.Exists(path.Text.Trim()))return;
                string title=name.Text.Trim();
                if(select.SelectedIndex>0)result=shown[select.SelectedIndex-1];
                else {
                    result=new TtsVoiceProfile{Id=Guid.NewGuid().ToString("N"),Model=model,Language=language};
                    profiles.Add(result);
                }
                result.Name=title;result.Audio=path.Text.Trim();
                dialog.DialogResult=DialogResult.OK;
            };
            load();dialog.ShowDialog(owner);
            return result;
        }
    }
}
