using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace GamerBuddy.Core;

/// <summary>A game found on this PC, with where it came from and, when the launcher keeps it, the hours already played.</summary>
public sealed record FoundGame(string Source, string Name, string Exe, string Id, double? Hours);

/// <summary>
/// Looks for installed games in the places every launcher uses: Steam, Epic, GOG, Ubisoft Connect, the EA app, Xbox and the
/// usual game folders on every drive. Hours played are read where the launcher stores them on this PC (Steam, GOG).
/// Epic, Ubisoft and EA do not keep hours locally, so those games come without hours.
/// </summary>
public static class Launchers
{
    // ---------- pure parsing (tested) ----------
    public static FoundGame? EpicFromJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            string S(string name) => r.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
            var name = S("DisplayName");
            var dir = S("InstallLocation");
            var exe = S("LaunchExecutable");
            if (name.Length == 0 || dir.Length == 0 || exe.Length == 0) return null;
            if (r.TryGetProperty("bIsIncompleteInstall", out var inc) && inc.ValueKind == JsonValueKind.True) return null;
            var main = S("MainGameAppName");
            if (main.Length > 0 && main != S("AppName")) return null; // an add-on, not the game
            if (r.TryGetProperty("AppCategories", out var cats) && cats.ValueKind == JsonValueKind.Array)
                if (!cats.EnumerateArray().Any(c => c.ValueKind == JsonValueKind.String && c.GetString() == "games")) return null;
            return new("Epic", name, Path.Combine(dir, exe.Replace('/', '\\')), S("AppName"), null);
        }
        catch (JsonException) { return null; }
    }

    /// <summary>"Games\Assassin's Creed Valhalla" gives the game name from an install folder.</summary>
    public static string NameFromFolder(string folder) =>
        Catalog.CleanName(Path.GetFileName(folder.TrimEnd('\\', '/')));

    private static readonly (string Folder, string Source)[] KnownFolders =
    [
        (@"Program Files\Epic Games", "Epic"),
        (@"Program Files (x86)\Epic Games", "Epic"),
        (@"Epic Games", "Epic"),
        (@"Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games", "Ubisoft Connect"),
        (@"Program Files\Ubisoft\Ubisoft Game Launcher\games", "Ubisoft Connect"),
        (@"Ubisoft Games", "Ubisoft Connect"),
        (@"Program Files\EA Games", "EA app"),
        (@"Program Files (x86)\EA Games", "EA app"),
        (@"Program Files\Electronic Arts", "EA app"),
        (@"Program Files (x86)\Origin Games", "EA app"),
        (@"EA Games", "EA app"),
        (@"GOG Games", "GOG"),
        (@"Program Files (x86)\GOG Galaxy\Games", "GOG"),
        (@"XboxGames", "Xbox"),
        (@"Program Files\Rockstar Games", "Rockstar"),
        (@"Program Files\Riot Games", "Riot"),
        (@"Riot Games", "Riot"),
        (@"Program Files (x86)\Battle.net", "Battle.net"),
        (@"Program Files\Amazon Games\Library", "Amazon Games"),
        (@"SteamLibrary\steamapps\common", "Steam"),
        (@"Games", "Other"),
        (@"Program Files\Games", "Other"),
    ];

    public static IReadOnlyList<(string Folder, string Source)> Folders => KnownFolders;

    /// <summary>Which launcher a path belongs to, going by the usual folder names.</summary>
    public static string SourceOf(string path)
    {
        foreach (var (folder, source) in KnownFolders.OrderByDescending(k => k.Folder.Length))
            if (path.Contains("\\" + folder + "\\", StringComparison.OrdinalIgnoreCase)) return source;
        return "Other";
    }

    // ---------- the scan ----------
    public static List<FoundGame> ScanAll(string? steamRoot, Action<string>? progress = null)
    {
        var found = new List<FoundGame>();
        void Add(IEnumerable<FoundGame> items) { foreach (var f in items) if (File.Exists(f.Exe) || f.Exe.Length > 0) found.Add(f); }

        progress?.Invoke("Steam");
        if (steamRoot != null)
        {
            var hours = SteamHours(steamRoot);
            Add(Steam.Scan(steamRoot).Select(s => new FoundGame("Steam", s.Game.Name, s.Exe, s.Game.AppId, hours.TryGetValue(s.Game.AppId, out var m) ? m / 60.0 : null)));
        }
        progress?.Invoke("Epic Games");
        Add(Epic());
        progress?.Invoke("GOG");
        Add(Gog());
        progress?.Invoke("Ubisoft Connect");
        Add(Ubisoft());
        progress?.Invoke("EA, Xbox and the usual game folders");
        Add(FolderScan());

        // One entry per game file. The launcher's own record wins over a guess from the folder.
        return found.Where(f => f.Exe.Length > 0)
            .GroupBy(f => f.Exe.ToLowerInvariant()).Select(g => g.OrderBy(f => f.Source == "Other" ? 1 : 0).First())
            .GroupBy(f => Regex.Replace(f.Name.ToLowerInvariant(), "[^a-z0-9]", "")).Select(g => g.OrderByDescending(f => f.Hours.HasValue).ThenBy(f => f.Source == "Other" ? 1 : 0).First())
            .OrderBy(f => f.Source).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static string? SteamRoot()
    {
        var reg = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        foreach (var c in new[] { reg?.Replace('/', '\\'), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam") })
            if (!string.IsNullOrEmpty(c) && Directory.Exists(c)) return c;
        return null;
    }

    /// <summary>Minutes played per Steam app id, from Steam's own file on this PC.</summary>
    public static Dictionary<string, double> SteamHours(string steamRoot)
    {
        var result = new Dictionary<string, double>();
        try
        {
            var users = Path.Combine(steamRoot, "userdata");
            if (!Directory.Exists(users)) return result;
            foreach (var file in Directory.EnumerateFiles(users, "localconfig.vdf", SearchOption.AllDirectories))
                foreach (var (id, minutes) in Steam.Playtimes(File.ReadAllText(file)))
                    result[id] = Math.Max(minutes, result.GetValueOrDefault(id));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return result;
    }

    private static IEnumerable<FoundGame> Epic()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests");
        if (!Directory.Exists(folder)) yield break;
        foreach (var file in Directory.EnumerateFiles(folder, "*.item"))
        {
            FoundGame? g = null;
            try { g = EpicFromJson(File.ReadAllText(file)); } catch (IOException) { }
            if (g != null) yield return g;
        }
    }

    private static IEnumerable<FoundGame> Gog()
    {
        var hours = GogHours();
        using var games = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games");
        if (games == null) yield break;
        foreach (var id in games.GetSubKeyNames())
        {
            using var k = games.OpenSubKey(id);
            var name = k?.GetValue("gameName") as string;
            var dir = k?.GetValue("path") as string;
            var exe = k?.GetValue("exe") as string ?? k?.GetValue("exeFile") as string;
            if (name == null || dir == null || exe == null) continue;
            if (!Path.IsPathRooted(exe)) exe = Path.Combine(dir, exe);
            yield return new("GOG", name, exe, id, hours.TryGetValue("gog_" + id, out var m) ? m / 60.0 : null);
        }
    }

    /// <summary>Minutes per GOG release key, read from a copy of GOG Galaxy's database.</summary>
    private static Dictionary<string, double> GogHours()
    {
        var result = new Dictionary<string, double>();
        var db = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GOG.com", "Galaxy", "storage", "galaxy-2.0.db");
        if (!File.Exists(db)) return result;
        var copy = Path.Combine(Path.GetTempPath(), "gb-galaxy-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            File.Copy(db, copy, true);
            using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = copy, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "SELECT releaseKey, SUM(minutesInGame) FROM GameTimes GROUP BY releaseKey";
            using var r = cmd.ExecuteReader();
            while (r.Read()) if (!r.IsDBNull(0) && !r.IsDBNull(1)) result[r.GetString(0)] = r.GetDouble(1);
        }
        catch (Exception e) when (e is IOException or SqliteException or UnauthorizedAccessException) { }
        finally { try { File.Delete(copy); } catch (IOException) { } }
        return result;
    }

    private static IEnumerable<FoundGame> Ubisoft()
    {
        using var installs = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs");
        if (installs == null) yield break;
        foreach (var id in installs.GetSubKeyNames())
        {
            using var k = installs.OpenSubKey(id);
            var dir = (k?.GetValue("InstallDir") as string)?.Replace('/', '\\');
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
            var exe = BiggestExe(dir);
            if (exe != null) yield return new("Ubisoft Connect", NameFromFolder(dir), exe, id, null);
        }
    }

    private static string? BiggestExe(string dir)
    {
        try { return Steam.PickExe(Directory.EnumerateFiles(dir, "*.exe", SearchOption.AllDirectories).Take(400).Select(f => (f, new FileInfo(f).Length))); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    private static IEnumerable<FoundGame> FolderScan()
    {
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
            foreach (var (folder, source) in KnownFolders)
            {
                var root = Path.Combine(drive.RootDirectory.FullName, folder);
                if (!Directory.Exists(root)) continue;
                IEnumerable<string> children;
                try { children = Directory.EnumerateDirectories(root).ToList(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
                foreach (var dir in children)
                {
                    var name = Path.GetFileName(dir);
                    if (name.StartsWith('.') || name is "Launcher" or "Common Files" or "DirectXRedist" or "Redist" or "Redistributables" or ".egstore") continue;
                    var exe = BiggestExe(dir);
                    if (exe != null) yield return new(source, NameFromFolder(dir), exe, "", null);
                }
            }
    }
}
