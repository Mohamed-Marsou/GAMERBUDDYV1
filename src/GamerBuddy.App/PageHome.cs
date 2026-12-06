using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using GamerBuddy.Core;

namespace GamerBuddy.App;

public sealed partial class MainWindow
{
    private static readonly string[] DayLetters = ["M", "T", "W", "T", "F", "S", "S"];

    private FrameworkElement Home()
    {
        var games = _app.Store.Games();
        var sessions = _app.Store.Sessions();
        var alerts = _app.Store.OpenAlerts();
        var profile = _app.Settings.Profile;
        var hour = DateTime.Now.Hour;
        var greeting = profile.IsBirthday(DateOnly.FromDateTime(DateTime.Today)) ? "Happy birthday" : hour < 12 ? "Good morning" : hour < 18 ? "Good afternoon" : "Good evening";
        var playing = _app.Engine.Current;

        var status = Ui.Row(8, new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), VerticalAlignment = VerticalAlignment.Center }.Res(Border.BackgroundProperty, playing != null ? "Cyan" : "Green"),
            Ui.Soft(playing != null ? "Playing " + playing.Name : "Watching for games"));
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(Ui.Col(4, Ui.Title($"{greeting}, {profile.DisplayName}"), status));
        var actions = Ui.Row(12, Ui.Button("Find my games", ImportGames), Ui.IconButton("Plus", "Add game", AddGame, true));
        Grid.SetColumn(actions, 1);
        actions.VerticalAlignment = VerticalAlignment.Top;
        header.Children.Add(actions);

        var rows = new List<UIElement?> { header };

        if (games.Count == 0)
        {
            rows.Add(Ui.Card(Ui.Row(32, Ui.Mascot(MascotMood.Sleeping, 140),
                Ui.Col(16, Ui.H2("Add your first game"), Ui.Soft("Let me find the games already on this PC (Steam, Epic, GOG, Ubisoft, EA, Xbox), or pick a game's .exe file. Tracking starts the moment a game runs."),
                    Ui.Row(12, Ui.IconButton("Download", "Find my games", ImportGames, true), Ui.Button("Pick a game file", AddGame)))), 40));
            rows.Add(Ui.Grid12(
                (HowCard("1", "Add your games", "I find them in your launchers, or pick a file."), 4),
                (HowCard("2", "Just play", "Stats show over the game. I watch from the tray."), 4),
                (HowCard("3", "Check your health", "See if your PC runs hotter over time."), 4)));
            return Ui.Page([.. rows]);
        }

        // hero + buddy
        var recent = sessions.Select(s => s.GameId).Distinct().Select(id => games.FirstOrDefault(g => g.Id == id)).OfType<Game>().Concat(games).Distinct().ToList();
        var hero = playing != null ? games.First(g => g.Id == playing.Id) : recent[0];
        var heroStats = PlayStats.From(sessions.Where(s => s.GameId == hero.Id).ToList());
        var lastText = sessions.FirstOrDefault(s => s.GameId == hero.Id) is { } ls ? $"last session {When(ls.StartUtc)}" : "never played yet";
        var play = Ui.IconButton("Play", playing?.Id == hero.Id ? "Playing now" : "Play", () => _app.Launch(hero), true);
        play.MinHeight = 48;
        Ui.Pulse(play);
        var heroCard = new Border { CornerRadius = new CornerRadius(16), MinHeight = 256, ClipToBounds = true, Child = new Grid() };
        var cover = Ui.Cover(hero, 256, false);
        cover.CornerRadius = new CornerRadius(16);
        var scrim = new Border { Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(200, 0, 0, 0), 90), CornerRadius = new CornerRadius(16) };
        var text = new TextBlock { Text = hero.Name, FontSize = 40, FontFamily = Ui.Display, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
        var meta = new TextBlock { Text = $"{Text.Short(heroStats.Total)} played · {lastText}", FontSize = 14, Foreground = Brushes.White };
        var eyebrow = new TextBlock { Text = playing?.Id == hero.Id ? "PLAYING NOW" : "CONTINUE PLAYING", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
        var timerBtn = Ui.Button("Set a timer", () => Go(() => GamePage(hero), "Library"));
        var pageBtn = Ui.Button("Game page", () => Go(() => GamePage(hero), "Library"));
        var info = Ui.Col(8, eyebrow, text, meta, Ui.Row(12, play, timerBtn, pageBtn).Margin(0, 8, 0, 0));
        info.VerticalAlignment = VerticalAlignment.Bottom;
        info.Margin = new Thickness(32);
        ((Grid)heroCard.Child).Children.Add(cover);
        ((Grid)heroCard.Child).Children.Add(scrim);
        ((Grid)heroCard.Child).Children.Add(info);

        var mood = _app.Mood;
        var weekSessions = sessions.Where(s => s.StartUtc > DateTime.UtcNow.AddDays(-7)).ToList();
        var warn = _app.Settings.Limits.TryGetValue(Part.Gpu, out var gl) ? gl.Warn : 83;
        var cool = weekSessions.Count(s => (s.MaxGpu ?? 0) < warn);
        var say = alerts.Count > 0 ? "Your graphics card ran hot recently. Want to look at it together?"
            : playing != null ? $"You are playing {playing.Name}. I am watching your temperatures."
            : _app.Engine.Timer.Done ? $"Time is up. Nice session, {profile.DisplayName}!"
            : _app.Quiet ? "Quiet mode is on. I will only speak up if something is critical."
            : weekSessions.Count == 0 ? "No sessions this week yet. Play something and I will keep an eye on things."
            : $"Nice week, {profile.DisplayName}. Your PC stayed cool in {cool} of {weekSessions.Count} sessions.";
        var quiet = Ui.Chip(_app.Quiet ? "Quiet on · tap to end" : "Quiet for 1 hour", _app.Quiet, () => { _app.SetQuiet(!_app.Quiet); Refresh(); });
        var buddy = Ui.Card(Ui.Col(16,
            Ui.Row(16, Ui.Mascot(mood, 96), Ui.Eyebrow($"{MascotArt.Name(App.MascotGender)} says")),
            Ui.Label(say, 18, "Text", false, true),
            Ui.Row(12, Ui.Button("Tell me more", () => GoNamed("Health")), quiet)));
        rows.Add(Ui.Grid12((heroCard, 8), (buddy, 4)));

        // live tiles
        var last = sessions.FirstOrDefault();
        var lastSamples = last == null ? [] : _app.Store.Samples(last.Id);
        var history = new List<Sample>(lastSamples.TakeLast(60));
        var latest = playing != null ? _app.Engine.Latest : lastSamples.LastOrDefault() ?? new Sample();
        var tiles = new List<(string Label, Func<Sample, double?> Pick, string Unit, string Color, Part? Part, string Note)>
        {
            ("Graphics card", s => s.GpuTemp, "°C", "Amber", Part.Gpu, ""),
            ("Processor", s => s.CpuTemp, "°C", "Violet", Part.Cpu, ""),
            ("Memory", s => s.RamUsed, "GB", "Green", null, ""),
            ("Average FPS", s => s.Fps, "FPS", "Cyan", null, ""),
        };
        var tileCards = new List<(UIElement, int)>();
        var updates = new List<Action<Sample>>();
        foreach (var (label, pick, unit, color, part, _) in tiles)
        {
            var value = Ui.Label("–", 40, "Text", true);
            var unitText = Ui.Label(unit, 14, "Soft");
            var note = Ui.Faint("");
            var pillHost = new ContentControl { Focusable = false, HorizontalAlignment = HorizontalAlignment.Right };
            var chart = new ChartView(64, true) { ColorKey = color };
            chart.Name(label + " trend");
            void Update(Sample s)
            {
                var v = pick(s);
                value.Text = v is { } x ? (unit == "GB" ? x.ToString("0.0", CultureInfo.InvariantCulture) : x.ToString("0", CultureInfo.InvariantCulture)) : "–";
                if (part is { } p && _app.Settings.Limits.TryGetValue(p, out var limit))
                {
                    var level = SafeLimits.Check(v, limit);
                    pillHost.Content = v == null ? null : level == Level.Ok ? Ui.Pill("Safe", "Green") : level == Level.Warning ? Ui.Pill("Watch", "Amber") : Ui.Pill("Hot", "Red");
                    note.Text = $"Limit {limit.Warn:0} {unit}";
                }
                else if (unit == "GB") { pillHost.Content = Ui.Pill("Normal", "Green"); note.Text = s.RamTotal is { } t && v is { } u ? $"of {t:0} GB · {u / t * 100:0}% in use" : ""; }
                else { pillHost.Content = v == null ? Ui.Pill("No data", "Amber") : Ui.Pill("Smooth", "Green"); note.Text = s.FpsLow is { } lo ? $"1% low {lo:0}" : _app.Engine.Fps.State is FpsState.NeedsRights or FpsState.Error ? "See Settings to turn on" : "Shows while you play"; }
                chart.Set(history.Select(pick));
            }
            updates.Add(Update);
            Update(latest);
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.Children.Add(Ui.Label(label, 13, "Soft", false, true));
            Grid.SetColumn(pillHost, 1);
            head.Children.Add(pillHost);
            tileCards.Add((Ui.Card(Ui.Col(4, head, Ui.Row(6, value, unitText), note, chart.Margin(0, 8, 0, 0)), 20), 3));
        }
        rows.Add(Ui.Grid12([.. tileCards]));
        _live = s =>
        {
            history.Add(s);
            if (history.Count > 60) history.RemoveAt(0);
            foreach (var u in updates) u(s);
        };

        foreach (var alert in alerts)
        {
            var name = games.FirstOrDefault(g => g.Id == alert.GameId)?.Name ?? "a game";
            var unit = SafeLimits.Unit(alert.Part);
            var banner = Ui.Card(Ui.Row(20, new TextBlock { Width = 0 },
                Ui.Icon("Warn", 32).Res(TextElement.ForegroundProperty, "Amber").Align(),
                Ui.Col(2, Ui.Label($"Your {SafeLimits.Name(alert.Part).ToLowerInvariant()} reached {alert.Peak:0} {unit} in {name}", 18, "Text", true),
                    Ui.Soft($"{When(alert.StartUtc)}. Stays here until you solve it, ignore it, or a cooler session passes.")),
                Ui.Row(12, Ui.Button("Solved", () => { _app.Store.SetAlertState(alert.Id, AlertState.Solved); Refresh(); }, true), Ui.Button("Ignore", () => { _app.Store.SetAlertState(alert.Id, AlertState.Ignored); Refresh(); }), Ui.Button("See graph", () => ShowAlert(alert)))), 20);
            banner.BorderThickness = new Thickness(2);
            banner.Res(Border.BorderBrushProperty, "Amber");
            banner.Name("Heat alert");
            rows.Add(banner);
        }

        // week + games
        var week = PlayStats.From(weekSessions);
        var lastWeek = PlayStats.From(sessions.Where(s => s.StartUtc > DateTime.UtcNow.AddDays(-14) && s.StartUtc <= DateTime.UtcNow.AddDays(-7)).ToList());
        var diff = week.Total.TotalHours - lastWeek.Total.TotalHours;
        var byDay = Enumerable.Range(0, 7).Select(i => weekSessions.Where(s => ((int)s.StartUtc.ToLocalTime().DayOfWeek + 6) % 7 == i).Sum(s => s.Duration.TotalHours)).ToList();
        var peakDay = byDay.IndexOf(byDay.Max());
        var weekChart = new ChartView(210) { Kind = ChartKind.Bars, Unit = " h", Highlight = byDay.Max() > 0 ? peakDay : -1 }.Set(byDay.Select(x => (double?)x), DayLetters);
        weekChart.Name("Hours played each day this week");
        var weekHead = new Grid();
        weekHead.ColumnDefinitions.Add(new ColumnDefinition());
        weekHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        weekHead.Children.Add(Ui.Col(0, Ui.H2("This week"), Ui.Soft("Hours played per day")));
        var weekNum = Ui.Col(0, Ui.Label(Text.Short(week.Total), 32, "Text", true), Ui.Label(diff >= 0 ? $"▲ {diff:0.0} h more than last week" : $"▼ {-diff:0.0} h less than last week", 13, diff >= 0 ? "Green" : "Amber", false, true));
        Grid.SetColumn(weekNum, 1);
        weekNum.HorizontalAlignment = HorizontalAlignment.Right;
        weekHead.Children.Add(weekNum);
        var weekCard = Ui.Card(Ui.Col(16, weekHead, weekChart));

        var list = Ui.Col(4, recent.Take(4).Select(g => (UIElement)GameRow(g, sessions)).ToArray());
        var listHead = new Grid();
        listHead.ColumnDefinitions.Add(new ColumnDefinition());
        listHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        listHead.Children.Add(Ui.H2("Your games"));
        var openLib = Ui.Button("Open library", () => GoNamed("Library"));
        Grid.SetColumn(openLib, 1);
        listHead.Children.Add(openLib);
        rows.Add(Ui.Grid12((weekCard, 7), (Ui.Card(Ui.Col(16, listHead, list)), 5)));

        return Ui.Page([.. rows]);
    }

    private FrameworkElement HowCard(string n, string title, string text) =>
        Ui.Card(Ui.Row(16, Ui.Ring(1, "Cyan", 44, Ui.Label(n, 18, "Text", true), 4), Ui.Col(2, Ui.Label(title, 16, "Text", false, true), Ui.Soft(text))));

    private Button GameRow(Game g, List<Session> sessions)
    {
        var mine = sessions.Where(s => s.GameId == g.Id).ToList();
        var hours = Text.Short(PlayStats.From(mine).Total);
        var when = mine.Count > 0 ? RelativeDay(mine[0].StartUtc) : "not played yet";
        var cover = Ui.Cover(g, 48);
        cover.Width = 48;
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = Ui.Col(0, Ui.Label(g.Name, 15, "Text", false, true), Ui.Faint($"{hours} · {when}"));
        text.Margin = new Thickness(16, 0, 0, 0);
        Grid.SetColumn(text, 1);
        var chevron = Ui.Icon("Chevron");
        chevron.Res(TextElement.ForegroundProperty, "Soft");
        Grid.SetColumn(chevron, 2);
        row.Children.Add(cover);
        row.Children.Add(text);
        row.Children.Add(chevron);
        var b = new Button { Content = row };
        b.Res(StyleProperty, "Row");
        b.Name("Open " + g.Name);
        b.Click += (_, _) => Go(() => GamePage(g), "Library");
        return b;
    }

    private static string RelativeDay(DateTime utc)
    {
        var days = (DateTime.Today - utc.ToLocalTime().Date).Days;
        return days <= 0 ? "today" : days == 1 ? "yesterday" : days < 7 ? $"{days} days ago" : utc.ToLocalTime().ToString("d MMM", CultureInfo.InvariantCulture);
    }
}
