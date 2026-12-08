namespace GamerBuddy.Core;

/// <summary>The numbers behind Home, Health, the game page and the recap. All rules here are plain and tested.</summary>
public static class Insights
{
    /// <summary>Time added by hand or brought from a launcher: it has a length but no readings, so it stays out of graphs and streaks.</summary>
    public static bool Imported(Session s) => s.AvgFps == null && s.MaxGpu == null && s.MaxCpu == null && s.MaxRam == null && s.Duration > TimeSpan.Zero;

    /// <summary>The Monday of the week that holds this day.</summary>
    public static DateTime Monday(DateTime day) => day.Date.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>Average value per week, oldest first, ending with the week of today. A week without readings is null.</summary>
    public static List<double?> Weekly(IEnumerable<(DateTime Local, double Value)> points, int weeks, DateTime today)
    {
        var first = Monday(today).AddDays(-7 * (weeks - 1));
        var sums = new double[weeks];
        var counts = new int[weeks];
        foreach (var (at, value) in points)
        {
            var week = (int)Math.Floor((at.Date - first).TotalDays / 7);
            if (week < 0 || week >= weeks) continue;
            sums[week] += value;
            counts[week]++;
        }
        return Enumerable.Range(0, weeks).Select(i => counts[i] == 0 ? (double?)null : Math.Round(sums[i] / counts[i], 1)).ToList();
    }

    /// <summary>
    /// How much a weekly series moved: the last three weeks with readings against the first three.
    /// Null until there are at least four weeks with readings.
    /// </summary>
    public static double? Change(IReadOnlyList<double?> weekly)
    {
        var v = weekly.OfType<double>().ToList();
        if (v.Count < 4) return null;
        var n = Math.Min(3, v.Count / 2);
        return v.TakeLast(n).Average() - v.Take(n).Average();
    }

    /// <summary>0 to 100. A rising part, an open heat alert and slowdowns take points away.</summary>
    public static int HealthScore(IEnumerable<double> rises, int openAlerts, double slowMinutes)
    {
        double score = 100;
        foreach (var rise in rises)
            if (rise >= Health.MinChange) score -= Math.Min(30, 6 + rise * 2);
        score -= Math.Min(30, openAlerts * 15);
        score -= Math.Min(20, slowMinutes);
        return (int)Math.Clamp(Math.Round(score), 0, 100);
    }

    /// <summary>How evenly frames arrived: the 1% low against the average, and how often FPS dropped far below it.</summary>
    public static (int Score, int StuttersPerHour)? Smoothness(IReadOnlyList<Sample> samples)
    {
        var read = samples.Where(s => s.Fps is > 0).ToList();
        if (read.Count < 6) return null;
        var avg = read.Average(s => s.Fps!.Value);
        var lows = read.Where(s => s.FpsLow is > 0).Select(s => s.FpsLow!.Value).ToList();
        var low = lows.Count > 0 ? lows.Average() : read.Min(s => s.Fps!.Value);
        var drops = read.Count(s => s.Fps < avg * 0.7);
        var hours = Math.Max(1.0 / 60, (read[^1].TimeUtc - read[0].TimeUtc).TotalHours);
        return ((int)Math.Clamp(Math.Round(low / avg * 115), 0, 100), (int)Math.Round(drops / hours));
    }

    /// <summary>One session in a word. Warm starts 8 degrees under the limit.</summary>
    public static (string Word, string Class) Verdict(Session s, double gpuWarn, double cpuWarn)
    {
        if (s.MaxGpu == null && s.MaxCpu == null) return ("No readings", "");
        if (s.MaxGpu >= gpuWarn || s.MaxCpu >= cpuWarn) return ("Ran hot", "hot");
        if (s.MaxGpu >= gpuWarn - 8 || s.MaxCpu >= cpuWarn - 8) return ("Warm", "warm");
        return ("Cool", "good");
    }

    /// <summary>0 to 100 for one session: heat near the limit and slowdowns take points away.</summary>
    public static int SessionScore(Session s, double gpuWarn, double cpuWarn)
    {
        double score = 100;
        foreach (var (peak, limit) in new[] { (s.MaxGpu, gpuWarn), (s.MaxCpu, cpuWarn) })
            if (peak is { } p && p > limit - 15) score -= (p - (limit - 15)) * 1.5;
        score -= Math.Min(30, s.ThrottleSeconds / 10);
        if (s.AvgFps is > 0 && s.LowFps is > 0) score -= Math.Max(0, 0.7 - s.LowFps.Value / s.AvgFps.Value) * 50;
        return (int)Math.Clamp(Math.Round(score), 0, 100);
    }
}
