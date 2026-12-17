using System;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

partial class StudioClone {
    void BuildDownloadSettings(TableLayoutPanel root,Form dialog,
        Action<int,string,Func<string>,Action> bind,Action refresh) {
        var qualityGroup=SettingsGroup(root,"CHẤT LƯỢNG VIDEO");
        var quality=SettingsCombo("Chất lượng tải xuống",DownloadPreferences.QualityLabels);
        quality.SelectedIndex=Array.IndexOf(DownloadPreferences.QualityIds,DownloadPreferences.Quality);
        SettingsRow(qualityGroup,"Chất lượng tải xuống",quality,220);
        bind(6,DownloadPreferences.QualityKey,()=>DownloadPreferences.QualityIds[quality.SelectedIndex],()=>quality.SelectedIndex=0);
        quality.SelectedIndexChanged+=delegate{refresh();};
        ReviewNote(qualityGroup,"Áp dụng cho các lượt tải mới trên mọi nền tảng. Chọn Cao nhất để lấy chất lượng tốt nhất nguồn cung cấp. Các mức còn lại ưu tiên độ phân giải đã chọn; nếu nguồn không có, bộ tải sẽ chọn chất lượng có sẵn phù hợp. Video thấp hơn mức đã chọn vẫn tải bình thường và có cảnh báo. Không phóng to video.");

        var cacheGroup=SettingsGroup(root,"BỘ NHỚ ĐỆM DANH MỤC");
        const string cacheLabel="Dung lượng tối đa trên ổ đĩa";
        var capacity=new SettingsNumber(cacheLabel,1,DownloadPreferences.CacheMaximum,50,DownloadPreferences.CacheMegabytes,"MB");
        SettingsRow(cacheGroup,cacheLabel,capacity,220);
        bind(6,DownloadPreferences.CacheKey,()=>capacity.Value.ToString(CultureInfo.InvariantCulture),
            ()=>capacity.Value=DownloadPreferences.CacheDefault);
        capacity.ValueChanged+=delegate{refresh();};
        ReviewNote(cacheGroup,"Lưu ảnh bìa và trang đầu của danh mục để mở lại nhanh. Mặc định 200 MB.");

        var storage=SettingsGroup(root,"THƯ MỤC LƯU TRỮ");
        AddDownloadFolder(storage,dialog,"Video tải xuống",DownloadPreferences.VideoKey,DownloadPreferences.VideoDefault,
            DownloadPreferences.VideoFolder,bind,refresh);
        AddDownloadFolder(storage,dialog,"Manga tải xuống",DownloadPreferences.MangaKey,DownloadPreferences.MangaDefault,
            DownloadPreferences.MangaFolder,bind,refresh);
        AddDownloadFolder(storage,dialog,"Video đã xuất",DownloadPreferences.ExportKey,"",
            ReadPreference(DownloadPreferences.ExportKey),bind,refresh);
    }

    static void AddDownloadFolder(TableLayoutPanel storage,Form dialog,string label,string key,string defaultFolder,
        string initial,Action<int,string,Func<string>,Action> bind,Action refresh) {
        var box=SettingsInput(label,initial,false);
        if(key==DownloadPreferences.ExportKey)
            box.HandleCreated+=delegate{SendMessage(box.Handle,0x1501,IntPtr.Zero,"Dùng thư mục dự án nếu để trống");};
        var row=new TableLayoutPanel{AutoSize=true,ColumnCount=2,RowCount=1,Margin=Padding.Empty,BackColor=storage.BackColor};
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,133));
        var browse=SettingsButton("Chọn thư mục",126);
        browse.LineIcon="folder";browse.Margin=new Padding(7,0,0,0);
        browse.AccessibleName="Chọn thư mục · "+label;
        browse.Click+=delegate{
            using(var chooser=new FolderBrowserDialog{SelectedPath=Directory.Exists(box.Text)?box.Text:""})
                if(chooser.ShowDialog(dialog)==DialogResult.OK)box.Text=chooser.SelectedPath;
        };
        row.Controls.Add(new SettingsEditSurface(box){Dock=DockStyle.Fill,Margin=Padding.Empty},0,0);
        row.Controls.Add(browse,1,0);
        SettingsRow(storage,label,row,146);
        bind(6,key,()=>box.Text.Trim().Length==0?defaultFolder:box.Text.Trim(),()=>box.Text=defaultFolder);
        box.TextChanged+=delegate{refresh();};
    }
}
