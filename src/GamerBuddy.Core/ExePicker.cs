using System.Text.RegularExpressions;

namespace GamerBuddy.Core;

/// <summary>One program in a game's folder: its path, size and the product name written inside it.</summary>
public sealed record ExeFile(string Path, long Size, string Product);

/// <summary>
/// Guesses which program in a folder starts the game. Only the folder itself is read, never what is inside its
/// subfolders. The player always confirms the guess.
/// </summary>
public static class ExePicker
{
    private static readonly Regex NotTheGame = new(@"(?i)(crash|redist|dxsetup|dotnet|setup|unins|install|helper|updater|bootstrapper|prereq|webhelper|cefprocess|easyanticheat|^eac|beservice|battleye|activation|cleanup|touchup|report)", RegexOptions.Compiled);

    /// <summary>The programs directly in the folder.</summary>
    public static List<ExeFile> Read(string folder)
    {
        try
        {
            return Directory.EnumerateFiles(folder, "*.exe", SearchOption.TopDirectoryOnly).Take(200).Select(f =>
            {
                string product;
                try { product = System.Diagnostics.FileVersionInfo.GetVersionInfo(f).ProductName?.Trim() ?? ""; }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { product = ""; }
                return new ExeFile(f, new FileInfo(f).Length, product);
            }).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    private static string Key(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "");

    /// <summary>"Red Dead Redemption 2" gives "rdr2".</summary>
    private static string Initials(string name) =>
        string.Concat(Regex.Matches(name, @"\d+|[A-Za-z]+").Select(m => char.IsDigit(m.Value[0]) ? m.Value : m.Value[..1])).ToLowerInvariant();

    private static int Score(string folderName, ExeFile exe, long biggest)
    {
        var file = System.IO.Path.GetFileNameWithoutExtension(exe.Path);
        var (name, key, product) = (Key(folderName), Key(Catalog.CleanName(file)), Key(exe.Product));
        var raw = Key(file);
        var initials = Initials(folderName);
        var score = 0;
        if (raw == name || key == name) score += 100;
        else if (initials.Length > 1 && (raw == initials || key == initials)) score += 80;
        else if (key.Length > 2 && name.Length > 2 && (name.Contains(key) || key.Contains(name))) score += 55;
        else if (initials.Length > 2 && raw.Contains(initials)) score += 40;
        if (product.Length > 2 && name.Length > 2 && (product.Contains(name) || name.Contains(product))) score += 30;
        if (biggest > 0) score += (int)(25 * exe.Size / (double)biggest);
        if (Launchers.IsLauncherExe(exe.Path) || file.StartsWith("Play", StringComparison.OrdinalIgnoreCase)) score -= 30;
        return score;
    }

    /// <summary>The likely game files, best first. Installers and other helpers are left out.</summary>
    public static List<ExeFile> Rank(string folderName, IEnumerable<ExeFile> files)
    {
        var games = files.Where(f => !NotTheGame.IsMatch(System.IO.Path.GetFileNameWithoutExtension(f.Path))).ToList();
        var biggest = games.Count > 0 ? games.Max(f => f.Size) : 0;
        return games.OrderByDescending(f => Score(folderName, f, biggest)).ThenByDescending(f => f.Size).Take(5).ToList();
    }
}
