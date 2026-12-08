using System.Text.RegularExpressions;
using GamerBuddy.Core;

namespace GamerBuddy.App;

/// <summary>Adding, finding and decorating games. Works with or without a window.</summary>
public sealed partial class App
{
    private readonly HashSet<long> _enriching = [];
    private Task<List<FoundGame>>? _scan;

    private static string Key(string name) => Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]", "");

    public bool Scanning => _scan is { IsCompleted: false };

    /// <summary>Every game the launchers know about. Two callers share one scan.</summary>
    public Task<List<FoundGame>> ScanAsync()
    {
        if (_scan is { IsCompleted: false }) return _scan;
        var root = Launchers.SteamRoot();
        return _scan = Task.Run(() => Launchers.ScanAll(root).Where(f => !GameLinks.NotAGame(f.Name) && File.Exists(f.Exe)).ToList());
    }

    /// <summary>Found games that are not in the library yet.</summary>
    public List<FoundGame> New(IEnumerable<FoundGame> found, bool includeDismissed = false)
    {
        var games = Store.Games();
        var exes = games.Select(g => g.ExePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var names = games.Select(g => Key(g.Name)).ToHashSet();
        var ids = games.Select(g => g.Details?.SteamAppId ?? "").Where(x => x.Length > 0).ToHashSet();
        var dismissed = Settings.DismissedGames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return found.Where(f => !exes.Contains(f.Exe) && !names.Contains(Key(f.Name))
            && !(f.Source == "Steam" && ids.Contains(f.Id)) && (includeDismissed || !dismissed.Contains(f.Exe))).ToList();
    }

    public Game AddFound(FoundGame f)
    {
        if (Store.FindByExe(f.Exe) is { } known) return known;
        var game = new Game { Name = f.Name, ExePath = f.Exe, Source = f.Source };
        if (f.Source == "Steam" && f.Id.Length > 0) game.Details = new GameDetails { SteamAppId = f.Id };
        Store.Save(game);
        if (f.Hours is > 0 and var hours) { Settings.EditProfile(game.Id).PastHours = Math.Round(hours, 1); }
        Settings.DismissedGames.RemoveAll(x => string.Equals(x, f.Exe, StringComparison.OrdinalIgnoreCase));
        Save();
        _ = EnrichThenTellAsync(game.Id);
        return game;
    }

    /// <summary>Adds one game from its file. The name is a first guess; the store lookup improves it a moment later.</summary>
    public Game AddExe(string exe, string? name = null)
    {
        if (Store.FindByExe(exe) is { } known) return known;
        var game = new Game { Name = name is { Length: > 1 } ? name : Catalog.Candidates(exe).LastOrDefault() ?? Path.GetFileNameWithoutExtension(exe), ExePath = exe };
        var source = Launchers.SourceOf(exe);
        game.Source = exe.Contains(@"\steamapps\", StringComparison.OrdinalIgnoreCase) ? "Steam" : source == "Other" ? "" : source;
        Store.Save(game);
        Settings.DismissedGames.RemoveAll(x => string.Equals(x, exe, StringComparison.OrdinalIgnoreCase));
        Save();
        _ = EnrichThenTellAsync(game.Id, lookUpByFile: true);
        return game;
    }

    /// <summary>A picked file: a program, a shortcut to one, or a Steam or Epic internet shortcut.</summary>
    public async Task<(Game? Game, bool Added, string Message)> AddFileAsync(string path, string? name = null)
    {
        try
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            string target = path, extra = "";
            if (ext == ".lnk") (target, extra) = ReadShortcut(path);
            else if (ext == ".url") extra = GameLinks.FromUrlFile(await File.ReadAllTextAsync(path)) ?? "";

            if (GameLinks.SteamId(extra) is { } steamId) return await AddFromScanAsync(f => f.Source == "Steam" && f.Id == steamId, Path.GetFileNameWithoutExtension(path));
            if (GameLinks.EpicName(extra) is { } epic) return await AddFromScanAsync(f => f.Source == "Epic" && f.Id == epic, Path.GetFileNameWithoutExtension(path));

            if (!target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(target))
                return (null, false, $"{Path.GetFileName(path)} does not point to a game I can open. Pick the game's .exe file or its shortcut.");
            if (Store.FindByExe(target) is { } known) return (known, false, $"{known.Name} is already in your library.");
            var game = AddExe(target, name);
            // A shortcut usually carries the game's real name.
            if (ext == ".lnk" && Path.GetFileNameWithoutExtension(path) is { Length: > 2 } label)
            {
                game.Name = Regex.Replace(label, @"(?i)\s*-\s*(shortcut|raccourci)(\s*\(\d+\))?$", "").Trim();
                Store.Save(game);
            }
            return (game, true, $"{game.Name} is in your library.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            Log(e);
            return (null, false, $"Windows would not let me read {Path.GetFileName(path)}.");
        }
    }

    private async Task<(Game?, bool, string)> AddFromScanAsync(Func<FoundGame, bool> match, string label)
    {
        var found = (await ScanAsync()).FirstOrDefault(match);
        if (found == null) return (null, false, $"I could not find where {label} is installed. Pick its .exe file instead.");
        if (!New([found], includeDismissed: true).Any())
            return (Store.Games().FirstOrDefault(g => string.Equals(g.ExePath, found.Exe, StringComparison.OrdinalIgnoreCase) || Key(g.Name) == Key(found.Name)), false, $"{found.Name} is already in your library.");
        var game = AddFound(found);
        return (game, true, $"{game.Name} is in your library.");
    }

    /// <summary>Where a Windows shortcut points, and with which arguments.</summary>
    private static (string Target, string Arguments) ReadShortcut(string path)
    {
        var type = Type.GetTypeFromProgID("WScript.Shell");
        if (type == null) return (path, "");
        dynamic shell = Activator.CreateInstance(type)!;
        dynamic link = shell.CreateShortcut(path);
        return ((string)link.TargetPath, (string)link.Arguments);
    }

    public void RemoveGame(long id)
    {
        var game = Store.Games().FirstOrDefault(g => g.Id == id);
        if (game == null) return;
        Settings.DismissedGames.Add(game.ExePath);
        Settings.Games.Remove(id);
        if (Engine.Current?.Id == id) Engine.Forget();
        Store.DeleteGame(id);
        Save();
    }

    private async Task EnrichThenTellAsync(long id, bool lookUpByFile = false)
    {
        if (await EnrichAsync(id, lookUpByFile)) Push("changed");
    }

    /// <summary>
    /// Looks a game up on Steam's public store (no key) once, and keeps the facts and sharp pictures on this PC.
    /// Returns true when something changed.
    /// </summary>
    public async Task<bool> EnrichAsync(long id, bool lookUpByFile = false, bool force = false)
    {
        var game = Store.Games().FirstOrDefault(g => g.Id == id);
        if (game == null || !_enriching.Add(id)) return false;
        try
        {
            var d = game.Details ?? new GameDetails();
            var haveArt = d.ArtVersion >= GameDetails.CurrentArt && File.Exists(d.Hero);
            if (!force && (haveArt || d.TriedUtc is { } tried && DateTime.UtcNow - tried < TimeSpan.FromHours(6) && d.ArtVersion >= GameDetails.CurrentArt)) return false;

            var catalog = Catalog;
            var info = d.SteamAppId.Length > 0 ? await catalog.ByIdAsync(d.SteamAppId)
                : lookUpByFile && File.Exists(game.ExePath) ? await catalog.FindAsync(game.ExePath) ?? await catalog.SearchAsync(game.Name) : await catalog.SearchAsync(game.Name);
            // The game may have been removed or changed while we waited.
            game = Store.Games().FirstOrDefault(g => g.Id == id);
            if (game == null) return false;

            if (info?.Details is { } fresh)
            {
                await catalog.UpgradeArtAsync(fresh);
                await catalog.SaveImagesAsync(fresh, Store.CoverFolder);
                fresh.TriedUtc = DateTime.UtcNow;
                // Keep older pictures when a download failed this time.
                if (fresh.Hero.Length == 0) fresh.Hero = d.Hero;
                if (fresh.Poster.Length == 0) fresh.Poster = d.Poster;
                if (fresh.Logo.Length == 0) fresh.Logo = d.Logo;
                game = Store.Games().FirstOrDefault(g => g.Id == id);
                if (game == null) return false;
                game.Details = fresh;
                if (lookUpByFile && info.Name.Length > 0 && Catalog.Matches(game.Name, info.Name)) game.Name = info.Name;
                if (game.Genre.Length == 0) game.Genre = info.Genre;
                if (game.Developer.Length == 0) game.Developer = info.Developer;
                if (game.Released.Length == 0) game.Released = info.Released;
                if (game.Cover.Length == 0) game.Cover = await catalog.DownloadCoverAsync(info.CoverUrl, Store.CoverFolder);
            }
            else
            {
                d.TriedUtc = DateTime.UtcNow;
                d.ArtVersion = GameDetails.CurrentArt;
                game.Details = d;
            }
            Store.Save(game);
            return true;
        }
        catch (Exception e) { Log(e); return false; }
        finally { _enriching.Remove(id); }
    }

    /// <summary>Once after an upgrade, and for anything still missing: fetch sharper pictures in the background.</summary>
    private async Task RefreshArtAsync()
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2));
            foreach (var id in Store.Games().Select(g => g.Id).ToList())
            {
                if (Quitting) return;
                if (await EnrichAsync(id)) Push("changed");
            }
        }
        catch (Exception e) { Log(e); }
    }
}
