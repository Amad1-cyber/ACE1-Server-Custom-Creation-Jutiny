// Jutiny Server — graphical control panel for ACE.Server with a built-in console.
// Runs ACE.Server as a child process (stdin/stdout redirected) so console
// commands can be typed into the panel. If a server was started some other way,
// the panel attaches read-only by tailing ACE_Log.txt.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace JutinyServerGUI;

static class Program {
    [STAThread]
    static void Main(string[] args) {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(autoStart: args.Contains("--start")));
    }
}

static class Paths {
    public const string ServerDir = @"C:\ACE\Server";
    public const string ServerExe = @"C:\ACE\Server\ACE.Server.exe";
    public const string ServerLog = @"C:\ACE\Server\ACE_Log.txt";
    public const string ConfigJs = @"C:\ACE\Server\Config.js";
    public const string VersionFile = @"C:\ACE\version.json";
    public const string BumpScript = @"C:\ACE\Bump-Build.ps1";
    public const string WorldBuilderBat = @"C:\ACE\Launch-WorldBuilder.bat";
    public const string ExportTool = @"C:\ACE\Tools\JutinyExport\bin\Release\net8.0-windows\JutinyExport.exe";
    public const string ExportDir = @"C:\ACE\Build\jutiny-export";
    public static readonly string[] DatTargets = { @"C:\ACE\Dats", @"C:\Turbine\Asheron's Call" };
    public static readonly string[] DatFiles = { "client_cell_1.dat", "client_portal.dat", "client_highres.dat", "client_local_English.dat" };
}

static class Theme {
    public static readonly Color Back = Color.FromArgb(18, 20, 24);
    public static readonly Color Panel = Color.FromArgb(28, 31, 37);
    public static readonly Color Raised = Color.FromArgb(40, 44, 52);
    public static readonly Color Border = Color.FromArgb(58, 63, 74);
    public static readonly Color Text = Color.FromArgb(222, 226, 232);
    public static readonly Color Muted = Color.FromArgb(140, 148, 160);
    public static readonly Color Accent = Color.FromArgb(214, 170, 74);   // Jutiny gold
    public static readonly Color Green = Color.FromArgb(92, 196, 120);
    public static readonly Color Red = Color.FromArgb(230, 96, 96);
    public static readonly Color Amber = Color.FromArgb(232, 184, 82);
    public static readonly Color Cyan = Color.FromArgb(110, 196, 220);
    public static readonly Color Debug = Color.FromArgb(110, 118, 130);
}

sealed class MainForm : Form {
    // Server process state
    Process? _managed;                 // started by this panel: commands allowed
    Process? _external;                // started elsewhere: read-only
    long _logOffset;                   // tail position in ACE_Log.txt (external mode)
    bool _stopping;

    // Console
    readonly ConcurrentQueue<(string Text, Color Color)> _pending = new();
    readonly List<string> _history = new();
    int _historyIndex;
    int _hiddenSpawnWarnings;

    // UI
    readonly Label _title = new(), _version = new(), _endpoint = new(), _status = new(), _uptime = new(), _pid = new();
    readonly Panel _statusDot = new();
    readonly RichTextBox _console = new();
    readonly TextBox _input = new();
    readonly CheckBox _hideSpawn = new(), _showDebug = new(), _autoScroll = new();
    readonly Label _hiddenCount = new();
    readonly Button _start, _stop, _restart, _send;
    readonly ToolTip _tips = new();

    public MainForm(bool autoStart) {
        Text = "Jutiny Server — ACEmulator Control Panel";
        Width = 1280; Height = 800; MinimumSize = new Size(960, 600);
        BackColor = Theme.Back; ForeColor = Theme.Text;
        Font = new Font("Segoe UI", 9.5f);
        StartPosition = FormStartPosition.CenterScreen;
        Icon = AppIcon(32) ?? Icon;

        _start = MakeButton("▶  Start", Theme.Green, (_, _) => StartServer());
        _stop = MakeButton("■  Stop", Theme.Red, async (_, _) => await StopServer());
        _restart = MakeButton("↻  Restart", Theme.Amber, async (_, _) => { if (await StopServer()) StartServer(); });
        _send = MakeButton("Send", Theme.Accent, (_, _) => SendInput());

        Controls.Add(BuildConsoleArea());
        Controls.Add(BuildSidebar());
        Controls.Add(BuildHeader());

        var flush = new System.Windows.Forms.Timer { Interval = 100 };
        flush.Tick += (_, _) => FlushConsole();
        flush.Start();
        var poll = new System.Windows.Forms.Timer { Interval = 1000 };
        poll.Tick += (_, _) => Poll();
        poll.Start();

        LoadVersion();
        Poll();
        Append("Jutiny Server control panel ready.", Theme.Accent);
        if (_external != null)
            Append($"ACE.Server is already running outside the panel (PID {_external.Id}). Showing its log read-only — use Restart to bring it under the panel and type commands.", Theme.Amber);
        else if (autoStart)
            StartServer();
    }

