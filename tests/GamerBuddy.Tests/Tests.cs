using System.Net;
using GamerBuddy.Core;
using Xunit;

namespace GamerBuddy.Tests;

public class Tests
{
    private static readonly DateTime T0 = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    private static Dictionary<Part, Limit> Limits => SafeLimits.For("AMD Ryzen 5 5600 6-Core", "NVIDIA GeForce RTX 3060");

    [Fact]
    public void Limits_fit_the_hardware()
    {
        Assert.Equal(80, Limits[Part.Cpu].Warn);
        Assert.Equal(83, Limits[Part.Gpu].Warn);
        Assert.Equal(90, SafeLimits.For("AMD Ryzen 7 7700", "AMD Radeon")[Part.Cpu].Warn);
    }

    [Fact]
    public void Alert_needs_ten_seconds_notifies_once_and_again_when_critical()
    {
        var engine = new AlertEngine();
        var notices = new List<Level>();
        for (var i = 0; i <= 60; i++)
        {
            var r = engine.Feed(new Sample { TimeUtc = T0.AddSeconds(i), GpuTemp = i < 30 ? 85 : 92 }, Limits, 10, 1);
            if (i < 10) Assert.Empty(r);
            notices.AddRange(r.Where(x => x.Notify).Select(x => x.Alert.Level));
        }
        Assert.Equal([Level.Warning, Level.Critical], notices);
    }

    [Fact]
    public void Short_spike_does_not_alert()
    {
        var engine = new AlertEngine();
        for (var i = 0; i < 40; i++)
            Assert.Empty(engine.Feed(new Sample { TimeUtc = T0.AddSeconds(i), GpuTemp = i % 8 < 5 ? 90 : 60 }, Limits, 10, 1));
    }

    [Fact]
    public void Old_alert_passes_after_a_cool_session()
    {
        var alert = new Alert { StartUtc = T0, Part = Part.Gpu };
        Assert.True(AlertEngine.Passed(alert, T0.AddDays(1), TimeSpan.FromMinutes(20), 70, Limits[Part.Gpu]));
        Assert.False(AlertEngine.Passed(alert, T0.AddDays(1), TimeSpan.FromMinutes(2), 70, Limits[Part.Gpu]));
        Assert.False(AlertEngine.Passed(alert, T0.AddDays(1), TimeSpan.FromMinutes(20), null, Limits[Part.Gpu]));
    }

    [Fact]
    public void Sentence_follows_gender()
    {
        var p = new Profile { FirstName = "Sam", Gender = Gender.Male };
        const string t = "{title} {first} is playing {game} for {time}";
        Assert.Equal("Mr. Sam is playing Neon Drift for 01:24:09", Text.Sentence(t, p, "Neon Drift", new TimeSpan(1, 24, 9)));
        p.Gender = Gender.Female;
        Assert.StartsWith("Ms. Sam", Text.Sentence(t, p, "X", TimeSpan.Zero));
        p.Gender = Gender.Unspecified;
        Assert.StartsWith("Sam is", Text.Sentence(t, p, "X", TimeSpan.Zero));
        Assert.Equal(new DateOnly(1999, 3, 5), Text.ParseBirthday("5/3/1999"));
        Assert.Null(Text.ParseBirthday("31/02/1999"));
    }

    [Fact]
    public void Reminders_repeat_and_timer_fires_once()
    {
        var clock = new ReminderClock();
        var list = Settings.Defaults();
        var all = Enumerable.Range(0, 241).SelectMany(m => clock.Due(TimeSpan.FromMinutes(m), list)).Select(r => r.Name).ToList();
        Assert.Equal(8, all.Count(n => n == "Drink water"));
        Assert.Equal(1, all.Count(n => n == "Session timer"));
        Assert.DoesNotContain("Rest your eyes", all);
    }

    [Fact]
    public void Fps_comes_from_frame_times()
    {
        var times = Enumerable.Range(0, 301).Select(i => i * 10.0).ToList();
        var (fps, low) = Frames.Compute(times, 3000);
        Assert.Equal(100, fps!.Value, 1.0);
        Assert.Equal(100, low!.Value, 1.0);
        Assert.Null(Frames.Compute(times, 9000).Fps);
    }

