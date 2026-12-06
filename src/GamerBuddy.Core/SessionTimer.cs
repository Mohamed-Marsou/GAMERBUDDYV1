namespace GamerBuddy.Core;

/// <summary>A countdown that runs only while the game runs.</summary>
public sealed class SessionTimer
{
    public int TotalSeconds { get; private set; } = 3600;
    public double Remaining { get; private set; } = 3600;
    public bool Armed { get; private set; }
    public bool Done { get; private set; }

    public void Set(int minutes)
    {
        TotalSeconds = Math.Clamp(minutes, 1, 24 * 60) * 60;
        Remaining = TotalSeconds;
        Armed = false;
        Done = false;
    }

    public void Start()
    {
        if (Done || Remaining <= 0) { Remaining = TotalSeconds; Done = false; }
        Armed = true;
    }

    public void Pause() => Armed = false;

    public void Toggle() { if (Armed) Pause(); else Start(); }

    public void AddMinutes(int minutes)
    {
        Remaining += minutes * 60;
        TotalSeconds = Math.Max(TotalSeconds, (int)Math.Ceiling(Remaining));
        Done = false;
        Armed = true;
    }

    public void Reset() { Remaining = TotalSeconds; Armed = false; Done = false; }

    /// <summary>Advances the clock. Returns true on the tick the timer finishes.</summary>
    public bool Tick(double seconds, bool gameRunning)
    {
        if (!Armed || !gameRunning || Done) return false;
        Remaining -= seconds;
        if (Remaining > 0) return false;
        Remaining = 0;
        Armed = false;
        Done = true;
        return true;
    }

    public static string Clock(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling(seconds)));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";
    }
}
