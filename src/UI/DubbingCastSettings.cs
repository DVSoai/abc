using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class StudioClone {
    sealed class DubbingVoiceSelection {
        public string Engine,Language,Scope;
        public Dictionary<string,string>[] Voices;
        public event Action Changed;

        public void Update(string engine,string language,string service,Dictionary<string,string>[] voices) {
            Engine=engine;Language=language;Voices=voices;
            Scope=engine+"/"+language+(engine=="capcut"&&!string.IsNullOrWhiteSpace(service)?"/"+service.Trim().TrimEnd('/'):"");
            if(Changed!=null)Changed();
        }
    }

    static Dictionary<string,string> DubbingVoiceRecord(string id,string name,string locale,string gender,string description="") {
        return new Dictionary<string,string>{{"id",id},{"name",name},{"language",locale},{"gender",gender},{"description",description}};
    }

    static string VoiceField(Dictionary<string,string> record,string key) {
        string value;
        return record.TryGetValue(key,out value)?value??"":"";
    }

    static Dictionary<string,string>[] DubbingKnownVoices(string engine,string locale) {
        if(locale!="vi")return new Dictionary<string,string>[0];
        if(engine=="capcut")return new[]{
            DubbingVoiceRecord("BV075_streaming","Thanh Niên Tự Tin","vi-VN","male"),
            DubbingVoiceRecord("BV074_streaming","Cô Gái Hoạt Ngôn","vi-VN","female")};
        if(engine=="edge")return new[]{
            DubbingVoiceRecord("vi-VN-NamMinhNeural","Nam Minh","vi-VN","male"),
            DubbingVoiceRecord("vi-VN-HoaiMyNeural","Hoài My","vi-VN","female")};
        return new Dictionary<string,string>[0];
    }

    static string DubbingVoiceGender(Dictionary<string,string> record) {
        string gender=VoiceField(record,"gender").Trim().ToLowerInvariant();
        if(new[]{"male","nam","m"}.Contains(gender))return "male";
        if(new[]{"female","nữ","f"}.Contains(gender))return "female";
        var description=VoiceField(record,"description").Trim().ToLowerInvariant();
        if(Regex.IsMatch(description,@"^(male|nam)\b"))return "male";
        return Regex.IsMatch(description,@"^(female|nữ)\b")?"female":"";
    }

    void BuildDubbingCastSettings(TableLayoutPanel page,DubbingVoiceSelection selection,
        Action<int,string,Func<string>,Action> bind,Action refresh) {
        var group=SettingsGroup(page,"LỒNG TIẾNG GIỌNG NAM NỮ");
        var enabled=new SettingsCheck{Text="Bật lồng tiếng giọng nam nữ",Height=28,ForeColor=Ink,
            Checked=ReadPreference("voiceover-cast")=="1"};
        SettingsAdd(group,enabled);
        SettingsAdd(group,SettingsText("Câu chưa rõ vai dùng giọng chính.",9,false,true));
        var source=SettingsText("",9,false,true);SettingsAdd(group,source);
        var boxes=new[]{SettingsCombo("Giọng nam"),SettingsCombo("Giọng nữ")};
        SettingsRow(group,"Giọng nam",boxes[0],125);SettingsRow(group,"Giọng nữ",boxes[1],125);
        var note=SettingsText("",9,false,true);SettingsAdd(group,note);
        var serializer=new JavaScriptSerializer();
        Dictionary<string,string[]> presets=null;
        try {
            var json=ReadPreference("voiceover-cast-presets");
            if(json.Length>0)presets=serializer.Deserialize<Dictionary<string,string[]>>(json);
        } catch(ArgumentException){} catch(InvalidOperationException){}
        if(presets==null)presets=new Dictionary<string,string[]>();
        string[][] keys={new string[0],new string[0]};
        bool rebuilding=false;
        Action load=delegate {
            rebuilding=true;
            string[] saved;
            if(!presets.TryGetValue(selection.Scope,out saved)||saved==null||saved.Length!=2) {
                saved=selection.Engine==ReadPreference("voiceover-cast-engine")&&selection.Language=="vi"&&
                    selection.Scope=="edge/vi" ? new[]{ReadPreference("voiceover-male"),ReadPreference("voiceover-female")} :
                    new string[2];
            }
            var reference=DubbingKnownVoices(selection.Engine,selection.Language);
            var records=selection.Voices.Where(row=>!string.IsNullOrEmpty(VoiceField(row,"id"))&&
                !VoiceField(row,"id").StartsWith("__vieneu_style__:",StringComparison.Ordinal)&&
                (VoiceField(row,"language")==""||VoiceField(row,"language").Split('-')[0]==selection.Language))
                .GroupBy(row=>row["id"]).Select(bucket=>bucket.First()).ToArray();
            for(int i=0;i<2;i++) {
                string role=i==0?"male":"female";
                var options=records.Where(row=>DubbingVoiceGender(row)==role).ToArray();
                keys[i]=options.Select(row=>row["id"]).ToArray();
                var box=boxes[i];box.Items.Clear();
                box.Items.AddRange(options.Select(row=>row["name"]+(selection.Engine=="vieneu"?"":" · "+VoiceField(row,"language"))).ToArray());
                if(options.Length==0)box.Items.Add(i==0?"Nguồn này chưa có giọng nam":"Nguồn này chưa có giọng nữ");
                string id=saved[i];
                if(!keys[i].Contains(id)&&reference.Length==2) {
                    var alias=options.FirstOrDefault(row=>VoiceField(row,"cast_reference")==reference[i]["id"]);
                    id=alias==null?reference[i]["id"]:alias["id"];
                }
                box.SelectedIndex=Math.Max(0,Array.IndexOf(keys[i],id));
                box.Enabled=enabled.Checked&&options.Length>0;
            }
            source.Text=(selection.Engine=="edge"?"Microsoft Edge TTS":selection.Engine=="capcut"?"CapCut TTS":
                selection.Engine=="google"?"Google TTS":TtsModelLabels[Array.IndexOf(TtsModelIds,selection.Engine)])+" · "+selection.Language;
            note.Text=keys.All(items=>items.Length>0)?"Đã chọn sẵn hai giọng.":"Chọn nguồn có đủ giọng nam và nữ để dùng chế độ này.";
            rebuilding=false;
        };
        foreach(var box in boxes)box.SelectedIndexChanged+=delegate {
            if(rebuilding||keys.Any(items=>items.Length==0))return;
            presets[selection.Scope]=new[]{keys[0][boxes[0].SelectedIndex],keys[1][boxes[1].SelectedIndex]};
            refresh();
        };
        enabled.CheckedChanged+=delegate{load();refresh();};
        selection.Changed+=load;
        load();
        bind(1,"voiceover-cast",()=>enabled.Checked?"1":"0",()=>enabled.Checked=false);
        bind(1,"voiceover-cast-presets",()=>serializer.Serialize(presets),()=>{presets.Clear();load();});
    }
}