    [Fact]
    public void Database_keeps_everything_after_reopen()
    {
        var dir = Directory.CreateTempSubdirectory("gb").FullName;
        long gameId;
        using (var store = new Store(dir))
        {
            var s = store.LoadSettings();
            s.Profile.FirstName = "Sam";
            s.Limits = Limits;
            store.SaveSettings(s);
            var game = new Game { Name = "O'Brien's Game", ExePath = @"C:\g\a.exe" };
            store.Save(game);
            gameId = game.Id;
            var id = store.StartSession(gameId, T0);
            store.UpdateSession(new Session(id, gameId, T0, T0.AddHours(1), 120, 90, 70, null, 40));
            store.AddSample(id, new Sample { TimeUtc = T0, GpuTemp = 61 });
            var alert = new Alert { GameId = gameId, Part = Part.Gpu, StartUtc = T0, Peak = 85, Limit = 83 };
            store.Save(alert);
            store.SetAlertState(alert.Id, AlertState.Solved);
            store.UpdateReading(alert);
            Assert.Empty(store.OpenAlerts());
        }
        using (var store = new Store(dir))
        {
            Assert.Equal("Sam", store.LoadSettings().Profile.FirstName);
            Assert.Equal(83, store.LoadSettings().Limits[Part.Gpu].Warn);
            Assert.Equal(4, store.LoadSettings().Reminders.Count);
            Assert.Equal("O'Brien's Game", store.FindByExe(@"c:\G\A.EXE")!.Name);
            var session = Assert.Single(store.Sessions(gameId));
            Assert.Equal(1, PlayStats.From(store.Sessions()).Total.TotalHours);
            Assert.Equal(61, Assert.Single(store.Samples(session.Id)).GpuTemp);
            store.DeleteGame(gameId);
            Assert.Empty(store.Sessions());
        }
        Directory.Delete(dir, true);
    }

    [Theory]
    [InlineData(@"D:\Games\Hades\Hades.exe", "Hades")]
    [InlineData(@"D:\Games\NeonDrift\Binaries\Win64\NeonDrift-Win64-Shipping.exe", "Neon Drift")]
    public void Exe_name_is_cleaned(string path, string first) => Assert.Equal(first, Catalog.Candidates(path)[0]);

