using System.Text.Json;
using GamerBuddy.Core;
using Microsoft.Data.Sqlite;
using Xunit;

namespace GamerBuddy.Tests;

public class MascotTests
{
    [Fact]
    public void Female_profile_gets_the_girl_and_male_the_boy()
    {
        Assert.Equal(MascotGender.Female, MascotArt.GenderFor(Gender.Female));
        Assert.Equal(MascotGender.Male, MascotArt.GenderFor(Gender.Male));
        Assert.Equal(MascotGender.Female, MascotArt.GenderFor(Gender.Unspecified));
        Assert.NotEqual(MascotArt.Name(MascotGender.Female), MascotArt.Name(MascotGender.Male));
    }

    [Fact]
    public void Boy_is_blue_and_girl_is_pink_in_every_mood()
    {
        foreach (var mood in Enum.GetValues<MascotMood>())
        {
            var girl = MascotArt.Layers(MascotGender.Female, mood);
            var boy = MascotArt.Layers(MascotGender.Male, mood);
            Assert.Contains(girl, l => l.Fill == "#FF9EC8");
            Assert.Contains(boy, l => l.Fill == "#3B82F6");
            Assert.DoesNotContain(boy, l => l.Fill == "#FF9EC8");
            Assert.All(girl.Concat(boy), l => Assert.False(string.IsNullOrWhiteSpace(l.Data)));
        }
    }

    [Fact]
    public void Moods_change_the_face()
    {
        var faces = Enum.GetValues<MascotMood>().Select(m => string.Join("|", MascotArt.Layers(MascotGender.Female, m).Select(l => l.Data))).Distinct().Count();
        Assert.Equal(4, faces);
        Assert.StartsWith("<svg", MascotArt.ToSvg(MascotGender.Male, MascotMood.Sleeping));
    }
}

public class ShortcutTests
{
    [Fact]
    public void Defaults_are_on_and_global_ones_need_a_modifier()
    {
        var s = new Settings();
        Assert.All(Shortcuts.All, d => Assert.True(Shortcuts.IsOn(s, d)));
        Assert.All(Shortcuts.All.Where(d => d.Scope == ShortcutScope.Global), d => Assert.True(Shortcuts.ValidGlobal(d.DefaultKeys)));
        Assert.False(Shortcuts.ValidGlobal("H"));
    }

    [Fact]
    public void Keys_parse_to_win32_values()
    {
        Assert.Equal((0x2u | 0x4u, (uint)'H'), Shortcuts.Parse("Ctrl+Shift+H"));
        Assert.Equal((0u, 0x1Bu), Shortcuts.Parse("Esc"));
        Assert.Equal((0x1u, 0x71u), Shortcuts.Parse("Alt+F2"));
        Assert.Null(Shortcuts.Parse("Ctrl+Shift"));
        Assert.Equal("Ctrl+Shift+K", Shortcuts.Format(true, true, false, "K"));
        Assert.Equal(["?"], Shortcuts.Caps("Shift+/"));
    }

    [Fact]
    public void Turning_off_rebinding_and_conflicts_work()
    {
        var s = new Settings();
        Shortcuts.SetOn(s, "m", false);
        Assert.False(Shortcuts.IsOn(s, Shortcuts.Get("m")));
        Shortcuts.SetKeys(s, "t", "Ctrl+Alt+T");
        Assert.Equal("Ctrl+Alt+T", Shortcuts.KeysFor(s, Shortcuts.Get("t")));
        Assert.Equal("Show or hide the stats", Shortcuts.Conflict(s, "t", "Ctrl+Shift+H"));
        Assert.Null(Shortcuts.Conflict(s, "t", "Ctrl+Alt+Z"));
        Shortcuts.SetOn(s, "h", false);
        Assert.Null(Shortcuts.Conflict(s, "t", "Ctrl+Shift+H"));
        var copy = JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;
        Assert.False(Shortcuts.IsOn(copy, Shortcuts.Get("h")));
        Assert.Equal("Ctrl+Alt+T", Shortcuts.KeysFor(copy, Shortcuts.Get("t")));
    }
}

