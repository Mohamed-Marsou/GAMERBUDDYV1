using System.Diagnostics;
using System.Globalization;
using System.Security.Principal;
using System.Text.RegularExpressions;
using GamerBuddy.Core;

namespace GamerBuddy.App;

/// <summary>Turns what is stored into what each screen shows. Every number on screen comes from here.</summary>
public sealed class Views(App app)
{
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;
    public const string AppHost = "app.gamerbuddy.example", CoverHost = "covers.gamerbuddy.example", ProfileHost = "profile.gamerbuddy.example";
    private static readonly string[] WeekDays = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

    private Store Store => app.Store;
    private Settings S => app.Settings;
    private Engine Engine => app.Engine;

    private double Warn(Part p, double fallback) => S.Limits.TryGetValue(p, out var l) ? l.Warn : fallback;
    private double GpuWarn => Warn(Part.Gpu, 83);
    private double CpuWarn => Warn(Part.Cpu, 80);

    // ---------- small helpers ----------
    /// <summary>The web address of a saved picture. Looked up by file name, so a restored backup still works.</summary>
    public string Url(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        var name = Path.GetFileName(path);
        if (File.Exists(Path.Combine(Store.CoverFolder, name))) return $"https://{CoverHost}/{Uri.EscapeDataString(name)}";
        if (File.Exists(Path.Combine(App.ProfileFolder, name))) return $"https://{ProfileHost}/{Uri.EscapeDataString(name)}";
        return "";
    }

    private static string Length(TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes:00} m" : $"{Math.Max(0, (int)t.TotalMinutes)} m";
    private static string Hours(double h) => h <= 0 ? "0 h" : h < 10 ? Length(TimeSpan.FromHours(h)) : $"{Math.Round(h):0} h";
    private static string Clock(DateTime utc) => utc.ToLocalTime().ToString("HH:mm", En);
    private static string Date(DateTime utc) => utc.ToLocalTime().ToString("d MMM", En);

    private static string When(DateTime utc)
    {
        var local = utc.ToLocalTime();
        var days = (DateTime.Today - local.Date).Days;
        return days <= 0 ? "Today " + local.ToString("HH:mm", En) : days == 1 ? "Yesterday" : days < 7 ? local.ToString("dddd", En) : local.ToString("d MMM", En);
    }

    private static string Ago(DateTime utc)
    {
        var span = DateTime.UtcNow - utc;
        var days = (DateTime.Today - utc.ToLocalTime().Date).Days;
        if (span.TotalMinutes < 60) return "Just now";
        if (days <= 0) return (int)span.TotalHours == 1 ? "1 hour ago" : $"{(int)span.TotalHours} hours ago";
        return days == 1 ? "Yesterday" : days < 7 ? $"{days} days ago" : days < 14 ? "Last week" : utc.ToLocalTime().ToString("d MMM", En);
    }

    private static string Short(string name)
    {
        var s = Regex.Replace(name, "[™®©]", "");
        s = Regex.Replace(s, @"(?i)^(tom clancy'?s |ea sports |sid meier'?s |marvel'?s )", "").Trim();
        s = s.Replace("Redemption ", "", StringComparison.OrdinalIgnoreCase).Replace("Hearts of Iron", "HOI", StringComparison.OrdinalIgnoreCase);
        return s.Length > 22 ? s[..21].TrimEnd() + "…" : s;
    }

    private static string Plain(string name) => Regex.Replace(name, "[™®©]", "");

    /// <summary>At most this many points, each the average of its stretch, so long sessions stay quick to draw.</summary>
    private static List<double> Thin(IEnumerable<double?> values, int max = 110)
    {
        var v = values.OfType<double>().ToList();
        if (v.Count <= max) return v.Select(x => Math.Round(x, 1)).ToList();
        return Enumerable.Range(0, max).Select(i =>
        {
            int from = i * v.Count / max, to = Math.Max(from + 1, (i + 1) * v.Count / max);
            return Math.Round(v.Skip(from).Take(to - from).Average(), 1);
        }).ToList();
    }

    private static List<string> TimeLabels(IReadOnlyList<Sample> samples, int count = 5)
    {
        if (samples.Count < 2) return [];
        var from = samples[0].TimeUtc.ToLocalTime();
        var to = samples[^1].TimeUtc.ToLocalTime();
        return Enumerable.Range(0, count).Select(i => (from + (to - from) * (i / (count - 1.0))).ToString("HH:mm", En)).ToList();
    }

    private bool Dark => app.DarkTheme;

    // ---------- context shared by one request ----------
    private sealed record Ctx(List<Game> Games, List<Session> All, ILookup<long, Session> ByGame);

    private Ctx Load()
    {
        var games = Store.Games();
        var all = Store.Sessions();
        return new(games, all, all.ToLookup(s => s.GameId));
    }

    private static List<Session> Real(IEnumerable<Session> sessions) => sessions.Where(s => !Insights.Imported(s)).ToList();

    private double TotalHours(Ctx c, long gameId) => c.ByGame[gameId].Sum(s => s.Duration.TotalHours) + S.ProfileFor(gameId).PastHours;

    private DateTime? LastPlayed(Ctx c, long gameId) => Real(c.ByGame[gameId]).Select(s => (DateTime?)s.EndUtc).FirstOrDefault();

    /// <summary>Favourites always come first, then the most recently played.</summary>
    private List<Game> Sorted(Ctx c) => c.Games.OrderByDescending(g => g.Favorite).ThenByDescending(g => LastPlayed(c, g.Id) ?? g.AddedUtc ?? DateTime.MinValue).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();

    private object Card(Ctx c, Game g)
    {
        var real = Real(c.ByGame[g.Id]);
        var d = g.Details;
        var last = real.FirstOrDefault();
        var withHeat = real.FirstOrDefault(s => s.MaxGpu != null || s.MaxCpu != null);
        var (word, cls) = withHeat == null ? ("", "") : Insights.Verdict(withHeat, GpuWarn, CpuWarn);
        if (word == "Ran hot") word = "Hot";
        var fps = real.Take(10).Average(s => s.AvgFps);
        var peak = real.Take(5).Max(s => s.MaxGpu);
        var hours = TotalHours(c, g.Id);
        var genre = d?.Genres.Count > 0 ? string.Join(" · ", d.Genres.Take(2)) : g.Genre.Replace(", ", " · ");
        var released = d?.Released is { Length: > 0 } r ? r : g.Released;
        var year = Regex.Match(released ?? "", @"\b(19|20)\d{2}\b").Value;
        var poster = Url(d?.Poster ?? "");
        var hero = Url(d?.Hero ?? "");
        if (poster.Length == 0 && hero.Length == 0) hero = Url(g.Cover);
        var playing = Engine.Current?.Id == g.Id;
        var isNew = !playing && last == null && g.AddedUtc is { } a && DateTime.UtcNow - a < TimeSpan.FromDays(7);
        return new
        {
            id = g.Id,
            name = Plain(g.Name),
            @short = Short(g.Name),
            fav = g.Favorite,
            launcher = g.Source.Length > 0 && g.Source != "RAWG" ? g.Source : "Added by you",
            hours = Math.Round(hours, 1),
            hoursText = Hours(hours),
            sessions = real.Count,
            playing,
            lastText = playing ? "Playing now" : last == null ? "Never played" : Ago(last.EndUtc),
            lastStamp = last == null ? 0 : new DateTimeOffset(DateTime.SpecifyKind(last.EndUtc, DateTimeKind.Utc)).ToUnixTimeSeconds(),
            fps = fps is { } f ? (int?)Math.Round(f) : null,
            peak = peak is { } p ? (int?)Math.Round(p) : null,
            heat = word,
            heatClass = cls,
            hot = cls is "hot" or "warm",
            thisWeek = real.Any(s => s.StartUtc > DateTime.UtcNow.AddDays(-7)),
            isNew,
            genre,
            developer = d?.Developer is { Length: > 0 } dv ? dv : g.Developer,
            year,
            poster,
            hero,
            logo = Url(d?.Logo ?? ""),
            hasArt = poster.Length > 0 || hero.Length > 0,
        };
    }

