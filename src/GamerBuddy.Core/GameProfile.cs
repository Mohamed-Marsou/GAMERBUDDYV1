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

/// <summary>Turns a position on screen into "nearest corner plus distance" and back.</summary>
public static class Placement
{
    public static (Corner Corner, double X, double Y) From(double left, double top, double width, double height, double screenWidth, double screenHeight)
    {
        var right = left + width / 2 > screenWidth / 2;
        var bottom = top + height / 2 > screenHeight / 2;
        var x = Math.Clamp(right ? screenWidth - left - width : left, 0, Math.Max(0, screenWidth - width));
        var y = Math.Clamp(bottom ? screenHeight - top - height : top, 0, Math.Max(0, screenHeight - height));
        var corner = bottom ? right ? Corner.BottomRight : Corner.BottomLeft : right ? Corner.TopRight : Corner.TopLeft;
        return (corner, Math.Round(x), Math.Round(y));
    }

    public static (double Left, double Top) ToPoint(Corner corner, double x, double y, double width, double height, double screenWidth, double screenHeight) =>
        (corner is Corner.TopLeft or Corner.BottomLeft ? x : screenWidth - width - x,
         corner is Corner.TopLeft or Corner.TopRight ? y : screenHeight - height - y);
}
