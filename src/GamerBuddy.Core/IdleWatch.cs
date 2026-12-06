namespace GamerBuddy.Core;

public sealed record ProcUse(string Name, double CpuPercent, double MemoryMb);

public sealed record Finding(long Id, DateTime AtUtc, string Kind, string Title, string Detail, string Process, bool Open);

/// <summary>A suspicion raised while nobody is playing: what it is, who caused it, and a plain-words explanation.</summary>
public sealed record Suspicion(string Kind, string Title, string Detail, string Process);

/// <summary>
/// Quiet-time watching. While no game runs and the player is away, a program that keeps the processor or memory busy,
/// or a graphics card that works hard for nothing, is reported once. Short bursts are ignored on purpose.
/// </summary>
public sealed class IdleWatch
{
    public double CpuLimit { get; init; } = 40;
    public int CpuSamples { get; init; } = 6;
    public double MemoryLimitMb { get; init; } = 3500;
    public double GpuLimit { get; init; } = 40;
    public int GpuSamples { get; init; } = 4;
    public double TempLimit { get; init; } = 80;
    public int TempSamples { get; init; } = 4;
    public TimeSpan RepeatAfter { get; init; } = TimeSpan.FromHours(6);

    private readonly Dictionary<string, int> _cpuRun = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _said = new(StringComparer.OrdinalIgnoreCase);
    private int _gpuRun, _tempRun;

    private bool Fresh(string key, DateTime now)
    {
        if (_said.TryGetValue(key, out var at) && now - at < RepeatAfter) return false;
        _said[key] = now;
        return true;
    }

    /// <param name="away">The player has not touched the PC for a while.</param>
    public List<Suspicion> Feed(IEnumerable<ProcUse> processes, double? gpuLoad, double? cpuTemp, bool away, bool gameRunning, ISet<string> ignored, DateTime nowUtc)
    {
        var found = new List<Suspicion>();
        if (gameRunning || !away) { _cpuRun.Clear(); _gpuRun = _tempRun = 0; return found; }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in processes)
        {
            if (ignored.Contains(p.Name)) continue;
            seen.Add(p.Name);
            if (p.CpuPercent >= CpuLimit)
            {
                var run = _cpuRun.GetValueOrDefault(p.Name) + 1;
                _cpuRun[p.Name] = run;
                if (run >= CpuSamples && Fresh("cpu:" + p.Name, nowUtc))
                    found.Add(new("Processor", $"{p.Name} keeps your processor busy", $"It used about {p.CpuPercent:0}% of the processor while you were away. If you do not know why, check it in Task Manager.", p.Name));
            }
            else _cpuRun[p.Name] = 0;
            if (p.MemoryMb >= MemoryLimitMb && Fresh("mem:" + p.Name, nowUtc))
                found.Add(new("Memory", $"{p.Name} holds a lot of memory", $"It is using {p.MemoryMb / 1024:0.0} GB while you are away. A program that only grows can be a leak.", p.Name));
        }
        foreach (var gone in _cpuRun.Keys.Where(k => !seen.Contains(k)).ToList()) _cpuRun.Remove(gone);

        _gpuRun = gpuLoad is { } g && g >= GpuLimit ? _gpuRun + 1 : 0;
        if (_gpuRun >= GpuSamples && Fresh("gpu", nowUtc))
            found.Add(new("Graphics", "Your graphics card is busy and nothing is playing", $"It runs at about {gpuLoad:0}% while you are away and no game is open. Mining software or a stuck program can do this.", ""));

        _tempRun = cpuTemp is { } t && t >= TempLimit ? _tempRun + 1 : 0;
        if (_tempRun >= TempSamples && Fresh("temp", nowUtc))
            found.Add(new("Heat", "Your processor is hot while idle", $"It sits at {cpuTemp:0} °C with nobody using the PC. Check for a busy program, dust, or a fan that is not spinning.", ""));
        return found;
    }
}
