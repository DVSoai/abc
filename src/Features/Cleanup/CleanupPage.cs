using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal static class CleanupPage {
    static readonly string Cache = Path.Combine(StudioClone.DownloadStateFolder,"Cache");

    internal static FileInfo[] Preview(string folder, DateTime cutoffUtc) {
        if (!Directory.Exists(folder) || (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
            return new FileInfo[0];
        return new DirectoryInfo(folder).GetFiles("*.partial", SearchOption.TopDirectoryOnly)
            .Where(file => (file.Attributes & FileAttributes.ReparsePoint) == 0 && file.LastWriteTimeUtc < cutoffUtc)
            .ToArray();
    }

    internal static void Show(Form owner) {
        using (var dialog = new Form { Text = "Dọn rác", Width = 700, Height = 440,
            StartPosition = FormStartPosition.CenterParent }) {
            var files = new ListBox { Dock = DockStyle.Fill };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
            var clean = new Button { Text = "Xóa tệp tạm đã liệt kê", AutoSize = true };
            var refresh = new Button { Text = "Quét lại", AutoSize = true };
            var status = new Label { AutoSize = true };
            FileInfo[] candidates = new FileInfo[0];
            Action scan = delegate {
                try {
                    candidates = Preview(Cache, DateTime.UtcNow.AddDays(-1));
                    files.Items.Clear();
                    files.Items.AddRange(candidates.Select(file => file.Name + "  ·  " + file.Length + " byte").Cast<object>().ToArray());
                    status.Text = candidates.Length == 0 ? "Không có lượt tải dở quá 24 giờ."
                        : string.Format("{0} tệp · {1:N0} byte", candidates.Length, candidates.Sum(file => file.Length));
                    clean.Enabled = candidates.Length > 0;
                } catch (Exception error) { status.Text = error.Message; clean.Enabled = false; }
            };
            clean.Click += delegate {
                if (MessageBox.Show(dialog, "Xóa các tệp tải dở đã liệt kê?", "Dọn rác",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                try {
                    var current = Preview(Cache, DateTime.UtcNow.AddDays(-1));
                    foreach (var file in current.Where(file => candidates.Any(seen =>
                        seen.FullName == file.FullName && seen.LastWriteTimeUtc == file.LastWriteTimeUtc)))
                        file.Delete();
                    scan();
                } catch (Exception error) { status.Text = error.Message; }
            };
            refresh.Click += delegate { scan(); };
            bar.Controls.AddRange(new Control[] { refresh, clean, status });
            dialog.Controls.Add(files); dialog.Controls.Add(bar); scan();
            dialog.ShowDialog(owner);
        }
    }

    internal static string CreatePartial() {
        Directory.CreateDirectory(Cache);
        return Path.Combine(Cache, Guid.NewGuid().ToString("N") + ".partial");
    }
}
