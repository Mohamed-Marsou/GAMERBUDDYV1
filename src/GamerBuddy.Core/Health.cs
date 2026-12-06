namespace GamerBuddy.Core;

public sealed record SessionStats(double? AvgGpu, double? P95Gpu, double? AvgCpu, double? P95Cpu, double ThrottleSeconds)
{
    public static SessionStats From(IReadOnlyList<Sample> samples, double gpuWarn = 83, double cpuWarn = 80)
    {
        static double? Avg(IEnumerable<double> v) { var l = v.ToList(); return l.Count == 0 ? null : l.Average(); }
        static double? P95(IEnumerable<double> v)
        {
            var l = v.OrderBy(x => x).ToList();
            return l.Count == 0 ? null : l[Math.Min(l.Count - 1, (int)Math.Ceiling(l.Count * 0.95) - 1)];
        }
        var gpu = samples.Where(s => s.GpuTemp.HasValue).Select(s => s.GpuTemp!.Value).ToList();
        var cpu = samples.Where(s => s.CpuTemp.HasValue).Select(s => s.CpuTemp!.Value).ToList();
        var throttle = Throttle.Seconds(samples, s => s.GpuTemp, s => s.GpuLoad, s => s.GpuClock, gpuWarn)
                       + Throttle.Seconds(samples, s => s.CpuTemp, s => s.CpuLoad, s => s.CpuClock, cpuWarn);
        return new(Avg(gpu), P95(gpu), Avg(cpu), P95(cpu), throttle);
    }
}

/// <summary>
/// Slowdown detection. A part is throttling when it is near its warning temperature, hard at work,
/// and running well under its usual speed for 30 seconds in a row.
/// </summary>
public static class Throttle
{
    public static double Seconds(IReadOnlyList<Sample> samples, Func<Sample, double?> temp, Func<Sample, double?> load, Func<Sample, double?> clock, double warn)
    {
        var clocks = samples.Select(clock).Where(c => c is > 0).Select(c => c!.Value).OrderBy(c => c).ToList();
        if (clocks.Count < 6) return 0;
        var median = clocks[clocks.Count / 2];
        double total = 0, run = 0;
        for (var i = 1; i < samples.Count; i++)
        {
            var s = samples[i];
            var hot = temp(s) is { } t && t >= warn - 3 && load(s) is >= 90 && clock(s) is { } c && c > 0 && c < median * 0.9;
            var gap = Math.Min(30, (s.TimeUtc - samples[i - 1].TimeUtc).TotalSeconds);
            if (hot) run += gap;
            else { if (run >= 30) total += run; run = 0; }
        }
        if (run >= 30) total += run;
        return total;
    }
}

public enum TrendDirection { NotEnough, Same, Cooler, Hotter }

public sealed record Comparison(double Before, double After, int BeforeCount, int AfterCount)
{
    public double Delta => After - Before;
}

public sealed record WeekPoint(DateTime WeekStart, double? Temp, double Hours, int Sessions, double ThrottleMinutes);

/// <summary>Turns saved sessions into plain-words health facts. Needs enough sessions before it says anything.</summary>
public static class Health
{
    public const double MinChange = 3;
    public const int TrendSessions = 5;
    public const int ComparisonSessions = 3;

    /// <summary>The heat figure for one session: the 95th percentile when known, else the peak.</summary>
    public static double? Temp(Session s) => s.P95Gpu ?? s.MaxGpu;

    /// <summary>Newest first. Compares the last N sessions with the N before them.</summary>
    public static (TrendDirection Direction, double Delta) Trend(IReadOnlyList<Session> newestFirst, int n = TrendSessions)
    {
        var temps = newestFirst.Select(Temp).Where(t => t.HasValue).Select(t => t!.Value).ToList();
        if (temps.Count < n * 2) return (TrendDirection.NotEnough, 0);
        var recent = temps.Take(n).Average();
        var before = temps.Skip(n).Take(n).Average();
        var delta = recent - before;
        return (Math.Abs(delta) < MinChange ? TrendDirection.Same : delta < 0 ? TrendDirection.Cooler : TrendDirection.Hotter, delta);
    }