    // ---------- the shell around every page ----------
    public object Shell()
    {
        var c = Load();
        var gender = App.MascotGender;
        string Svg(MascotMood m) => "data:image/svg+xml;charset=utf-8," + Uri.EscapeDataString(MascotArt.ToSvg(gender, m));
        var p = S.Profile;
        var alerts = Store.OpenAlerts();
        return new
        {
            name = p.DisplayName,
            welcome = p.FirstName.Length == 0,
            theme = Dark ? "dark" : "light",
            motion = app.CanAnimate,
            eco = S.EcoMode && Engine.Current != null,
            playing = Engine.Current is { } g ? new { id = g.Id, name = Plain(g.Name), seconds = (int)Engine.Played.TotalSeconds } : null,
            buddy = new { watching = Svg(MascotMood.Watching), cheering = Svg(MascotMood.Cheering), worried = Svg(MascotMood.Worried), sleeping = Svg(MascotMood.Sleeping), male = gender == MascotGender.Male },
            avatar = Url(p.AvatarPath),
            games = Sorted(c).Select(x => new { id = x.Id, name = Plain(x.Name), fav = x.Favorite }),
            notices = alerts.Select(a => new
            {
                id = a.Id,
                title = $"{SafeLimits.Name(a.Part)} reached {a.Peak:0} {SafeLimits.Unit(a.Part)}",
                text = $"{Plain(c.Games.FirstOrDefault(x => x.Id == a.GameId)?.Name ?? "A game")}, {When(a.StartUtc)}. Limit {a.Limit:0} {SafeLimits.Unit(a.Part)}.",
            }),
            findings = Store.Findings(openOnly: true).Count,
            keys = new[] { "find", "help", "esc" }.ToDictionary(k => k, k => Shortcuts.IsOn(S, Shortcuts.Get(k)) ? Shortcuts.KeysFor(S, Shortcuts.Get(k)) : ""),
            elevated = FpsMeter.Elevated,
            version = App.Version,
        };
    }

    // ---------- temperature history ----------
    private sealed record Series(List<double> Data, List<string> Labels, List<object> Marks, double? Change, int Weeks);

    /// <summary>Weekly averages, without the empty weeks, with the logged changes marked on it.</summary>
    private Series Weekly(IEnumerable<(DateTime Local, double Value)> points, int weeks, IEnumerable<GameEvent> events)
    {
        var all = Insights.Weekly(points, weeks, DateTime.Today);
        var first = Insights.Monday(DateTime.Today).AddDays(-7 * (weeks - 1));
        var kept = all.Select((v, i) => (v, week: first.AddDays(7 * i))).Where(x => x.v != null).ToList();
        var data = kept.Select(x => x.v!.Value).ToList();
        var count = Math.Min(4, kept.Count);
        var labels = count < 2 ? kept.Select(x => x.week.ToString("d MMM", En)).ToList()
            : Enumerable.Range(0, count).Select(i => kept[(int)Math.Round(i * (kept.Count - 1) / (count - 1.0))].week.ToString("d MMM", En)).ToList();
        var marks = new List<object>();
        foreach (var e in events.OrderBy(e => e.AtUtc))
        {
            var index = kept.FindIndex(x => x.week.AddDays(7) > e.AtUtc.ToLocalTime());
            if (index > 0 && e.AtUtc.ToLocalTime() >= first) marks.Add(new { i = index, t = e.Title.Length > 18 ? e.Title[..17] + "…" : e.Title });
        }
        return new(data, labels, marks.TakeLast(3).ToList(), Insights.Change(all), weeks);
    }

    private static IEnumerable<(DateTime, double)> Temps(IEnumerable<Session> sessions, bool cpu) =>
        sessions.Select(s => (At: s.StartUtc.ToLocalTime(), V: cpu ? s.AvgCpu ?? s.MaxCpu : s.AvgGpu ?? s.MaxGpu)).Where(x => x.V != null).Select(x => (x.At, x.V!.Value));

    private static string Span(int weeks) => weeks <= 4 ? "4 weeks" : weeks <= 13 ? "3 months" : "6 months";

    // ---------- Home ----------
    public object Home()
    {
        var c = Load();
        var real = Real(c.All);
        var events = Store.Events();
        var games = Sorted(c);
        var currentId = Engine.Current?.Id ?? real.FirstOrDefault()?.GameId ?? games.FirstOrDefault()?.Id ?? 0;
        var monday = Insights.Monday(DateTime.Today);
        var days = new double[7];
        var lastWeek = 0.0;
        foreach (var s in real)
        {
            var at = s.StartUtc.ToLocalTime();
            if (at >= monday) days[((int)at.DayOfWeek + 6) % 7] += s.Duration.TotalHours;
            else if (at >= monday.AddDays(-7)) lastWeek += s.Duration.TotalHours;
        }
        var week = real.Where(s => s.StartUtc.ToLocalTime() >= monday && (s.MaxGpu != null || s.MaxCpu != null)).ToList();
        var cool = week.Count(s => Insights.Verdict(s, GpuWarn, CpuWarn).Class == "good");
        var health = Analyse(c, 12, events);
        var alerts = Store.OpenAlerts();
        var hour = DateTime.Now.Hour;
        var say = Engine.Current is { } now ? $"You're playing {Plain(now.Name)}. I'm watching your PC while you do."
            : alerts.Count > 0 ? $"Your {SafeLimits.Name(alerts[0].Part).ToLowerInvariant()} {(alerts[0].Part == Part.Memory ? "filled up" : "ran hot")} while you played. Have a look at Health."
            : week.Count == 0 ? games.Count == 0 ? "Add your first game and I will watch your PC while you play." : "Play something and I will tell you how your PC copes."
            : cool == week.Count ? week.Count == 1 ? "Nice work. Your PC stayed cool in your session this week." : $"Nice work. Your PC stayed cool in all {week.Count} sessions this week."
            : $"Your PC stayed cool in {cool} of {week.Count} sessions this week.";

