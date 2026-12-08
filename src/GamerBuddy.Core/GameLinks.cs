using System.Text.RegularExpressions;

namespace GamerBuddy.Core;

/// <summary>Reads what a dropped shortcut points to.</summary>
public static class GameLinks
{
    /// <summary>The Steam app id in "steam://rungameid/123" or "steam.exe -applaunch 123".</summary>
    public static string? SteamId(string text)
    {
        var m = Regex.Match(text ?? "", @"(?i)(?:steam://(?:rungameid|run)/|-applaunch\s+)(\d{1,10})(?!\d)");
        return m.Success ? m.Groups[1].Value : null;
    }

    /// <summary>The Epic app name in "com.epicgames.launcher://apps/NAME?action=launch" (the name may be "a%3Ab%3Ac").</summary>
    public static string? EpicName(string text)
    {
        var m = Regex.Match(text ?? "", @"(?i)com\.epicgames\.launcher://apps/([^?\s]+)");
        return m.Success ? Uri.UnescapeDataString(m.Groups[1].Value).Split(':')[^1] : null;
    }

    /// <summary>The address inside a .url file.</summary>
    public static string? FromUrlFile(string content)
    {
        var m = Regex.Match(content ?? "", @"(?im)^\s*URL\s*=\s*(\S+)");
        return m.Success ? m.Groups[1].Value : null;
    }

    /// <summary>Things a launcher installs that are not games.</summary>
    public static bool NotAGame(string name) =>
        Regex.IsMatch(name ?? "", @"(?i)(redistributable|steamworks|proton|steam linux|steamvr|directx|dedicated server|\bSDK\b|benchmark tool|wallpaper engine|online services|anti.?cheat)")
        // The launchers themselves live in the same folders as their games.
        || Regex.IsMatch((name ?? "").Trim(), @"(?i)^(ea desktop|ea app|ea core|origin|steam|epic games( launcher)?|launcher|riot client|riot vanguard|social club|rockstar games( launcher)?|ubisoft( connect| game launcher)?|battle.?net|gog galaxy|amazon games|common( files)?|support|redist)$");
}