public class TimerTests
{
    [Fact]
    public void Timer_counts_only_while_the_game_runs_and_finishes_once()
    {
        var t = new SessionTimer();
        t.Set(1);
        t.Start();
        Assert.False(t.Tick(30, gameRunning: false));
        Assert.Equal(60, t.Remaining);
        Assert.False(t.Tick(30, true));
        Assert.True(t.Tick(31, true));
        Assert.True(t.Done);
        Assert.False(t.Tick(10, true));
    }

    [Fact]
    public void Pause_resume_and_extra_minutes()
    {
        var t = new SessionTimer();
        t.Set(2);
        t.Start();
        t.Tick(60, true);
        t.Pause();
        t.Tick(60, true);
        Assert.Equal(60, t.Remaining);
        t.AddMinutes(10);
        Assert.Equal(660, t.Remaining);
        Assert.True(t.Armed);
        Assert.Equal("11:00", SessionTimer.Clock(t.Remaining));
        Assert.Equal("1:00:00", SessionTimer.Clock(3600));
    }
}

public class HealthTests
{
    private static Session S(int daysAgo, double temp, double throttle = 0) =>
        new(daysAgo, 1, DateTime.UtcNow.AddDays(-daysAgo), DateTime.UtcNow.AddDays(-daysAgo).AddHours(1), 100, 80, temp + 3, 60, 9, temp - 2, temp, 55, 58, 0, throttle);

    [Fact]
    public void Trend_needs_enough_sessions_and_a_real_change()
    {
        Assert.Equal(TrendDirection.NotEnough, Health.Trend([S(1, 70), S(2, 70)]).Direction);
        var cooler = Enumerable.Range(0, 10).Select(i => S(i + 1, i < 5 ? 68 : 75)).ToList();
        Assert.Equal(TrendDirection.Cooler, Health.Trend(cooler).Direction);
        var hotter = Enumerable.Range(0, 10).Select(i => S(i + 1, i < 5 ? 80 : 72)).ToList();
        Assert.Equal(TrendDirection.Hotter, Health.Trend(hotter).Direction);
        var same = Enumerable.Range(0, 10).Select(i => S(i + 1, 71 + i % 2)).ToList();
        Assert.Equal(TrendDirection.Same, Health.Trend(same).Direction);
    }

    [Fact]
    public void Before_and_after_compares_the_weeks_around_an_event()
    {
        var at = DateTime.UtcNow.AddDays(-14);
        var all = new[] { S(30, 78), S(25, 77), S(20, 79), S(10, 70), S(7, 69), S(3, 71) };
        var c = Health.BeforeAfter(all, at)!;
        Assert.Equal(3, c.BeforeCount);
        Assert.Equal(3, c.AfterCount);
        Assert.True(c.Delta < -6);
        Assert.Null(Health.BeforeAfter(all.Take(4), at));
        var words = Health.Verdict(c, (TrendDirection.NotEnough, 0), "Neon Drift", "Cleaned dust filters", at.ToLocalTime());
        Assert.Contains("cooler", words);
        Assert.Contains("Cleaned dust filters", words);
        Assert.Contains("Play a few more sessions", Health.Verdict(null, (TrendDirection.NotEnough, 0), "x", null, null));
    }

