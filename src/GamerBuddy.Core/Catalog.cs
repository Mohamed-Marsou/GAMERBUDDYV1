using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GamerBuddy.Core;

public sealed record GameInfo(string Name, string Genre, string Developer, string Released, string Description, string CoverUrl, string Source, GameDetails? Details = null);

/// <summary>Keeps what was fetched, so it is never fetched twice.</summary>
public interface ICache
{
    string? Get(string key);
    void Put(string key, string value);
}

/// <summary>Finds game details: by exe name first, then by folder name. Steam needs no key; RAWG is used only with a key.</summary>
public sealed class Catalog(HttpClient http, string rawgKey = "", ICache? cache = null)
{
    private static readonly string[] SkipFolders = ["bin", "binaries", "win64", "win32", "x64", "x86", "retail", "game", "games", "shipping", "system", "release"];

    public static string CleanName(string raw)
    {
        var s = Regex.Replace(raw, @"(?i)[-_ .]*(win64|win32|x64|x86|shipping|dx11|dx12|vulkan|launcher)(?=$|[-_ .])", " ");
        s = Regex.Replace(s, @"(?<=[a-z])(?=[A-Z])", " ");
        s = Regex.Replace(s, @"(?<=[A-Za-z]{2})(?=\d)", " ");
        s = Regex.Replace(s, @"[_\-.]+|[™®©]", " ");
        return Regex.Replace(s, @"\s+", " ").Trim();
    }

    /// <summary>Names to try, in order: the exe name, then the first folder that says something.</summary>
    public static List<string> Candidates(string exePath)
    {
        var list = new List<string>();
        var exe = CleanName(Path.GetFileNameWithoutExtension(exePath));
        if (exe.Length > 1) list.Add(exe);
        var dir = Path.GetDirectoryName(exePath);
        while (!string.IsNullOrEmpty(dir))
        {
            var name = Path.GetFileName(dir);
            if (name.Length > 1 && !SkipFolders.Contains(name.ToLowerInvariant()))
            {
                var clean = CleanName(name);
                if (clean.Length > 1 && !list.Any(x => Key(x) == Key(clean))) list.Add(clean);
                break;
            }
            dir = Path.GetDirectoryName(dir);
        }
        return list;
    }

    private static string Key(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "");

    public static bool Matches(string asked, string found)
    {
        string a = Key(asked), f = Key(found);
        if (a.Length < 2 || f.Length < 2) return false;
        if (a == f) return true;
        var (shorter, longer) = a.Length < f.Length ? (a, f) : (f, a);
        return shorter.Length >= 5 && longer.Contains(shorter) && (double)shorter.Length / longer.Length >= 0.6;
    }

    public async Task<GameInfo?> FindAsync(string exePath, CancellationToken ct = default)
    {
        var key = "exe:" + exePath.ToLowerInvariant();
        if (Saved(key) is { } known) return known;
        foreach (var name in Candidates(exePath))
            if (await SearchAsync(name, ct) is { } info) return Keep(key, info);
        return null;
    }

    // Answers saved by an older version have no store id and no picture addresses, so they are asked for again.
    private GameInfo? Saved(string key) => cache?.Get(key) is { } json && JsonSerializer.Deserialize<GameInfo>(json) is { } info
        && (info.Source != "Steam" || info.Details?.SteamAppId.Length > 0) ? info : null;

    private GameInfo Keep(string key, GameInfo info)
    {
        cache?.Put(key, JsonSerializer.Serialize(info));
        return info;
    }

    // Only found games are kept: a miss may succeed later, for example after adding a key.
    public async Task<GameInfo?> SearchAsync(string name, CancellationToken ct = default)
    {
        var key = "name:" + Key(name);
        if (Saved(key) is { } known) return known;
        return await FetchAsync(name, ct) is { } info ? Keep(key, info) : null;
    }

    private async Task<GameInfo?> FetchAsync(string name, CancellationToken ct)
    {
        try { if (await Steam(name, ct) is { } s) return s; }
        catch (Exception e) when (Expected(e, ct)) { }
        if (rawgKey.Length == 0) return null;
        try { return await Rawg(name, ct); }
        catch (Exception e) when (Expected(e, ct)) { return null; }
    }

    // A timeout counts as "not found"; a cancel by the caller does not.
    private static bool Expected(Exception e, CancellationToken ct) =>
        e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException
        || (e is TaskCanceledException && !ct.IsCancellationRequested);

    private async Task<JsonDocument?> Get(string url, CancellationToken ct)
    {
        using var r = await http.GetAsync(url, ct);
        return r.StatusCode == HttpStatusCode.OK ? JsonDocument.Parse(await r.Content.ReadAsStringAsync(ct)) : null;
    }

