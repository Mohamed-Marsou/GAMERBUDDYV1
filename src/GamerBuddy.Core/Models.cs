namespace GamerBuddy.Core;

public enum Gender { Male, Female, Unspecified }
public enum AppTheme { System, Dark, Light }
public enum Corner { TopLeft, TopRight, BottomLeft, BottomRight }
public enum Level { Ok, Warning, Critical }
public enum AlertState { Open, Solved, Ignored, Passed }
public enum Part { Cpu, Gpu, Disk, Board, Memory }

/// <summary>A line the player adds to their profile, for example "Console: PS5" or "Main game: Neon Drift".</summary>
public sealed record ProfileExtra(string Label, string Value);

public sealed class Profile
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    /// <summary>What the buddy calls the player. Empty means the first name.</summary>
    public string Nickname { get; set; } = "";
    public string Bio { get; set; } = "";
    /// <summary>Path of the profile picture and the cover picture, copied into the app's data folder. Empty means none.</summary>
    public string AvatarPath { get; set; } = "";
    public string CoverPath { get; set; } = "";
    public List<ProfileExtra> Extras { get; set; } = [];
    public string DisplayName => Nickname.Trim().Length > 0 ? Nickname.Trim() : FirstName;
    public Gender Gender { get; set; } = Gender.Unspecified;
    public DateOnly? Birthday { get; set; }
    public string Color { get; set; } = "#35E6FF";
    public string Title => Gender switch { Gender.Male => "Mr.", Gender.Female => "Ms.", _ => "" };
    public bool IsBirthday(DateOnly today) => Birthday is { } b && b.Month == today.Month && b.Day == today.Day;
}

public sealed class OverlaySettings
{
    public bool AutoShow { get; set; } = true;
    public Corner Corner { get; set; } = Corner.TopLeft;
    public double MarginX { get; set; } = 22;
    public double MarginY { get; set; } = 18;
    public double Padding { get; set; } = 6;
    public string Font { get; set; } = "Bahnschrift";
    public double FontSize { get; set; } = 18;
    public bool Bold { get; set; } = true;
    public double StretchX { get; set; } = 1;
    public double StretchY { get; set; } = 1;
    public double LineGap { get; set; } = 2;
    public string TextColor { get; set; } = "#FFFFFF";
    public string WarnColor { get; set; } = "#FFB020";
    public string CriticalColor { get; set; } = "#FF4D6A";
    public string BackColor { get; set; } = "#000000";
    public double BackOpacity { get; set; }
    public double Opacity { get; set; } = 1;
    public string Sentence { get; set; } = "{title} {first} is playing {game} for {time}";
    public bool ShowSentence { get; set; } = true;
    public bool ShowGpu { get; set; } = true;
    public bool ShowCpu { get; set; } = true;
    public bool ShowMemory { get; set; } = true;
    public bool ShowFan { get; set; } = true;
    public bool ShowFps { get; set; } = true;
}

public sealed class Limit
{
    public double Warn { get; set; }
    public double Critical { get; set; }
}

public sealed class Reminder
{
    public string Name { get; set; } = "";
    public string Message { get; set; } = "";
    public int Minutes { get; set; }
    public bool On { get; set; }
    public bool Once { get; set; }
}

public sealed class Settings
{
    public Profile Profile { get; set; } = new();
    public OverlaySettings Overlay { get; set; } = new();
    public Dictionary<long, GameProfile> Games { get; set; } = new();
    public Dictionary<Part, Limit> Limits { get; set; } = new();
    public List<Reminder> Reminders { get; set; } = Defaults();
    public AppTheme Theme { get; set; } = AppTheme.System;
    public bool Animations { get; set; } = true;
    public bool StartWithWindows { get; set; } = true;
    public bool AlertSound { get; set; } = true;
    public Dictionary<string, ShortcutSetting> Shortcuts { get; set; } = new();
    public bool TourSeen { get; set; }
    public bool ReduceMotion { get; set; }
    /// <summary>When on, closing the window keeps Gamer Buddy running in the tray. Only "Quit" in the tray menu stops it.</summary>
    public bool RunInBackground { get; set; } = true;
    public bool BackgroundNoticeSeen { get; set; }
    /// <summary>Keep reading temperatures and speeds while no game runs, and report programs that waste resources while you are away.</summary>
    public bool IdleWatch { get; set; } = true;
    public List<string> IgnoredPrograms { get; set; } = [];
    public int AlertAfterSeconds { get; set; } = 10;
    public bool CheckUpdates { get; set; } = true;
    public string UpdateUrl { get; set; } = "";
    public DateTime? QuietUntilUtc { get; set; }
    public DateTime? LastUpdateCheckUtc { get; set; }
    public string RawgKeyProtected { get; set; } = "";

