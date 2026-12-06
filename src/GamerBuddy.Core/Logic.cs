using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GamerBuddy.Core;

public static class SafeLimits
{
    /// <summary>Suggested starting limits from the part names. The user can change them.</summary>
    public static Dictionary<Part, Limit> For(string cpu, string gpu)
    {
        cpu = cpu.ToUpperInvariant();
        gpu = gpu.ToUpperInvariant();
        Limit c = new() { Warn = 82, Critical = 92 };
        if (cpu.Contains("X3D")) c = new() { Warn = 80, Critical = 87 };
        else if (Regex.IsMatch(cpu, @"RYZEN \d 5\d{3}")) c = new() { Warn = 80, Critical = 88 };
        else if (Regex.IsMatch(cpu, @"RYZEN \d (7|9)\d{3}")) c = new() { Warn = 90, Critical = 95 };
        else if (cpu.Contains("INTEL")) c = new() { Warn = 85, Critical = 95 };
        Limit g = gpu.Contains("NVIDIA") || gpu.Contains("GEFORCE")
            ? new() { Warn = 83, Critical = 90 }
            : new() { Warn = 85, Critical = 95 };
        return new()
        {
            [Part.Cpu] = c,
            [Part.Gpu] = g,
            [Part.Disk] = new() { Warn = 65, Critical = 75 },
            [Part.Board] = new() { Warn = 75, Critical = 90 },
            [Part.Memory] = new() { Warn = 90, Critical = 96 },
        };
    }

    public static Level Check(double? value, Limit limit) =>
        value is not { } v ? Level.Ok : v >= limit.Critical ? Level.Critical : v >= limit.Warn ? Level.Warning : Level.Ok;

    public static string Name(Part p) => p switch { Part.Cpu => "Processor", Part.Gpu => "Graphics card", Part.Disk => "Storage", Part.Board => "Motherboard", _ => "Memory" };
    public static string Unit(Part p) => p == Part.Memory ? "%" : "°C";
}

/// <summary>Raises one alert when a value stays over its limit, and notifies again only if it gets critical.</summary>
public sealed class AlertEngine
{
    private sealed class Track { public DateTime? Over; public DateTime? Crit; public DateTime? Cool; public Alert? Alert; }
    private readonly Dictionary<Part, Track> _tracks = new();

    public sealed record Result(Alert Alert, bool Notify);

    public List<Result> Feed(Sample s, IReadOnlyDictionary<Part, Limit> limits, int afterSeconds, long gameId)
    {
        var results = new List<Result>();
        foreach (var (part, limit) in limits)
        {
            if (!_tracks.TryGetValue(part, out var t)) _tracks[part] = t = new Track();
            if (s.Value(part) is not { } v) continue;
            var level = SafeLimits.Check(v, limit);
            if (level == Level.Ok)
            {
                t.Over = t.Crit = null;
                if (t.Alert != null && v < limit.Warn - 3)
                {
                    t.Cool ??= s.TimeUtc;
                    if ((s.TimeUtc - t.Cool.Value).TotalSeconds >= 30) { t.Alert = null; t.Cool = null; }
                }
                else t.Cool = null;
                continue;
            }
            t.Cool = null;
            t.Over ??= s.TimeUtc;
            t.Crit = level == Level.Critical ? t.Crit ?? s.TimeUtc : null;
            if ((s.TimeUtc - t.Over.Value).TotalSeconds < afterSeconds) continue;
            var critical = t.Crit is { } since && (s.TimeUtc - since).TotalSeconds >= afterSeconds;
            if (t.Alert == null)
            {
                t.Alert = new Alert
                {
                    GameId = gameId, Part = part, Level = critical ? Level.Critical : Level.Warning,
                    Limit = critical ? limit.Critical : limit.Warn, Peak = v, StartUtc = t.Over.Value,
                    Seconds = (s.TimeUtc - t.Over.Value).TotalSeconds,
                };
                results.Add(new Result(t.Alert, true));
                continue;
            }
            var upgraded = critical && t.Alert.Level != Level.Critical;
            if (upgraded) { t.Alert.Level = Level.Critical; t.Alert.Limit = limit.Critical; }
            t.Alert.Peak = Math.Max(t.Alert.Peak, v);
            t.Alert.Seconds = Math.Max(t.Alert.Seconds, (s.TimeUtc - t.Alert.StartUtc).TotalSeconds);
            results.Add(new Result(t.Alert, upgraded));
        }
        return results;
    }

