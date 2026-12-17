using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class StudioClone {
    static string Preference(string name) {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Rinachi Studio-clone", name + ".txt");
    }

    internal static string DownloadStateFolder {get{return Path.GetDirectoryName(Preference(DownloadPreferences.VideoKey));}}

    internal static string ReadPreference(string name) {
        try { return LibraryPage.LoadFolder(Preference(name)); }
        catch (IOException) { return ""; }
        catch (UnauthorizedAccessException) { return ""; }
    }

    void AddPreferences(FlowLayoutPanel title,FlowLayoutPanel strip) {
        var appearance = ToolbarAction("Giao diện","configure",96);
        appearance.Click += delegate { ShowPaletteStudio(); };
        var settings = ToolbarAction("Thiết lập chung","configure",121,Color.FromArgb(104,84,156));
        settings.Click += delegate { ShowSettingsStudio(); };
        strip.Controls.Add(settings);
        strip.Controls.SetChildIndex(settings,1);
        title.Controls.Add(appearance);
        title.Controls.SetChildIndex(appearance,0);
        if (ReadPreference("appearance") == "contrast") ApplyContrast(this, true);
        ApplyStudioPalette(this);
    }

    void ShowAppearance() {
        using (var dialog = new Form { Text = "Giao diện", Width = 400, Height = 155,
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog }) {
            var row = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            var contrast = new CheckBox { Text = "Tương phản cao", AutoSize = true,
                Checked = ReadPreference("appearance") == "contrast" };
            var save = new WorkspaceButton { Text = "Áp dụng", AutoSize = true };
            save.Click += delegate {
                try {
                    LibraryPage.SaveFolder(Preference("appearance"), contrast.Checked ? "contrast" : "dark");
                    ApplyContrast(this, contrast.Checked);
                    dialog.Close();
                } catch (Exception err) { MessageBox.Show(dialog, err.Message); }
            };
            row.Controls.Add(contrast);
            row.Controls.Add(save);
            dialog.Controls.Add(row);
            dialog.ShowDialog(this);
        }
    }

    static void ApplyContrast(Control control, bool enabled) {
        var palette = control.Tag as Color[];
        if (palette == null && enabled) {
            palette = new[] { control.BackColor, control.ForeColor };
            control.Tag = palette;
        }
        if (palette != null) {
            control.BackColor = enabled ? Color.Black : palette[0];
            control.ForeColor = enabled ? Color.White : palette[1];
        }
        foreach (Control child in control.Controls) ApplyContrast(child, enabled);
    }

    string DefaultVoiceOutput {
        get {
            string result = ReadPreference("voice-output");
            return Directory.Exists(result) ? result : "";
        }
    }

    void ShowGeneralSettings() {
        using (var dialog = new Form { Text = "Thiết lập chung", Width = 700, Height = 175,
            StartPosition = FormStartPosition.CenterParent }) {
            var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            var path = new TextBox { Text = DefaultVoiceOutput, Width = 495,
                AccessibleName = "Thư mục xuất giọng đọc mặc định" };
            var browse = new WorkspaceButton { Text = "Chọn thư mục", AutoSize = true };
            var save = new WorkspaceButton { Text = "Lưu", AutoSize = true };
            browse.Click += delegate {
                using (var picker = new FolderBrowserDialog { SelectedPath = path.Text }) {
                    if (picker.ShowDialog(dialog) == DialogResult.OK) path.Text = picker.SelectedPath;
                }
            };
            save.Click += delegate {
                string output = path.Text.Trim();
                if (output.Length > 0 && !Directory.Exists(output)) {
                    MessageBox.Show(dialog, "Thư mục không tồn tại.");
                    return;
                }
                try {
                    LibraryPage.SaveFolder(Preference("voice-output"), output);
                    dialog.Close();
                } catch (Exception err) { MessageBox.Show(dialog, err.Message); }
            };
            panel.Controls.Add(new Label { Text = "Thư mục xuất giọng đọc mặc định", Width = 600 });
            panel.Controls.Add(path);
            panel.Controls.Add(browse);
            panel.Controls.Add(save);
            dialog.Controls.Add(panel);
            dialog.ShowDialog(this);
        }
    }
}


