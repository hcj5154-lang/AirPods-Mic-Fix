using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("AirPods Mic Fix")]
[assembly: AssemblyProduct("AirPods Mic Fix")]
[assembly: AssemblyDescription("Keep AirPods playback active during voice input on Windows")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

internal sealed class AirPodsTray : ApplicationContext {
    enum Mode { Auto, Always, Pause, Exit }
    const string Name = "AirPods Mic Fix";
    const string Key = @"Local\AirPodsMicFix_Session_";
    static readonly string[] Commands = {"--auto", "--always", "--pause", "--exit"};
    readonly EventWaitHandle[] signals;
    readonly AutoResetEvent changed = new AutoResetEvent(false);
    readonly Thread worker;
    readonly Thread guard;
    readonly ManualResetEvent quit = new ManualResetEvent(false);
    readonly ToolStripMenuItem recovery = new ToolStripMenuItem(T("丢失默认设备时尝试恢复", "Restore missing defaults"));
    readonly ToolStripMenuItem login = new ToolStripMenuItem(T("登录时启动", "Start at sign-in"));
    volatile DevicePair pair;
    static readonly bool Chinese = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
    static string T(string zh, string en) { return Chinese ? zh : en; }
    readonly ToolStripMenuItem recoveryStatus = new ToolStripMenuItem();
    volatile bool useRecovery;
    volatile string recoveryText = T("仅在输入和输出都只剩这副耳机时生效","Only if these are the sole input and output");
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly ToolStripMenuItem state = new ToolStripMenuItem();
    readonly ToolStripMenuItem auto = new ToolStripMenuItem(T("自动 · 使用麦克风时保持输出", "Auto · While the microphone is in use"));
    readonly ToolStripMenuItem always = new ToolStripMenuItem(T("持续保持输出（耗电较多）","Always · Uses more battery"));
    readonly ToolStripMenuItem pause = new ToolStripMenuItem(T("暂停","Pause"));
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly Icon standby = MakeIcon(Color.FromArgb(41,92,158));
    readonly Icon running = MakeIcon(Color.FromArgb(4,137,111));
    readonly Icon paused = MakeIcon(Color.FromArgb(93,105,116));
    volatile string status = T("正在检查耳机","Looking for AirPods");
    volatile bool streaming;
    volatile Mode mode;
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);

    static Icon MakeIcon(Color color) {
        using (var bm = new Bitmap(48, 48))
        using (var g = Graphics.FromImage(bm))
        using (var fill = new SolidBrush(color))
        using (var pen = new Pen(Color.White, 4)) {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.FillEllipse(fill, 1, 1, 46, 46);
            pen.StartCap = pen.EndCap = LineCap.Round;
            g.FillEllipse(Brushes.White, 18, 7, 12, 12);
            g.FillRectangle(Brushes.White, 18, 13, 12, 9);
            g.FillEllipse(Brushes.White, 18, 16, 12, 12);
            g.DrawArc(pen, 13, 10, 22, 23, 0, 180);
            g.DrawLine(pen, 24, 33, 24, 39);
            g.DrawLine(pen, 19, 39, 29, 39);
            IntPtr h = bm.GetHicon();
            try { using (var icon = Icon.FromHandle(h)) return (Icon)icon.Clone(); }
            finally { DestroyIcon(h); }
        }
    }

    AirPodsTray(EventWaitHandle[] controls, Mode initial) {
        signals = controls;
        mode = initial;
        state.Enabled = false;
        menu.Items.Add(Name).Enabled = false;
        menu.Items.Add(state);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.AddRange(new ToolStripItem[] {auto,always,pause});
        menu.Items.Add(new ToolStripSeparator());
        recovery.CheckOnClick = true;
        recovery.CheckedChanged += delegate { useRecovery = recovery.Checked; };
        recoveryStatus.Enabled = false;
        menu.Items.Add(recovery);
        menu.Items.Add(recoveryStatus);
        menu.Items.Add(new ToolStripSeparator());
        login.Click += delegate {
            try { SignIn.Set(!SignIn.Enabled); }
            catch (Exception) {
                MessageBox.Show(T("无法修改登录启动项，之前的设置已保留。", "Could not update the sign-in setting."), Name);
            }
            login.Checked = SignIn.Enabled;
        };
        login.Checked = SignIn.Enabled;
        menu.Opening += delegate { login.Checked = SignIn.Enabled; };
        menu.Items.Add(login);
        menu.Items.Add(T("退出", "Exit"), null, delegate { ExitThread(); });
        auto.Click += delegate { Select(Mode.Auto); };
        always.Click += delegate { Select(Mode.Always); };
        pause.Click += delegate { Select(Mode.Pause); };
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += delegate { Select(mode == Mode.Pause ? Mode.Auto : Mode.Pause); };
        RefreshStatus();
        tray.Visible = true;
        worker = new Thread(Work);
        worker.IsBackground = true;
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
        guard = new Thread(Recover);
        guard.IsBackground = true;
        guard.SetApartmentState(ApartmentState.MTA);
        guard.Start();
        timer.Interval = 250;
        timer.Tick += delegate {
            for (int n=0; n<signals.Length; ++n) {
                if (!signals[n].WaitOne(0)) continue;
                if (n==(int)Mode.Exit) { ExitThread(); return; }
                Select((Mode)n);
            }
            RefreshStatus();
        };
        timer.Start();
    }

    void Select(Mode next) {
        mode = next; changed.Set();
        RefreshStatus();
    }

    void RefreshStatus() {
        if (recoveryStatus.Text != recoveryText) recoveryStatus.Text = recoveryText;
        auto.Checked = mode==Mode.Auto;
        always.Checked = mode==Mode.Always;
        pause.Checked = mode==Mode.Pause;
        Icon icon = pause.Checked ? paused : (streaming ? running : standby);
        if (tray.Icon != icon) tray.Icon = icon;
        string text = status;
        if (state.Text != text) {
            state.Text = text;
            tray.Text = Name + " · " + text;
        }
    }

    bool EnabledForRecovery() { return useRecovery && mode != Mode.Pause && mode != Mode.Exit; }
    void Recover() {
        Stopwatch time = Stopwatch.StartNew();
        using(var check = new MissingDefaults()) {
            while(!quit.WaitOne(750)) {
                try {
                    if (!EnabledForRecovery()) { check.Dispose(); continue; }
                    DevicePair found = pair;
                    if (check.Ready(time.ElapsedMilliseconds,check.Eligible(found)) &&
                        check.TryRestore(found,delegate { return EnabledForRecovery() && found == pair; }))
                        recoveryText=T("上次尝试恢复时间 ", "Last recovery attempt ") + DateTime.Now.ToString("HH:mm:ss");
                } catch (Exception) { check.Dispose(); }
            }
        }
    }

    internal static bool SamePair(DevicePair a, DevicePair b) {
        return a == b || (a != null && b != null &&
            String.Equals(a.Mic, b.Mic, StringComparison.OrdinalIgnoreCase) &&
            String.Equals(a.Headphones, b.Headphones, StringComparison.OrdinalIgnoreCase));
    }

    void Work() {
        var watch = Stopwatch.StartNew();
        long holdUntil = 0, nextPoll = 0, nextScan = 0;
        using (var sound = new AirPodsAudio()) {
            while (mode != Mode.Exit) {
                int delay = 300;
                try {
                    Mode current = mode;
                    long now = watch.ElapsedMilliseconds;
                    if (current == Mode.Pause) {
                        pair = null;
                        nextScan = 0;
                        sound.Dispose();
                        holdUntil = 0;
                        status = T("已暂停","Paused");
                        delay = 2000;
                    } else if (now >= nextPoll) {
                        nextPoll = now + 300;
                        // Refresh endpoint IDs on reconnect and when Windows changes default pairs.
                        if (pair == null || now >= nextScan) {
                            DevicePair found = sound.Detect();
                            nextScan = now + 3000;
                            if (!SamePair(pair, found)) {
                                sound.Stop();
                                pair = found;
                                holdUntil = 0;
                            }
                        }
                        var selected = pair;
                        bool? active = selected == null ? (bool?)null :
                            current==Mode.Always ? true : sound.MicBusy(selected);
                        if (active == null) {
                            holdUntil = 0;
                            sound.Stop();
                            pair = null;
                            status = T("等待可识别的 AirPods", "Waiting for one AirPods pair");
                            delay = 1200;
                        } else {
                            if (active.Value) holdUntil = now + 2000;
                            if (now < holdUntil) {
                                if (sound.Start(selected)) status = selected.Name + T(" · 正在保持输出", " · Keeping output active");
                                else { pair = null; status = T("等待耳机输出", "Waiting for output"); delay = 1200; }
                            } else {
                                sound.Stop();
                                status = selected.Name + T(" · 等待使用麦克风", " · Ready");
                            }
                        }
                    }
                    if (sound.Playing) { sound.Fill(); delay = 50; }
                } catch (Exception ex) {
                    sound.Dispose();
                    pair = null;
                    holdUntil = 0;
                    status = T("正在重试 0x","Retrying 0x") + ex.HResult.ToString("X8");
                    delay = 1200;
                }
                streaming = sound.Playing;
                if (changed.WaitOne(delay)) { nextPoll = nextScan = holdUntil = 0; }
            }
        }
    }

    protected override void ExitThreadCore() {
        timer.Stop(); tray.Visible = false;
        mode = Mode.Exit; changed.Set(); quit.Set();
        if (guard.Join(1500)) quit.Dispose();
        if (worker.Join(2000)) changed.Dispose();
        timer.Dispose(); tray.Dispose(); menu.Dispose();
        standby.Dispose(); running.Dispose(); paused.Dispose();
        base.ExitThreadCore();
    }

    [STAThread] static void Main(string[] args) {
        int request = args.Length == 0 ? 0 : Array.IndexOf(Commands, args[0]);
        if (request<0 || args.Length>1) return;
        bool first;
        using (var mutex = new Mutex(true, Key+"Owner", out first)) {
            if (!first) {
                try { using (var cmd = EventWaitHandle.OpenExisting(Key+request)) cmd.Set(); }
                catch (WaitHandleCannotBeOpenedException) { }
                return;
            }
            var commands = new EventWaitHandle[Commands.Length];
            try {
                if (request == (int)Mode.Exit) return;
                for (int n=0; n<commands.Length; ++n)
                    commands[n] = new EventWaitHandle(false, EventResetMode.AutoReset, Key+n);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var app = new AirPodsTray(commands,(Mode)request)) Application.Run(app);
            } finally {
                foreach (var handle in commands) if (handle != null) handle.Dispose();
                mutex.ReleaseMutex();
            }
        }
    }
}
