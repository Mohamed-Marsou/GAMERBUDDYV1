using System.Text.Json;
using GamerBuddy.Core;
using Xunit;

namespace GamerBuddy.Tests;

public class InsightTests
{
    private static Session S(double? gpu = 60, double? cpu = 60, double throttle = 0, double? ram = 9) =>
        new(1, 1, DateTime.UtcNow.AddHours(-1), DateTime.UtcNow, gpu == null ? null : 100, gpu == null ? null : 80, gpu, cpu, ram, ThrottleSeconds: throttle);

    [Fact]
    public void Imported_hours_have_no_readings()
    {
        Assert.True(Insights.Imported(new Session(1, 1, DateTime.UtcNow.AddHours(-3), DateTime.UtcNow, null, null, null, null, null)));
        Assert.False(Insights.Imported(S(null, null)));
        Assert.False(Insights.Imported(S()));
    }

    [Fact]
    public void Weekly_averages_and_change()
    {
        var today = new DateTime(2026, 12, 7);
        var points = Enumerable.Range(0, 12).Select(i => (today.AddDays(-7 * (11 - i)), 64.0 + i));
        var weeks = Insights.Weekly(points, 12, today);
        Assert.Equal(12, weeks.Count);
        Assert.Equal(64, weeks[0]);
        Assert.Equal(75, weeks[^1]);
        Assert.Equal(9, Insights.Change(weeks)!.Value, 3);
        Assert.Null(Insights.Change([70, null, 71, null]));
        Assert.All(Insights.Weekly([], 4, today), v => Assert.Null(v));
    }

    [Fact]
    public void Health_score_drops_for_rising_heat_alerts_and_slowdowns()
    {
        Assert.Equal(100, Insights.HealthScore([], 0, 0));
        Assert.Equal(100, Insights.HealthScore([2], 0, 0));
        Assert.Equal(80, Insights.HealthScore([7], 0, 0));
        Assert.True(Insights.HealthScore([7], 1, 12) < 60);
        Assert.Equal(0, Insights.HealthScore([30, 30, 30], 5, 99));
    }

    [Fact]
    public void Session_words_and_score()
    {
        Assert.Equal("Cool", Insights.Verdict(S(), 83, 80).Word);
        Assert.Equal("Warm", Insights.Verdict(S(76), 83, 80).Word);
        Assert.Equal("Ran hot", Insights.Verdict(S(86), 83, 80).Word);
        Assert.Equal("No readings", Insights.Verdict(S(null, null), 83, 80).Word);
        Assert.Equal(100, Insights.SessionScore(S(), 83, 80));
        Assert.True(Insights.SessionScore(S(88, 70, 120), 83, 80) < 70);
    }

    [Fact]
    public void Smoothness_needs_readings_and_counts_drops()
    {
        var t0 = DateTime.UtcNow;
        Assert.Null(Insights.Smoothness([new Sample { Fps = 60 }]));
        var steady = Enumerable.Range(0, 60).Select(i => new Sample { TimeUtc = t0.AddSeconds(i * 5), Fps = 120, FpsLow = 105 }).ToList();
        Assert.Equal((100, 0), Insights.Smoothness(steady)!.Value);
        var rough = Enumerable.Range(0, 60).Select(i => new Sample { TimeUtc = t0.AddSeconds(i * 5), Fps = i % 10 == 0 ? 30 : 120, FpsLow = 40 }).ToList();
        var r = Insights.Smoothness(rough)!.Value;
        Assert.True(r.Score < 60 && r.StuttersPerHour > 20);
    }

    [Fact]
    public void Overlay_values_are_kept_in_bounds()
    {
        var o = new OverlaySettings { Layout = "x", PosX = 4, Size = 99, Back = 3, Font = "Wingdings", Color = "red", Items = ["fps", "evil", "vram", "low"] }.Clean();
        Assert.Equal(("full", 1.0, 28.0, 0.9, "Bahnschrift", "#FFFFFF"), (o.Layout, o.PosX, o.Size, o.Back, o.Font, o.Color));
        Assert.Equal(["fps", "low", "vram"], o.Visible());
        o.Layout = "slim";
        Assert.Equal(["fps"], o.Visible());
        o.Layout = "fps";
        Assert.Equal(["fps"], o.Visible());
    }

    [Fact]
    public void Dropped_shortcuts_are_understood()
    {
        Assert.Equal("1174180", GameLinks.SteamId("steam://rungameid/1174180"));
        Assert.Equal("730", GameLinks.SteamId("-applaunch 730 -novid"));
        Assert.Null(GameLinks.SteamId("https://example.com/730"));
        Assert.Equal("abc", GameLinks.EpicName("com.epicgames.launcher://apps/ns%3Aid%3Aabc?action=launch&silent=true"));
        Assert.Equal("steam://rungameid/5", GameLinks.FromUrlFile("[InternetShortcut]\r\nIconIndex=0\r\nURL=steam://rungameid/5\r\n"));
        Assert.True(GameLinks.NotAGame("Steamworks Common Redistributables"));
        Assert.False(GameLinks.NotAGame("Red Dead Redemption 2"));
        Assert.All(new[] { "EA Desktop", "Epic Online Services", "Riot Client", "Battle net", "Launcher" }, n => Assert.True(GameLinks.NotAGame(n)));
        Assert.All(new[] { "Origins", "Steam Rails", "Star Wars Battlefront" }, n => Assert.False(GameLinks.NotAGame(n)));
    }

