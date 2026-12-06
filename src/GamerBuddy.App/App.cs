using System.Diagnostics;
using System.Media;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using GamerBuddy.Core;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace GamerBuddy.App;

public sealed partial class App : Application
{
    public static string DataFolder { get; private set; } = Environment.GetEnvironmentVariable("GAMERBUDDY_DATA") is { Length: > 0 } custom
        ? custom
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GamerBuddy");
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };
    /// <summary>The address of the small file that says which version is newest. Empty until the download site exists.</summary>
    public const string UpdateFeed = "";

    public Store Store { get; private set; } = null!;
    public Settings Settings { get; private set; } = null!;
    public Engine Engine { get; private set; } = null!;
    public bool OverlayHidden { get; private set; }
    /// <summary>True once Quit was chosen, so closing windows really closes them.</summary>
    public bool Quitting { get; private set; }
    /// <summary>Shortcuts that Windows refused because another program owns the keys.</summary>
    public HashSet<string> HotkeyFailed { get; } = [];

    /// <summary>A girl buddy for female profiles, a boy buddy for male ones.</summary>
    public static MascotGender MascotGender => Current is App { Settings: { } s } ? MascotArt.GenderFor(s.Profile.Gender) : MascotGender.Female;

    private MainWindow? _window;
    private OverlayWindow? _overlay;
    private PreviewWindow? _preview;
    private long? _previewGame;
    private string _previewName = "";
    private Forms.NotifyIcon? _tray;
    private HwndSource? _hotkeys;
    private readonly Dictionary<int, string> _hotkeyIds = [];
    private string _updateUrl = "";
    private DateTime _cheerUntil;
    private MascotMood _trayMood = (MascotMood)(-1);
    private MascotGender _trayGender = (MascotGender)(-1);

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--export-mascot") return MascotIcons.Export(args[1]);
        if (args.Length == 2 && args[0] == "--shots") return RunShots(args[1]);
        if (args.Contains("--install-autostart")) { SetAutostart(true); return 0; }
        if (args.Contains("--uninstall-autostart")) { SetAutostart(false); return 0; }

        using var one = new Mutex(true, @"Local\GamerBuddy", out var first);
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GamerBuddyShow");
        if (!first) { show.Set(); return 0; }

        var app = new App();
        app.DispatcherUnhandledException += (_, e) => { Log(e.Exception); e.Handled = true; };
        var wait = ThreadPool.RegisterWaitForSingleObject(show, (_, _) => app.Dispatcher.BeginInvoke(app.ShowMain), null, -1, false);
        app.Startup += (_, _) => app.Boot(args.Contains("--tray"));
        var code = app.Run();
        wait.Unregister(null);
        return code;
    }

    /// <summary>Errors only; no personal data.</summary>
    public static void Log(Exception e)
    {
        try
        {
            Directory.CreateDirectory(DataFolder);
            var file = Path.Combine(DataFolder, "errors.log");
            if (File.Exists(file) && new FileInfo(file).Length > 500_000) File.Delete(file);
            File.AppendAllText(file, $"{DateTime.UtcNow:O} {e.GetType().Name}: {e.Message}{Environment.NewLine}");
        }
        catch (IOException) { }
    }

    public void Prepare(string folder)
    {
        DataFolder = folder;
        Directory.CreateDirectory(folder);
        Backup.ApplyPending(folder);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Resources.MergedDictionaries.Add((ResourceDictionary)LoadComponent(new Uri("/GamerBuddy;component/theme.xaml", UriKind.Relative)));
        Store = new Store(folder);
        Settings = Store.LoadSettings();
        if (Settings.Limits.Count == 0) Settings.Limits = SafeLimits.For(Sensors.CpuName, "NVIDIA");
        Theme.Motion = !Settings.ReduceMotion;
        Theme.Apply(Settings.Theme);
        Engine = new Engine(Store, () => Settings);
    }

    private void Boot(bool toTray)
    {
        Prepare(DataFolder);
        Engine.Started += OnStarted;
        Engine.Stopped += OnStopped;
        Engine.Updated += OnUpdated;
        Engine.Raised += OnAlert;
        Engine.Remind += OnReminder;
        Engine.TimerFinished += OnTimerFinished;
        Engine.Start();
        SetAutostart(Settings.StartWithWindows);
        BuildTray();
        RegisterHotkeys();
        SystemEvents.UserPreferenceChanged += (_, _) => Dispatcher.BeginInvoke(() => { Theme.Apply(Settings.Theme); _window?.Refresh(); });

        var watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        watch.Tick += (_, _) => { ShowAlertAfterLeavingGame(); UpdateTray(); };
        watch.Start();

        if (!toTray || Settings.Profile.FirstName.Length == 0) ShowMain();
        _ = CheckUpdates(force: false);
    }

    // ---------- mood, tray ----------
    /// <summary>How the buddy feels right now: worried by an open alert, cheering after a finished timer, asleep when quiet.</summary>
    public MascotMood Mood
    {
        get
        {
            if (Store.OpenAlerts().Count > 0) return MascotMood.Worried;
            if (DateTime.UtcNow < _cheerUntil) return MascotMood.Cheering;
            if (Quiet || Engine.MuteAlerts) return MascotMood.Sleeping;
            return MascotMood.Watching;
        }
    }

    public bool Quiet => Settings.QuietUntilUtc is { } until && until > DateTime.UtcNow;

    public void SetQuiet(bool on)
    {
        Settings.QuietUntilUtc = on ? DateTime.UtcNow.AddHours(1) : null;
        Save();
        UpdateTray();
    }

    private void BuildTray()
    {
        _tray = new Forms.NotifyIcon { Text = "Gamer Buddy", Visible = true };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open Gamer Buddy", null, (_, _) => ShowMain());
        menu.Items.Add("Show or hide stats", null, (_, _) => ToggleOverlay());
        menu.Items.Add("Pause reminders", null, (_, _) => RunShortcut("r"));
        menu.Items.Add("Quiet for 1 hour", null, (_, _) => { SetQuiet(!Quiet); _window?.Refresh(); });
        menu.Items.Add("Quit", null, (_, _) => Quit());
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => ShowMain();
        _tray.BalloonTipClicked += (_, _) => { if (_updateUrl.Length > 0) Open(_updateUrl); else ShowMain(); };
        UpdateTray();
    }

    /// <summary>The tray icon follows the profile (girl or boy) and the mood.</summary>
    public void UpdateTray()
    {
        if (_tray == null) return;
        var (g, m) = (MascotGender, Mood);
        if (g == _trayGender && m == _trayMood) return;
        (_trayGender, _trayMood) = (g, m);
        var old = _tray.Icon;
        _tray.Icon = MascotIcons.TrayIcon(g, m);
        old?.Dispose();
        _tray.Text = Engine.Current is { } game ? "Gamer Buddy · playing " + game.Name : "Gamer Buddy";
    }

    // ---------- shortcuts ----------
    private void RegisterHotkeys()
    {
        _hotkeys = new HwndSource(new HwndSourceParameters("GamerBuddyKeys") { Width = 0, Height = 0, WindowStyle = 0 });
        _hotkeys.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
        {
            if (msg != 0x0312) return IntPtr.Zero;
            if (_hotkeyIds.TryGetValue(w.ToInt32(), out var id)) RunShortcut(id);
            handled = true;
            return IntPtr.Zero;
        });
        ApplyHotkeys();
    }

    /// <summary>Registers every shortcut that is on. Call again after the player turns one off or changes its keys.</summary>
    public void ApplyHotkeys()
    {
        if (_hotkeys == null) return;
        foreach (var id in _hotkeyIds.Keys) Native.UnregisterHotKey(_hotkeys.Handle, id);
        _hotkeyIds.Clear();
        HotkeyFailed.Clear();
        var n = 1;
        foreach (var def in Shortcuts.All.Where(d => d.Scope == ShortcutScope.Global && Shortcuts.IsOn(Settings, d)))
        {
            if (Shortcuts.Parse(Shortcuts.KeysFor(Settings, def)) is not { } k) { HotkeyFailed.Add(def.Id); continue; }
            if (Native.RegisterHotKey(_hotkeys.Handle, n, k.Modifiers | 0x4000, k.Key)) _hotkeyIds[n] = def.Id;
            else HotkeyFailed.Add(def.Id);
            n++;
        }
    }

    public void RunShortcut(string id)
    {
        switch (id)
        {
            case "h": ToggleOverlay(); break;
            case "o": ToastWindow.AcceptNewest(); break;
            case "m":
                Engine.MuteAlerts = !Engine.MuteAlerts;
                Note(Engine.MuteAlerts ? "Alerts muted" : "Alerts are back on", Engine.MuteAlerts ? "No heat pop-ups until the next game. They are still recorded." : "You will see heat pop-ups again.", Engine.MuteAlerts ? MascotMood.Sleeping : MascotMood.Watching);
                break;
            case "r":
                Engine.RemindersPaused = !Engine.RemindersPaused;
                Note(Engine.RemindersPaused ? "Reminders paused" : "Reminders are back on", "Water, walk and eye breaks.", Engine.RemindersPaused ? MascotMood.Sleeping : MascotMood.Watching);
                break;
            case "t":
                Engine.Timer.Toggle();
                if (Engine.Current != null) Engine.TimerGameId = Engine.Current.Id;
                Note(Engine.Timer.Armed ? "Timer started" : "Timer paused", $"{SessionTimer.Clock(Engine.Timer.Remaining)} left.", MascotMood.Watching);
                break;
            case "k":
                var ok = Engine.Mark("Marked with the shortcut");
                Note(ok ? "Moment marked" : "Nothing to mark", ok ? "Added to this session's report." : "Start a game first.", ok ? MascotMood.Cheering : MascotMood.Sleeping);
                break;
            case "g":
                if (_window is { IsVisible: true, IsActive: true }) _window.Hide(); else ShowMain();
                break;
        }
        _window?.Refresh();
        UpdateTray();
    }

    private void Note(string title, string message, MascotMood mood) => Toast(title, message, "Cyan", mood, 4);

    // ---------- windows ----------
    public void ShowMain()
    {
        if (_window == null)
        {
            _window = new MainWindow(this);
            _window.Closed += (_, _) => { _window = null; Engine.Watching = false; };
        }
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    public void Quit()
    {
        Quitting = true;
        ToastWindow.CloseAll();
        if (_hotkeys != null) foreach (var id in _hotkeyIds.Keys) Native.UnregisterHotKey(_hotkeys.Handle, id);
        _tray?.Dispose();
        Engine.Dispose();
        Store.Dispose();
        Shutdown();
    }

    /// <summary>Closes the app and starts it again. Used after a backup is restored.</summary>
    public void Restart()
    {
        var exe = Environment.ProcessPath!;
        Quit();
        Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
    }

    // ---------- engine events ----------
    private void OnStarted(Game game)
    {
        OverlayHidden = !Settings.ProfileFor(game.Id).ShowOverlay;
        ClosePreview();
        var birthday = Settings.Profile.IsBirthday(DateOnly.FromDateTime(DateTime.Today)) ? " Happy birthday!" : "";
        Toast($"{game.Name} detected", $"Tracking started. Have fun, {Settings.Profile.FirstName}.{birthday}", "Cyan", MascotMood.Cheering, 6);
        _window?.Refresh();
        UpdateTray();
    }

    private void OnStopped(Session session)
    {
        _overlay?.Close();
        _overlay = null;
        ToastWindow.CloseAll();
        _window?.Refresh();
        ShowAlertAfterLeavingGame();
        UpdateTray();
    }

    private void OnUpdated(Sample sample)
    {
        if (Engine.Current is { } game && !OverlayHidden)
        {
            if (_overlay == null) { _overlay = new OverlayWindow(); _overlay.Show(); }
            _overlay.Render(Settings, Settings.OverlayFor(game.Id), game.Name, Engine.Played, sample);
        }
        else if (_overlay != null) { _overlay.Close(); _overlay = null; }
        _window?.Live(sample);
    }

    private void OnReminder(Reminder r)
    {
        if (Quiet) return;
        Toast(r.Name, $"{Settings.Profile.FirstName}, {r.Message}.", "Cyan", MascotMood.Watching, 60,
            ("Done", () => { }, true), ("In 10 min", () => { var t = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) }; t.Tick += (_, _) => { t.Stop(); OnReminder(r); }; t.Start(); }, false));
    }

    /// <summary>Shows what the "time's up" pop-up looks like, without changing the timer.</summary>
    public void PreviewTimerToast() =>
        Toast($"Time's up, {Settings.Profile.DisplayName}", "This is a preview of your timer pop-up.", "Cyan", MascotMood.Cheering, 8, ("Dismiss", () => { }, true), ("+ 10 min", () => { }, false));

    private void OnTimerFinished()
    {
        _cheerUntil = DateTime.UtcNow.AddSeconds(30);
        var game = Engine.Current;
        if (game == null || Settings.ProfileFor(game.Id).TimerSound) SystemSounds.Asterisk.Play();
        var length = Engine.Timer.TotalSeconds >= 3600 ? $"{Engine.Timer.TotalSeconds / 3600.0:0.#} h" : $"{Engine.Timer.TotalSeconds / 60} min";
        Toast($"Time's up, {Settings.Profile.DisplayName}", $"Your {length} timer{(game != null ? " for " + game.Name : "")} is done.", "Cyan", MascotMood.Cheering, 0,
            ("Dismiss", () => Engine.Timer.Reset(), true), ("+ 10 min", () => Engine.Timer.AddMinutes(10), false));
        _window?.Refresh();
        UpdateTray();
    }

    // ---------- the pop-up over the game ----------
    public bool PreviewOn => _preview != null;
    /// <summary>Raised after the preview was dragged, so the editor can redraw.</summary>
    public event Action? PreviewMoved;

    /// <summary>Shows draggable stats on the desktop. gameId null means the app's own look.</summary>
    public void ShowPreview(long? gameId, string gameName)
    {
        ClosePreview();
        _previewGame = gameId;
        _previewName = gameName;
        _preview = new PreviewWindow();
        _preview.Moved += () => { Save(); PreviewMoved?.Invoke(); };
        _preview.Show();
        RefreshOverlay();
    }

    public void ClosePreview()
    {
        _preview?.Close();
        _preview = null;
    }

    public void RefreshOverlay()
    {
        _preview?.Render(Settings, _previewGame is { } id ? Settings.OverlayFor(id) : Settings.Overlay, _previewName);
        if (Engine.Current is { } game) _overlay?.Render(Settings, Settings.OverlayFor(game.Id), game.Name, Engine.Played, Engine.Latest);
    }

    /// <summary>Applies a game's "show stats" switch while it runs.</summary>
    public void SetOverlayShown(long gameId, bool shown)
    {
        if (Engine.Current?.Id != gameId) return;
        OverlayHidden = !shown;
        if (!shown) { _overlay?.Close(); _overlay = null; }
    }

    private void ToggleOverlay()
    {
        OverlayHidden = !OverlayHidden;
        if (OverlayHidden) { _overlay?.Close(); _overlay = null; }
    }

    public void Toast(string title, string message, string colorKey, MascotMood mood, int seconds, params (string Text, Action Click, bool Primary)[] actions) =>
        new ToastWindow(title, message, colorKey, mood, actions.Length > 0 ? actions : [("OK", () => { }, true)], seconds).Show();

    private void OnAlert(Alert alert)
    {
        var critical = alert.Level == Level.Critical;
        if (Quiet && !critical) return;
        if (Settings.ProfileFor(alert.GameId).AlertSound) SystemSounds.Exclamation.Play();
        var unit = SafeLimits.Unit(alert.Part);
        Toast($"{(critical ? "Critical" : "Warning")}: {SafeLimits.Name(alert.Part)} at {alert.Peak:0} {unit}",
            $"Limit is {alert.Limit:0} {unit}. Lower the graphics settings or check fans and airflow.",
            critical ? "Red" : "Amber", MascotMood.Worried, 0, ("OK", () => { }, true), ("Mute this session", () => Engine.MuteAlerts = true, false));
        _window?.Refresh();
        UpdateTray();
    }

    /// <summary>When the player leaves the game, open the app and show the alert there.</summary>
    private void ShowAlertAfterLeavingGame()
    {
        var unseen = Store.OpenAlerts().FirstOrDefault(a => !a.Seen);
        if (unseen == null) return;
        if (Engine.Current != null)
        {
            var front = Native.ForegroundProcess();
            if (front == 0 || front == Engine.ProcessId || front == Environment.ProcessId && _window?.IsActive != true) return;
            if (string.Equals(Native.ProcessPath(front), Engine.Current.ExePath, StringComparison.OrdinalIgnoreCase)) return;
        }
        Store.MarkSeen(unseen.Id);
        ToastWindow.CloseAll();
        ShowMain();
        _window!.ShowAlert(unseen);
    }

    public void Launch(Game game)
    {
        if (!File.Exists(game.ExePath)) { MessageBox.Show("The game file is no longer there:\n" + game.ExePath + "\n\nOpen the game page and choose Edit to point to the new place.", "Gamer Buddy"); return; }
        try
        {
            // When this app has administrator rights, ask Explorer to start the game so it does not get them.
            var start = FpsMeter.Elevated
                ? new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"\"{game.ExePath}\"")
                : new ProcessStartInfo(game.ExePath) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(game.ExePath) };
            Process.Start(start);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Log(e);
            MessageBox.Show("Windows could not start this game.", "Gamer Buddy");
        }
    }

    public static void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception e) { Log(e); }
    }

    public void Save()
    {
        Theme.Motion = !Settings.ReduceMotion;
        Store.SaveSettings(Settings);
        RefreshOverlay();
    }

    /// <summary>
    /// Normal start uses the Run key. With administrator rights, and only when installed under Program Files
    /// (so no other program can swap the file), a task starts it with those rights.
    /// </summary>
    public static void SetAutostart(bool on)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        var protectedFolder = Environment.ProcessPath!.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + @"\", StringComparison.OrdinalIgnoreCase);
        var hasTask = Schtasks("/query", "/tn", "GamerBuddy");
        if (!on)
        {
            key.DeleteValue("GamerBuddy", false);
            if (hasTask) Schtasks("/delete", "/tn", "GamerBuddy", "/f");
        }
        else if (FpsMeter.Elevated && protectedFolder && Schtasks("/create", "/tn", "GamerBuddy", "/sc", "onlogon", "/rl", "highest", "/f", "/tr", $"\"{Environment.ProcessPath}\" --tray"))
            key.DeleteValue("GamerBuddy", false);
        else if (!hasTask) key.SetValue("GamerBuddy", $"\"{Environment.ProcessPath}\" --tray");
    }

    private static bool Schtasks(params string[] args)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe")) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) start.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(start)!;
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            return p.WaitForExit(5000) && p.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception e) { Log(e); return false; }
    }

    public Catalog Catalog => new(Http, RawgKey, Store);

    public string RawgKey
    {
        get
        {
            if (Settings.RawgKeyProtected.Length == 0) return "";
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(Settings.RawgKeyProtected), null, DataProtectionScope.CurrentUser)); }
            catch (Exception e) when (e is CryptographicException or FormatException) { return ""; }
        }
    }

    public async Task<string> CheckUpdates(bool force)
    {
        if (!UpdateFeed.StartsWith("https://", StringComparison.Ordinal)) return "Updates will be announced on the Gamer Buddy page.";
        if (!force && (!Settings.CheckUpdates || !Updates.Due(Settings.LastUpdateCheckUtc, DateTime.UtcNow))) return "";
        try
        {
            var json = await Http.GetStringAsync(UpdateFeed);
            Settings.LastUpdateCheckUtc = DateTime.UtcNow;
            Store.SaveSettings(Settings);
            var found = Updates.Parse(json, typeof(App).Assembly.GetName().Version!);
            if (found is not { } update) return "You have the latest version.";
            _updateUrl = update.Url;
            _tray?.ShowBalloonTip(8000, "Update available", $"Version {update.Version}. Click to open the download page.", Forms.ToolTipIcon.Info);
            return $"Version {update.Version} is available.";
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { Log(e); return "Could not check. Try again later."; }
    }
}