    private sealed class Fake(Func<string, string?> reply) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];
        public string Type { get; set; } = "";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.ToString();
            Asked.Add(url);
            var body = reply(url);
            var content = new StringContent(body ?? "");
            if (body == "picture") content.Headers.ContentType = new(Type);
            return Task.FromResult(new HttpResponseMessage(body == null ? HttpStatusCode.NotFound : HttpStatusCode.OK) { Content = content });
        }
    }

    [Fact]
    public async Task Search_falls_back_to_the_folder_name_then_gives_up()
    {
        var fake = new Fake(url =>
            url.Contains("storesearch") ? url.Contains("Hearts") ? """{"items":[{"id":5,"name":"Hearts of Iron IV"}]}""" : """{"items":[]}"""
            : """{"5":{"success":true,"data":{"name":"Hearts of Iron IV","short_description":"War &amp; strategy","developers":["Studio"],"genres":[{"description":"Strategy"}],"release_date":{"date":"2016"},"header_image":""}}}""");
        var catalog = new Catalog(new HttpClient(fake));
        var info = await catalog.FindAsync(@"D:\Games\Hearts of Iron IV\hoi4.exe", TestContext.Current.CancellationToken);
        Assert.Equal("War & strategy", info!.Description);
        Assert.Contains("hoi", fake.Asked[0]);
        Assert.Null(await catalog.FindAsync(@"D:\Zzz\qqq.exe", TestContext.Current.CancellationToken));
        Assert.Null(await new Catalog(new HttpClient(new Fake(_ => null))).FindAsync(@"D:\A\bc.exe", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Fetched_details_and_cover_are_never_fetched_again()
    {
        var ct = TestContext.Current.CancellationToken;
        var dir = Directory.CreateTempSubdirectory("gb").FullName;
        var online = new Fake(url => url.Contains("storesearch") ? """{"items":[{"id":5,"name":"Hades"}]}"""
            : url.Contains("appdetails") ? """{"5":{"success":true,"data":{"name":"Hades","header_image":"https://x.test/a.jpg"}}}""" : "picture");
        online.Type = "image/jpeg";
        string cover;
        using (var store = new Store(dir))
        {
            var catalog = new Catalog(new HttpClient(online), "", store);
            var info = await catalog.FindAsync(@"D:\Games\Hades\Hades.exe", ct);
            cover = await catalog.DownloadCoverAsync(info!.CoverUrl, store.CoverFolder, ct);
        }
        using (var store = new Store(dir))
        {
            var offline = new Fake(_ => null);
            var catalog = new Catalog(new HttpClient(offline), "", store);
            var info = await catalog.FindAsync(@"D:\Games\Hades\Hades.exe", ct);
            Assert.Equal("Hades", info!.Name);
            Assert.Equal("Hades", (await catalog.SearchAsync("hades", ct))!.Name);
            Assert.Equal(cover, await catalog.DownloadCoverAsync(info.CoverUrl, store.CoverFolder, ct));
            Assert.True(File.Exists(cover));
            Assert.Empty(offline.Asked);
        }
        Directory.Delete(dir, true);
    }

    [Fact]
    public void Each_game_keeps_its_own_profile()
    {
        var dir = Directory.CreateTempSubdirectory("gb").FullName;
        using (var store = new Store(dir))
        {
            var s = store.LoadSettings();
            Assert.True(s.ProfileFor(1).Alerts);
            Assert.Empty(s.Games); // only looking does not save
            var p = s.EditProfile(1);
            p.Alerts = false;
            p.Overlay = s.Overlay.Copy();
            p.Overlay.Corner = Corner.BottomRight;
            p.Overlay.FontSize = 30;
            store.SaveSettings(s);
        }
        using (var store = new Store(dir))
        {
            var s = store.LoadSettings();
            Assert.False(s.ProfileFor(1).Alerts);
            Assert.Equal(Corner.BottomRight, s.OverlayFor(1).Corner);
            Assert.Equal(30, s.OverlayFor(1).FontSize);
            Assert.Equal(Corner.TopLeft, s.OverlayFor(2).Corner);
            Assert.Equal(18, s.Overlay.FontSize);
        }
        Directory.Delete(dir, true);
    }

    [Theory]
    [InlineData(10, 20, Corner.TopLeft, 10, 20)]
    [InlineData(1700, 20, Corner.TopRight, 20, 20)]
    [InlineData(10, 960, Corner.BottomLeft, 10, 20)]
    [InlineData(5000, 5000, Corner.BottomRight, 0, 0)]
    public void Dragged_position_becomes_corner_and_distance(double left, double top, Corner corner, double x, double y)
    {
        var r = Placement.From(left, top, 200, 100, 1920, 1080);
        Assert.Equal((corner, x, y), (r.Corner, r.X, r.Y));
        var back = Placement.ToPoint(r.Corner, r.X, r.Y, 200, 100, 1920, 1080);
        Assert.InRange(back.Left, 0, 1720);
        Assert.InRange(back.Top, 0, 980);
    }

    [Fact]
    public void Update_is_offered_only_when_newer_and_https()
    {
        Assert.NotNull(Updates.Parse("""{"version":"1.2.0","url":"https://x.test/r"}""", new Version(1, 0, 0)));
        Assert.Null(Updates.Parse("""{"version":"1.0.0","url":"https://x.test/r"}""", new Version(1, 0, 0)));
        Assert.Null(Updates.Parse("""{"version":"2.0.0","url":"file:///c:/x.exe"}""", new Version(1, 0, 0)));
        Assert.Null(Updates.Parse("not json", new Version(1, 0, 0)));
        Assert.True(Updates.Due(null, T0));
        Assert.False(Updates.Due(T0, T0.AddDays(10)));
    }
}
