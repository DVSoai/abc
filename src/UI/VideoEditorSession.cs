using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class VideoEditorSession {
    internal readonly Panel Surface = new Panel { Dock = DockStyle.Fill, AccessibleName = "Trình biên tập Edit Video" };
    readonly Label loading = new Label { Dock = DockStyle.Fill, Text = "Đang mở dự án video…", TextAlign = System.Drawing.ContentAlignment.MiddleCenter };
    readonly string projectPath;
    internal string ProjectPath {get{return projectPath;}}
    Process process;
    bool ready, active;
    string lastView;

    internal event Action CloseCancelled;

    internal VideoEditorSession(string path) {
        projectPath = path;
        Surface.Controls.Add(loading);
        Surface.SizeChanged += delegate { UpdateView(); };
    }

    internal async Task Run() {
        string app = AppDomain.CurrentDomain.BaseDirectory;
        string root = Path.GetFullPath(Path.Combine(app, "..", ".."));
        string editor = Path.Combine(app, "editor", "studio_editor.py");
        if (!File.Exists(editor)) editor = Path.Combine(root, "editor", "studio_editor.py");
        if (!File.Exists(editor)) throw new FileNotFoundException("Không tìm thấy bộ biên tập Qt.", editor);
        string python = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(editor)), ".venv", "Scripts", "python.exe");
        if (!File.Exists(python)) python = "python.exe";
        var settings = new ProcessStartInfo(python, Quote(editor) + " " + Quote(Path.GetFullPath(projectPath)) + " --embed " + Surface.Handle.ToInt64()) {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        settings.EnvironmentVariables["RINACHI_CLONE_EXE"] = Application.ExecutablePath;
        var geminiKey=AssistantSource.Gemini.Key;
        if(geminiKey.Length>0)settings.EnvironmentVariables["GEMINI_API_KEY"]=geminiKey;
        settings.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
        try {
            process = Process.Start(settings);
        } catch (Win32Exception error) {
            throw new InvalidOperationException("Cần cài Python và thêm vào PATH.", error);
        }
        if (process == null) throw new InvalidOperationException("Không thể mở bộ biên tập.");
        using (var editorProcess = process) {
            try {
                var output = ReadOutput(editorProcess.StandardOutput);
                var errors = editorProcess.StandardError.ReadToEndAsync();
                await Task.WhenAll(output, errors, Task.Run(() => editorProcess.WaitForExit()));
                if (editorProcess.ExitCode != 0) {
                    string error = await errors;
                    if (error.Contains("No module named 'PySide6'"))
                        throw new InvalidOperationException("Cần cài PySide6 cho Python. Xem hướng dẫn trong README.");
                    var lines = error.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    throw new InvalidOperationException(lines.LastOrDefault() ?? "Bộ biên tập đã thoát do lỗi.");
                }
            } finally {
                process = null;
            }
        }
    }

    async Task ReadOutput(StreamReader reader) {
        string line;
        while ((line = await reader.ReadLineAsync()) != null) {
            if (line == "ready") {
                ready = true;
                loading.Visible = false;
                UpdateView();
            } else if (line == "close-cancelled") {
                var cancelled = CloseCancelled;
                if (cancelled != null) cancelled();
            }
        }
    }

    internal void SetActive(bool value) {
        active = value;
        UpdateView();
    }

    void UpdateView() {
        if (!ready) return;
        var size = Surface.ClientSize;
        string view = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                                    "view {0} {1} {2}", size.Width, size.Height, active ? 1 : 0);
        if (view != lastView && Send(view)) lastView = view;
    }

    internal bool RequestClose() {
        return Send("close");
    }

    bool Send(string command) {
        if (process == null || process.HasExited) return false;
        try {
            process.StandardInput.WriteLine(command);
            process.StandardInput.Flush();
            return true;
        } catch (IOException) {
            return false;
        }
    }

    static string Quote(string path) { return "\"" + path + "\""; }
}
