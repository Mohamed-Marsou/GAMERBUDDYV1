using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using GamerBuddy.Core;

namespace GamerBuddy.App;

/// <summary>
/// "GamerBuddy.exe --shots folder": fills a throw-away database with sample data and saves a picture of each page.
/// It never touches the real data folder. Used to check the look without playing a game.
/// </summary>
public sealed partial class App
{
    public static int RunShots(string folder)
    {
        Directory.CreateDirectory(folder);
        var app = new App();
        app.Startup += (_, _) => app.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { try { app.Shots(folder); } catch (Exception e) { File.WriteAllText(Path.Combine(folder, "shots-error.txt"), e.ToString()); } app.Shutdown(); });
        return app.Run();
    }

    private void Shots(string folder)
    {
        var temp = Path.Combine(Path.GetTempPath(), "gb-shots-" + Guid.NewGuid().ToString("N"));
        Prepare(temp);
        Seed();
        Theme.Motion = false;
        var window = new MainWindow(this) { Left = -4000, Top = 0, Width = 1360, Height = 900, ShowInTaskbar = false };
        window.Show();
        Theme.Motion = false;
        foreach (var (gender, dark, pages) in new (Gender, bool, string[])[]
        {
            (Gender.Female, true, ["Home", "Library", "Game", "Rich", "Health", "Shortcuts", "Settings", "Profile", "Report"]),
            (Gender.Male, false, ["Home", "Game", "Health", "Profile"]),
        })
        {
            Settings.Profile.Gender = gender;
            Settings.Theme = dark ? AppTheme.Dark : AppTheme.Light;
            Theme.Apply(Settings.Theme);
            foreach (var page in pages)
            {
                var png = window.Snapshot(page);
                File.WriteAllBytes(Path.Combine(folder, $"{(gender == Gender.Female ? "girl" : "boy")}-{(dark ? "dark" : "light")}-{page.ToLowerInvariant()}.png"), MascotIcons.Png(png));
            }
        }
        window.Close();
        Quitting = true;
        Store.Dispose();
        try { Directory.Delete(temp, true); } catch (IOException) { }
    }

    private void Seed()
    {
        var p = Settings.Profile;
        p.FirstName = "Mohamed"; p.LastName = "Tmarsou"; p.Nickname = "Mo"; p.Bio = "Racing and strategy games, late at night.";
        p.Extras = [new("Platform", "PC"), new("Main game", "Neon Drift"), new("Controller", "Gamepad")];
        Settings.Reminders[0].On = true;
        var names = new[] { ("Neon Drift", "Racing"), ("Iron Frontier", "Strategy"), ("Void Harbor", "Adventure"), ("Skyforge", "Action"), ("Ashen Vale", "RPG") };
        var games = names.Select((n, i) => { var g = new Game { Name = n.Item1, Genre = n.Item2, ExePath = $@"C:\Games\{n.Item1}\{n.Item1.Replace(" ", "")}.exe", Favorite = i == 0, Source = "Steam", Description = "Sample game used for the screenshots." }; Store.Save(g); return g; }).ToList();
        Store.Save(new Game { Name = "Hearts of Iron IV", ExePath = @"C:\Games\hoi4\hoi4.exe", Source = "Steam", Details = new GameDetails { SteamAppId = "394360" } });
        var now = DateTime.UtcNow;
        var cleanedAt = now.AddDays(-25);
        Store.AddEvent(cleanedAt, "Cleaned dust filters", "Maintenance", null);
        Store.AddEvent(now.AddDays(-9), "GPU driver update", "Software", null);
        var rnd = new Random(7);
        for (var i = 40; i >= 1; i--)
        {
            var game = games[i % 3 == 0 ? 1 : i % 5 == 0 ? 2 : 0];
            var start = now.AddDays(-i * 2.1).AddHours(-(i % 5));
            var minutes = 50 + rnd.Next(100);
            var id = Store.StartSession(game.Id, start);
            var after = start > cleanedAt;
            var samples = new List<Sample>();
            for (var m = 0; m < minutes; m += 2)
            {
                var t = (after ? 68 : 71 + (40 - i) * 0.25) + 4 * Math.Sin(m / 17.0) + rnd.NextDouble() * 2;
                var load = 92 + 5 * Math.Sin(m / 11.0);
                samples.Add(new Sample { TimeUtc = start.AddMinutes(m), GpuTemp = t, GpuLoad = load, GpuClock = 1900 - (t > 80 ? 260 : 0) + rnd.Next(30), CpuTemp = 58 + 6 * Math.Sin(m / 13.0), CpuLoad = 40 + 12 * Math.Sin(m / 9.0), CpuClock = 4400, RamUsed = 9 + 0.01 * m, RamTotal = 16, Fps = 141 + 9 * Math.Sin(m / 7.0) + rnd.Next(5), FpsLow = 96, DiskTemp = 41, BoardTemp = 35 });
            }
            foreach (var s in samples) Store.AddSample(id, s);
            var st = SessionStats.From(samples);
            Store.UpdateSession(new Session(id, game.Id, start, start.AddMinutes(minutes), samples.Average(s => s.Fps), 96, samples.Max(s => s.GpuTemp), samples.Max(s => s.CpuTemp), samples.Max(s => s.RamUsed),
                st.AvgGpu, st.P95Gpu, st.AvgCpu, st.P95Cpu, 0, st.ThrottleSeconds));
            if (i == 1) Store.AddMarker(id, start.AddMinutes(30), "Stutter on the last lap");
        }
        for (var i = 0; i < 200; i++)
            Store.AddIdleSample(new Sample { TimeUtc = now.AddMinutes(-i * 7), CpuTemp = 42 + 3 * Math.Sin(i / 9.0), GpuTemp = 36 + Math.Sin(i / 5.0), CpuLoad = 6 + 5 * Math.Abs(Math.Sin(i / 3.0)), RamUsed = 7, RamTotal = 16 });
        Store.AddFinding(now.AddHours(-5), "Processor", "chrome keeps your processor busy", "It used about 52% of the processor while you were away. If you do not know why, check it in Task Manager.", "chrome");
        Store.AddFinding(now.AddHours(-30), "Sleep", "PC woke up", "It slept for 7 h 12 m.", "");
        Store.AddAlertForShots(games[0].Id, now);
        Store.SaveSettings(Settings);
    }
}
