using System.Text.Json;

namespace GamerBuddy.Core;

/// <summary>A newer version and the page to get it from.</summary>
public sealed record Update(string Version, string Page);

/// <summary>Reads the newest release from the project's public releases page on GitHub.</summary>
public static class Updates
{
    public const string Repository = "Mohamed-Marsou/GAMERBUDDYV1";
    public static string Address => $"https://api.github.com/repos/{Repository}/releases/latest";
    private static string Pages => $"https://github.com/{Repository}/";

    /// <summary>The release in the answer, only when it is newer than this copy and its page is ours.</summary>
    public static Update? Newer(string current, string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            if (!r.TryGetProperty("tag_name", out var tag) || !r.TryGetProperty("html_url", out var url)) return null;
            var number = tag.GetString()?.TrimStart('v', 'V') ?? "";
            var page = url.GetString() ?? "";
            if (!System.Version.TryParse(number, out var found) || !System.Version.TryParse(current, out var mine)) return null;
            if (!page.StartsWith(Pages, StringComparison.OrdinalIgnoreCase)) return null;
            return Full(found) > Full(mine) ? new Update(number, page) : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return null; }
    }

    // "0.1" and "0.1.0" are the same version.
    private static System.Version Full(System.Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));
}
