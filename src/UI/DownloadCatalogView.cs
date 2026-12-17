using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed class DownloadCatalogView : UserControl {
    static readonly Color Canvas = Color.FromArgb(22, 26, 34);
    static readonly Color Surface = Color.FromArgb(29, 35, 45);
    static readonly Color Toolbar = Color.FromArgb(37, 46, 61);
    static readonly Color Border = Color.FromArgb(58, 71, 93);
    static readonly Color Highlight = Color.FromArgb(48, 65, 91);
    static readonly Color Ink = Color.FromArgb(225, 232, 248);
    static readonly Color Muted = Color.FromArgb(155, 171, 197);

    readonly Action<string> openFile;
    readonly Label summary = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    readonly Button tilesButton = MakeButton("Lưới");
    readonly Button listButton = MakeButton("Danh sách");
    readonly Button openButton = MakeButton("Mở tệp");
    readonly DataGridView list = new DataGridView();
    readonly FlowLayoutPanel tiles = new FlowLayoutPanel();
    readonly List<CatalogFile> files = new List<CatalogFile>();
    readonly Dictionary<string, Button> cards = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
    bool tileMode = true;
    bool updatingSelection;
    string selected;

    internal DownloadCatalogView(Action<string> openFile) {
        if (openFile == null) throw new ArgumentNullException("openFile");
        this.openFile = openFile;
        Dock = DockStyle.Fill;
        BackColor = Canvas;
        ForeColor = Ink;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(8) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        summary.ForeColor = Muted;
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill };
        actions.Controls.AddRange(new Control[] { tilesButton, listButton, openButton });
        header.Controls.Add(summary, 0, 0);
        header.Controls.Add(actions, 1, 0);
        var content = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Canvas };
        tiles.Dock = DockStyle.Fill;
        tiles.AutoScroll = true;
        tiles.BackColor = Canvas;
        tiles.Padding = new Padding(2);
        SetUpList();
        content.Controls.Add(list);
        content.Controls.Add(tiles);
        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(content, 0, 1);
        Controls.Add(layout);

        tilesButton.Click += delegate { SetMode(true); };
        listButton.Click += delegate { SetMode(false); };
        openButton.Click += delegate { OpenSelected(); };
        ShowFiles(Enumerable.Empty<string>());
    }

    internal string SelectedPath { get { return selected; } }

    internal void ShowFiles(IEnumerable<string> paths) {
        if (paths == null) throw new ArgumentNullException("paths");
        string previous = selected;
        files.Clear();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths) {
            if (string.IsNullOrWhiteSpace(path)) continue;
            try {
                var info = new FileInfo(path);
                if (info.Exists && seen.Add(info.FullName))
                    files.Add(new CatalogFile(info.FullName, info.Name, info.Length, info.LastWriteTime));
            } catch (IOException) { }
              catch (UnauthorizedAccessException) { }
              catch (ArgumentException) { }
              catch (NotSupportedException) { }
        }
        files.Sort((left, right) => {
            int date = right.Modified.CompareTo(left.Modified);
            return date != 0 ? date : StringComparer.CurrentCultureIgnoreCase.Compare(left.Name, right.Name);
        });

        updatingSelection = true;
        list.SuspendLayout();
        tiles.SuspendLayout();
        try {
            list.Rows.Clear();
            while (tiles.Controls.Count > 0) tiles.Controls[0].Dispose();
            cards.Clear();
            foreach (CatalogFile file in files) {
                int row = list.Rows.Add(file.Name, file.SizeText, file.ModifiedText);
                list.Rows[row].Tag = file.Path;
                list.Rows[row].Cells[0].ToolTipText = file.Path;
                AddCard(file);
            }
            selected = previous != null && cards.ContainsKey(previous) ? previous : null;
            ApplySelection();
            summary.Text = files.Count == 0 ? "Chưa có tệp đã tải." : files.Count + " tệp đã tải";
        } finally {
            tiles.ResumeLayout();
            list.ResumeLayout();
            updatingSelection = false;
        }
        SetMode(tileMode);
    }

    void SetUpList() {
        list.Dock = DockStyle.Fill;
        list.BackgroundColor = Canvas;
        list.BorderStyle = BorderStyle.FixedSingle;
        list.GridColor = Border;
        list.EnableHeadersVisualStyles = false;
        list.ColumnHeadersDefaultCellStyle.BackColor = Toolbar;
        list.ColumnHeadersDefaultCellStyle.ForeColor = Ink;
        list.DefaultCellStyle.BackColor = Surface;
        list.DefaultCellStyle.ForeColor = Ink;
        list.DefaultCellStyle.SelectionBackColor = Highlight;
        list.DefaultCellStyle.SelectionForeColor = Ink;
        list.RowHeadersVisible = false;
        list.MultiSelect = false;
        list.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        list.ReadOnly = true;
        list.AllowUserToAddRows = false;
        list.AllowUserToDeleteRows = false;
        list.AllowUserToResizeRows = false;
        list.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tên tệp", FillWeight = 55, SortMode = DataGridViewColumnSortMode.NotSortable });
        list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dung lượng", FillWeight = 18, SortMode = DataGridViewColumnSortMode.NotSortable });
        list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cập nhật", FillWeight = 27, SortMode = DataGridViewColumnSortMode.NotSortable });
        list.SelectionChanged += delegate {
            if (updatingSelection) return;
            selected = list.SelectedRows.Count == 0 ? null : list.SelectedRows[0].Tag as string;
            PaintSelection();
        };
        list.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs args) {
            if (args.RowIndex >= 0) OpenSelected();
        };
        list.KeyDown += OpenOnEnter;
    }

    void AddCard(CatalogFile file) {
        var card = MakeButton(file.Name + Environment.NewLine + file.SizeText + " · " + file.ModifiedText);
        card.AutoSize = false;
        card.AutoEllipsis = true;
        card.Size = new Size(212, 88);
        card.Padding = new Padding(8, 6, 8, 6);
        card.TextAlign = ContentAlignment.MiddleLeft;
        card.AccessibleName = file.Name;
        card.AccessibleDescription = file.SizeText + ", " + file.ModifiedText;
        card.Click += delegate {
            selected = file.Path;
            ApplySelection();
        };
        card.MouseDoubleClick += delegate { selected = file.Path; ApplySelection(); OpenSelected(); };
        card.KeyDown += delegate(object sender, KeyEventArgs args) {
            if (args.KeyCode == Keys.Enter) {
                selected = file.Path;
                ApplySelection();
                OpenOnEnter(sender, args);
            }
        };
        cards.Add(file.Path, card);
        tiles.Controls.Add(card);
    }

    void ApplySelection() {
        bool previousState = updatingSelection;
        updatingSelection = true;
        try {
            list.ClearSelection();
            if (selected != null) {
                foreach (DataGridViewRow row in list.Rows) {
                    if (!StringComparer.OrdinalIgnoreCase.Equals(row.Tag as string, selected)) continue;
                    list.CurrentCell = row.Cells[0];
                    row.Selected = true;
                    break;
                }
            }
            PaintSelection();
        } finally { updatingSelection = previousState; }
    }

    void PaintSelection() {
        foreach (var item in cards)
            item.Value.BackColor = StringComparer.OrdinalIgnoreCase.Equals(item.Key, selected) ? Highlight : Surface;
        openButton.Enabled = selected != null;
    }

    void SetMode(bool tile) {
        tileMode = tile;
        bool available = files.Count != 0;
        tiles.Visible = available && tile;
        list.Visible = available && !tile;
        tilesButton.BackColor = tile ? Highlight : Toolbar;
        listButton.BackColor = tile ? Toolbar : Highlight;
        tilesButton.AccessibleDescription = tile ? "Đang dùng chế độ lưới" : "Chuyển sang lưới";
        listButton.AccessibleDescription = tile ? "Chuyển sang danh sách" : "Đang dùng chế độ danh sách";
        ApplySelection();
    }

    void OpenOnEnter(object sender, KeyEventArgs args) {
        if (args.KeyCode != Keys.Enter) return;
        args.Handled = true;
        args.SuppressKeyPress = true;
        OpenSelected();
    }

    void OpenSelected() {
        if (selected == null) return;
        if (!File.Exists(selected)) {
            MessageBox.Show(this, "Không tìm thấy tệp đã chọn.", "Tệp đã tải", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            ShowFiles(files.Select(file => file.Path).ToArray());
            return;
        }
        try { openFile(selected); }
        catch (Exception error) {
            MessageBox.Show(this, error.Message, "Không mở được tệp", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    static Button MakeButton(string text) {
        var button = new Button { AutoSize = true, Text = text, BackColor = Toolbar, ForeColor = Ink,
            FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false, Padding = new Padding(5, 2, 5, 2) };
        button.FlatAppearance.BorderColor = Border;
        return button;
    }

    sealed class CatalogFile {
        internal readonly string Path, Name;
        internal readonly DateTime Modified;
        readonly long length;

        internal CatalogFile(string path, string name, long length, DateTime modified) {
            Path = path;
            Name = name;
            this.length = length;
            Modified = modified;
        }

        internal string SizeText {
            get {
                if (length >= 1073741824) return FormatSize(length / 1073741824.0, "GiB");
                if (length >= 1048576) return FormatSize(length / 1048576.0, "MiB");
                if (length >= 1024) return FormatSize(length / 1024.0, "KiB");
                return length.ToString(CultureInfo.CurrentCulture) + " B";
            }
        }

        internal string ModifiedText { get { return Modified.ToString("g", CultureInfo.CurrentCulture); } }

        static string FormatSize(double number, string unit) {
            return number.ToString("0.##", CultureInfo.CurrentCulture) + " " + unit;
        }
    }
}
