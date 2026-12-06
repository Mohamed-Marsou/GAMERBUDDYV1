using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GamerBuddy.Core;

public sealed record GameInfo(string Name, string Genre, string Developer, string Released, string Description, string CoverUrl, string Source);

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

    private GameInfo? Saved(string key) => cache?.Get(key) is { } json ? JsonSerializer.Deserialize<GameInfo>(json) : null;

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
    private static string Clean(string html) => WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " ")).Trim();

    private async Task<GameInfo?> Steam(string name, CancellationToken ct)
    {
        using var search = await Get($"https://store.steampowered.com/api/storesearch/?term={Uri.EscapeDataString(name)}&l=english&cc=US", ct);
        if (search == null) return null;
        var hit = search.RootElement.GetProperty("items").EnumerateArray().FirstOrDefault(i => Matches(name, S(i, "name")));
        if (hit.ValueKind != JsonValueKind.Object) return null;
        var id = hit.GetProperty("id").GetInt64();
        using var details = await Get($"https://store.steampowered.com/api/appdetails?appids={id}&l=english", ct);
        if (details == null || !details.RootElement.GetProperty(id.ToString()).TryGetProperty("data", out var d))
            return new GameInfo(Clean(S(hit, "name")), "", "", "", "", "", "Steam");
        var genre = d.TryGetProperty("genres", out var g) ? string.Join(", ", g.EnumerateArray().Take(3).Select(x => S(x, "description"))) : "";
        var dev = d.TryGetProperty("developers", out var dv) ? string.Join(", ", dv.EnumerateArray().Take(2).Select(x => x.GetString())) : "";
        var date = d.TryGetProperty("release_date", out var rd) ? S(rd, "date") : "";
        return new GameInfo(Clean(S(d, "name")), genre, dev, date, Clean(S(d, "short_description")), S(d, "header_image"), "Steam");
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

    /// <summary>Saves a cover. Only https, only images, only up to 5 MB.</summary>
    public async Task<string> DownloadCoverAsync(string url, string folder, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return "";
        if (cache?.Get("cover:" + url) is { } saved && File.Exists(saved)) return saved;
        try
        {
            using var r = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
            var type = r.Content.Headers.ContentType?.MediaType;
            if (!r.IsSuccessStatusCode || type is not ("image/jpeg" or "image/png")) return "";
            if (r.Content.Headers.ContentLength is > 5_000_000) return "";
            var bytes = await r.Content.ReadAsByteArrayAsync(ct);
            if (bytes.Length > 5_000_000) return "";
            var path = Path.Combine(folder, Guid.NewGuid().ToString("N") + (type == "image/png" ? ".png" : ".jpg"));
            await File.WriteAllBytesAsync(path, bytes, ct);
            cache?.Put("cover:" + url, path);
            return path;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException) { return ""; }
    }
}