    [Fact]
    public void Slowdown_needs_heat_load_and_a_clock_drop_for_30_seconds()
    {
        var t0 = DateTime.UtcNow;
        Sample Make(int i, double clock) => new() { TimeUtc = t0.AddSeconds(i * 5), GpuTemp = 82, GpuLoad = 99, GpuClock = clock };
        var steady = Enumerable.Range(0, 30).Select(i => Make(i, 1900)).ToList();
        Assert.Equal(0, Throttle.Seconds(steady, s => s.GpuTemp, s => s.GpuLoad, s => s.GpuClock, 83));
        var dip = Enumerable.Range(0, 30).Select(i => Make(i, i is >= 10 and < 20 ? 1500 : 1900)).ToList();
        Assert.True(Throttle.Seconds(dip, s => s.GpuTemp, s => s.GpuLoad, s => s.GpuClock, 83) >= 40);
        var blip = Enumerable.Range(0, 30).Select(i => Make(i, i is >= 10 and < 12 ? 1500 : 1900)).ToList();
        Assert.Equal(0, Throttle.Seconds(blip, s => s.GpuTemp, s => s.GpuLoad, s => s.GpuClock, 83));
    }

    [Fact]
    public void Session_stats_and_zones()
    {
        var samples = Enumerable.Range(0, 100).Select(i => new Sample { TimeUtc = DateTime.UtcNow.AddSeconds(i * 5), GpuTemp = 60 + i * 0.3, CpuTemp = 50 }).ToList();
        var st = SessionStats.From(samples);
        Assert.InRange(st.AvgGpu!.Value, 74, 76);
        Assert.InRange(st.P95Gpu!.Value, 87, 90);
        var (cool, warm, hot) = Health.Zones(samples, 70, 83);
        Assert.Equal(1, cool + warm + hot, 3);
        Assert.True(cool > 0.3 && warm > 0.3 && hot > 0.1);
    }

    [Fact]
    public void Idle_and_sleep_rules()
    {
        Assert.Equal(0, Away.IdleSeconds(TimeSpan.FromMinutes(3), 5));
        Assert.Equal(5, Away.IdleSeconds(TimeSpan.FromMinutes(12), 5));
        Assert.Equal(0, Away.IdleSeconds(TimeSpan.FromMinutes(12), 5, gpuLoad: 80)); // a controller player is busy, not away
        var t = DateTime.UtcNow;
        Assert.True(Away.Slept(t, t.AddMinutes(10)));
        Assert.False(Away.Slept(t, t.AddSeconds(5)));
        var s = new Session(1, 1, t, t.AddHours(2), null, null, null, null, null, IdleSeconds: 1800);
        Assert.Equal(TimeSpan.FromMinutes(90), s.Duration);
    }
}

public class IdleWatchTests
{
    private static List<ProcUse> Busy(double cpu = 60) => [new("miner", cpu, 200), new("quiet", 1, 100)];

    [Fact]
    public void A_busy_program_is_reported_once_after_several_quiet_checks()
    {
        var w = new IdleWatch();
        var now = DateTime.UtcNow;
        var none = new HashSet<string>();
        var got = new List<Suspicion>();
        for (var i = 0; i < 12; i++) got.AddRange(w.Feed(Busy(), 5, 40, away: true, gameRunning: false, none, now.AddSeconds(i * 30)));
        var s = Assert.Single(got);
        Assert.Equal("miner", s.Process);
        Assert.Equal("Processor", s.Kind);
    }

    [Fact]
    public void Nothing_is_reported_while_playing_or_while_the_player_is_there_or_for_ignored_programs()
    {
        var now = DateTime.UtcNow;
        var none = new HashSet<string>();
        var w = new IdleWatch();
        for (var i = 0; i < 12; i++) Assert.Empty(w.Feed(Busy(), 90, 85, away: true, gameRunning: true, none, now.AddSeconds(i * 30)));
        for (var i = 0; i < 12; i++) Assert.Empty(w.Feed(Busy(), 90, 85, away: false, gameRunning: false, none, now.AddSeconds(i * 30)));
        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "MINER" };
        for (var i = 0; i < 12; i++) Assert.Empty(w.Feed(Busy(), null, null, true, false, ignored, now.AddSeconds(i * 30)));
    }

    [Fact]
    public void A_short_burst_does_not_count_and_memory_gpu_and_heat_are_watched()
    {
        var w = new IdleWatch();
        var now = DateTime.UtcNow;
        var none = new HashSet<string>();
        for (var i = 0; i < 12; i++) Assert.Empty(w.Feed(i % 3 == 0 ? Busy() : [new("miner", 2, 100)], null, null, true, false, none, now.AddSeconds(i * 30)));
        var big = new IdleWatch();
        Assert.Contains(big.Feed([new("leaky", 1, 5000)], null, null, true, false, none, now), s => s.Kind == "Memory");
        var gpu = new IdleWatch();
        var kinds = new List<string>();
        for (var i = 0; i < 6; i++) kinds.AddRange(gpu.Feed([], 70, 88, true, false, none, now.AddSeconds(i * 30)).Select(s => s.Kind));
        Assert.Contains("Graphics", kinds);
        Assert.Contains("Heat", kinds);
    }
}