        var temps12 = health.Gpu;
        var rising = health.Rising.FirstOrDefault();
        var snoozed = S.AdviceSnoozedUntilUtc > DateTime.UtcNow;
        var lastFpsSession = real.FirstOrDefault(s => s.AvgFps != null);
        var away = Store.Findings().Where(f => f.Open || f.AtUtc > DateTime.UtcNow.AddDays(-2)).Take(3)
            .Select(f => new { tag = f.Kind.ToUpperInvariant() == "PROCESSOR" ? "CPU" : f.Kind.ToUpperInvariant(), cls = f.Kind == "Sleep" ? "cyan" : "warm", text = $"{f.Title}, {When(f.AtUtc).ToLowerInvariant()}." }).ToList<object>();
        if (away.Count == 0) away.Add(S.IdleWatch ? new { tag = "OK", cls = "good", text = "Nothing odd while you were away." } : new { tag = "OFF", cls = "", text = "Idle watching is switched off." });

        return new
        {
            current = currentId,
            games = games.Select(g => Card(c, g)),
            greeting = $"{(hour < 5 ? "Good night" : hour < 12 ? "Good morning" : hour < 18 ? "Good afternoon" : "Good evening")}, {S.Profile.DisplayName}",
            say,
            mood = Engine.Current != null ? "watching" : alerts.Count > 0 || rising != null ? "worried" : cool > 0 ? "cheering" : "watching",
            rig = new
            {
                score = health.Score,
                state = health.Score >= 85 ? "Healthy" : health.Score >= 65 ? "Needs a look" : "Check it",
                lastFps = lastFpsSession?.AvgFps is { } f ? (int?)Math.Round(f) : null,
                fpsSpark = lastFpsSession == null ? [] : Thin(Store.Samples(lastFpsSession.Id).Select(x => x.Fps), 40),
            },
            week = new { days = days.Select(d => Math.Round(d, 1)), total = Math.Round(days.Sum(), 1), delta = Math.Round(days.Sum() - lastWeek, 1), today = ((int)DateTime.Today.DayOfWeek + 6) % 7 },
            attention = rising == null || snoozed ? null : new
            {
                title = $"Your {rising.Name.ToLowerInvariant()} runs {rising.Change:0} °C hotter than {Span(12)} ago",
                text = rising.Id == "cpu" ? "Same PC, more heat. Clean the cooler first. If it stays high, the thermal paste is probably due."
                    : "Same PC, more heat. Clean the dust filters and check that every fan spins.",
                data = rising.Series.Data,
                labels = rising.Series.Labels,
            },
            temps = new
            {
                gpu = new { data = temps12.Data, labels = temps12.Labels, marks = temps12.Marks, limit = GpuWarn },
                cpu = new { data = health.Cpu.Data, labels = health.Cpu.Labels, marks = health.Cpu.Marks, limit = CpuWarn },
            },
            goal = new { played = (int)app.MinutesPlayedToday(), budget = S.DailyBudgetMinutes },
            latest = real.Take(4).Select(s => Row(c, s)),
            away,
        };
    }

    private object Row(Ctx c, Session s)
    {
        var game = c.Games.FirstOrDefault(g => g.Id == s.GameId);
        var (word, cls) = Insights.Verdict(s, GpuWarn, CpuWarn);
        return new
        {
            id = s.Id,
            gameId = s.GameId,
            game = Short(game?.Name ?? "Game"),
            image = game == null ? "" : Url(game.Details?.Poster ?? "") is { Length: > 0 } p ? p : Url(game.Cover),
            when = When(s.StartUtc),
            length = Length(s.Duration),
            fps = s.AvgFps is { } f ? (int?)Math.Round(f) : null,
            peak = (s.MaxGpu ?? s.MaxCpu) is { } top ? (int?)Math.Round(top) : null,
            word,
            cls,
        };
    }

    // ---------- Library ----------
    public object Library()
    {
        var c = Load();
        var games = Sorted(c);
        return new
        {
            games = games.Select(g => Card(c, g)),
            count = games.Count,
            hours = (int)Math.Round(games.Sum(g => TotalHours(c, g.Id))),
            launchers = Launchers.Installed().Select(l => new { name = l.Name, installed = l.Installed }),
            auto = S.AutoAddGames,
            scanning = app.Scanning,
            elevated = FpsMeter.Elevated,
        };
    }

