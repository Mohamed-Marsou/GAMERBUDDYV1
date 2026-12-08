using System.Diagnostics;
using System.Windows.Threading;
using GamerBuddy.Core;

namespace GamerBuddy.App;

/// <summary>Watches for games in the library and records a session while one runs.</summary>
public sealed class Engine : IDisposable
{
    private readonly Store _store;
    private readonly Func<Settings> _settings;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly Sensors _sensors = new();
    private readonly FpsMeter _fps = new();

    private AlertEngine _alerts = new();
    private ReminderClock _reminders = new();
    private Process? _process;
    private Session? _session;
    private DateTime _lastSeen, _lastSaved, _lastTick, _lastSampled;
    private double _fpsSum, _lowSum, _idle;
    private int _fpsCount, _lowCount;
    private bool _busy;

    public Game? Current { get; private set; }
    public Sample Latest { get; private set; } = new();
    public int ProcessId => _process?.Id ?? 0;
    public long? SessionId => _session?.Id;
    public TimeSpan Played => _session == null ? TimeSpan.Zero : TimeSpan.FromSeconds(Math.Max(0, (DateTime.UtcNow - _session.StartUtc).TotalSeconds - _idle));
    public Sensors Sensors => _sensors;
    public FpsMeter Fps => _fps;
    /// <summary>Set while the window is open, so live readings are shown.</summary>
    public bool Watching { get; set; }
    /// <summary>The session countdown. It only runs while a game does.</summary>
    public SessionTimer Timer { get; } = new();
    public long TimerGameId { get; set; }
    /// <summary>Alerts are still recorded but no pop-up is shown. Cleared when the next game starts.</summary>
    public bool MuteAlerts { get; set; }
    public bool RemindersPaused { get; set; }

    public event Action<Game>? Started;
    public event Action<Session>? Stopped;
    public event Action<Sample>? Updated;
    public event Action<Alert>? Raised;
    public event Action<Reminder>? Remind;
    public event Action? TimerFinished;

    private readonly IdleWatch _watch = new();
    private DateTime _lastIdleRead;
    private Dictionary<int, TimeSpan> _cpuTimes = [];
    private DateTime _cpuTimesAt;

    public Engine(Store store, Func<Settings> settings)
    {
        _store = store;
        _settings = settings;
        _timer.Tick += async (_, _) => await Tick();
    }

    public void Start()
    {
        try { _store.PruneSamples(DateTime.UtcNow.AddDays(-90)); } catch (Exception e) { App.Log(e); }
        _timer.Start();
        // A game may already be running: look now rather than at the first tick.
        _ = Tick();
    }

    /// <summary>The running process of a game, or null when it is not running.</summary>
    public Process? RunningProcess(Game game) => game.Id == Current?.Id && _process != null ? _process : FindRunning([game])?.Process;

    private async Task Tick()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var now = DateTime.UtcNow;
            var dt = _lastTick == default ? 1 : Math.Min(5, (now - _lastTick).TotalSeconds);
            // A long gap means the PC slept. The session ends when it went to sleep.
            if (_lastTick != default && Away.Slept(_lastTick, now) && Current != null)
            {
                _lastSeen = _lastTick;
                End();
            }
            _lastTick = now;

            if (Current == null)
            {
                var games = _store.Games();
                var found = await Task.Run(() => FindRunning(games));
                if (found is { } f) Begin(f.Game, f.Process);
            }
            if (Current != null && !Alive()) { End(); return; }

            if (Current != null)
            {
                var idleSeconds = Away.IdleSeconds(Native.IdleTime(), dt, Latest.GpuLoad);
                _idle += idleSeconds;
                if (Timer.Tick(dt - idleSeconds, true)) TimerFinished?.Invoke();
            }

            if (Current != null || Watching)
            {
                var countFps = Current == null || _settings().ProfileFor(Current.Id).CountFps;
                var (fps, low) = countFps ? _fps.Read() : (null, null);
                Latest = await Task.Run(() => _sensors.Read(fps, low));
                if (Current != null) Record(Latest);
                Updated?.Invoke(Latest);
            }
            // Quiet-time watching also runs while the window is open: the player may have left it that way.
            if (Current == null && _settings().IdleWatch) await IdleTick(now);
            else if (Current == null && !Watching && _sensors.IsOpen) _sensors.Close();