public class SteamTests
{
    [Fact]
    public void Library_folders_and_manifests_are_read()
    {
        var vdf = "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"D:\\\\Games\\\\SteamLibrary\"\n\t}\n}";
        Assert.Equal([@"C:\Program Files (x86)\Steam", @"D:\Games\SteamLibrary"], Steam.LibraryPaths(vdf));
        var acf = "\"AppState\"\n{\n\t\"appid\"\t\t\"1245620\"\n\t\"name\"\t\t\"ELDEN RING\"\n\t\"installdir\"\t\t\"ELDEN RING\"\n}";
        var g = Steam.Manifest(acf)!;
        Assert.Equal(("1245620", "ELDEN RING", "ELDEN RING"), (g.AppId, g.Name, g.InstallDir));
        Assert.Null(Steam.Manifest("\"AppState\" { }"));
    }

    [Fact]
    public void The_main_exe_is_the_biggest_one_that_is_not_a_helper()
    {
        var exe = Steam.PickExe([(@"C:\g\UnityCrashHandler64.exe", 900), (@"C:\g\vcredist_x64.exe", 5000), (@"C:\g\Game.exe", 300), (@"C:\g\Tool.exe", 100)]);
        Assert.Equal(@"C:\g\Game.exe", exe);
        Assert.Null(Steam.PickExe([(@"C:\g\setup.exe", 1)]));
    }
}