    [Fact]
    public void The_game_behind_a_launcher_is_followed()
    {
        const string launcher = @"C:\Games\Hearts of Iron IV\dowser.exe";
        Assert.True(Launchers.IsLauncherExe(launcher));
        Assert.True(Launchers.IsLauncherExe(@"C:\Games\RDR2\Launcher.exe"));
        Assert.False(Launchers.IsLauncherExe(@"C:\Games\RDR2\RDR2.exe"));
        Assert.True(Launchers.BehindLauncher(launcher, @"C:\Games\Hearts of Iron IV\hoi4.exe"));
        Assert.False(Launchers.BehindLauncher(launcher, @"C:\Games\Hearts of Iron IV\CrashReporter.exe"));
        Assert.False(Launchers.BehindLauncher(launcher, launcher));
        Assert.False(Launchers.BehindLauncher(launcher, @"C:\Games\Other\x.exe"));
        Assert.False(Launchers.BehindLauncher(@"C:\launcher.exe", @"C:\Windows\explorer.exe"));
        Assert.False(Launchers.BehindLauncher(@"C:\Program Files\Rockstar Games\Launcher\Launcher.exe", @"C:\Program Files\Rockstar Games\Launcher\RockstarService.exe"));
        Assert.Equal(@"C:\g\hoi4.exe", Steam.PickExe([(@"C:\g\dowser.exe", 900), (@"C:\g\hoi4.exe", 100)]));
        Assert.Equal(@"C:\g\launcher.exe", Steam.PickExe([(@"C:\g\launcher.exe", 900)]));
    }

    [Fact]
    public void A_steam_game_running_as_another_file_is_still_found()
    {
        const string saved = @"C:\Steam\steamapps\common\Siege\RainbowSix.exe";
        Assert.True(Launchers.SameSteamGame(saved, @"C:\Steam\steamapps\common\Siege\bin\RainbowSix_DX11.exe"));
        Assert.False(Launchers.SameSteamGame(saved, @"C:\Steam\steamapps\common\Siege\CrashReporter.exe"));
        Assert.False(Launchers.SameSteamGame(saved, @"C:\Steam\steamapps\common\Other\Other.exe"));
        Assert.False(Launchers.SameSteamGame(@"C:\Games\Thing\thing.exe", @"C:\Games\Thing\other.exe"));
    }

    [Fact]
    public void Steam_asset_answer_gives_the_sharp_pictures()
    {
        const string json = """{"response":{"store_items":[{"assets":{"asset_url_format":"steam/apps/5/${FILENAME}?t=1","library_hero":"library_hero.jpg","library_hero_2x":"abc/library_hero_2x.jpg","library_capsule":"library_600x900.jpg"},"screenshots":{"all_ages_screenshots":[{"filename":"steam/apps/5/ss_1.jpg?t=1"},{"filename":"../bad.jpg"}]}}]}}""";
        var d = new GameDetails();
        using var doc = JsonDocument.Parse(json);
        Catalog.ParseAssets(doc.RootElement, d);
        Assert.Equal("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/5/abc/library_hero_2x.jpg?t=1", d.HeroUrl);
        Assert.EndsWith("/library_600x900.jpg?t=1", d.PosterUrl);
        Assert.Single(d.ScreenUrls);
        using var empty = JsonDocument.Parse("{}");
        Catalog.ParseAssets(empty.RootElement, d);
        Assert.Single(d.ScreenUrls);
    }

    [Fact]
    public void Breaks_and_new_settings_survive_the_database()
    {
        var dir = Directory.CreateTempSubdirectory("gb").FullName;
        using (var store = new Store(dir))
        {
            store.AddRest(DateTime.UtcNow, false);
            store.AddRest(DateTime.UtcNow, true);
            Assert.Equal(2, store.Rests(DateTime.UtcNow.AddHours(-1)).Count);
            var g = new Game { Name = "G", ExePath = @"C:\g.exe" };
            store.Save(g);
            Assert.NotNull(store.Games()[0].AddedUtc);
            var s = store.LoadSettings();
            s.EditProfile(g.Id).PastHours = 12.5;
            s.DismissedGames.Add(@"C:\x.exe");
            s.AutoAddGames = false;
            store.SaveSettings(s);
            var back = store.LoadSettings();
            Assert.Equal(12.5, back.ProfileFor(g.Id).PastHours);
            Assert.False(back.AutoAddGames);
            Assert.Single(back.DismissedGames);
            Assert.Equal(120, back.DailyBudgetMinutes);
            store.DeleteHistory();
            Assert.Empty(store.Rests(DateTime.UtcNow.AddHours(-1)));
        }
        Directory.Delete(dir, true);
    }
}
