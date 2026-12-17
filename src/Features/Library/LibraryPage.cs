using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal static class LibraryPage {
    static readonly string[] Media = { ".mp4", ".mkv", ".mov", ".avi", ".webm", ".wav", ".mp3", ".m4a", ".srt" };
    static readonly string[] Images = { ".png", ".jpg", ".jpeg", ".gif", ".bmp" };

    internal static string[] Items(string folder, bool manga, string query) {
        string[] entries = manga
            ? Directory.GetDirectories(folder).Where(path => !Path.GetFileName(path).StartsWith(".rinachi-download-") && Pages(path).Length > 0).ToArray()
            : Directory.GetFiles(folder).Where(path => ContainsExtension(Media, path)).ToArray();
        return entries.Where(path => Path.GetFileName(path).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)
            .OrderBy(path => Path.GetFileName(path), StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    internal static string[] Pages(string folder) {
        return Directory.GetFiles(folder).Where(path => ContainsExtension(Images, path))
            .OrderBy(path => Path.GetFileName(path), StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    static bool ContainsExtension(string[] extensions, string path) {
        return extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    }

    internal static void SaveFolder(string config, string folder) {
        Directory.CreateDirectory(Path.GetDirectoryName(config));
        string staging = config + "." + Guid.NewGuid().ToString("N");
        try {
            File.WriteAllText(staging, folder);
            if (File.Exists(config)) File.Replace(staging, config, null);
            else File.Move(staging, config);
        } finally {
            File.Delete(staging);
        }
    }

    internal static string LoadFolder(string config) {
        return File.Exists(config) ? File.ReadAllText(config) : "";
    }

    internal static string Config(bool manga) {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Rinachi Studio-clone", manga ? "manga-library.txt" : "media-library.txt");
    }

    internal static TabPage Create(bool manga) {
        var page = new TabPage(manga ? "Kho manga" : "Kho");
        string config = Config(manga);
        string folder = "";
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(18) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var browse = new Button { Text = "Chọn thư mục kho", AutoSize = true };
        var search = new TextBox { Width = 250, AccessibleName = "Tìm theo tên" };
        var open = new Button { Text = manga ? "Đọc chương" : "Mở mục đã chọn", AutoSize = true };
        var reload = new Button { Text = "Làm mới", AutoSize = true };
        var list = new ListBox { Dock = DockStyle.Fill };
        var status = new Label { Text = "Chọn thư mục để bắt đầu.", AutoSize = true };
        string[] results = new string[0];
        Action refresh = delegate {
            list.Items.Clear();
            open.Enabled = false;
            if (!Directory.Exists(folder)) {
                status.Text = "Chọn thư mục kho có thể đọc được.";
                return;
            }
            try {
                results = Items(folder, manga, search.Text.Trim());
                list.Items.AddRange(results.Select(Path.GetFileName).Cast<object>().ToArray());
                status.Text = results.Length + " mục · " + folder;
            } catch (Exception error) { status.Text = error.Message; }
        };
        try { folder = LoadFolder(config); } catch (IOException error) { status.Text = error.Message; }
        browse.Click += delegate {
            using (var dialog = new FolderBrowserDialog()) {
                if (Directory.Exists(folder)) dialog.SelectedPath = folder;
                if (dialog.ShowDialog(layout.FindForm()) != DialogResult.OK) return;
                try { SaveFolder(config, dialog.SelectedPath); folder = dialog.SelectedPath; refresh(); }
                catch (Exception error) { status.Text = error.Message; }
            }
        };
        search.TextChanged += delegate { refresh(); };
        reload.Click += delegate { refresh(); };
        list.SelectedIndexChanged += delegate { open.Enabled = list.SelectedIndex >= 0; };
        open.Click += delegate {
            if (list.SelectedIndex < 0) return;
            try {
                string selected = results[list.SelectedIndex];
                if (manga) ReadChapter(layout.FindForm(), selected);
                else Process.Start(new ProcessStartInfo(selected) { UseShellExecute = true });
            } catch (Exception error) { status.Text = error.Message; }
        };
        list.DoubleClick += delegate { open.PerformClick(); };
        actions.Controls.AddRange(new Control[] { browse, new Label { Text = "Tìm theo tên", AutoSize = true }, search, reload, open });
        layout.Controls.Add(actions); layout.Controls.Add(list); layout.Controls.Add(status); page.Controls.Add(layout);
        layout.VisibleChanged += delegate {
            if (!layout.Visible) return;
            try { folder = LoadFolder(config); refresh(); }
            catch (Exception error) { status.Text = error.Message; }
        };
        refresh();
        return page;
    }

    internal static void ReadChapter(Control owner, string folder) {
        string[] pages = Pages(folder);
        if (pages.Length == 0) throw new IOException("Chương chưa có ảnh.");
        int position = 0;
        using (var dialog = new Form { Text = Path.GetFileName(folder), Width = 780, Height = 720,
            StartPosition = FormStartPosition.CenterParent }) {
            var image = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
            var back = new Button { Text = "Trang trước" };
            var next = new Button { Text = "Trang sau" };
            var label = new Label { AutoSize = true };
            Action show = delegate {
                Bitmap frame;
                using (var input = Image.FromFile(pages[position])) frame = new Bitmap(input);
                var old = image.Image;
                image.Image = frame;
                if (old != null) old.Dispose();
                label.Text = (position + 1) + " / " + pages.Length;
                back.Enabled = position > 0;
                next.Enabled = position + 1 < pages.Length;
            };
            Action<int> shift = delta => {
                position += delta;
                try { show(); }
                catch (Exception error) { position -= delta; MessageBox.Show(dialog, error.Message); }
            };
            back.Click += delegate { shift(-1); };
            next.Click += delegate { shift(1); };
            bar.Controls.AddRange(new Control[] { back, next, label });
            dialog.Controls.Add(image); dialog.Controls.Add(bar);
            try { show(); dialog.ShowDialog(owner); }
            finally { if (image.Image != null) image.Image.Dispose(); }
        }
    }

    internal static int Test(string root) {
        string chapter = Path.Combine(root, "Chương 01");
        Directory.CreateDirectory(chapter);
        string media = Path.Combine(root, "Mẫu.srt");
        File.WriteAllText(media, "1\n00:00:00,000 --> 00:00:01,000\nMẫu");
        using(var frame = new Bitmap(2, 2)) frame.Save(Path.Combine(chapter, "001.png"), System.Drawing.Imaging.ImageFormat.Png);
        string preferences = Path.Combine(root, "settings", "folder.txt");
        SaveFolder(preferences, chapter);
        SaveFolder(preferences, root);
        string stale = Path.Combine(root, "stale.partial");
        File.WriteAllText(stale, "temporary");
        File.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddDays(-2));
        File.WriteAllText(Path.Combine(root, "fresh.partial"), "active");
        return CleanupPage.Preview(root, DateTime.UtcNow.AddDays(-1)).Single().FullName == stale
            && LoadFolder(preferences) == root && Items(root, false, "mẫu").Single() == media
            && Items(root, true, "01").Single() == chapter && Pages(chapter).Length == 1 ? 0 : 1;
    }
}