    private static string S(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
    private static string Clean(string html) => Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " ")), @"[ 	]{2,}", " ").Replace(" .", ".").Replace(" ,", ",").Trim();

    private async Task<GameInfo?> Steam(string name, CancellationToken ct)
    {
        using var search = await Get($"https://store.steampowered.com/api/storesearch/?term={Uri.EscapeDataString(name)}&l=english&cc=US", ct);
        if (search == null) return null;
        var hit = search.RootElement.GetProperty("items").EnumerateArray().FirstOrDefault(i => Matches(name, S(i, "name")));
        if (hit.ValueKind != JsonValueKind.Object) return null;
        var id = hit.GetProperty("id").GetInt64();
        return await SteamById(id.ToString(), Clean(S(hit, "name")), ct);
    }

    /// <summary>Everything Steam's store says about one app. Used for Steam imports, where the id is already known.</summary>
    public async Task<GameInfo?> ByIdAsync(string appId, CancellationToken ct = default)
    {
        try { return await SteamById(appId, "", ct); }
        catch (Exception e) when (Expected(e, ct)) { return null; }
    }

    private async Task<GameInfo?> SteamById(string id, string fallbackName, CancellationToken ct)
    {
        using var details = await Get($"https://store.steampowered.com/api/appdetails?appids={id}&l=english", ct);
        if (details == null || !details.RootElement.TryGetProperty(id, out var entry) || !entry.TryGetProperty("data", out var d))
            return fallbackName.Length == 0 ? null : new GameInfo(fallbackName, "", "", "", "", "", "Steam", new GameDetails { SteamAppId = id });
        return ParseSteam(id, d);
    }

    /// <summary>Turns Steam's appdetails data into our own record. Public so it can be tested.</summary>
    public static GameInfo ParseSteam(string id, JsonElement d)
    {
        List<string> Names(string prop, string field, int take) => d.TryGetProperty(prop, out var g) && g.ValueKind == JsonValueKind.Array
            ? g.EnumerateArray().Take(take).Select(x => field.Length == 0 ? x.GetString() ?? "" : S(x, field)).Where(x => x.Length > 0).ToList() : [];
        var genres = Names("genres", "description", 4);
        var devs = Names("developers", "", 2);
        var pubs = Names("publishers", "", 2);
        var date = d.TryGetProperty("release_date", out var rd) ? S(rd, "date") : "";
        string Req(string key) => d.TryGetProperty("pc_requirements", out var pr) && pr.ValueKind == JsonValueKind.Object ? Clean(Regex.Replace(S(pr, key), @"(?i)<br\s*/?>|</li>", "\n")) : "";
        var shots = d.TryGetProperty("screenshots", out var sh) && sh.ValueKind == JsonValueKind.Array ? sh.EnumerateArray().Select(x => S(x, "path_full")).Where(x => x.StartsWith("https://", StringComparison.Ordinal)).Take(8).ToList() : [];
        int? score = d.TryGetProperty("metacritic", out var mc) && mc.ValueKind == JsonValueKind.Object && mc.TryGetProperty("score", out var sc) && sc.TryGetInt32(out var sv) ? sv : null;
        var about = Clean(S(d, "about_the_game"));
        if (about.Length > 1400) about = about[..1400].TrimEnd() + "…";
        var details = new GameDetails
        {
            SteamAppId = id, Short = Clean(S(d, "short_description")), About = about,
            Developer = string.Join(", ", devs), Publisher = string.Join(", ", pubs), Released = date, Website = S(d, "website"), Rating = score,
            Genres = genres, Features = Names("categories", "description", 8).Where(f => f is "Single-player" or "Multi-player" or "Co-op" or "Online Co-op" or "PvP" or "Steam Achievements" or "Full controller support" or "Partial Controller Support" or "Steam Cloud" or "Cross-Platform Multiplayer" or "Remote Play Together").Take(3).ToList(),
            MinRequirements = Req("minimum"), RecRequirements = Req("recommended"), ScreenUrls = shots,
            HeroUrl = GameDetails.SteamImage(id, "library_hero.jpg"), PosterUrl = GameDetails.SteamImage(id, "library_600x900.jpg"), LogoUrl = GameDetails.SteamImage(id, "logo.png"),
        };
        return new GameInfo(Clean(S(d, "name")), string.Join(", ", genres.Take(3)), string.Join(", ", devs), date, details.Short, S(d, "header_image"), "Steam", details);
    }

    private const string AssetBase = "https://shared.akamai.steamstatic.com/store_item_assets/";

    /// <summary>
    /// Asks Steam's public store service (no key) where the sharpest pictures of a game are: the 3840 px wide hero,
    /// the 1200 px box art and full size screenshots. Newer games keep them in folders the fixed addresses miss.
    /// </summary>
    public async Task UpgradeArtAsync(GameDetails d, CancellationToken ct = default)
    {
        if (!long.TryParse(d.SteamAppId, out var id)) return;
        var input = JsonSerializer.Serialize(new { ids = new[] { new { appid = id } }, context = new { language = "english", country_code = "US" }, data_request = new { include_assets = true, include_screenshots = true } });
        try
        {
            using var doc = await Get("https://api.steampowered.com/IStoreBrowseService/GetItems/v1?input_json=" + Uri.EscapeDataString(input), ct);
            if (doc != null) ParseAssets(doc.RootElement, d);
        }
        catch (Exception e) when (Expected(e, ct)) { }
    }

    /// <summary>Reads the store service answer into the picture addresses. Public so it can be tested.</summary>
    public static void ParseAssets(JsonElement root, GameDetails d)
    {
        if (!root.TryGetProperty("response", out var response) || !response.TryGetProperty("store_items", out var items) || items.ValueKind != JsonValueKind.Array) return;
        var item = items.EnumerateArray().FirstOrDefault();
        if (item.ValueKind != JsonValueKind.Object) return;
        if (item.TryGetProperty("assets", out var a))
        {
            var format = S(a, "asset_url_format");
            string Url(params string[] keys)
            {
                foreach (var k in keys)
                    if (S(a, k) is { Length: > 0 } file && format.Contains("${FILENAME}")) return AssetBase + format.Replace("${FILENAME}", file);
                return "";
            }
            if (Url("library_hero_2x", "library_hero") is { Length: > 0 } hero) d.HeroUrl = hero;
            if (Url("library_capsule_2x", "library_capsule") is { Length: > 0 } poster) d.PosterUrl = poster;
        }
        if (item.TryGetProperty("screenshots", out var shots) && shots.TryGetProperty("all_ages_screenshots", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            var urls = list.EnumerateArray().Select(x => S(x, "filename")).Where(f => f.Length > 0 && !f.Contains("..")).Select(f => AssetBase + f).Take(4).ToList();
            if (urls.Count > 0) d.ScreenUrls = urls;
        }
    }

    /// <summary>Saves the hero, box art, logo and a few screenshots to the folder and writes their paths into the details.</summary>
    public async Task SaveImagesAsync(GameDetails d, string folder, CancellationToken ct = default)
    {
        d.Hero = d.HeroUrl.Length > 0 ? await DownloadCoverAsync(d.HeroUrl, folder, ct) : "";
        d.Poster = d.PosterUrl.Length > 0 ? await DownloadCoverAsync(d.PosterUrl, folder, ct) : "";
        d.Logo = d.LogoUrl.Length > 0 ? await DownloadCoverAsync(d.LogoUrl, folder, ct) : "";
        d.Shots = [];
        foreach (var url in d.ScreenUrls.Take(3))
            if (await DownloadCoverAsync(url, folder, ct) is { Length: > 0 } path) d.Shots.Add(path);
        // Older games have no wide hero picture: the first screenshot makes a good banner.
        if (d.Hero.Length == 0 && d.Shots.Count > 0) d.Hero = d.Shots[0];
        d.ArtVersion = GameDetails.CurrentArt;
    }

    private async Task<GameInfo?> Rawg(string name, CancellationToken ct)
    {
        using var doc = await Get($"https://api.rawg.io/api/games?page_size=5&search={Uri.EscapeDataString(name)}&key={Uri.EscapeDataString(rawgKey)}", ct);
        if (doc == null) return null;
        var hit = doc.RootElement.GetProperty("results").EnumerateArray().FirstOrDefault(i => Matches(name, S(i, "name")));
        if (hit.ValueKind != JsonValueKind.Object) return null;
        var genre = hit.TryGetProperty("genres", out var g) ? string.Join(", ", g.EnumerateArray().Take(3).Select(x => S(x, "name"))) : "";
        return new GameInfo(S(hit, "name"), genre, "", S(hit, "released"), "", S(hit, "background_image"), "RAWG");
    }

    /// <summary>Saves a cover. Only https, only images, only up to 8 MB.</summary>
    public async Task<string> DownloadCoverAsync(string url, string folder, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return "";
        if (cache?.Get("cover:" + url) is { } saved && File.Exists(saved)) return saved;
        try
        {
            using var r = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
            var type = r.Content.Headers.ContentType?.MediaType;
            if (!r.IsSuccessStatusCode || type is not ("image/jpeg" or "image/png")) return "";
            if (r.Content.Headers.ContentLength is > 8_000_000) return "";
            var bytes = await r.Content.ReadAsByteArrayAsync(ct);
            if (bytes.Length > 8_000_000) return "";
            var path = Path.Combine(folder, Guid.NewGuid().ToString("N") + (type == "image/png" ? ".png" : ".jpg"));
            await File.WriteAllBytesAsync(path, bytes, ct);
            cache?.Put("cover:" + url, path);
            return path;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException) { return ""; }
    }
}
