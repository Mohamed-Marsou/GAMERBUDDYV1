using System.Text.RegularExpressions;

namespace GamerBuddy.Core;

/// <summary>Everything the game page can show about a game, found online once and kept on this PC.</summary>
public sealed class GameDetails
{
    public string SteamAppId { get; set; } = "";
    /// <summary>When we last looked online. Used so a game is not searched again and again.</summary>
    public DateTime? TriedUtc { get; set; }
    public string Short { get; set; } = "";
    public string About { get; set; } = "";
    public string Developer { get; set; } = "";
    public string Publisher { get; set; } = "";
    public string Released { get; set; } = "";
    public string Website { get; set; } = "";
    public int? Rating { get; set; }
    public List<string> Genres { get; set; } = [];
    public List<string> Features { get; set; } = [];
    public string MinRequirements { get; set; } = "";
    public string RecRequirements { get; set; } = "";
    public List<string> ScreenUrls { get; set; } = [];
    public string HeroUrl { get; set; } = "";
    public string PosterUrl { get; set; } = "";
    public string LogoUrl { get; set; } = "";
    // saved pictures on this PC
    public string Hero { get; set; } = "";
    public string Poster { get; set; } = "";
    public string Logo { get; set; } = "";
    public List<string> Shots { get; set; } = [];
    /// <summary>Which picture rules saved these files. Older ones are fetched again, in higher resolution.</summary>
    public int ArtVersion { get; set; }
    public const int CurrentArt = 2;

    public bool HasAnything => About.Length > 0 || Short.Length > 0 || Developer.Length > 0 || Hero.Length > 0 || Poster.Length > 0 || Shots.Count > 0;

    public bool ShouldSearch(DateTime nowUtc) => !HasAnything && (TriedUtc is not { } t || nowUtc - t > TimeSpan.FromDays(3));

    /// <summary>"Needs 8 GB RAM" from a requirements text. Null when it does not say.</summary>
    public static int? RamGb(string requirements)
    {
        var m = Regex.Match(requirements ?? "", @"(?i)(?:memory|ram)[^0-9]{0,20}(\d{1,5})\s*(GB|MB)|(\d{1,5})\s*(GB|MB)\s*(?:of\s*)?RAM");
        if (!m.Success) return null;
        var number = int.Parse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[3].Value);
        var unit = (m.Groups[2].Success ? m.Groups[2].Value : m.Groups[4].Value).ToUpperInvariant();
        return unit == "MB" ? Math.Max(1, number / 1024) : number;
    }

    public static string SteamImage(string appId, string file) => $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/{file}";
}