    // ---------- one game ----------
    private static readonly string[] Closable = ["chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "Discord", "Spotify", "ms-teams", "Teams", "Slack", "WhatsApp", "Telegram"];

    private static string Pretty(string process) => process.ToLowerInvariant() switch
    {
        "chrome" => "Chrome", "msedge" => "Edge", "firefox" => "Firefox", "opera" => "Opera", "brave" => "Brave", "ms-teams" or "teams" => "Teams", _ => process,
    };

    /// <summary>The background app that holds the most memory, among those that are safe to ask to close.</summary>
    private static (string Process, double Gb)? Heavy()
    {
        (string, double)? best = null;
        foreach (var name in Closable)
        {
            double bytes = 0;
            foreach (var p in Process.GetProcessesByName(name))
            {
                using (p) bytes += p.WorkingSet64;
            }
            var gb = bytes / 1073741824.0;
            if (gb >= 0.7 && (best == null || gb > best.Value.Item2)) best = (name, gb);
        }
        return best;
    }

    public static bool IsClosable(string process) => Closable.Contains(process, StringComparer.OrdinalIgnoreCase);

    private static double? FreeGb(string path)
    {
        try { return new DriveInfo(Path.GetPathRoot(path)!).AvailableFreeSpace / 1073741824.0; }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { return null; }
    }

    private static int MemoryGb() => (int)Math.Round(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1073741824.0);

    public object? GamePage(long id)
    {
        var c = Load();
        var game = c.Games.FirstOrDefault(g => g.Id == id);
        if (game == null) return null;
        var d = game.Details;
        var all = c.ByGame[id].ToList();
        var real = Real(all);
        var events = Store.Events(id);
        var last = real.FirstOrDefault(s => s.MaxGpu != null || s.MaxCpu != null || s.AvgFps != null);
        var samples = last == null ? [] : Store.Samples(last.Id);
        var stats = PlayStats.From(real);

        // pre-flight
        var live = Engine.Latest;
        var checks = new List<object>();
        if (live.GpuTemp is { } gt) checks.Add(new { ok = gt < GpuWarn - 15, text = gt < GpuWarn - 15 ? $"Graphics card cool, {gt:0}°" : $"Graphics card already at {gt:0}°" });
        if (live is { RamTotal: { } total, RamUsed: { } used }) checks.Add(new { ok = total - used > 4, text = $"{total - used:0.0} GB memory free" });
        var free = FreeGb(game.ExePath);
        if (free is { } fr) checks.Add(new { ok = fr > 15, text = $"{fr:0} GB free on the game drive" });
        if (!File.Exists(game.ExePath)) checks.Add(new { ok = false, text = "Game file not found" });
        var heavy = Heavy();

        // pictures that take turns in the banner
        var banners = new List<string>();
        if (game.Banner == "gb:default") { }
        else if (game.Banner.Length > 0 && game.Banner != "gb:official" && Url(game.Banner) is { Length: > 0 } own) banners.Add(own);
        else if (d != null)
        {
            if (Url(d.Hero) is { Length: > 0 } hero) banners.Add(hero);
            foreach (var shot in d.Shots) if (Url(shot) is { Length: > 0 } u && !banners.Contains(u) && banners.Count < 3) banners.Add(u);
        }

        // heat over 12 weeks
        var gpu = Weekly(Temps(real, false), 12, events);
        var comparison = events.Select(e => (e, cmp: Health.BeforeAfter(real, e.AtUtc))).FirstOrDefault(x => x.cmp != null && Math.Abs(x.cmp.Delta) >= Health.MinChange);
        var change = comparison.cmp != null ? comparison.cmp.Delta : gpu.Change;
        var heatNote = change is not { } ch ? new { text = real.Count < 4 ? "Needs a few more sessions" : "Steady", cls = "" }
            : Math.Abs(ch) < Health.MinChange ? new { text = "Steady", cls = "good" }
            : new { text = $"{(ch < 0 ? "▼" : "▲")} {Math.Abs(ch):0}° {(ch < 0 ? "cooler" : "hotter")}{(comparison.cmp != null ? " since " + comparison.e.Title.ToLowerInvariant() : " lately")}", cls = ch < 0 ? "good" : "warm" };

        var smooth = Insights.Smoothness(samples);
        var best = real.Where(s => s.Duration.TotalMinutes >= 5 && (s.MaxGpu != null || s.AvgFps != null)).OrderByDescending(s => Insights.SessionScore(s, GpuWarn, CpuWarn)).ThenByDescending(s => s.Duration).FirstOrDefault();
        var zoneSamples = real.Take(5).SelectMany(s => Store.Samples(s.Id)).ToList();
        var (cool, warm, hot) = Health.Zones(zoneSamples, GpuWarn - 13, GpuWarn);

        // can this PC run it
        var needs = new List<object>();
        if (d != null && GameDetails.RamGb(d.MinRequirements) is { } ram)
            needs.Add(new { text = $"Memory: needs {ram} GB, you have {MemoryGb()} GB", pill = MemoryGb() >= ram * 2 ? "Plenty" : MemoryGb() >= ram ? "Enough" : "Too little", cls = MemoryGb() >= ram ? "good" : "hot" });
        var graphics = Regex.Match(d?.MinRequirements ?? "", @"(?im)graphics\s*:\s*(.+)$").Groups[1].Value.Trim();
        if (graphics.Length > 0) needs.Add(new { text = $"Graphics asked: {(graphics.Length > 70 ? graphics[..69] + "…" : graphics)}", pill = Engine.Sensors.GpuName.Length > 0 ? "You have " + Regex.Replace(Engine.Sensors.GpuName, "(?i)nvidia |amd |geforce ", "") : "Compare", cls = "cyan" });
        if (free is { } f2) needs.Add(new { text = $"Disk: {f2:0} GB free on the game drive", pill = f2 > 20 ? "Fine" : "Getting low", cls = f2 > 20 ? "good" : "warm" });

        var profile = S.ProfileFor(id);
        var look = S.OverlayFor(id);
        var timer = Engine.Timer;
        var mine = Engine.TimerGameId == id;
        var hours = TotalHours(c, id);
        var gpuPeak = real.Max(s => s.MaxGpu);

        return new
        {
            game = Card(c, game),
            exe = game.ExePath,
            banners,
            checks,
            heavy = heavy is { } h ? new { process = h.Process, name = Pretty(h.Process), text = $"{Pretty(h.Process)} holds {h.Gb:0.0} GB" } : null,
            totals = new
            {
                hours = Hours(hours),
                sessions = real.Count,
                pastHours = profile.PastHours,
                fps = stats.AvgFps is { } af ? (int?)Math.Round(af) : null,
                low = real.Average(s => s.LowFps) is { } lw ? (int?)Math.Round(lw) : null,
                peak = gpuPeak is { } pk ? (int?)Math.Round(pk) : null,
                peakOk = gpuPeak < GpuWarn,
                slowdowns = real.Take(20).Count(s => s.ThrottleSeconds >= 30),
            },
            heat = new { data = gpu.Data, labels = gpu.Labels, marks = gpu.Marks, limit = GpuWarn, note = heatNote },
            smooth = smooth is { } sm ? new { score = sm.Score, text = sm.StuttersPerHour == 0 ? "Frames arrive evenly. No stutters seen." : $"About {sm.StuttersPerHour} small stutters per hour." } : null,
            fpsWords = Engine.Fps.State == FpsState.Off ? (CanCountFrames() ? "FPS appears here after your next session." : "Turn on FPS in Settings to see this.") : Engine.Fps.Words,
            days = stats.HoursByWeekday.Select(x => Math.Round(x, 1)),
            best = best == null ? null : new
            {
                id = best.Id,
                title = $"{best.StartUtc.ToLocalTime().ToString("dddd d MMM", En)}, {Length(best.Duration)}",
                text = $"{(best.AvgFps is { } bf ? $"{bf:0} FPS average, " : "")}{(best.MaxGpu is { } bg ? $"never above {bg:0}°." : "no temperature readings.")}",
            },
            last = last == null ? null : new
            {
                when = $"{When(last.StartUtc)} · {Length(last.Duration)}",
                labels = TimeLabels(samples),
                fps = Thin(samples.Select(x => x.Fps)),
                gpu = Thin(samples.Select(x => x.GpuTemp)),
                cpu = Thin(samples.Select(x => x.CpuTemp)),
                load = Thin(samples.Select(x => x.GpuLoad)),
                ram = Thin(samples.Select(x => x.RamUsed)),
            },
            limits = new { gpu = GpuWarn, cpu = CpuWarn },
            zones = zoneSamples.Any(s => s.GpuTemp != null) ? new { cool = (int)Math.Round(cool * 100), warm = (int)Math.Round(warm * 100), hot = (int)Math.Round(hot * 100) } : null,
            needs,
            overlay = new { layout = look.Layout, x = look.PosX, y = look.PosY, items = look.Items, font = look.Font, color = look.Color, size = look.Size, back = look.Back, red = look.RedWhenHot, show = profile.ShowOverlay, own = profile.Overlay != null },
            sessions = all.OrderByDescending(s => s.StartUtc).Take(80).Select(s =>
            {
                var imported = Insights.Imported(s);
                var (word, cls) = imported ? ("Added by hand", "") : Insights.Verdict(s, GpuWarn, CpuWarn);
                return new
                {
                    id = s.Id,
                    when = When(s.StartUtc),
                    length = Length(s.Duration),
                    fps = s.AvgFps is { } v ? (int?)Math.Round(v) : null,
                    peak = s.MaxGpu is { } m ? (int?)Math.Round(m) : null,
                    markers = Store.Markers(s.Id).Count,
                    word,
                    cls,
                    imported,
                };
            }),
            timer = new
            {
                minutes = profile.TimerMinutes,
                remaining = mine ? (int)Math.Ceiling(timer.Remaining) : profile.TimerMinutes * 60,
                total = mine ? timer.TotalSeconds : profile.TimerMinutes * 60,
                armed = mine && timer.Armed,
                running = mine && timer.Armed && Engine.Current != null,
                done = mine && timer.Done,
            },
            keys = Shortcuts.Caps(Shortcuts.KeysFor(S, Shortcuts.Get("t"))),
            hideKeys = Shortcuts.Caps(Shortcuts.KeysFor(S, Shortcuts.Get("h"))),
        };
    }

    // ---------- one session ----------
    public object? SessionPage(long id)
    {
        var c = Load();
        var s = c.All.FirstOrDefault(x => x.Id == id) ?? Real(c.All).FirstOrDefault();
        if (s == null) return null;
        var game = c.Games.FirstOrDefault(g => g.Id == s.GameId);
        var samples = Store.Samples(s.Id);
        var others = Real(c.ByGame[s.GameId]).Where(x => x.Id != s.Id).ToList();
        var usualFps = others.Average(x => x.AvgFps);
        var usualCpu = others.Average(x => x.MaxCpu);
        var score = Insights.SessionScore(s, GpuWarn, CpuWarn);
        var smooth = Insights.Smoothness(samples);
        var slow = s.ThrottleSeconds >= 30;
        var hot = Insights.Verdict(s, GpuWarn, CpuWarn).Class == "hot";
        var title = hot ? "A hot one." : slow ? "Heat slowed your PC down." : score >= 85 ? "Clean run." : score >= 65 ? "Solid session." : "A rough one.";
        title += $" {Length(s.Duration)}, {(slow ? $"{Length(TimeSpan.FromSeconds(s.ThrottleSeconds))} of slowdowns" : "no slowdowns")}.";
        var pins = new List<object>();
        var span = Math.Max(1, (s.EndUtc - s.StartUtc).TotalSeconds);
        double At(DateTime t) => Math.Clamp((t - s.StartUtc).TotalSeconds / span * 100, 2, 98);
        foreach (var m in Store.Markers(s.Id)) pins.Add(new { pos = At(m.AtUtc), icon = "warn", title = $"{Clock(m.AtUtc)} you marked: {m.Note}" });
        foreach (var r in Store.Rests(s.StartUtc).Where(r => r.Done && r.AtUtc <= s.EndUtc)) pins.Add(new { pos = At(r.AtUtc), icon = "check", title = $"{Clock(r.AtUtc)} break taken" });
        var d = game?.Details;
        var hero = d == null ? "" : Url(d.Hero);
        return new
        {
            id = s.Id,
            gameId = s.GameId,
            game = Plain(game?.Name ?? "Game"),
            @short = Short(game?.Name ?? "Game"),
            hero,
            title,
            range = $"{When(s.StartUtc)}{(When(s.StartUtc).StartsWith("Today") ? "" : " " + Clock(s.StartUtc))} to {Clock(s.EndUtc)}",
            score = Insights.Imported(s) ? (int?)null : score,
            mood = hot || slow ? "worried" : "cheering",
            fps = s.AvgFps is { } f ? (int?)Math.Round(f) : null,
            fpsDelta = s.AvgFps is { } a && usualFps is { } u ? (int?)Math.Round(a - u) : null,
            low = s.LowFps is { } l ? (int?)Math.Round(l) : null,
            stutters = smooth?.StuttersPerHour,
            gpuPeak = s.MaxGpu is { } g ? (int?)Math.Round(g) : null,
            gpuAvg = (s.AvgGpu ?? samples.Average(x => x.GpuTemp)) is { } ga ? (int?)Math.Round(ga) : null,
            cpuPeak = s.MaxCpu is { } cp ? (int?)Math.Round(cp) : null,
            cpuDelta = s.MaxCpu is { } m2 && usualCpu is { } uc ? (int?)Math.Round(m2 - uc) : null,
            labels = TimeLabels(samples),
            series = new
            {
                fps = Thin(samples.Select(x => x.Fps)),
                gpu = Thin(samples.Select(x => x.GpuTemp)),
                cpu = Thin(samples.Select(x => x.CpuTemp)),
                load = Thin(samples.Select(x => x.GpuLoad)),
                ram = Thin(samples.Select(x => x.RamUsed)),
                fan = Thin(samples.Select(x => x.GpuFan)),
            },
            limits = new { gpu = GpuWarn, cpu = CpuWarn },
            pins,
        };
    }

    // ---------- health ----------
    private sealed record PartView(string Id, string Name, string Icon, string Color, Series Series, double? Value, string Unit, double? Change);
    private sealed record Rise(string Id, string Name, double Change, Series Series);
    private sealed record Analysis(int Score, List<PartView> Parts, List<Rise> Rising, Series Gpu, Series Cpu, Series Disk);

    private Analysis Analyse(Ctx c, int weeks, List<GameEvent> events)
    {
        var real = Real(c.All);
        var since = DateTime.Today.AddDays(-7 * weeks);
        var recent = real.Where(s => s.StartUtc.ToLocalTime() >= since).ToList();
        var samples = recent.Take(40).SelectMany(s => Store.Samples(s.Id)).ToList();
        var cpu = Weekly(Temps(real, true), weeks, events);
        var gpu = Weekly(Temps(real, false), weeks, events);
        var disk = Weekly(samples.Where(x => x.DiskTemp != null).Select(x => (x.TimeUtc.ToLocalTime(), x.DiskTemp!.Value)), weeks, events);
        var ram = Weekly(samples.Where(x => x.RamPercent != null).Select(x => (x.TimeUtc.ToLocalTime(), x.RamPercent!.Value)), weeks, events);
        double? Last(Series s) => s.Data.Count > 0 ? s.Data[^1] : null;
        var parts = new List<PartView>
        {
            new("cpu", "Processor", "chip", "var(--violet)", cpu, Last(cpu), "°", cpu.Change),
            new("gpu", "Graphics card", "layers", "var(--warm)", gpu, Last(gpu), "°", gpu.Change),
            new("ssd", "Storage", "folder", "var(--cyan)", disk, Last(disk), "°", disk.Change),
            new("ram", "Memory", "ram", "var(--good)", ram, Last(ram), "%", null),
        };
        var rising = parts.Where(p => p.Id != "ram" && p.Change >= Health.MinChange).OrderByDescending(p => p.Change)
            .Select(p => new Rise(p.Id, p.Name, p.Change!.Value, p.Series)).ToList();
        var slow = real.Where(s => s.StartUtc > DateTime.UtcNow.AddDays(-14)).Sum(s => s.ThrottleSeconds) / 60;
        var score = Insights.HealthScore(rising.Select(r => r.Change), Store.OpenAlerts().Count, slow);
        return new(score, parts, rising, gpu, cpu, disk);
    }

    public object HealthPage(int weeks)
    {
        weeks = weeks is 4 or 26 ? weeks : 12;
        var c = Load();
        var events = Store.Events();
        var real = Real(c.All);
        var a = Analyse(c, weeks, events);
        var alerts = Store.OpenAlerts();
        var sensorless = real.Count > 0 && real.All(s => s.MaxCpu == null);

        string headline, text, pill, pillClass;
        if (alerts.Count > 0)
        {
            var x = alerts[0];
            (pill, pillClass) = ("NEEDS A LOOK", "hot");
            headline = $"Your {SafeLimits.Name(x.Part).ToLowerInvariant()} went over its limit.";
            text = $"It reached {x.Peak:0} {SafeLimits.Unit(x.Part)} {When(x.StartUtc).ToLowerInvariant()} (limit {x.Limit:0}). Clean the dust filters, check that fans spin, or cap the frame rate.";
        }
        else if (a.Rising.Count > 0)
        {
            var r = a.Rising[0];
            (pill, pillClass) = (a.Rising.Count == 1 ? "ONE THING TO FIX" : $"{a.Rising.Count} THINGS TO FIX", "warm");
            headline = $"Your {r.Name.ToLowerInvariant()} is slowly getting hotter.{(a.Rising.Count == 1 ? " Everything else is stable." : "")}";
            text = $"Up {r.Change:0} °C in {Span(weeks)}. Cleaning the cooler usually fixes this; if not, replace the thermal paste. {Health.Caveat}";
        }
        else if (a.Gpu.Data.Count < 4)
        {
            (pill, pillClass) = ("STILL LEARNING", "");
            headline = real.Count == 0 ? "Play a session and your PC's story starts here." : "Nothing wrong so far. I need a few more weeks to see a trend.";
            text = "I compare weeks of your own play. After about four weeks with games I can say if something is changing.";
        }
        else
        {
            (pill, pillClass) = ("ALL GOOD", "good");
            headline = "Your PC is steady. Nothing to fix.";
            text = $"No part moved by {Health.MinChange:0} °C or more in {Span(weeks)}. {Health.Caveat}";
        }

        object PartCard(PartView p)
        {
            var (note, cls) = p.Value == null ? (p.Id == "cpu" && sensorless ? "Needs the sensor driver" : "No readings yet", "")
                : p.Change is { } ch && ch >= Health.MinChange ? ($"▲ {ch:0}° in {Span(weeks)}", "warm")
                : p.Change is { } cc && cc <= -Health.MinChange ? ($"▼ {Math.Abs(cc):0}° cooler", "good")
                : p.Id == "ram" ? ($"{(p.Series.Data.Count > 0 ? p.Series.Data.Max() : 0):0}% peak week", p.Series.Data.DefaultIfEmpty().Max() >= Warn(Part.Memory, 90) ? "warm" : "good")
                : ("Stable", "good");
            return new { id = p.Id, name = p.Name, icon = p.Icon, color = p.Color, value = p.Value is { } v ? (int?)Math.Round(v) : null, unit = p.Unit, note, cls, data = p.Series.Data };
        }

        object Story(Series s, double limit, string color) => new { data = s.Data, labels = s.Labels, marks = s.Marks, limit, color };

        // "it worked last time": the biggest improvement around something the player logged
        object? worked = null;
        var comparisons = events.SelectMany(e => new[]
        {
            (e, part: "Graphics card", cmp: Health.BeforeAfter(real, e.AtUtc)),
            (e, part: "Processor", cmp: Health.BeforeAfter(real.Select(s => s with { P95Gpu = s.P95Cpu, MaxGpu = s.MaxCpu }), e.AtUtc)),
        }).Where(x => x.cmp != null).ToList();
        if (comparisons.Count > 0)
        {
            var x = comparisons.OrderBy(x => x.cmp!.Delta).First();
            var slowBefore = real.Count(s => s.ThrottleSeconds >= 30 && s.StartUtc < x.e.AtUtc && s.StartUtc >= x.e.AtUtc.AddDays(-28));
            var slowAfter = real.Count(s => s.ThrottleSeconds >= 30 && s.StartUtc >= x.e.AtUtc && s.StartUtc <= x.e.AtUtc.AddDays(28));
            worked = new
            {
                subtitle = $"{x.part}, around \"{x.e.Title}\" on {Date(x.e.AtUtc)}",
                before = (int)Math.Round(x.cmp!.Before),
                after = (int)Math.Round(x.cmp.After),
                delta = (int)Math.Round(x.cmp.Delta),
                note = slowBefore > slowAfter ? $"and slowdowns went from {slowBefore} to {(slowAfter == 0 ? "none" : slowAfter.ToString(En))}" : x.cmp.Delta <= -Health.MinChange ? "cooler since then" : x.cmp.Delta >= Health.MinChange ? "hotter since then" : "no real change",
                title = x.cmp.Delta <= -Health.MinChange ? "It worked last time" : "Before and after",
            };
        }

        var hotGames = c.Games.Select(g => (g, temp: Real(c.ByGame[g.Id]).Where(s => s.MaxGpu != null).Take(5).Average(s => s.MaxGpu))).Where(x => x.temp != null)
            .OrderByDescending(x => x.temp).Take(6).Select(x => new
            {
                id = x.g.Id,
                name = Short(x.g.Name),
                image = Url(x.g.Details?.Poster ?? "") is { Length: > 0 } p ? p : Url(x.g.Cover),
                temp = (int)Math.Round(x.temp!.Value),
                color = x.temp >= GpuWarn ? "var(--hot)" : x.temp >= GpuWarn - 8 ? "var(--warm)" : "var(--good)",
            });

        var idle = Store.IdleSamples(DateTime.UtcNow.AddHours(-24));
        var useCpu = idle.Any(s => s.CpuTemp != null);
        var idleData = Thin(idle.Select(s => useCpu ? s.CpuTemp : s.GpuTemp), 96);
        var findings = Store.Findings().Take(8).ToList();
        var idleMarks = new List<object>();
        if (idle.Count > 1 && idleData.Count > 1)
            foreach (var f in findings.Where(f => f.Process.Length > 0 && f.AtUtc >= idle[0].TimeUtc).Take(3))
                idleMarks.Add(new { i = (int)Math.Clamp((f.AtUtc - idle[0].TimeUtc).TotalSeconds / Math.Max(1, (idle[^1].TimeUtc - idle[0].TimeUtc).TotalSeconds) * (idleData.Count - 1), 0, idleData.Count - 1), t = f.Process });

        var first = Insights.Monday(DateTime.Today).AddDays(-7 * 51);
        var perDay = real.GroupBy(s => s.StartUtc.ToLocalTime().Date).ToDictionary(g => g.Key, g => g.Sum(s => s.Duration.TotalHours));
        var map = Enumerable.Range(0, 52 * 7).Select(i => first.AddDays(i)).Select(day => day > DateTime.Today ? -1 : Math.Round(perDay.GetValueOrDefault(day), 1)).ToList();

        var hoursBase = real.Sum(s => s.Duration.TotalHours);
        return new
        {
            weeks,
            subtitle = $"Your PC over time, in plain words. Based on {Hours(hoursBase)} of play and idle readings.",
            score = a.Score,
            pill,
            pillClass,
            headline,
            text,
            mood = pillClass == "good" ? "cheering" : pillClass == "" ? "watching" : "worried",
            alerts = alerts.Select(x => new { id = x.Id, title = $"{SafeLimits.Name(x.Part)} at {x.Peak:0} {SafeLimits.Unit(x.Part)}" }),
            parts = a.Parts.Select(PartCard),
            story = new { cpu = Story(a.Cpu, CpuWarn, "var(--violet)"), gpu = Story(a.Gpu, GpuWarn, "var(--warm)"), ssd = Story(a.Disk, Warn(Part.Disk, 65), "var(--cyan)") },
            startPart = a.Rising.FirstOrDefault()?.Id is "gpu" or "ssd" ? a.Rising[0].Id : a.Cpu.Data.Count > 0 ? "cpu" : "gpu",
            events = events.Take(6).Select(e => new { id = e.Id, title = e.Title, when = Date(e.AtUtc) }),
            steps = new[]
            {
                ("dust", "Blow out the cooler and filters", "10 minutes · free", "Easy", "good"),
                ("fans", "Check every fan spins", "2 minutes · free", "Easy", "good"),
                ("paste", "Replace thermal paste", "30 minutes · only if still hot", "Medium", "warm"),
            }.Select(x => new { id = x.Item1, title = x.Item2, sub = x.Item3, level = x.Item4, cls = x.Item5, done = S.DoneSteps.TryGetValue(x.Item1, out var at) && DateTime.UtcNow - at < TimeSpan.FromDays(90) }),
            worked,
            hotGames,
            idle = new { data = idleData, marks = idleMarks, labels = TimeLabels(idle), what = useCpu ? "Processor" : "Graphics card" },
            watching = S.IdleWatch,
            findings = findings.Select(f => new { id = f.Id, when = When(f.AtUtc), title = f.Title, detail = f.Detail, process = f.Process, type = f.Kind, cls = f.Kind == "Sleep" ? "cyan" : "warm", open = f.Open }),
            map,
        };
    }

    public string HealthReport()
    {
        var c = Load();
        var real = Real(c.All);
        var events = Store.Events();
        var lines = new List<string>
        {
            "Gamer Buddy health report", $"Made {DateTime.Now.ToString("d MMMM yyyy", En)}", "",
            $"Processor: {Sensors.CpuName}", $"Graphics: {Engine.Sensors.GpuName}", $"Board: {Engine.Sensors.BoardName}", $"System: {Environment.OSVersion.VersionString}", "",
        };
        var a = Analyse(c, 12, events);
        lines.Add($"Health score: {a.Score} out of 100");
        foreach (var p in a.Parts) lines.Add($"{p.Name}: {(p.Value is { } v ? $"{v:0}{p.Unit}" : "no readings")}{(p.Change is { } ch ? $", {(ch >= 0 ? "+" : "")}{ch:0.0} in 3 months" : "")}");
        lines.Add(Health.Caveat);
        lines.Add("");
        foreach (var e in events) lines.Add($"Change {Date(e.AtUtc)}: {e.Title}");
        lines.Add("");
        foreach (var s in real.Take(25))
            lines.Add($"{s.StartUtc.ToLocalTime():yyyy-MM-dd HH:mm}  {Length(s.Duration),10}  {Plain(c.Games.FirstOrDefault(g => g.Id == s.GameId)?.Name ?? "?")}  FPS {Text.Number(s.AvgFps)}  GPU peak {Text.Number(s.MaxGpu, " °C")}  CPU peak {Text.Number(s.MaxCpu, " °C")}");
        foreach (var f in Store.Findings().Take(10)) lines.Add($"While away {f.AtUtc.ToLocalTime():d MMM HH:mm}: {f.Title}");
        return string.Join(Environment.NewLine, lines);
    }

    // ---------- monthly recap ----------
    private (int Shown, int Done) Breaks(DateTime from, DateTime to)
    {
        var rows = Store.Rests(from.ToUniversalTime()).Where(r => r.AtUtc < to.ToUniversalTime()).ToList();
        var shown = rows.Count(r => !r.Done);
        return (shown, Math.Min(shown, rows.Count(r => r.Done)));
    }

    private static int Streak(IEnumerable<Session> sessions)
    {
        var dates = sessions.Select(s => s.StartUtc.ToLocalTime().Date).Distinct().OrderBy(d => d).ToList();
        int best = 0, run = 0;
        for (var i = 0; i < dates.Count; i++)
        {
            run = i > 0 && dates[i] - dates[i - 1] == TimeSpan.FromDays(1) ? run + 1 : 1;
            best = Math.Max(best, run);
        }
        return best;
    }

    public object Recap(string key)
    {
        var c = Load();
        var real = Real(c.All);
        var thisMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var months = Enumerable.Range(0, 3).Select(i => thisMonth.AddMonths(i - 2)).ToList();
        List<Session> In(DateTime m) => real.Where(s => s.StartUtc.ToLocalTime() >= m && s.StartUtc.ToLocalTime() < m.AddMonths(1)).ToList();
        // Early in a month the one just finished is the interesting one.
        var month = months.FirstOrDefault(m => m.ToString("yyyy-MM", En) == key);
        if (month == default) month = DateTime.Today.Day <= 10 && In(months[1]).Count > 0 ? months[1] : thisMonth;
        var mine = In(month);
        var before = In(month.AddMonths(-1));
        var hours = mine.Sum(s => s.Duration.TotalHours);
        var delta = hours - before.Sum(s => s.Duration.TotalHours);
        var weeks = new double[(DateTime.DaysInMonth(month.Year, month.Month) + 6) / 7];
        foreach (var s in mine) weeks[(s.StartUtc.ToLocalTime().Day - 1) / 7] += s.Duration.TotalHours;
        var byDay = new double[7];
        foreach (var s in mine) byDay[((int)s.StartUtc.ToLocalTime().DayOfWeek + 6) % 7] += s.Duration.TotalHours;
        var bestDay = Array.IndexOf(byDay, byDay.Max());
        var name = month.ToString("MMMM", En);
        var top = mine.GroupBy(s => s.GameId).Select(g => (game: c.Games.FirstOrDefault(x => x.Id == g.Key), hours: g.Sum(s => s.Duration.TotalHours))).Where(x => x.game != null).OrderByDescending(x => x.hours).Take(3)
            .Select(x => new { card = Card(c, x.game!), text = $"{Hours(x.hours)} in {name}" }).ToList();
        var smooth = mine.Where(s => s.AvgFps != null).GroupBy(s => s.GameId).Select(g => (id: g.Key, fps: g.Average(s => s.AvgFps!.Value))).OrderByDescending(x => x.fps).FirstOrDefault();
        var (shown, done) = Breaks(month, month.AddMonths(1));
        var temps = mine.Where(s => s.AvgGpu != null || s.MaxGpu != null).OrderBy(s => s.StartUtc).Select(s => (s.AvgGpu ?? s.MaxGpu)!.Value).ToList();
        double? change = temps.Count >= 6 ? temps.TakeLast(3).Average() - temps.Take(3).Average() : null;
        var streak = Streak(mine);
        var quote = mine.Count == 0 ? $"A quiet {name}." : $"{Hours(hours)}, {streak}-day streak{(change <= -Health.MinChange ? ", and a cooler PC" : change >= Health.MinChange ? ", and a warmer PC" : "")}.";
        return new
        {
            months = months.Select(m => new { key = m.ToString("yyyy-MM", En), label = m.ToString("MMMM", En) }),
            month = month.ToString("yyyy-MM", En),
            title = $"Your {name}",
            hours = Math.Round(hours, hours < 10 ? 1 : 0),
            text = mine.Count == 0 ? "No games played yet in this month."
                : $"{(before.Count == 0 ? "" : $"{Hours(Math.Abs(delta))} {(delta >= 0 ? "more" : "less")} than {month.AddMonths(-1).ToString("MMMM", En)}. ")}{month.AddDays(bestDay - ((int)month.DayOfWeek + 6) % 7).ToString("dddd", En)} is your day: {Hours(byDay[bestDay])} of it.",
            weeks = weeks.Select(w => Math.Round(w, 1)),
            top,
            streak,
            smoothest = smooth.id == 0 ? null : new { name = Short(c.Games.FirstOrDefault(g => g.Id == smooth.id)?.Name ?? "?"), fps = (int)Math.Round(smooth.fps) },
            breaks = shown == 0 ? (int?)null : (int)Math.Round(done * 100.0 / shown),
            change = change is { } ch ? (int?)Math.Round(ch) : null,
            quote,
        };
    }

    // ---------- shortcuts ----------
    public object Keys()
    {
        object Row(string id, string icon)
        {
            var d = Shortcuts.Get(id);
            return new { id, icon, name = d.Name, text = d.Description, keys = Shortcuts.Caps(Shortcuts.KeysFor(S, d)), on = Shortcuts.IsOn(S, d), failed = app.HotkeyFailed.Contains(id) };
        }
        return new
        {
            global = new[] { Row("h", "layers"), Row("o", "check"), Row("m", "bell"), Row("t", "clock"), Row("k", "warn"), Row("r", "reset"), Row("g", "home") },
            local = new[] { Row("find", "search"), Row("esc", "x"), Row("help", "keys") },
        };
    }

    // ---------- settings ----------
    private bool CanCountFrames()
    {
        if (FpsMeter.Elevated) return true;
        // "Performance Log Users" may record frame events without administrator rights.
        var group = new SecurityIdentifier("S-1-5-32-559");
        return WindowsIdentity.GetCurrent().Groups?.Contains(group) == true;
    }

    public object SettingsPage()
    {
        var canFps = CanCountFrames() && !Engine.Fps.Refused;
        var pending = !canFps && Store.Get("fps-allowed") == "yes";
        var cpu = Engine.Latest.CpuTemp != null;
        double Limit(Part p, double f) => S.Limits.TryGetValue(p, out var l) ? l.Warn : f;
        return new
        {
            fps = new { ok = canFps, pending, blocked = Engine.Fps.Refused },
            cpu = new { ok = cpu, elevated = FpsMeter.Elevated },
            toggles = new { background = S.RunInBackground, startWithWindows = S.StartWithWindows, idleWatch = S.IdleWatch, autoAdd = S.AutoAddGames, eco = S.EcoMode, motion = !S.ReduceMotion, alertSound = S.AlertSound, updates = S.CheckUpdates },
            theme = S.Theme.ToString().ToLowerInvariant(),
            limits = new[]
            {
                new { id = "Gpu", name = "Graphics card", value = Limit(Part.Gpu, 83), min = 60, max = 100, unit = "°" },
                new { id = "Cpu", name = "Processor", value = Limit(Part.Cpu, 80), min = 60, max = 100, unit = "°" },
                new { id = "Disk", name = "Storage", value = Limit(Part.Disk, 65), min = 40, max = 90, unit = "°" },
                new { id = "Memory", name = "Memory", value = Limit(Part.Memory, 90), min = 60, max = 99, unit = "%" },
            },
            reminders = S.Reminders.Where(r => !r.Once).Select(r => new { name = r.Name, minutes = r.Minutes, on = r.On }),
            ignored = S.IgnoredPrograms,
            version = App.Version,
        };
    }

    // ---------- profile ----------
    public object Profile()
    {
        var c = Load();
        var real = Real(c.All);
        var p = S.Profile;
        var hours = c.Games.Sum(g => TotalHours(c, g.Id));
        var since = real.Count > 0 ? real[^1].StartUtc.ToLocalTime() : c.Games.Select(g => g.AddedUtc?.ToLocalTime()).Min() ?? DateTime.Now;
        var rests = Breaks(DateTime.Today.AddDays(-90), DateTime.Today.AddDays(1));
        var health = Analyse(c, 12, Store.Events());
        (string, string) State(string id) => health.Rising.Any(r => r.Id == id) ? ("Warming", "warm") : health.Parts.First(x => x.Id == id).Value == null ? ("No readings", "") : ("Good", "good");
        var late = real.Count(s => s.StartUtc.ToLocalTime().Hour is >= 22 or < 5);
        var coolRuns = real.Count(s => Insights.Verdict(s, GpuWarn, CpuWarn).Class == "good");
        object Badge(string name, string icon, int have, int need, string how) => new { name, icon, got = have >= need, text = have >= need ? "Earned" : $"{how} · {Math.Min(have, need)} of {need}" };
        var gpuName = Engine.Sensors.GpuName;
        return new
        {
            name = p.DisplayName,
            firstName = p.FirstName,
            nickname = p.Nickname,
            bio = p.Bio,
            gender = p.Gender.ToString(),
            avatar = Url(p.AvatarPath),
            cover = Url(p.CoverPath),
            level = 1 + (int)Math.Floor(Math.Sqrt(hours / 2.5)),
            since = since.ToString("MMM yyyy", En),
            hours = (int)Math.Round(hours),
            games = c.Games.Count,
            streak = Streak(real),
            breaks = rests.Shown == 0 ? (int?)null : (int)Math.Round(rests.Done * 100.0 / rests.Shown),
            extras = p.Extras.Select(x => new { label = x.Label, value = x.Value }),
            rig = new[]
            {
                new { label = "Processor", value = Regex.Replace(Sensors.CpuName, @"(?i)\(r\)|\(tm\)|\s*\d+-core processor|cpu @.*$|^amd |^intel ", "").Trim(), pill = State("cpu").Item1, cls = State("cpu").Item2 },
                new { label = "Graphics", value = gpuName.Length > 0 ? Regex.Replace(gpuName, "(?i)nvidia |amd |geforce ", "") : "Reading…", pill = State("gpu").Item1, cls = State("gpu").Item2 },
                new { label = "Memory", value = $"{MemoryGb()} GB", pill = State("ram").Item1, cls = State("ram").Item2 },
            },
            badges = new[]
            {
                Badge("Night owl", "moon", late, 10, "10 late sessions"),
                Badge("Cool runner", "temp", coolRuns, 10, "10 safe sessions"),
                Badge("Marathon", "flame", real.Any(s => s.Duration.TotalHours >= 3) ? 1 : 0, 1, "A 3 hour session"),
                Badge("Collector", "library", c.Games.Count, 10, "10 games added"),
            },
        };
    }
}