    /// <summary>Average heat in the weeks before and after a moment, for sessions of one game. Null without enough sessions on both sides.</summary>
    public static Comparison? BeforeAfter(IEnumerable<Session> sessions, DateTime atUtc, int windowDays = 28)
    {
        var all = sessions.Where(s => Temp(s).HasValue).ToList();
        var before = all.Where(s => s.StartUtc < atUtc && s.StartUtc >= atUtc.AddDays(-windowDays)).Select(s => Temp(s)!.Value).ToList();
        var after = all.Where(s => s.StartUtc >= atUtc && s.StartUtc <= atUtc.AddDays(windowDays)).Select(s => Temp(s)!.Value).ToList();
        return before.Count < ComparisonSessions || after.Count < ComparisonSessions ? null : new(before.Average(), after.Average(), before.Count, after.Count);
    }

    /// <summary>One sentence and one next step.</summary>
    public static string Verdict(Comparison? c, (TrendDirection Direction, double Delta) trend, string game, string? eventTitle, DateTime? eventLocal)
    {
        if (c != null && eventTitle != null && eventLocal != null && Math.Abs(c.Delta) >= MinChange)
        {
            var when = eventLocal.Value.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture);
            return c.Delta < 0
                ? $"{game} runs {Math.Abs(c.Delta):0} °C cooler since \"{eventTitle}\" on {when}. Keep doing that."
                : $"{game} runs {c.Delta:0} °C hotter since \"{eventTitle}\" on {when}. Check fans and dust, or undo that change.";
        }
        return trend.Direction switch
        {
            TrendDirection.Cooler => $"{game} runs about {Math.Abs(trend.Delta):0} °C cooler than before. Nice.",
            TrendDirection.Hotter => $"{game} runs about {trend.Delta:0} °C hotter than before. Clean the dust filters and check the fans.",
            TrendDirection.Same => $"{game} runs at about the same temperature as before. Nothing to do.",
            _ => "Play a few more sessions and Axo will tell you if your PC is changing.",
        };
    }

    public const string Caveat = "Room temperature and game updates also change results.";

    public static List<WeekPoint> Weekly(IEnumerable<Session> sessions, int weeks, DateTime todayLocal, bool byDay = false)
    {
        var list = sessions.ToList();
        var result = new List<WeekPoint>();
        var step = byDay ? 1 : 7;
        var last = byDay ? todayLocal.Date : todayLocal.Date.AddDays(-(((int)todayLocal.DayOfWeek + 6) % 7));
        for (var i = weeks - 1; i >= 0; i--)
        {
            var from = last.AddDays(-step * i);
            var to = from.AddDays(step);
            var inside = list.Where(s => s.StartUtc.ToLocalTime() >= from && s.StartUtc.ToLocalTime() < to).ToList();
            var temps = inside.Select(Temp).Where(t => t.HasValue).Select(t => t!.Value).ToList();
            result.Add(new(from, temps.Count == 0 ? null : temps.Average(), inside.Sum(s => s.Duration.TotalHours), inside.Count, inside.Sum(s => s.ThrottleSeconds) / 60));
        }
        return result;
    }

    /// <summary>Share of play time in cool, warm and hot (hot is over the limit).</summary>
    public static (double Cool, double Warm, double Hot) Zones(IEnumerable<Sample> samples, double coolBelow, double warn)
    {
        var t = samples.Select(s => s.GpuTemp).Where(v => v.HasValue).Select(v => v!.Value).ToList();
        if (t.Count == 0) return (0, 0, 0);
        double cool = t.Count(v => v < coolBelow), hot = t.Count(v => v >= warn);
        return (cool / t.Count, (t.Count - cool - hot) / t.Count, hot / t.Count);
    }
}

/// <summary>Idle and sleep rules for the session clock.</summary>
public static class Away
{
    public static readonly TimeSpan IdleAfter = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan SleepGap = TimeSpan.FromSeconds(90);

    /// <summary>True when the time between two checks is so long that the PC was asleep.</summary>
    public static bool Slept(DateTime previousUtc, DateTime nowUtc) => nowUtc - previousUtc > SleepGap;

    /// <summary>Seconds of the last interval to count as away: all of it once the player has been idle past the limit.</summary>
    /// <summary>A busy graphics card means someone is playing with a controller, so that is never "away".</summary>
    public static double IdleSeconds(TimeSpan idleFor, double intervalSeconds, double? gpuLoad = null, TimeSpan? limit = null) =>
        idleFor >= (limit ?? IdleAfter) && (gpuLoad ?? 0) < 25 ? intervalSeconds : 0;
}
