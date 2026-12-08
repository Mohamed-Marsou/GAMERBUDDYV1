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
    private static readonly string? CustomData = Environment.GetEnvironmentVariable("GAMERBUDDY_DATA") is { Length: > 0 } custom ? Path.GetFullPath(custom) : null;
    public static string DataFolder { get; } = CustomData ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GamerBuddy");
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    public const string Version = "0.1.0";

    public Store Store { get; private set; } = null!;
    public Settings Settings { get; private set; } = null!;
    public Engine Engine { get; private set; } = null!;
    public bool OverlayHidden { get; private set; }
    /// <summary>True once Quit was chosen, so closing windows really closes them.</summary>
    public bool Quitting { get; private set; }
    /// <summary>Shortcuts that Windows refused because another program owns the keys.</summary>
    public HashSet<string> HotkeyFailed { get; } = [];

    /// <summary>The Volt core for male profiles, the Nova core for female ones.</summary>
    public static MascotGender MascotGender => Current is App { Settings: { } s } ? MascotArt.GenderFor(s.Profile.Gender) : MascotGender.Male;

    private MainWindow? _window;
    private OverlayWindow? _overlay;
    private Forms.NotifyIcon? _tray;
    private HwndSource? _hotkeys;
    private readonly Dictionary<int, string> _hotkeyIds = [];
    private bool _capturing;
    private DateTime _cheerUntil;
    private MascotMood _trayMood = (MascotMood)(-1);
    private MascotGender _trayGender = (MascotGender)(-1);

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--export-mascot") return MascotIcons.Export(args[1]);
        if (args.Contains("--setup-tasks")) return SetupTasks(args.Contains("--startup"));
        if (args.Contains("--remove-tasks")) return RemoveTasks();
        if (HandOver(args)) return 0;
        // An elevated app must not let another program steer its web view through these.
        if (FpsMeter.Elevated)
            foreach (var name in new[] { "WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS", "WEBVIEW2_BROWSER_EXECUTABLE_FOLDER", "WEBVIEW2_USER_DATA_FOLDER" })
                Environment.SetEnvironmentVariable(name, null);

        // A test copy with its own data folder can run beside the real one.
        var suffix = CustomData == null ? "" : "-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(CustomData.ToLowerInvariant())))[..8];
        using var one = new Mutex(true, @"Local\GamerBuddy" + suffix, out var first);
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GamerBuddyShow" + suffix);
        if (!first) { show.Set(); return 0; }

        var app = new App();
        app.DispatcherUnhandledException += (_, e) => { Log(e.Exception); e.Handled = true; };
        var wait = ThreadPool.RegisterWaitForSingleObject(show, (_, _) => app.Dispatcher.BeginInvoke(() => app.ShowMain()), null, -1, false);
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

    private void Boot(bool toTray)
    {
        Directory.CreateDirectory(DataFolder);
        Backup.ApplyPending(DataFolder);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Resources.MergedDictionaries.Add((ResourceDictionary)LoadComponent(new Uri("/GamerBuddy;component/theme.xaml", UriKind.Relative)));
        Store = new Store(DataFolder);
        Settings = Store.LoadSettings();
        if (Settings.Limits.Count == 0) Settings.Limits = SafeLimits.For(Sensors.CpuName, "NVIDIA");
        Directory.CreateDirectory(ProfileFolder);
        // The first v0.1 build drew a dark box behind the in-game numbers. Clear it once; the slider can bring it back.
        if (Store.Get("overlay-clear") == null)
        {
            Settings.Overlay.Back = 0;
            foreach (var look in Settings.Games.Values.Select(g => g.Overlay).OfType<OverlaySettings>()) look.Back = 0;
            Store.SaveSettings(Settings);
            Store.Put("overlay-clear", "yes");
        }

        Engine = new Engine(Store, () => Settings);
        Engine.Started += OnStarted;
        Engine.Stopped += OnStopped;
        Engine.Updated += OnUpdated;
        Engine.Raised += OnAlert;
        Engine.Remind += OnReminder;
        Engine.TimerFinished += OnTimerFinished;
        Engine.Start();
        // A test copy never touches the real start-up entry.
        if (CustomData == null) SetAutostart(Settings.StartWithWindows);
        BuildTray();
        RegisterHotkeys();
        SystemEvents.UserPreferenceChanged += (_, _) => Dispatcher.BeginInvoke(() => Push("changed"));

        var watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        watch.Tick += (_, _) => { ShowAlertAfterLeavingGame(); NudgeBudget(); UpdateTray(); CheckUpdatesDaily(); };
        watch.Start();

        if (!toTray || Settings.Profile.FirstName.Length == 0) ShowMain();
        _ = RefreshArtAsync();
    }

    public static string ProfileFolder => Path.Combine(DataFolder, "profile");

    public bool DarkTheme => Settings.Theme == AppTheme.Dark || (Settings.Theme == AppTheme.System && !WindowsPrefersLight());

    private static bool WindowsPrefersLight() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0) is 1;

    /// <summary>False when the player turned motion off or Windows asks for less of it.</summary>
    public bool CanAnimate => !Settings.ReduceMotion && SystemParameters.ClientAreaAnimation;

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

    private void BuildTray()
    {
        _tray = new Forms.NotifyIcon { Text = "Gamer Buddy", Visible = true };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open Gamer Buddy", null, (_, _) => ShowMain());
        menu.Items.Add("Show or hide stats", null, (_, _) => ToggleOverlay());
        menu.Items.Add("Pause reminders", null, (_, _) => RunShortcut("r"));
        menu.Items.Add("Quiet for 1 hour", null, (_, _) => { Settings.QuietUntilUtc = Quiet ? null : DateTime.UtcNow.AddHours(1); Save(); UpdateTray(); });
        menu.Items.Add("Quit", null, (_, _) => Quit());
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => ShowMain();
        UpdateTray();
    }

    /// <summary>The tray icon follows the profile and the mood.</summary>
    public void UpdateTray()
    {
        if (_tray == null) return;
        var (g, m) = (MascotGender, Mood);
        var text = Engine.Current is { } game ? "Gamer Buddy · playing " + game.Name : "Gamer Buddy";
        _tray.Text = text.Length > 120 ? text[..120] : text;
        if (g == _trayGender && m == _trayMood) return;
        (_trayGender, _trayMood) = (g, m);
        var old = _tray.Icon;
        _tray.Icon = MascotIcons.TrayIcon(g, m);
        old?.Dispose();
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

    /// <summary>While the player records new keys, global shortcuts are let go so the page can see them.</summary>
    public void SetCapturing(bool on)
    {
        _capturing = on;
        ApplyHotkeys();
    }

    /// <summary>Registers every shortcut that is on. Call again after the player turns one off or changes its keys.</summary>
    public void ApplyHotkeys()
    {
        if (_hotkeys == null) return;
        foreach (var id in _hotkeyIds.Keys) Native.UnregisterHotKey(_hotkeys.Handle, id);
        _hotkeyIds.Clear();
        HotkeyFailed.Clear();
        if (_capturing) return;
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
                if (_window is { IsVisible: true, IsActive: true }) _window.Close(); else ShowMain();
                break;
        }
        UpdateTray();
    }

    private void Note(string title, string message, MascotMood mood) => Toast(title, message, mood, 4);

    // ---------- windows ----------
    public void ShowMain(string? route = null)
    {
        if (_window == null)
        {
            _window = new MainWindow(this, route);
            _window.Closed += (_, _) =>
            {
                _window = null;
                _capturing = false;
                Engine.Watching = false;
                ApplyHotkeys();
            };
            Engine.Watching = true;
        }
        else if (route != null) _window.Push("go", new { route });
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    /// <summary>Tells the open window something happened. Does nothing when there is no window.</summary>
    public void Push(string name, object? data = null) => _window?.Push(name, data);

    public void Quit()
    {
        Quitting = true;
        ToastWindow.CloseAll();
        _overlay?.Close();
        _window?.Close();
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
        // The helper waits for this copy to close, so the new one does not find it still running.
        var shell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        var command = $"Wait-Process -Id {Environment.ProcessId} -ErrorAction SilentlyContinue; Start-Process -FilePath '{exe.Replace("'", "''")}'";
        Process.Start(new ProcessStartInfo(shell, $"-NoProfile -WindowStyle Hidden -Command \"{command}\"") { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden });
        Quit();
    }

    // ---------- engine events ----------
    private void OnStarted(Game game)
    {
        OverlayHidden = !Settings.ProfileFor(game.Id).ShowOverlay || !Settings.OverlayFor(game.Id).AutoShow;
        var birthday = Settings.Profile.IsBirthday(DateOnly.FromDateTime(DateTime.Today)) ? " Happy birthday!" : "";
        var title = Engine.Played > TimeSpan.FromMinutes(1) ? $"You're playing {game.Name}" : $"{game.Name} detected";
        Toast(title, $"Tracking started. Have fun, {Settings.Profile.DisplayName}.{birthday}", MascotMood.Cheering, 6);
        Push("changed");
        UpdateTray();
    }

    private void OnStopped(Session session)
    {
        _overlay?.Close();
        _overlay = null;
        ToastWindow.CloseAll();
        Push("changed");
        ShowAlertAfterLeavingGame();
        UpdateTray();
    }

    private void OnUpdated(Sample sample)
    {
        if (Engine.Current is { } game && !OverlayHidden)
        {
            if (_overlay == null) { _overlay = new OverlayWindow(); _overlay.Show(); }
            _overlay.Render(Settings, Settings.OverlayFor(game.Id), Engine.Played, sample);
        }
        else if (_overlay != null) { _overlay.Close(); _overlay = null; }
        _window?.Live(sample);
    }

    private void OnReminder(Reminder r)
    {
        if (Quiet) return;
        Store.AddRest(DateTime.UtcNow, false);
        ShowReminder(r);
    }

    private void ShowReminder(Reminder r) =>
        Toast(r.Name, $"{Settings.Profile.DisplayName}, {r.Message}.", MascotMood.Watching, 60,
            ("Done", () => Store.AddRest(DateTime.UtcNow, true)),
            ("In 10 min", () =>
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
                t.Tick += (_, _) => { t.Stop(); ShowReminder(r); };
                t.Start();
            }));

    /// <summary>Shows what a break pop-up looks like.</summary>
    public void PreviewReminder() =>
        Toast("Drink water", $"{Settings.Profile.DisplayName}, water time. (This is a preview.)", MascotMood.Watching, 8, ("Done", () => { }), ("In 10 min", () => { }));

    public double MinutesPlayedToday()
    {
        var today = DateTime.Today;
        var done = Store.Sessions().Where(s => s.Id != Engine.SessionId && s.StartUtc.ToLocalTime() >= today && !Insights.Imported(s)).Sum(s => s.Duration.TotalMinutes);
        return done + Engine.Played.TotalMinutes;
    }

    private DateTime _budgetChecked;

    /// <summary>One gentle word a day when the play time the player aimed for is reached.</summary>
    private void NudgeBudget()
    {
        if (Engine.Current == null || Settings.DailyBudgetMinutes <= 0 || Quiet || DateTime.UtcNow - _budgetChecked < TimeSpan.FromSeconds(30)) return;
        _budgetChecked = DateTime.UtcNow;
        var today = DateTime.Today.ToString("yyyy-MM-dd");
        if (Settings.BudgetNudgedOn == today || MinutesPlayedToday() < Settings.DailyBudgetMinutes) return;
        Settings.BudgetNudgedOn = today;
        Save();
        Toast("That is your goal for today", $"You reached {Text.Short(TimeSpan.FromMinutes(Settings.DailyBudgetMinutes))} of play, {Settings.Profile.DisplayName}.", MascotMood.Cheering, 20, ("OK", () => { }));
    }

    private void OnTimerFinished()
    {
        _cheerUntil = DateTime.UtcNow.AddSeconds(30);
        var game = Engine.Current;
        if (game == null || Settings.ProfileFor(game.Id).TimerSound) SystemSounds.Asterisk.Play();
        var length = Engine.Timer.TotalSeconds >= 3600 ? $"{Engine.Timer.TotalSeconds / 3600.0:0.#} hour" : $"{Engine.Timer.TotalSeconds / 60} minute";
        Toast($"Time's up, {Settings.Profile.DisplayName}", $"Your {length} timer{(game != null ? " for " + game.Name : "")} is done.", MascotMood.Cheering, 0,
            ("Done", () => Engine.Timer.Reset()), ("+ 10 min", () => Engine.Timer.AddMinutes(10)));
        Push("changed");
        UpdateTray();
    }

    // ---------- the stats over the game ----------
    public void RefreshOverlay()
    {
        if (Engine.Current is { } game) _overlay?.Render(Settings, Settings.OverlayFor(game.Id), Engine.Played, Engine.Latest);
    }

    private void ToggleOverlay()
    {
        OverlayHidden = !OverlayHidden;
        if (OverlayHidden) { _overlay?.Close(); _overlay = null; }
    }

    public void Toast(string title, string message, MascotMood mood, int seconds, params (string Text, Action Click)[] actions) =>
        new ToastWindow(this, title, message, mood, actions.Length > 0 ? actions : [("OK", () => { })], seconds).Show();

    private void OnAlert(Alert alert)
    {
        var critical = alert.Level == Level.Critical;
        if (Quiet && !critical) return;
        if (Settings.ProfileFor(alert.GameId).AlertSound && Settings.AlertSound) SystemSounds.Exclamation.Play();
        var unit = SafeLimits.Unit(alert.Part);
        Toast($"{SafeLimits.Name(alert.Part)} at {alert.Peak:0} {unit}",
            $"Over your {alert.Limit:0} {unit} limit. Try capping FPS, or check fans and airflow.",
            MascotMood.Worried, 0, ("OK", () => { }), ("Mute this session", () => Engine.MuteAlerts = true));
        Push("changed");
        UpdateTray();
    }

    /// <summary>When the player leaves the game, open the app on the health page and show the alert there.</summary>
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
        ShowMain("health");
        Toast($"{SafeLimits.Name(unseen.Part)} reached {unseen.Peak:0} {SafeLimits.Unit(unseen.Part)}", "It happened while you were playing. The health page has the details.", MascotMood.Worried, 15, ("OK", () => { }));
    }

    /// <summary>Brings a running game forward. False when it is not running, so it can be started.</summary>
    public bool Resume(Game game)
    {
        if (Engine.RunningProcess(game) is not { } running) return false;
        try
        {
            running.Refresh();
            if (running.MainWindowHandle != IntPtr.Zero) Native.BringForward(running.MainWindowHandle);
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { Log(e); }
        return true;
    }

    /// <summary>Starts a game. Returns a plain sentence when it could not.</summary>
    public string? Launch(Game game)
    {
        var steam = game.ExePath.Contains(@"\steamapps\", StringComparison.OrdinalIgnoreCase) && game.Details?.SteamAppId is { Length: > 0 } id && id.All(char.IsAsciiDigit) ? game.Details.SteamAppId : null;
        if (!File.Exists(game.ExePath)) return "The game file is no longer there. Open the game page, then the three dots, to point to the new place.";
        try
        {
            ProcessStartInfo start;
            // When this app has administrator rights, ask Explorer to start the game (or Steam) so it does not get them.
            if (FpsMeter.Elevated) start = ViaExplorer(steam != null ? "steam://rungameid/" + steam : game.ExePath);
            else if (steam != null) start = new ProcessStartInfo("steam://rungameid/" + steam) { UseShellExecute = true };
            else start = new ProcessStartInfo(game.ExePath) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(game.ExePath) };
            Process.Start(start);
            return null;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Log(e);
            return "Windows could not start this game.";
        }
    }

    public static void Open(string target)
    {
        try { Process.Start(FpsMeter.Elevated ? ViaExplorer(target) : new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception e) { Log(e); }
    }

    public void Save()
    {
        Store.SaveSettings(Settings);
        RefreshOverlay();
    }

    private static ProcessStartInfo ViaExplorer(string target) =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"\"{target}\"");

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
}