public class StoreUpgradeTests
{
    private static string Temp() { var d = Path.Combine(Path.GetTempPath(), "gbt-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); return d; }

    [Fact]
    public void An_old_database_is_upgraded_and_keeps_its_data()
    {
        var dir = Temp();
        try
        {
            using (var old = new SqliteConnection($"Data Source={Path.Combine(dir, "gamerbuddy.db")};Pooling=False"))
            {
                old.Open();
                var c = old.CreateCommand();
                c.CommandText = """
                    CREATE TABLE setting(key TEXT PRIMARY KEY, value TEXT NOT NULL);
                    CREATE TABLE game(id INTEGER PRIMARY KEY, name TEXT NOT NULL, exe TEXT NOT NULL UNIQUE COLLATE NOCASE, cover TEXT, genre TEXT, developer TEXT, released TEXT, description TEXT, source TEXT, favorite INTEGER NOT NULL DEFAULT 0);
                    CREATE TABLE session(id INTEGER PRIMARY KEY, game_id INTEGER NOT NULL REFERENCES game(id) ON DELETE CASCADE, start TEXT NOT NULL, end TEXT NOT NULL, avg_fps REAL, low_fps REAL, max_gpu REAL, max_cpu REAL, max_ram REAL);
                    CREATE TABLE sample(session_id INTEGER NOT NULL, at TEXT NOT NULL, data TEXT NOT NULL);
                    CREATE TABLE alert(id INTEGER PRIMARY KEY, game_id INTEGER NOT NULL, part INTEGER, level INTEGER, lim REAL, peak REAL, start TEXT, seconds REAL, state INTEGER, seen INTEGER);
                    CREATE TABLE cache(key TEXT PRIMARY KEY, value TEXT NOT NULL);
                    INSERT INTO game(name,exe) VALUES('Old Game','C:\old.exe');
                    INSERT INTO session(game_id,start,end,max_gpu) VALUES(1,'2026-10-01T10:00:00.0000000Z','2026-10-01T11:00:00.0000000Z',77);
                    """;
                c.ExecuteNonQuery();
            }
            using var store = new Store(dir);
            Assert.Equal(Store.SchemaVersion, store.UserVersion());
            var game = Assert.Single(store.Games());
            Assert.Equal("Old Game", game.Name);
            Assert.Equal("", game.ProcessName);
            var s = Assert.Single(store.Sessions());
            Assert.Equal(77, s.MaxGpu);
            Assert.Null(s.P95Gpu);
            store.UpdateSession(s with { P95Gpu = 80, ThrottleSeconds = 90, IdleSeconds = 30 });
            Assert.Equal(80, store.Sessions()[0].P95Gpu);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Events_markers_findings_idle_samples_and_manual_sessions()
    {
        var dir = Temp();
        try
        {
            using var store = new Store(dir);
            var game = new Game { Name = "G", ExePath = @"C:\g.exe", ProcessName = "realgame" };
            store.Save(game);
            Assert.Equal("realgame", store.Games()[0].ProcessName);
            var sid = store.AddManualSession(game.Id, DateTime.UtcNow.AddDays(-2), TimeSpan.FromHours(3));
            Assert.Equal(TimeSpan.FromHours(3), store.Sessions()[0].Duration);
            store.AddMarker(sid, DateTime.UtcNow, "stutter");
            Assert.Equal("stutter", Assert.Single(store.Markers(sid)).Note);
            store.AddEvent(DateTime.UtcNow, "Cleaned", "Maintenance", game.Id);
            store.AddEvent(DateTime.UtcNow, "New paste", "Hardware", null);
            Assert.Equal(2, store.Events(game.Id).Count);
            Assert.Single(store.Events(), e => e.GameId == null);
            var id = store.AddFinding(DateTime.UtcNow, "Processor", "x busy", "detail", "x");
            Assert.Single(store.Findings(openOnly: true));
            store.CloseFinding(id);
            Assert.Empty(store.Findings(openOnly: true));
            store.AddIdleSample(new Sample { CpuTemp = 40 });
            Assert.Single(store.IdleSamples(DateTime.UtcNow.AddHours(-1)));
            store.DeleteSession(sid);
            Assert.Empty(store.Sessions());
            store.DeleteHistory();
            Assert.Empty(store.Findings());
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Backup_round_trip_and_profile_details_survive()
    {
        var dir = Temp();
        var copy = Temp();
        try
        {
            using (var store = new Store(dir))
            {
                var s = new Settings();
                s.Profile.FirstName = "Sara"; s.Profile.Gender = Gender.Female; s.Profile.Nickname = "Sa"; s.Profile.Bio = "hi";
                s.Profile.Extras = [new("Console", "PS5")];
                s.RunInBackground = false; s.IdleWatch = false; s.IgnoredPrograms = ["chrome"];
                store.SaveSettings(s);
                store.Save(new Game { Name = "Kept", ExePath = @"C:\k.exe" });
                var zip = Path.Combine(dir, "b.zip");
                Backup.Create(store, zip);
                Assert.True(Backup.IsBackup(zip));
                Backup.Stage(copy, zip);
            }
            Assert.True(Backup.ApplyPending(copy));
            using var restored = new Store(copy);
            var loaded = restored.LoadSettings();
            Assert.Equal("Sa", loaded.Profile.DisplayName);
            Assert.Equal(new ProfileExtra("Console", "PS5"), Assert.Single(loaded.Profile.Extras));
            Assert.False(loaded.RunInBackground);
            Assert.False(loaded.IdleWatch);
            Assert.Equal("Kept", Assert.Single(restored.Games()).Name);
            Assert.False(Backup.IsBackup(Path.Combine(dir, "gamerbuddy.db")));
        }
        finally { Directory.Delete(dir, true); Directory.Delete(copy, true); }
    }

    [Fact]
    public void Defaults_keep_the_app_in_the_background_and_watching()
    {
        var s = new Settings();
        Assert.True(s.RunInBackground);
        Assert.True(s.IdleWatch);
        Assert.Equal("Mo", new Profile { FirstName = "Mohamed", Nickname = " Mo " }.DisplayName);
        Assert.Equal("Mohamed", new Profile { FirstName = "Mohamed" }.DisplayName);
        Assert.Equal(60, new GameProfile().TimerMinutes);
    }
}

public class LauncherTests
{
    [Fact]
    public void Vdf_reads_nested_blocks_and_playtimes()
    {
        var text = "\"UserLocalConfigStore\"\n{\n\t\"Software\"\n\t{\n\t\t\"Valve\"\n\t\t{\n\t\t\t\"Steam\"\n\t\t\t{\n\t\t\t\t\"apps\"\n\t\t\t\t{\n\t\t\t\t\t\"394360\"\n\t\t\t\t\t{\n\t\t\t\t\t\t\"LastPlayed\"\t\t\"1700000000\"\n\t\t\t\t\t\t\"Playtime\"\t\t\"3600\"\n\t\t\t\t\t}\n\t\t\t\t\t\"730\" { \"Playtime\" \"120\" }\n\t\t\t\t\t\"999\" { \"LastPlayed\" \"1\" }\n\t\t\t\t}\n\t\t\t}\n\t\t}\n\t}\n}";
        var hours = Steam.Playtimes(text);
        Assert.Equal(3600, hours["394360"]);
        Assert.Equal(120, hours["730"]);
        Assert.False(hours.ContainsKey("999"));
        var root = Vdf.Parse(text);
        Assert.NotNull(Vdf.Dig(root, "usERlocalconfigstore/software"));
        Assert.Null(Vdf.Dig(root, "nothing/here"));
        Assert.Empty(Steam.Playtimes("not a vdf file"));
    }

    [Fact]
    public void Epic_manifest_gives_name_and_exe_but_skips_add_ons_and_unfinished_installs()
    {
        var game = "{\"DisplayName\":\"WWI Isonzo\",\"InstallLocation\":\"D:\\\\Epic Games\\\\Isonzo\",\"LaunchExecutable\":\"Isonzo/Binaries/Win64/Isonzo.exe\",\"AppName\":\"abc\",\"MainGameAppName\":\"abc\",\"AppCategories\":[\"public\",\"games\",\"applications\"]}";
        var g = Launchers.EpicFromJson(game)!;
        Assert.Equal(("Epic", "WWI Isonzo"), (g.Source, g.Name));
        Assert.EndsWith(@"Binaries\Win64\Isonzo.exe", g.Exe);
        Assert.Null(Launchers.EpicFromJson(game.Replace("\"AppName\":\"abc\"", "\"AppName\":\"dlc\"")));
        Assert.Null(Launchers.EpicFromJson(game.Replace("\"games\"", "\"addons\"")));
        Assert.Null(Launchers.EpicFromJson(game.Replace("\"AppName\"", "\"bIsIncompleteInstall\":true,\"AppName\"")));
        Assert.Null(Launchers.EpicFromJson("{ broken"));
    }

    [Fact]
    public void Launcher_is_guessed_from_the_folder()
    {
        Assert.Equal("Ubisoft Connect", Launchers.SourceOf(@"C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Far Cry 6\FarCry6.exe"));
        Assert.Equal("EA app", Launchers.SourceOf(@"D:\Program Files\EA Games\FC 25\FC25.exe"));
        Assert.Equal("Xbox", Launchers.SourceOf(@"E:\XboxGames\Forza\Content\Forza.exe"));
        Assert.Equal("Other", Launchers.SourceOf(@"E:\Random\thing.exe"));
        Assert.Equal("Far Cry 6", Launchers.NameFromFolder(@"C:\x\games\Far Cry 6\"));
    }

    [Fact]
    public void Scanning_this_pc_never_crashes()
    {
        var found = Launchers.ScanAll(null);
        Assert.NotNull(found);
        Assert.All(found, f => Assert.False(string.IsNullOrWhiteSpace(f.Name)));
    }
}

public class DetailsTests
{
    [Theory]
    [InlineData("Minimum: OS: Windows 10 Processor: Core i5 Memory: 8 GB RAM Graphics: GTX 960", 8)]
    [InlineData("Memory: 4096 MB RAM", 4)]
    [InlineData("needs 16 GB RAM and a good card", 16)]
    [InlineData("OS: Windows 10, no numbers here", null)]
    public void Memory_need_is_read_from_the_requirements(string text, int? expected) => Assert.Equal(expected, GameDetails.RamGb(text));

    [Fact]
    public void Steam_store_data_becomes_game_details()
    {
        var json = "{\"name\":\"Hearts of Iron IV\",\"short_description\":\"Lead your nation.\",\"about_the_game\":\"<p>Your <b>nation</b> awaits.</p>\",\"developers\":[\"Paradox Development Studio\"],\"publishers\":[\"Paradox Interactive\"],\"header_image\":\"https://x/header.jpg\",\"release_date\":{\"date\":\"6 Jun, 2016\"},\"genres\":[{\"description\":\"Simulation\"},{\"description\":\"Strategy\"}],\"categories\":[{\"description\":\"Single-player\"},{\"description\":\"Valve Anti-Cheat enabled\"},{\"description\":\"Steam Cloud\"}],\"metacritic\":{\"score\":79},\"pc_requirements\":{\"minimum\":\"<ul><li>Memory: 4 GB RAM</li></ul>\"},\"screenshots\":[{\"path_full\":\"https://x/1.jpg\"},{\"path_full\":\"http://bad/2.jpg\"}]}";
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var info = Catalog.ParseSteam("394360", doc.RootElement);
        var d = info.Details!;
        Assert.Equal("Hearts of Iron IV", info.Name);
        Assert.Equal("Simulation, Strategy", info.Genre);
        Assert.Equal("Your nation awaits.", d.About);
        Assert.Equal(79, d.Rating);
        Assert.Equal(["Single-player", "Steam Cloud"], d.Features);
        Assert.Equal(["https://x/1.jpg"], d.ScreenUrls);
        Assert.Equal(4, GameDetails.RamGb(d.MinRequirements));
        Assert.EndsWith("/394360/library_hero.jpg", d.HeroUrl);
        Assert.True(new GameDetails().ShouldSearch(DateTime.UtcNow));
        Assert.False(new GameDetails { TriedUtc = DateTime.UtcNow }.ShouldSearch(DateTime.UtcNow));
        Assert.False(d.ShouldSearch(DateTime.UtcNow));
    }

    [Fact]
    public void Details_banner_and_hours_survive_the_database()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gbt-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            using var store = new Store(dir);
            var g = new Game { Name = "G", ExePath = @"C:\g.exe", Banner = @"C:\b.jpg", Details = new GameDetails { SteamAppId = "1", Developer = "Dev", Genres = ["RPG"], Shots = ["a.jpg"] } };
            store.Save(g);
            var back = store.Games()[0];
            Assert.Equal(@"C:\b.jpg", back.Banner);
            Assert.Equal("Dev", back.Details!.Developer);
            Assert.Equal(["a.jpg"], back.Details.Shots);
            back.Details.About = "changed";
            store.Save(back);
            Assert.Equal("changed", store.Games()[0].Details!.About);
        }
        finally { Directory.Delete(dir, true); }
    }
}