    // ---------------------------------------------------------------- layout

    Control BuildHeader() {
        var header = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = Theme.Panel, Padding = new Padding(20, 12, 20, 10) };
        header.Paint += (_, e) => e.Graphics.DrawLine(new Pen(Theme.Border), 0, header.Height - 1, header.Width, header.Height - 1);

        _title.Text = "JUTINY"; _title.Font = new Font("Georgia", 20f, FontStyle.Bold); _title.ForeColor = Theme.Accent;
        _title.AutoSize = true; _title.Location = new Point(80, 10);
        _version.Font = new Font("Segoe UI", 9.5f); _version.ForeColor = Theme.Muted; _version.AutoSize = true; _version.Location = new Point(82, 48);
        if (AppIcon(48) is { } logo)
            header.Controls.Add(new PictureBox { Image = logo.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(52, 52), Location = new Point(18, 12), BackColor = Theme.Panel });

        var right = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 620, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = Theme.Panel, Padding = new Padding(0, 14, 0, 0) };
        right.Controls.Add(Stat("Uptime", _uptime));
        right.Controls.Add(Stat("Process", _pid));
        right.Controls.Add(Stat("Address", _endpoint));
        var statusBox = Stat("Status", _status);
        _statusDot.Size = new Size(10, 10); _statusDot.Location = new Point(0, 30);
        _statusDot.Paint += (_, e) => { e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; e.Graphics.Clear(Theme.Panel); e.Graphics.FillEllipse(new SolidBrush(_statusDot.ForeColor), 0, 0, 9, 9); };
        statusBox.Controls.Add(_statusDot);
        _status.Location = new Point(14, 24);
        right.Controls.Add(statusBox);

        header.Controls.Add(right);
        header.Controls.Add(_title);
        header.Controls.Add(_version);
        return header;
    }

    static Icon? AppIcon(int size) {
        var path = Path.Combine(AppContext.BaseDirectory, "jutiny.ico");
        try { return File.Exists(path) ? new Icon(path, size, size) : null; } catch { return null; }
    }

    static Panel Stat(string caption, Label value) {
        var box = new Panel { Width = 140, Height = 50, BackColor = Theme.Panel, Margin = new Padding(12, 0, 0, 0) };
        box.Controls.Add(new Label { Text = caption.ToUpperInvariant(), ForeColor = Theme.Muted, Font = new Font("Segoe UI", 7.5f, FontStyle.Bold), AutoSize = true, Location = new Point(0, 2) });
        value.ForeColor = Theme.Text; value.Font = new Font("Segoe UI Semibold", 10.5f); value.AutoSize = true; value.Location = new Point(0, 24); value.Text = "—";
        box.Controls.Add(value);
        return box;
    }

    Control BuildSidebar() {
        var side = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 210, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Panel, Padding = new Padding(14, 16, 14, 14), AutoScroll = true };
        side.Paint += (_, e) => e.Graphics.DrawLine(new Pen(Theme.Border), side.Width - 1, 0, side.Width - 1, side.Height);

        side.Controls.Add(Section("SERVER"));
        side.Controls.Add(_start); side.Controls.Add(_stop); side.Controls.Add(_restart);

        side.Controls.Add(Section("COMMANDS"));
        foreach (var (label, cmd, tip) in new[] {
            ("Population", "pop", "Show how many players are online"),
            ("Open world", "world open", "Allow players to log in"),
            ("Close world", "world close", "Block new logins"),
            ("All commands", "acecommands", "List every console command") })
            side.Controls.Add(MakeButton(label, Theme.Raised, (_, _) => SendCommand(cmd), tip));

        side.Controls.Add(Section("BUILD & WORLD"));
        side.Controls.Add(MakeButton("Bump build", Theme.Raised, async (_, _) => await BumpBuild(), "Increment the build number (version.json + database)"));
        side.Controls.Add(MakeButton("Deploy Jutiny DATs", Theme.Raised, async (_, _) => await DeployDats(), "Export the WorldBuilder project, apply the Jutiny patches, and install the DATs for client and server"));
        side.Controls.Add(MakeButton("Open WorldBuilder", Theme.Raised, (_, _) => Launch(Paths.WorldBuilderBat), "Edit the Jutiny landscape, buildings and NPCs"));

        side.Controls.Add(Section("FILES"));
        side.Controls.Add(MakeButton("Config.js", Theme.Raised, (_, _) => Launch("notepad.exe", Paths.ConfigJs)));
        side.Controls.Add(MakeButton("Server folder", Theme.Raised, (_, _) => Launch("explorer.exe", Paths.ServerDir)));
        side.Controls.Add(MakeButton("Full log file", Theme.Raised, (_, _) => Launch("notepad.exe", Paths.ServerLog)));
        return side;
    }

    static Label Section(string text) => new() {
        Text = text, ForeColor = Theme.Muted, Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
        AutoSize = false, Width = 180, Height = 28, TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 6, 0, 4)
    };

    Button MakeButton(string text, Color color, EventHandler onClick, string? tip = null) {
        bool filled = color != Theme.Raised;
        var b = new Button {
            Text = text, Width = 180, Height = 34, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            BackColor = filled ? Color.FromArgb(46, color) : Theme.Raised, ForeColor = filled ? color : Theme.Text,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0), Margin = new Padding(0, 0, 0, 6),
            Font = new Font("Segoe UI Semibold", 9.5f)
        };
        b.FlatAppearance.BorderColor = filled ? Color.FromArgb(120, color) : Theme.Border;
        b.FlatAppearance.MouseOverBackColor = filled ? Color.FromArgb(80, color) : Theme.Border;
        b.Click += onClick;
        if (tip != null) _tips.SetToolTip(b, tip);
        return b;
    }

    Control BuildConsoleArea() {
        var area = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 14), BackColor = Theme.Back };

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, BackColor = Theme.Back, WrapContents = false };
        toolbar.Controls.Add(new Label { Text = "CONSOLE", ForeColor = Theme.Accent, Font = new Font("Segoe UI", 9f, FontStyle.Bold), AutoSize = true, Margin = new Padding(0, 7, 18, 0) });
        Check(_hideSpawn, "Hide Dereth spawn warnings", true, toolbar);
        Check(_showDebug, "Show debug lines", true, toolbar);
        Check(_autoScroll, "Auto-scroll", true, toolbar);
        _hiddenCount.ForeColor = Theme.Muted; _hiddenCount.AutoSize = true; _hiddenCount.Margin = new Padding(8, 7, 0, 0);
        toolbar.Controls.Add(_hiddenCount);
        var clear = new LinkLabel { Text = "Clear", LinkColor = Theme.Muted, ActiveLinkColor = Theme.Accent, AutoSize = true, Margin = new Padding(14, 7, 0, 0) };
        clear.LinkClicked += (_, _) => { _console.Clear(); _hiddenSpawnWarnings = 0; UpdateHiddenCount(); };
        toolbar.Controls.Add(clear);

        _console.Dock = DockStyle.Fill; _console.ReadOnly = true; _console.BorderStyle = BorderStyle.None;
        _console.BackColor = Color.FromArgb(12, 13, 16); _console.ForeColor = Theme.Text;
        _console.Font = new Font("Cascadia Mono", 9.5f); _console.WordWrap = false; _console.DetectUrls = false;
        var consoleFrame = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 8, 4, 8), BackColor = Color.FromArgb(12, 13, 16) };
        consoleFrame.Controls.Add(_console);

        var inputRow = new Panel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(0, 10, 0, 0), BackColor = Theme.Back };
        var prompt = new Label { Text = "ACE >>", Dock = DockStyle.Left, Width = 62, ForeColor = Theme.Accent, Font = new Font("Cascadia Mono", 10f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
        _input.Dock = DockStyle.Fill; _input.BorderStyle = BorderStyle.FixedSingle; _input.BackColor = Theme.Raised; _input.ForeColor = Theme.Text;
        _input.Font = new Font("Cascadia Mono", 11f);
        _input.PlaceholderText = "Type a server command (e.g. pop, world open, acecommands) and press Enter";
        _input.KeyDown += OnInputKey;
        _send.Dock = DockStyle.Right; _send.Width = 90; _send.Margin = Padding.Empty; _send.TextAlign = ContentAlignment.MiddleCenter; _send.Padding = Padding.Empty;
        inputRow.Controls.Add(_input); inputRow.Controls.Add(prompt); inputRow.Controls.Add(_send);

        area.Controls.Add(consoleFrame);
        area.Controls.Add(inputRow);
        area.Controls.Add(toolbar);
        return area;
    }

    static void Check(CheckBox box, string text, bool on, Control parent) {
        box.Text = text; box.Checked = on; box.AutoSize = true; box.ForeColor = Theme.Muted; box.Margin = new Padding(0, 6, 14, 0);
        parent.Controls.Add(box);
    }

    // ---------------------------------------------------------------- server

    void StartServer() {
        if (IsRunning) { Append("Server is already running.", Theme.Amber); return; }
        if (!File.Exists(Paths.ServerExe)) { Append($"Not found: {Paths.ServerExe}", Theme.Red); return; }

        var psi = new ProcessStartInfo(Paths.ServerExe) {
            WorkingDirectory = Paths.ServerDir, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
        p.OutputDataReceived += (_, e) => { if (e.Data != null) Enqueue(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) _pending.Enqueue((e.Data, Theme.Red)); };
        p.Exited += (_, _) => _pending.Enqueue(($"ACE.Server exited (code {SafeExitCode(p)}).", _stopping ? Theme.Muted : Theme.Red));
        p.Start();
        p.BeginOutputReadLine(); p.BeginErrorReadLine();
        _managed = p;
        Append($"Starting ACE.Server (PID {p.Id})…", Theme.Green);
        Poll();
    }

    async Task<bool> StopServer() {
        if (_managed is { HasExited: false } p) {
            _stopping = true;
            Append("Sending stop-now — saving players and shutting down…", Theme.Amber);
            SendRaw("stop-now");
            var exited = await Task.Run(() => p.WaitForExit(60_000));
            if (!exited) { Append("Server did not exit within 60 s; forcing it to close.", Theme.Red); p.Kill(true); }
            _stopping = false;
            Poll();
            return true;
        }
        if (_external is { HasExited: false } ext) {
            var answer = MessageBox.Show(this,
                "This server was started outside the panel, so it can't be asked to save and shut down.\n\n" +
                "Close it anyway? Make sure no players are online first.",
                "Stop external server", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return false;
            ext.Kill(true);
            await Task.Run(() => ext.WaitForExit(15_000));
            Append($"External ACE.Server (PID {ext.Id}) closed.", Theme.Amber);
            Poll();
            return true;
        }
        Append("Server is not running.", Theme.Muted);
        return true;
    }

    bool IsRunning => _managed is { HasExited: false } || _external is { HasExited: false };

    static string SafeExitCode(Process p) { try { return p.ExitCode.ToString(); } catch { return "?"; } }

    void Poll() {
        if (_managed is { HasExited: true }) _managed = null;
        if (_managed == null) {
            var found = Process.GetProcessesByName("ACE.Server").FirstOrDefault();
            if (found?.Id != _external?.Id) {
                _external = found;
                if (found != null) _logOffset = new FileInfo(Paths.ServerLog) is { Exists: true } fi ? Math.Max(0, fi.Length - 16_000) : 0;
            }
        } else {
            _external = null;
        }
        if (_external != null) TailLog();

        var proc = _managed ?? _external;
        bool running = proc is { HasExited: false };
        _status.Text = running ? (_managed != null ? "Online" : "Online (external)") : "Offline";
        _statusDot.ForeColor = running ? Theme.Green : Theme.Red;
        _statusDot.Invalidate();
        _pid.Text = running ? proc!.Id.ToString() : "—";
        _uptime.Text = running ? FormatUptime(DateTime.Now - SafeStart(proc!)) : "—";

        _start.Enabled = !running;
        _stop.Enabled = running;
        _restart.Enabled = running;
        bool canType = _managed is { HasExited: false };
        _input.Enabled = canType; _send.Enabled = canType;
        _input.PlaceholderText = canType
            ? "Type a server command (e.g. pop, world open, acecommands) and press Enter"
            : running ? "Read-only: this server was started outside the panel. Restart it here to type commands." : "Start the server to type commands";
    }

    static DateTime SafeStart(Process p) { try { return p.StartTime; } catch { return DateTime.Now; } }

    static string FormatUptime(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes:00}m" : $"{t.Minutes}m {t.Seconds:00}s";

    void TailLog() {
        try {
            using var fs = new FileStream(Paths.ServerLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (fs.Length < _logOffset) _logOffset = 0;   // log rotated
            fs.Seek(_logOffset, SeekOrigin.Begin);
            using var reader = new StreamReader(fs, Encoding.UTF8);
            string? line;
            while ((line = reader.ReadLine()) != null) Enqueue(line);
            _logOffset = fs.Length;
        } catch (IOException) { }
    }

    // ---------------------------------------------------------------- console

    void OnInputKey(object? sender, KeyEventArgs e) {
        if (e.KeyCode == Keys.Enter) { SendInput(); e.SuppressKeyPress = true; }
        else if (e.KeyCode == Keys.Up && _history.Count > 0) {
            _historyIndex = Math.Max(0, _historyIndex - 1); _input.Text = _history[_historyIndex]; _input.SelectionStart = _input.Text.Length; e.Handled = true;
        } else if (e.KeyCode == Keys.Down && _history.Count > 0) {
            _historyIndex = Math.Min(_history.Count, _historyIndex + 1);
            _input.Text = _historyIndex < _history.Count ? _history[_historyIndex] : ""; _input.SelectionStart = _input.Text.Length; e.Handled = true;
        }
    }

    void SendInput() {
        var cmd = _input.Text.Trim();
        if (cmd.Length == 0) return;
        _input.Clear();
        SendCommand(cmd);
    }

    void SendCommand(string cmd) {
        if (_managed is not { HasExited: false }) {
            Append(IsRunning
                ? "Commands need a server started from this panel. Use Restart to bring it under the panel."
                : "Start the server first.", Theme.Amber);
            return;
        }
        if (_history.Count == 0 || _history[^1] != cmd) _history.Add(cmd);
        _historyIndex = _history.Count;
        Append($"ACE >> {cmd}", Theme.Accent);
        SendRaw(cmd);
    }

    void SendRaw(string cmd) {
        try { _managed?.StandardInput.WriteLine(cmd); _managed?.StandardInput.Flush(); }
        catch (Exception ex) { Append($"Could not send command: {ex.Message}", Theme.Red); }
    }

    void Enqueue(string line) {
        // ACE's interactive prompt arrives glued to the next output line.
        while (line.StartsWith("ACE >> ")) line = line[7..];
        if (line.Length == 0) return;
        _pending.Enqueue((line, ColorFor(line)));
    }

    static Color ColorFor(string line) =>
        line.Contains(" ERROR ") || line.Contains(" FATAL ") || line.Contains("Exception") ? Theme.Red :
        line.Contains(" WARN ") ? Theme.Amber :
        line.Contains(" DEBUG ") ? Theme.Debug :
        line.Contains("[CHAT]") || line.Contains("[LOGIN]") ? Theme.Cyan :
        Theme.Text;

    void Append(string text, Color color) => _pending.Enqueue((text, color));

    void FlushConsole() {
        if (_pending.IsEmpty) return;
        var batch = new List<(string Text, Color Color)>();
        while (batch.Count < 2000 && _pending.TryDequeue(out var item)) {
            if (_hideSpawn.Checked && item.Text.Contains("couldn't spawn")) { _hiddenSpawnWarnings++; continue; }
            if (!_showDebug.Checked && item.Color == Theme.Debug) continue;
            batch.Add(item);
        }
        UpdateHiddenCount();
        if (batch.Count == 0) return;

        _console.SuspendLayout();
        foreach (var (text, color) in batch) {
            _console.SelectionStart = _console.TextLength;
            _console.SelectionLength = 0;
            _console.SelectionColor = color;
            _console.AppendText(text + Environment.NewLine);
        }
        // Keep the view responsive on long sessions.
        if (_console.Lines.Length > 6000) {
            _console.Select(0, _console.GetFirstCharIndexFromLine(_console.Lines.Length - 5000));
            _console.ReadOnly = false; _console.SelectedText = ""; _console.ReadOnly = true;
        }
        _console.ResumeLayout();
        if (_autoScroll.Checked) { _console.SelectionStart = _console.TextLength; _console.ScrollToCaret(); }
    }

    void UpdateHiddenCount() =>
        _hiddenCount.Text = _hiddenSpawnWarnings > 0 ? $"({_hiddenSpawnWarnings} hidden)" : "";

    // ---------------------------------------------------------------- tools

    void LoadVersion() {
        try {
            var v = JsonNode.Parse(File.ReadAllText(Paths.VersionFile))!;
            _title.Text = (v["ServerName"]?.GetValue<string>() ?? "Jutiny").ToUpperInvariant();
            _version.Text = $"{v["Version"]}  ·  Build {v["Build"]}  ·  ACEmulator control panel";
            _endpoint.Text = $"{v["PublicIP"]}:{v["Port"]}";
        } catch (Exception ex) {
            _version.Text = "version.json unreadable";
            Append($"Could not read {Paths.VersionFile}: {ex.Message}", Theme.Amber);
        }
    }

    async Task BumpBuild() {
        Append("Bumping build number…", Theme.Accent);
        await RunTool("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{Paths.BumpScript}\"");
        LoadVersion();
    }

    async Task DeployDats() {
        if (Process.GetProcessesByName("acclient").Length > 0) {
            MessageBox.Show(this, "Close the Asheron's Call client first — it keeps the DAT files open.", "Deploy Jutiny DATs", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (MessageBox.Show(this,
                "This exports the Jutiny WorldBuilder project, applies the Jutiny patches (tower, START map, spawn point) and installs the DATs for both the server and the game client.\n\n" +
                "The server will be stopped for a few minutes. Continue?",
                "Deploy Jutiny DATs", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            return;

        bool wasRunning = IsRunning;
        if (wasRunning && !await StopServer()) return;

        Append("Exporting WorldBuilder project…", Theme.Accent);
        if (await RunTool(Paths.ExportTool, $"export \"{Paths.ExportDir}\"") != 0) { Append("Export failed — DATs not changed.", Theme.Red); return; }
        Append("Applying Jutiny patches…", Theme.Accent);
        if (await RunTool(Paths.ExportTool, $"finalize \"{Paths.ExportDir}\"") != 0) { Append("Finalize failed — DATs not changed.", Theme.Red); return; }

        Append("Installing DATs for server and client…", Theme.Accent);
        try {
            await Task.Run(() => {
                foreach (var dir in Paths.DatTargets)
                    foreach (var f in Paths.DatFiles)
                        File.Copy(Path.Combine(Paths.ExportDir, f), Path.Combine(dir, f), overwrite: true);
            });
            Append("Jutiny DATs deployed.", Theme.Green);
        } catch (Exception ex) {
            Append($"Copy failed: {ex.Message}", Theme.Red);
            return;
        }
        if (wasRunning) StartServer();
    }

    async Task<int> RunTool(string file, string args) {
        try {
            var psi = new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using var p = new Process { StartInfo = psi };
            p.OutputDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) _pending.Enqueue(("  " + e.Data, Theme.Muted)); };
            p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) _pending.Enqueue(("  " + e.Data, Theme.Red)); };
            p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
            await p.WaitForExitAsync();
            return p.ExitCode;
        } catch (Exception ex) {
            Append($"Could not run {Path.GetFileName(file)}: {ex.Message}", Theme.Red);
            return -1;
        }
    }

    void Launch(string file, string? args = null) {
        try { Process.Start(new ProcessStartInfo(file, args ?? "") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(file) is { Length: > 0 } d ? d : Paths.ServerDir }); }
        catch (Exception ex) { Append($"Could not open {file}: {ex.Message}", Theme.Red); }
    }

    protected override async void OnFormClosing(FormClosingEventArgs e) {
        // A server started here writes to the panel's pipes, so it can't outlive the panel.
        if (_managed is { HasExited: false } && !_stopping) {
            e.Cancel = true;
            if (MessageBox.Show(this, "The server is running from this panel. Closing the panel will save players and shut the server down. Continue?",
                    "Jutiny Server", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;
            await StopServer();
            Close();
            return;
        }
        base.OnFormClosing(e);
    }
}
