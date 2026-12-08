using System.Text.RegularExpressions;

namespace GamerBuddy.Core;

public sealed record SteamGame(string AppId, string Name, string InstallDir);

/// <summary>Reads Steam's own text files so installed games can be added in one click. No login, no network.</summary>
public static partial class Steam
{
    [GeneratedRegex("\"(?<k>[^\"]+)\"\\s+\"(?<v>(?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex Pair();

    private static string Unescape(string s) => s.Replace("\\\\", "\\").Replace("\\\"", "\"");

    public static List<string> LibraryPaths(string libraryFoldersVdf) =>
        Pair().Matches(libraryFoldersVdf).Where(m => m.Groups["k"].Value == "path").Select(m => Unescape(m.Groups["v"].Value)).Distinct().ToList();

    public static SteamGame? Manifest(string acf)
    {
        string? Get(string key) => Pair().Matches(acf).FirstOrDefault(m => m.Groups["k"].Value.Equals(key, StringComparison.OrdinalIgnoreCase)) is { Success: true } m ? Unescape(m.Groups["v"].Value) : null;
        var (id, name, dir) = (Get("appid"), Get("name"), Get("installdir"));
        return id == null || name == null || dir == null ? null : new(id, name, dir);
    }

    /// <summary>Minutes played per app id, from Steam's localconfig.vdf.</summary>
    public static Dictionary<string, double> Playtimes(string localConfig)
    {
        var result = new Dictionary<string, double>();
        var root = Vdf.Parse(localConfig);
        var apps = Vdf.Dig(root, "UserLocalConfigStore/Software/Valve/Steam/apps") ?? Vdf.Dig(root, "UserLocalConfigStore/Software/valve/Steam/Apps");
        if (apps == null) return result;
        foreach (var (id, node) in apps)
            if (node is Dictionary<string, object> app && app.TryGetValue("Playtime", out var v) && v is string text && double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var minutes) && minutes > 0)
                result[id] = minutes;
        return result;
    }

    private static readonly Regex NotTheGame = new(@"(?i)(crash|redist|vcredist|dxsetup|dotnet|setup|unins|installer|launcher_helper|eac|battleye|webhelper|cef|ue4prereq|prereq|helper|updater|bootstrap)", RegexOptions.Compiled);

    /// <summary>The main exe of an install folder: the biggest one that is not a helper or installer.</summary>
    public static string? PickExe(IEnumerable<(string Path, long Size)> exes) =>
        exes.Where(e => !NotTheGame.IsMatch(System.IO.Path.GetFileName(e.Path)))
            .OrderBy(e => Launchers.IsLauncherExe(e.Path) ? 1 : 0).ThenByDescending(e => e.Size).Select(e => e.Path).FirstOrDefault();

    /// <summary>Everything installed, found from the Steam folder. Safe to call when Steam is not there.</summary>
    public static List<(SteamGame Game, string Exe)> Scan(string steamRoot)
    {
        var found = new List<(SteamGame, string)>();
        try
        {
            var vdf = System.IO.Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
            var libs = File.Exists(vdf) ? LibraryPaths(File.ReadAllText(vdf)) : [];
            if (!libs.Contains(steamRoot, StringComparer.OrdinalIgnoreCase)) libs.Add(steamRoot);
            foreach (var lib in libs)
            {
                var apps = System.IO.Path.Combine(lib, "steamapps");
                if (!Directory.Exists(apps)) continue;
                foreach (var acf in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
                {
                    var game = Manifest(File.ReadAllText(acf));
                    if (game == null || NotTheGame.IsMatch(game.Name) && game.Name.Contains("Redistributable", StringComparison.OrdinalIgnoreCase)) continue;
                    var dir = System.IO.Path.Combine(apps, "common", game.InstallDir);
                    if (!Directory.Exists(dir)) continue;
                    var exes = Directory.EnumerateFiles(dir, "*.exe", SearchOption.AllDirectories).Take(400).Select(f => (f, new FileInfo(f).Length));
                    if (PickExe(exes) is { } exe) found.Add((game, exe));
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return found;
    }
}