    /// <summary>An older open alert passes when a session of five minutes or more stayed under the warning limit.</summary>
    public static bool Passed(Alert alert, DateTime sessionStartUtc, TimeSpan length, double? sessionMax, Limit limit) =>
        alert.State == AlertState.Open && alert.StartUtc < sessionStartUtc && length >= TimeSpan.FromMinutes(5) && sessionMax is { } m && m < limit.Warn;
}

public sealed class ReminderClock
{
    private readonly Dictionary<string, int> _count = new();

    /// <summary>Returns reminders that became due at this play time.</summary>
    public List<Reminder> Due(TimeSpan played, IEnumerable<Reminder> reminders)
    {
        var due = new List<Reminder>();
        foreach (var r in reminders.Where(r => r.On && r.Minutes > 0))
        {
            var n = (int)(played.TotalMinutes / r.Minutes);
            if (r.Once) n = Math.Min(n, 1);
            if (n > _count.GetValueOrDefault(r.Name)) { _count[r.Name] = n; due.Add(r); }
        }
        return due;
    }
}

public static class Text
{
    public static string Clock(TimeSpan t) => $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
    public static string Short(TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes} m" : $"{(int)t.TotalMinutes} m";
    public static string Number(double? v, string unit = "", string format = "0") =>
        v is { } x ? x.ToString(format, CultureInfo.InvariantCulture) + unit : "–";

    public static string Sentence(string template, Profile p, string game, TimeSpan played)
    {
        var s = template.Replace("{title}", p.Title).Replace("{first}", p.FirstName).Replace("{last}", p.LastName)
            .Replace("{game}", game).Replace("{time}", Clock(played));
        return Regex.Replace(s, " {2,}", " ").Trim();
    }

    public static DateOnly? ParseBirthday(string s) =>
        DateOnly.TryParseExact(s.Trim(), ["d/M/yyyy", "dd/MM/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
        && d.Year >= 1900 && d <= DateOnly.FromDateTime(DateTime.Today) ? d : null;
}

public static class Frames
{
    /// <summary>FPS over the last second, and the 1% low from the slowest frames in the window.</summary>
    public static (double? Fps, double? Low) Compute(IReadOnlyList<double> timesMs, double nowMs)
    {
        var recent = timesMs.Count(t => t > nowMs - 1000);
        if (recent == 0) return (null, null);
        var gaps = new List<double>();
        for (var i = 1; i < timesMs.Count; i++) gaps.Add(timesMs[i] - timesMs[i - 1]);
        if (gaps.Count < 10) return (recent, null);
        gaps.Sort();
        var p99 = gaps[(int)Math.Ceiling(gaps.Count * 0.99) - 1];
        return (recent, p99 > 0 ? 1000 / p99 : null);
    }
}

public sealed record PlayStats(TimeSpan Total, int Sessions, TimeSpan Average, TimeSpan Longest, double[] HoursByWeekday, int Streak, double? AvgFps, double? MaxGpu, double? MaxCpu)
{
    public static PlayStats From(IReadOnlyList<Session> list)
    {
        var total = TimeSpan.FromTicks(list.Sum(s => s.Duration.Ticks));
        var days = new double[7];
        foreach (var s in list) days[((int)s.StartUtc.ToLocalTime().DayOfWeek + 6) % 7] += s.Duration.TotalHours;
        var dates = list.Select(s => s.StartUtc.ToLocalTime().Date).Distinct().OrderBy(d => d).ToList();
        int best = 0, run = 0;
        for (var i = 0; i < dates.Count; i++)
        {
            run = i > 0 && dates[i] - dates[i - 1] == TimeSpan.FromDays(1) ? run + 1 : 1;
            best = Math.Max(best, run);
        }
        return new(total, list.Count, list.Count == 0 ? TimeSpan.Zero : total / list.Count,
            list.Count == 0 ? TimeSpan.Zero : list.Max(s => s.Duration), days, best,
            list.Average(s => s.AvgFps), list.Max(s => s.MaxGpu), list.Max(s => s.MaxCpu));
    }
}

public static class Updates
{
    public static bool Due(DateTime? lastUtc, DateTime nowUtc) => lastUtc is not { } l || nowUtc - l >= TimeSpan.FromDays(30);

    /// <summary>Reads {"version":"1.1.0","url":"https://..."} and returns the page only if it is newer.</summary>
    public static (Version Version, string Url)? Parse(string json, Version current)
    {
        try
        {
            using var d = JsonDocument.Parse(json);
            var url = d.RootElement.GetProperty("url").GetString() ?? "";
            return Version.TryParse(d.RootElement.GetProperty("version").GetString(), out var v) && v > current && url.StartsWith("https://", StringComparison.Ordinal)
                ? (v, url) : null;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }
}
