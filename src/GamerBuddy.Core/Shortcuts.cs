namespace GamerBuddy.Core;

public enum ShortcutScope { Global, App }

public sealed class ShortcutSetting
{
    public bool Enabled { get; set; } = true;
    /// <summary>Null means the default keys.</summary>
    public string? Keys { get; set; }
}

public sealed record ShortcutDef(string Id, string Name, string Description, string DefaultKeys, ShortcutScope Scope, bool Fixed = false);

/// <summary>Every shortcut, its keys and whether it is on. Global ones work over a game; app ones only inside the window.</summary>
public static class Shortcuts
{
    public static readonly IReadOnlyList<ShortcutDef> All =
    [
        new("h", "Show or hide the stats", "Turns the in-game stats overlay on or off.", "Ctrl+Shift+H", ShortcutScope.Global),
        new("o", "Dismiss the newest pop-up", "Same as pressing OK, without taking focus from the game.", "Ctrl+Shift+O", ShortcutScope.Global),
        new("m", "Mute alerts for this session", "Silences heat and memory alerts until the next game starts.", "Ctrl+Shift+M", ShortcutScope.Global),
        new("r", "Pause or resume reminders", "Water, walk and eye breaks.", "Ctrl+Shift+R", ShortcutScope.Global),
        new("t", "Start or stop the session timer", "Uses the length you set on the game page.", "Ctrl+Shift+T", ShortcutScope.Global),
        new("k", "Mark this moment", "Drops a marker on the session, for example \"stutter here\".", "Ctrl+Shift+K", ShortcutScope.Global),
        new("g", "Open or hide Gamer Buddy", "Brings the app forward, or back to the tray.", "Ctrl+Shift+G", ShortcutScope.Global),
        new("esc", "Close menus and dialogs", "Closes the open dialog, or goes back one step.", "Esc", ShortcutScope.App),
        new("nav", "Jump between pages", "1 Home, 2 Library, 3 Health, 4 Recap, 5 Keys, 6 Settings.", "Ctrl+1-6", ShortcutScope.App, true),
        new("find", "Search games and actions", "Opens the search box from any screen.", "Ctrl+K", ShortcutScope.App),
        new("help", "Show this page", "From anywhere inside the app.", "Shift+/", ShortcutScope.App),
    ];

    public static ShortcutDef Get(string id) => All.First(d => d.Id == id);

    public static bool IsOn(Settings s, ShortcutDef d) => !s.Shortcuts.TryGetValue(d.Id, out var x) || x.Enabled;

    public static string KeysFor(Settings s, ShortcutDef d) =>
        d.Fixed ? d.DefaultKeys : s.Shortcuts.TryGetValue(d.Id, out var x) && !string.IsNullOrWhiteSpace(x.Keys) ? x.Keys : d.DefaultKeys;

    public static void SetOn(Settings s, string id, bool on)
    {
        if (!s.Shortcuts.TryGetValue(id, out var x)) s.Shortcuts[id] = x = new ShortcutSetting();
        x.Enabled = on;
    }

    public static void SetKeys(Settings s, string id, string? keys)
    {
        if (!s.Shortcuts.TryGetValue(id, out var x)) s.Shortcuts[id] = x = new ShortcutSetting();
        x.Keys = keys;
    }

    /// <summary>Keys as the caps to draw, for example ["Ctrl","Shift","H"]. "Shift+/" is shown as "?".</summary>
    public static string[] Caps(string keys) => keys == "Shift+/" ? ["?"] : keys.Split('+');

    public static string Pretty(string keys) => string.Join(" + ", Caps(keys));

    /// <summary>"Ctrl+Shift+H" to modifiers (Win32 values) and a virtual key. Null if it cannot be a hotkey.</summary>
    public static (uint Modifiers, uint Key)? Parse(string keys)
    {
        uint mods = 0;
        string? key = null;
        foreach (var part in keys.Split('+', StringSplitOptions.TrimEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "alt": mods |= 0x1; break;
                case "ctrl": mods |= 0x2; break;
                case "shift": mods |= 0x4; break;
                case "win": mods |= 0x8; break;
                default: key = part; break;
            }
        }
        if (key == null) return null;
        var vk = VirtualKey(key);
        return vk == 0 ? null : (mods, vk);
    }

    public static uint VirtualKey(string key)
    {
        if (key.Length == 1 && char.IsAsciiLetter(key[0])) return char.ToUpperInvariant(key[0]);
        if (key.Length == 1 && char.IsAsciiDigit(key[0])) return key[0];
        if (key.Equals("Esc", StringComparison.OrdinalIgnoreCase)) return 0x1B;
        if (key == "/") return 0xBF;
        if (key.Length is 2 or 3 && (key[0] == 'F' || key[0] == 'f') && int.TryParse(key[1..], out var f) && f is >= 1 and <= 12) return (uint)(0x70 + f - 1);
        return 0;
    }

    /// <summary>Builds the text for a key press, in the same form the defaults use.</summary>
    public static string Format(bool ctrl, bool shift, bool alt, string key)
    {
        var parts = new List<string>();
        if (ctrl) parts.Add("Ctrl");
        if (shift) parts.Add("Shift");
        if (alt) parts.Add("Alt");
        parts.Add(key);
        return string.Join('+', parts);
    }

    /// <summary>Name of another shortcut of the same scope that already uses these keys, if any.</summary>
    public static string? Conflict(Settings s, string id, string keys)
    {
        var mine = Get(id);
        foreach (var other in All)
            if (other.Id != id && other.Scope == mine.Scope && IsOn(s, other) && string.Equals(KeysFor(s, other), keys, StringComparison.OrdinalIgnoreCase))
                return other.Name;
        return null;
    }

    /// <summary>A global shortcut needs a modifier, so it cannot swallow normal typing inside a game.</summary>
    public static bool ValidGlobal(string keys) => Parse(keys) is { Modifiers: not 0 };
}