    // A saved list replaces these; System.Text.Json does not append to a settable list.
    public static List<Reminder> Defaults() =>
    [
        new() { Name = "Drink water", Message = "water time", Minutes = 30, On = true },
        new() { Name = "Take a walk", Message = "stand up and take a short walk", Minutes = 90, On = true },
        new() { Name = "Rest your eyes", Message = "look far away for 20 seconds", Minutes = 20 },
        new() { Name = "Session timer", Message = "your session timer is up", Minutes = 120, On = true, Once = true },
    ];
}

public sealed class Game
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string ExePath { get; set; } = "";
    public string Cover { get; set; } = "";
    public string Genre { get; set; } = "";
    public string Developer { get; set; } = "";
    public string Released { get; set; } = "";
    public string Description { get; set; } = "";
    public string Source { get; set; } = "";
    public bool Favorite { get; set; }
    /// <summary>For games started by a launcher: the real game process name, without .exe. Empty means match by file path.</summary>
    public string ProcessName { get; set; } = "";
    /// <summary>A banner the player picked. Empty means the game's own picture, or a generic one.</summary>
    public string Banner { get; set; } = "";
    public GameDetails? Details { get; set; }
}

public sealed record GameEvent(long Id, DateTime AtUtc, string Title, string Kind, long? GameId);

public sealed record Marker(long Id, long SessionId, DateTime AtUtc, string Note);

public sealed record Session(long Id, long GameId, DateTime StartUtc, DateTime EndUtc, double? AvgFps, double? LowFps, double? MaxGpu, double? MaxCpu, double? MaxRam,
    double? AvgGpu = null, double? P95Gpu = null, double? AvgCpu = null, double? P95Cpu = null, double IdleSeconds = 0, double ThrottleSeconds = 0)
{
    /// <summary>Time actually played: away time (no keyboard or mouse for a while) is taken off.</summary>
    public TimeSpan Duration { get { var d = EndUtc - StartUtc - TimeSpan.FromSeconds(IdleSeconds); return d < TimeSpan.Zero ? TimeSpan.Zero : d; } }
}

public sealed record Sample
{
    public DateTime TimeUtc { get; init; } = DateTime.UtcNow;
    public double? CpuTemp { get; init; }
    public double? CpuLoad { get; init; }
    public double? CpuClock { get; init; }
    public double? GpuTemp { get; init; }
    public double? GpuLoad { get; init; }
    public double? GpuClock { get; init; }
    public double? GpuFan { get; init; }
    public double? VramUsed { get; init; }
    public double? VramTotal { get; init; }
    public double? RamUsed { get; init; }
    public double? RamTotal { get; init; }
    public double? DiskTemp { get; init; }
    public double? BoardTemp { get; init; }
    public double? Fps { get; init; }
    public double? FpsLow { get; init; }
    public double? RamPercent => RamUsed is { } u && RamTotal is { } t && t > 0 ? u / t * 100 : null;
    public double? Value(Part p) => p switch { Part.Cpu => CpuTemp, Part.Gpu => GpuTemp, Part.Disk => DiskTemp, Part.Board => BoardTemp, _ => RamPercent };
}

public sealed class Alert
{
    public long Id { get; set; }
    public long GameId { get; set; }
    public Part Part { get; set; }
    public Level Level { get; set; }
    public double Limit { get; set; }
    public double Peak { get; set; }
    public DateTime StartUtc { get; set; }
    public double Seconds { get; set; }
    public AlertState State { get; set; }
    public bool Seen { get; set; }
}