            // Eco: while a game runs, read every 2 seconds instead of every second.
            var eco = Current != null && _settings().EcoMode;
            _timer.Interval = TimeSpan.FromSeconds(Current != null || Watching ? eco ? 2 : 1 : 3);
        }
        catch (Exception e) { App.Log(e); }
        finally { _busy = false; }
    }

    /// <summary>
    /// Every 30 seconds while no game runs: read the main temperatures and speeds, remember them, and look for a program that
    /// wastes the PC while the player is away. Costs very little, and can be switched off in Settings.
    /// </summary>
    private async Task IdleTick(DateTime now)
    {
        if (now - _lastIdleRead < TimeSpan.FromSeconds(30)) return;
        _lastIdleRead = now;
        var (sample, procs) = await Task.Run(() =>
        {
            var s = _sensors.Read();
            return (s, ProcessUse(now));
        });
        _store.AddIdleSample(sample);
        var away = Native.IdleTime() >= TimeSpan.FromMinutes(5);
        var ignored = _settings().IgnoredPrograms.ToHashSet(StringComparer.OrdinalIgnoreCase);
        ignored.Add("GamerBuddy");
        foreach (var s in _watch.Feed(procs, sample.GpuLoad, sample.CpuTemp, away, Current != null, ignored, now))
            _store.AddFinding(now, s.Kind, s.Title, s.Detail, s.Process);
    }

    /// <summary>Processor share and memory per program since the last look.</summary>
    private List<ProcUse> ProcessUse(DateTime now)
    {
        var result = new List<ProcUse>();
        var times = new Dictionary<int, TimeSpan>();
        var wall = (now - _cpuTimesAt).TotalSeconds;
        var cores = Environment.ProcessorCount;
        var byName = new Dictionary<string, (double Cpu, double Mem)>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id is 0 or 4) continue;
                var cpu = p.TotalProcessorTime;
                times[p.Id] = cpu;
                var pct = _cpuTimes.TryGetValue(p.Id, out var before) && wall > 1 ? (cpu - before).TotalSeconds / wall / cores * 100 : 0;
                var cur = byName.GetValueOrDefault(p.ProcessName);
                byName[p.ProcessName] = (cur.Cpu + pct, cur.Mem + p.WorkingSet64 / 1048576.0);
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
            finally { p.Dispose(); }
        }
        _cpuTimes = times;
        _cpuTimesAt = now;
        foreach (var (name, v) in byName) result.Add(new ProcUse(name, v.Cpu, v.Mem));
        return result;
    }

    private static (Game Game, Process Process)? FindRunning(List<Game> games)
    {
        foreach (var game in games)
        {
            var named = game.ProcessName.Length > 0;
            var name = named ? game.ProcessName : Path.GetFileNameWithoutExtension(game.ExePath);
            foreach (var p in Process.GetProcessesByName(name))
            {
                // A launcher on its own is not the game; the program behind it is looked for below.
                if (named || !Launchers.IsLauncherExe(game.ExePath) && string.Equals(Native.ProcessPath(p.Id), game.ExePath, StringComparison.OrdinalIgnoreCase)) return (game, p);
                p.Dispose();
            }
        }
        // Second look, by folder: the game behind a launcher, or a Steam game that runs as a different file.
        var behind = games.Where(g => g.ProcessName.Length == 0 && (Launchers.IsLauncherExe(g.ExePath) || g.ExePath.Contains(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase))).ToList();
        if (behind.Count == 0) return null;
        (Game, Process)? found = null;
        foreach (var p in Process.GetProcesses())
        {
            if (found == null)
            {
                var path = Native.ProcessPath(p.Id);
                if (path.Length > 0 && behind.FirstOrDefault(g => Launchers.IsLauncherExe(g.ExePath)
                        ? Launchers.BehindLauncher(g.ExePath, path)
                        // Only a program with a window counts, so a background helper is not mistaken for the game.
                        : Launchers.SameSteamGame(g.ExePath, path) && p.MainWindowHandle != IntPtr.Zero) is { } game) { found = (game, p); continue; }
            }
            p.Dispose();
        }
        return found;
    }

    private bool Alive()
    {
        try
        {
            if (_process != null && !_process.HasExited) { _lastSeen = DateTime.UtcNow; return true; }
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        // A game may restart itself; wait before closing the session.
        if (FindRunning([Current!]) is { } again)
        {
            _process = again.Process;
            _fps.Start(_process.Id);
            _lastSeen = DateTime.UtcNow;
            return true;
        }
        _process = null;
        return DateTime.UtcNow - _lastSeen < TimeSpan.FromSeconds(15);
    }

    private void Begin(Game game, Process process)
    {
        Current = game;
        _process = process;
        var now = DateTime.UtcNow;
        var start = now;
        try { start = process.StartTime.ToUniversalTime(); } catch (Exception e) { App.Log(e); }
        _lastSeen = _lastSaved = now;
        _lastSampled = default;
        _idle = 0;
        MuteAlerts = false;
        // If Gamer Buddy was restarted while this game kept running, carry on with the same session.
        _session = _store.Sessions(game.Id).FirstOrDefault(s => Math.Abs((s.StartUtc - start).TotalSeconds) < 2)
            ?? new Session(_store.StartSession(game.Id, start), game.Id, start, now, null, null, null, null, null);
        _idle = _session.IdleSeconds;
        _alerts = new AlertEngine();
        _reminders = new ReminderClock();
        _reminders.Due(now - start, _settings().Reminders); // do not fire reminders that were due before we saw the game
        _fpsSum = _lowSum = 0;
        _fpsCount = _lowCount = 0;
        _fps.Start(process.Id);
        if (TimerGameId != game.Id && !Timer.Armed) { Timer.Set(_settings().ProfileFor(game.Id).TimerMinutes); TimerGameId = game.Id; }
        Started?.Invoke(game);
    }

    /// <summary>Lets go of the running session without saving it: its game or its history was just deleted.</summary>
    public void Forget()
    {
        if (Current == null) return;
        Current = null;
        _session = null;
        _process = null;
        _fps.Stop();
        Stopped?.Invoke(new Session(0, 0, DateTime.UtcNow, DateTime.UtcNow, null, null, null, null, null));
    }

    /// <summary>Adds a marker to the running session.</summary>
    public bool Mark(string note)
    {
        if (_session == null) return false;
        _store.AddMarker(_session.Id, DateTime.UtcNow, note);
        return true;
    }

    private void Record(Sample s)
    {
        var settings = _settings();
        if (s.Fps is { } f) { _fpsSum += f; _fpsCount++; }
        if (s.FpsLow is { } l) { _lowSum += l; _lowCount++; }
        static double? Max(double? a, double? b) => a is { } x ? b is { } y ? Math.Max(x, y) : x : b;
        _session = _session! with
        {
            EndUtc = _lastSeen,
            AvgFps = _fpsCount > 0 ? _fpsSum / _fpsCount : null,
            LowFps = _lowCount > 0 ? _lowSum / _lowCount : null,
            MaxGpu = Max(_session.MaxGpu, s.GpuTemp),
            MaxCpu = Max(_session.MaxCpu, s.CpuTemp),
            MaxRam = Max(_session.MaxRam, s.RamUsed),
            IdleSeconds = _idle,
        };
        // One saved reading every 5 seconds, whatever the read speed.
        if (s.TimeUtc - _lastSampled >= TimeSpan.FromSeconds(4.5)) { _store.AddSample(_session.Id, s); _lastSampled = s.TimeUtc; }
        if ((DateTime.UtcNow - _lastSaved).TotalSeconds >= 15) { _store.UpdateSession(_session); _lastSaved = DateTime.UtcNow; }

        var profile = settings.ProfileFor(Current!.Id);
        if (!profile.Alerts) _alerts = new AlertEngine();
        else foreach (var r in _alerts.Feed(s, settings.Limits, settings.AlertAfterSeconds, Current.Id))
        {
            if (r.Alert.Id == 0)
            {
                var open = _store.OpenAlerts().FirstOrDefault(a => a.Part == r.Alert.Part);
                if (open != null) _store.SetAlertState(open.Id, AlertState.Passed); // replaced by the newer one
                _store.Save(r.Alert);
            }
            else _store.UpdateReading(r.Alert);
            if (r.Notify && !MuteAlerts) Raised?.Invoke(r.Alert);
        }
        // Always advance the clock, so turning reminders on later does not fire old ones.
        foreach (var reminder in _reminders.Due(Played, settings.Reminders.Where(x => !x.Once)))
            if (profile.Reminders && !RemindersPaused) Remind?.Invoke(reminder);
    }

    private void End()
    {
        var samples = _store.Samples(_session!.Id);
        var limits = _settings().Limits;
        var stats = SessionStats.From(samples, limits.TryGetValue(Part.Gpu, out var g) ? g.Warn : 83, limits.TryGetValue(Part.Cpu, out var c) ? c.Warn : 80);
        var session = _session! with
        {
            EndUtc = _lastSeen, IdleSeconds = _idle,
            AvgGpu = stats.AvgGpu, P95Gpu = stats.P95Gpu, AvgCpu = stats.AvgCpu, P95Cpu = stats.P95Cpu, ThrottleSeconds = stats.ThrottleSeconds,
        };
        _store.UpdateSession(session);
        foreach (var alert in _store.OpenAlerts())
        {
            var max = samples.Count == 0 ? null : samples.Max(x => x.Value(alert.Part));
            if (limits.TryGetValue(alert.Part, out var limit) && AlertEngine.Passed(alert, session.StartUtc, session.Duration, max, limit))
                _store.SetAlertState(alert.Id, AlertState.Passed);
        }
        Current = null;
        _session = null;
        _process = null;
        _fps.Stop();
        if (!Watching) _sensors.Close();
        Stopped?.Invoke(session);
    }

    public void Dispose()
    {
        _timer.Stop();
        if (_session != null) _store.UpdateSession(_session with { EndUtc = _lastSeen, IdleSeconds = _idle });
        _fps.Dispose();
        _sensors.Dispose();
    }
}
