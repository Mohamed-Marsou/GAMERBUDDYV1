namespace GamerBuddy.Core;

public enum Gender { Male, Female, Unspecified }
public enum AppTheme { System, Dark, Light }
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

/// <summary>The stats shown over a game: what, where and how they look.</summary>
public sealed class OverlaySettings
{
    public bool AutoShow { get; set; } = true;
    /// <summary>"full" (one line each), "slim" (one row) or "fps".</summary>
    public string Layout { get; set; } = "full";
    /// <summary>Where the box sits, from 0 (left or top) to 1 (right or bottom).</summary>
    public double PosX { get; set; }
    public double PosY { get; set; }
    public List<string> Items { get; set; } = ["fps", "low", "gpu", "cpu", "ram", "time"];
    public string Font { get; set; } = "Bahnschrift";
    public string Color { get; set; } = "#FFFFFF";
    public double Size { get; set; } = 16;
    /// <summary>How dark the box behind the numbers is. 0 is fully transparent, which is the default.</summary>
    public double Back { get; set; }
    public bool RedWhenHot { get; set; } = true;

    public static readonly string[] AllItems = ["fps", "low", "gpu", "cpu", "ram", "vram", "time"];
    public static readonly string[] Fonts = ["Bahnschrift", "Segoe UI", "Consolas", "Impact"];
    public static readonly string[] Colors = ["#FFFFFF", "#C8FF3D", "#4FD8FF", "#FFB547", "#FF7BC8", "#B7A3FF"];

    /// <summary>The items to draw, in order, for the chosen layout.</summary>
    public List<string> Visible() => Layout switch
    {
        "fps" => ["fps"],
        "slim" => AllItems.Where(i => Items.Contains(i) && i is not ("low" or "vram")).ToList(),
        _ => AllItems.Where(Items.Contains).ToList(),
    };

    /// <summary>Keeps values that come from a saved file or the screen inside what the app can draw.</summary>
    public OverlaySettings Clean()
    {
        Layout = Layout is "slim" or "fps" ? Layout : "full";
        PosX = Math.Clamp(PosX, 0, 1);
        PosY = Math.Clamp(PosY, 0, 1);
        Items = AllItems.Where((Items ?? []).Contains).ToList();
        Font = Fonts.Contains(Font) ? Font : Fonts[0];
        Color = Colors.Contains(Color) ? Color : Colors[0];
        Size = Math.Clamp(Size, 11, 28);
        Back = Math.Clamp(Back, 0, 0.9);
        return this;
    }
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
    /// <summary>Look through the launchers when the Library opens, and add new games without asking.</summary>
    public bool AutoAddGames { get; set; } = true;
    /// <summary>Games the player removed or undid. They are never added again by themselves.</summary>
    public List<string> DismissedGames { get; set; } = [];
    /// <summary>No animations in the app while a game runs.</summary>
    public bool EcoMode { get; set; } = true;
    /// <summary>Play time the player aims for in a day, in minutes. 0 is off.</summary>
    public int DailyBudgetMinutes { get; set; } = 120;
    public string BudgetNudgedOn { get; set; } = "";
    /// <summary>Health checklist steps the player ticked, with when.</summary>
    public Dictionary<string, DateTime> DoneSteps { get; set; } = new();
    public DateTime? AdviceSnoozedUntilUtc { get; set; }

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
    public DateTime? AddedUtc { get; set; }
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
