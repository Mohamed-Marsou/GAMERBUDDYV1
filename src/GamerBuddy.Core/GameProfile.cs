using System.Text.Json;

namespace GamerBuddy.Core;

/// <summary>What one game does differently. A game without one follows the app's settings.</summary>
public sealed class GameProfile
{
    public bool ShowOverlay { get; set; } = true;
    public bool Alerts { get; set; } = true;
    public bool AlertSound { get; set; } = true;
    public bool Reminders { get; set; } = true;
    public bool CountFps { get; set; } = true;
    public int TimerMinutes { get; set; } = 60;
    public bool TimerSound { get; set; } = true;
    /// <summary>Hours played before Gamer Buddy. They count in totals and stay out of graphs and streaks.</summary>
    public double PastHours { get; set; }
    /// <summary>Null means: use the app's overlay look.</summary>
    public OverlaySettings? Overlay { get; set; }
}

public static class GameSettings
{
    /// <summary>The saved profile, or the app's defaults without saving anything.</summary>
    public static GameProfile ProfileFor(this Settings s, long gameId) =>
        s.Games.TryGetValue(gameId, out var p) ? p : new GameProfile { ShowOverlay = s.Overlay.AutoShow, AlertSound = s.AlertSound };

    public static GameProfile EditProfile(this Settings s, long gameId) =>
        s.Games.TryGetValue(gameId, out var p) ? p : s.Games[gameId] = s.ProfileFor(gameId);

    public static OverlaySettings OverlayFor(this Settings s, long gameId) => s.ProfileFor(gameId).Overlay ?? s.Overlay;

    public static OverlaySettings Copy(this OverlaySettings o) => JsonSerializer.Deserialize<OverlaySettings>(JsonSerializer.Serialize(o))!;
}

/// <summary>Turns a 0..1 position into screen coordinates, keeping a margin around the edges.</summary>
public static class Placement
{
    public const double Margin = 14;

    public static (double Left, double Top) ToPoint(double posX, double posY, double width, double height, double screenWidth, double screenHeight) =>
        (Margin + Math.Clamp(posX, 0, 1) * Math.Max(0, screenWidth - width - Margin * 2),
         Margin + Math.Clamp(posY, 0, 1) * Math.Max(0, screenHeight - height - Margin * 2));
}
