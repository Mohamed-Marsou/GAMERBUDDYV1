using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GamerBuddy.Core;

namespace GamerBuddy.App;

public sealed partial class MainWindow
{
    private string _metric = "fps";

    private sealed record Metric(string Id, string Name, Func<Sample, double?> Pick, string Unit, string Color, Part? Part, double? YMin = null, double? YMax = null);

    private IEnumerable<Metric> Metrics() =>
    [
        new("fps", "FPS", s => s.Fps, "", "Cyan", null),
        new("gpu", "GPU temp", s => s.GpuTemp, " °C", "Amber", Part.Gpu),
        new("cpu", "CPU temp", s => s.CpuTemp, " °C", "Violet", Part.Cpu),
        new("load", "GPU load", s => s.GpuLoad, " %", "Green", null, 0, 100),
        new("ram", "Memory", s => s.RamUsed, " GB", "Text", null),
    ];

    private static List<string> TimeLabels(IReadOnlyList<Sample> samples)
    {
        if (samples.Count < 2) return [];
        var from = samples[0].TimeUtc.ToLocalTime();
        var to = samples[^1].TimeUtc.ToLocalTime();
        return Enumerable.Range(0, 5).Select(i => (from + (to - from) * (i / 4.0)).ToString("HH:mm", CultureInfo.InvariantCulture)).ToList();
    }

    private FrameworkElement GamePage(Game game)
    {
        var sessions = _app.Store.Sessions(game.Id);
        var stats = PlayStats.From(sessions);
        var last = sessions.FirstOrDefault();
        var samples = last == null ? [] : _app.Store.Samples(last.Id);
        var profile = _app.Settings.EditProfile(game.Id);
        var playing = _app.Engine.Current?.Id == game.Id;
        var limits = _app.Settings.Limits;

        // ----- banner
        var back = Ui.IconButton("Back", "Back to home", () => GoNamed("Home"));
        back.HorizontalAlignment = HorizontalAlignment.Left;
        var play = Ui.IconButton("Play", playing ? "Playing now" : "Play", () => _app.Launch(game), true);
        play.MinHeight = 48;
        Ui.Pulse(play);
        var fav = Ui.Button(game.Favorite ? "♥ Favourite" : "♡ Favourite", () => { game.Favorite = !game.Favorite; _app.Store.Save(game); Refresh(); });
        fav.MinHeight = 48;
        System.Windows.Automation.AutomationProperties.SetItemStatus(fav, game.Favorite ? "on" : "off");
        var info = string.Join(" · ", new[] { game.Genre, game.Developer, game.Released }.Where(x => x.Length > 0));
        var banner = new Grid { MinHeight = 232 };
        var cover = Ui.Cover(game, 232, false);
        cover.CornerRadius = new CornerRadius(16);
        banner.Children.Add(cover);
        banner.Children.Add(new Border { CornerRadius = new CornerRadius(16), Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(190, 0, 0, 0), 90) });
        var title = new TextBlock { Text = game.Name.ToUpperInvariant(), FontSize = 44, FontFamily = Ui.Display, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
        var meta = new TextBlock { Text = info.Length > 0 ? info : "Added by you", FontSize = 14, Foreground = Brushes.White };
        var bannerGrid = new Grid { Margin = new Thickness(32, 0, 32, 28), VerticalAlignment = VerticalAlignment.Bottom };
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition());
        bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bannerGrid.Children.Add(Ui.Col(4, title, meta));
        var bannerButtons = Ui.Row(12, play, fav);
        bannerButtons.VerticalAlignment = VerticalAlignment.Bottom;
        Grid.SetColumn(bannerButtons, 1);
        bannerGrid.Children.Add(bannerButtons);
        banner.Children.Add(bannerGrid);

        var manage = Ui.Row(8, Ui.Button("Game settings", () => Go(() => Ui.Page(Ui.IconButton("Back", "Back to " + game.Name, () => Go(() => GamePage(game), "Library")).Align(), Ui.Title("Settings for " + game.Name), GameOptions(game)), "Library")), Ui.Button("Edit game", () => EditGame(game)), Ui.Button("Add a past session", () => AddPastSession(game)), Ui.Button("Remove from library", () => RemoveGame(game)));

        // ----- totals
        var peakGpu = stats.MaxGpu;
        var gpuWarn = limits.TryGetValue(Part.Gpu, out var gl) ? gl.Warn : 83;
        var totals = Ui.Grid12(
            (Ui.Stat("Total played", sessions.Count == 0 ? "0 h" : Text.Short(stats.Total), $"{stats.Sessions} sessions"), 3),
            (Ui.Stat("Average session", sessions.Count == 0 ? "–" : Text.Short(stats.Average), sessions.Count == 0 ? "" : "Longest " + Text.Short(stats.Longest)), 3),
            (Ui.Stat("Average FPS", Text.Number(stats.AvgFps), stats.AvgFps == null ? "Needs the FPS switch on" : "", stats.AvgFps == null ? "Soft" : "Green"), 3),
            (Ui.Stat("Peak temperature", Text.Number(peakGpu, " °C"), peakGpu == null ? "" : peakGpu < gpuWarn ? "GPU · all safe" : "GPU · over the limit", peakGpu == null ? "Soft" : peakGpu < gpuWarn ? "Green" : "Red"), 3));

        // ----- session graph
        var metric = Metrics().FirstOrDefault(m => m.Id == _metric) ?? Metrics().First();
        var graphHost = new StackPanel();
        FrameworkElement Graph()
        {
            var chart = new ChartView(260) { ColorKey = metric.Color, Unit = metric.Unit, ShowAverage = true, YMin = metric.YMin, YMax = metric.YMax };
            if (metric.Part is { } p && limits.TryGetValue(p, out var l)) chart.Limit = l.Warn;
            chart.Set(samples.Select(metric.Pick), TimeLabels(samples));
            chart.Empty = metric.Id == "fps" ? "No FPS yet. " + _app.Engine.Fps.Words : "No readings yet. Play a session.";
            var values = samples.Select(metric.Pick).OfType<double>().ToList();
            string F(double v) => (metric.Unit == " GB" ? v.ToString("0.0", CultureInfo.InvariantCulture) : v.ToString("0", CultureInfo.InvariantCulture)) + metric.Unit;
            var cells = values.Count == 0 ? new[] { ("Lowest", "–"), ("Average", "–"), ("Highest", "–"), ("Detail", "–") } : new[]
            {
                ("Lowest", F(values.Min())), ("Average", F(values.Average())), ("Highest", F(values.Max())),
                metric.Id == "fps" ? ("1% low", Text.Number(last?.LowFps)) : metric.Part != null && chart.Limit is { } lim ? ("Over limit", $"{values.Count(v => v >= lim) * 5 / 60.0:0} min") : metric.Id == "ram" ? ("Total", Text.Number(samples.LastOrDefault()?.RamTotal, " GB")) : ("Full use", $"{values.Count(v => v >= 95) * 100 / values.Count}% of time"),
            };
            var sum = new UniformGrid4(cells);
            return Ui.Col(16, chart, Ui.Divider(), sum);
        }
        var chips = new WrapPanel();
        void Rebuild() { graphHost.Children.Clear(); graphHost.Children.Add(Graph()); }
        foreach (var m in Metrics())
        {
            var chip = Ui.Chip(m.Name, m.Id == metric.Id, () => { _metric = m.Id; Refresh(); });
            chip.Margin = new Thickness(0, 0, 8, 8);
            chips.Children.Add(chip);
        }
        Rebuild();
        var graphHead = new Grid();
        graphHead.ColumnDefinitions.Add(new ColumnDefinition());
        graphHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        graphHead.Children.Add(Ui.H2("Last session"));
        var when = Ui.Faint(last == null ? "" : $"{When(last.StartUtc)} · {Text.Short(last.Duration)}");
        Grid.SetColumn(when, 1);
        graphHead.Children.Add(when);
        var graphCard = Ui.Card(Ui.Col(16, graphHead, chips, graphHost));

        // ----- timer
        var timerCard = Ui.Card(TimerBox(game, profile));

        // ----- donut, days, smoothness
        var zoneSamples = sessions.Take(5).SelectMany(s => _app.Store.Samples(s.Id)).ToList();
        var (cool, warm, hot) = Health.Zones(zoneSamples, 70, gpuWarn);
        var hasZones = zoneSamples.Any(s => s.GpuTemp.HasValue);
        var donutCenter = Ui.Col(0, Ui.Label(sessions.Count == 0 ? "–" : Text.Short(stats.Total), 22, "Text", true), Ui.Faint("played"));
        donutCenter.HorizontalAlignment = HorizontalAlignment.Center;
        var donut = Ui.Donut([(cool, "Green"), (warm, "Amber"), (hot, "Red")], 136, donutCenter);
        donut.Name(hasZones ? $"Time by temperature: {cool:P0} cool, {warm:P0} warm, {hot:P0} hot" : "No temperature data yet");
        Border Swatch(string c) => new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(4), VerticalAlignment = VerticalAlignment.Center }.Res(Border.BackgroundProperty, c);
        UIElement Legend(string name, double share, string c)
        {
            var g = new Grid { MinHeight = 28 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var n = Ui.Label(name, 14).Margin(8, 0, 8, 0);
            Grid.SetColumn(n, 1);
            var p = Ui.Label(hasZones ? share.ToString("P0") : "–", 14, "Text", false, true);
            Grid.SetColumn(p, 2);
            g.Children.Add(Swatch(c)); g.Children.Add(n); g.Children.Add(p);
            return g;
        }
        var zoneCard = Ui.Card(Ui.Col(16, Ui.H2("Time by temperature"),
            Ui.Row(20, donut, Ui.Col(4, Legend("Cool", cool, "Green"), Legend("Warm", warm, "Amber"), Legend("Hot", hot, "Red"))),
            Ui.Faint($"Cool is under 70 °C, warm up to {gpuWarn:0} °C, hot is over your limit.")));

        var dayChart = new ChartView(190) { Kind = ChartKind.Bars, Unit = " h", ColorKey = "Violet", Highlight = stats.HoursByWeekday.Max() > 0 ? Array.IndexOf(stats.HoursByWeekday, stats.HoursByWeekday.Max()) : -1 }
            .Set(stats.HoursByWeekday.Select(x => (double?)x), Days);
        dayChart.Name("Hours played by weekday");
        var dayCard = Ui.Card(Ui.Col(16, Ui.H2("Days you play"), dayChart));

        var fpsSamples = samples.Where(s => s.Fps.HasValue).ToList();
        FrameworkElement smooth;
        if (fpsSamples.Count < 5 || stats.AvgFps == null)
            smooth = Ui.Col(8, Ui.Soft("No FPS readings yet."), Ui.Faint(_app.Engine.Fps.Words));
        else
        {
            var avg = fpsSamples.Average(s => s.Fps!.Value);
            var low = last?.LowFps ?? avg * 0.7;
            var score = (int)Math.Clamp(low / avg * 100, 0, 100);
            var stutters = fpsSamples.Count(s => s.Fps < avg * 0.7) * 5 / Math.Max(0.05, last!.Duration.TotalHours) / 60;
            var bar = new Border { Height = 12, CornerRadius = new CornerRadius(6) }.Res(Border.BackgroundProperty, "Card2");
            var fill = new Border { Height = 12, CornerRadius = new CornerRadius(6), HorizontalAlignment = HorizontalAlignment.Left }.Res(Border.BackgroundProperty, score >= 70 ? "Green" : score >= 45 ? "Amber" : "Red");
            var barGrid = new Grid();
            barGrid.Children.Add(bar);
            barGrid.Children.Add(fill);
            barGrid.SizeChanged += (_, e) => fill.Width = e.NewSize.Width * score / 100.0;
            barGrid.Name($"Smoothness {score} out of 100");
            UIElement Pair(string a, string b) { var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.Children.Add(Ui.Soft(a)); var v = Ui.Label(b, 14, "Text", false, true); Grid.SetColumn(v, 1); g.Children.Add(v); return g; }
            smooth = Ui.Col(12,
                Ui.Row(8, Ui.Label(score.ToString(), 40, "Text", true), Ui.Soft(score >= 70 ? "out of 100 · Very smooth" : score >= 45 ? "out of 100 · Some stutter" : "out of 100 · Stuttery").Align(HorizontalAlignment.Left, VerticalAlignment.Bottom)),
                barGrid, Pair("Average FPS", avg.ToString("0")), Pair("1% low FPS", low.ToString("0")), Pair("Stutters per hour", stutters.ToString("0")));
        }
        var smoothCard = Ui.Card(Ui.Col(16, Ui.H2("Smoothness"), smooth));

        // ----- sessions table
        var table = Ui.Col(0, SessionHeader());
        foreach (var s in sessions.Take(12)) table.Children.Add(SessionRow(s, gpuWarn));
        if (sessions.Count == 0) table.Children.Add(Ui.Row(16, Ui.Mascot(MascotMood.Sleeping, 72), Ui.Soft("Your graphs and sessions appear after the first time you play.")).Margin(0, 16, 0, 0));
        var sessionsCard = Ui.Card(Ui.Col(16, Ui.H2("Latest sessions"), table));
        var about = game.Description.Length > 0 ? Ui.Card(Ui.Col(8, Ui.H2("About"), Ui.Soft(game.Description), Ui.Faint(game.ExePath + (game.Source.Length > 0 ? " · details from " + game.Source : "")))) : null;

        return Ui.Page(back, banner, manage, totals, Ui.Grid12((graphCard, 8), (timerCard, 4)), Ui.Grid12((zoneCard, 4), (dayCard, 4), (smoothCard, 4)), sessionsCard, about);
    }

    private static readonly string[] Days = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

    private sealed class UniformGrid4 : Grid
    {
        public UniformGrid4((string K, string V)[] cells)
        {
            for (var i = 0; i < cells.Length; i++)
            {
                ColumnDefinitions.Add(new ColumnDefinition());
                var cell = Ui.Col(0, Ui.Eyebrow(cells[i].K), Ui.Label(cells[i].V, 20, "Text", true));
                SetColumn(cell, i);
                Children.Add(cell);
            }
        }
    }

    // ---------- timer ----------
    private FrameworkElement TimerBox(Game game, GameProfile profile)
    {
        var timer = _app.Engine.Timer;
        if (!timer.Armed && !timer.Done && _app.Engine.TimerGameId != game.Id) { timer.Set(profile.TimerMinutes); _app.Engine.TimerGameId = game.Id; }
        var ringHost = new ContentControl { Focusable = false, HorizontalAlignment = HorizontalAlignment.Center };
        var state = Ui.Faint("");
        var button = Ui.Button("", () => { });
        button.Res(StyleProperty, "Primary");
        button.MinHeight = 48;
        void Paint()
        {
            var clock = Ui.Label(SessionTimer.Clock(timer.Remaining), 30, "Text", true);
            var frac = timer.TotalSeconds == 0 ? 0 : timer.Remaining / timer.TotalSeconds;
            ringHost.Content = Ui.Ring(frac, "Cyan", 176, Ui.Col(0, clock, state.Align(HorizontalAlignment.Center)), 10);
            state.Text = timer.Done ? "done" : timer.Armed ? (_app.Engine.Current != null ? "running" : "waiting for the game") : timer.Remaining < timer.TotalSeconds ? "paused" : "ready";
            button.Content = timer.Armed ? "Pause timer" : timer.Remaining < timer.TotalSeconds && timer.Remaining > 0 ? "Resume timer" : "Start timer";
            ringHost.Name($"Timer {SessionTimer.Clock(timer.Remaining)} left, {state.Text}");
        }
        button.Click += (_, _) => { timer.Toggle(); _app.Engine.TimerGameId = game.Id; Paint(); };
        _second = Paint;
        Paint();

        void Choose(int minutes)
        {
            profile.TimerMinutes = minutes;
            _app.Save();
            timer.Set(minutes);
            _app.Engine.TimerGameId = game.Id;
            Refresh();
        }
        var presets = new[] { 30, 60, 120, 180 };
        var chips = Ui.Chips(presets.Select(m => (m >= 60 ? $"{m / 60} h" : $"{m} min", profile.TimerMinutes == m, (Action)(() => Choose(m)))).Append(("Custom", !presets.Contains(profile.TimerMinutes), () => CustomTimer(profile, Choose))));
        chips.HorizontalAlignment = HorizontalAlignment.Center;
        var sound = Ui.Line("Play a sound", Ui.Switch(profile.TimerSound, on => { profile.TimerSound = on; _app.Save(); }, "Play a sound when the timer ends"));
        var keys = Shortcuts.Caps(Shortcuts.KeysFor(_app.Settings, Shortcuts.Get("t")));
        return Ui.Col(16, Ui.Col(0, Ui.H2("Session timer"), Ui.Soft("Get a notification when time is up.")), ringHost, chips, button,
            Ui.Button("Preview the notification", _app.PreviewTimerToast),
            sound,
            Ui.Row(6, [Ui.Faint("Shortcut"), .. keys.Select(k => (UIElement)KeyCap(k))]).Align(HorizontalAlignment.Center));
    }

    private void CustomTimer(GameProfile profile, Action<int> choose)
    {
        var box = new TextBox { Text = profile.TimerMinutes.ToString(), Width = 120, MaxLength = 4, HorizontalAlignment = HorizontalAlignment.Left }.Name("Timer length in minutes");
        var error = Ui.Label("", 13, "Red");
        Modal(Ui.Col(12, Ui.H2("Custom timer"), Ui.Soft("How many minutes of play before the notification?"), box, error,
            Ui.Row(8, Ui.Button("Cancel", CloseModal), Ui.Button("Set timer", () =>
            {
                if (!int.TryParse(box.Text, out var m) || m is < 1 or > 1440) { error.Text = "Type a number from 1 to 1440."; return; }
                CloseModal();
                choose(m);
            }, true))), 420);
        box.Focus();
        box.SelectAll();
    }

    private static Border KeyCap(string text)
    {
        var t = Ui.Label(text, 13, "Text", false, true);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        var b = new Border { Child = t, MinWidth = 32, Height = 32, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1, 1, 1, 3), Padding = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        b.Res(Border.BackgroundProperty, "Card2").Res(Border.BorderBrushProperty, "Line");
        return b;
    }

    // ---------- sessions ----------
    private static Grid SessionGrid()
    {
        var g = new Grid { MinHeight = 56 };
        foreach (var w in new[] { 2.2, 1.2, 1, 1.1, 1.3 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        return g;
    }

    private UIElement SessionHeader()
    {
        var g = SessionGrid();
        g.MinHeight = 32;
        var i = 0;
        foreach (var h in new[] { "When", "Length", "Avg FPS", "GPU peak", "Verdict" })
        {
            var t = Ui.Eyebrow(h);
            Grid.SetColumn(t, i++);
            g.Children.Add(t);
        }
        return g;
    }

    private UIElement SessionRow(Session s, double warn)
    {
        var g = SessionGrid();
        void Put(UIElement e, int col) { e.SetValue(Grid.ColumnProperty, col); g.Children.Add(e); }
        Put(Ui.Label(When(s.StartUtc), 14, "Text", false, true), 0);
        Put(Ui.Label(Text.Short(s.Duration), 14), 1);
        Put(Ui.Label(Text.Number(s.AvgFps), 14), 2);
        Put(Ui.Label(Text.Number(s.MaxGpu, " °C"), 14), 3);
        var temp = Health.Temp(s);
        Put(temp == null ? Ui.Label("–", 14, "Soft") : temp < 70 ? Ui.Pill("Cool", "Green") : temp < warn ? Ui.Pill("Warm", "Amber") : Ui.Pill("Too hot", "Red"), 4);
        var buttons = Ui.Row(8, Ui.Button("Open report", () => Go(() => Report(s), "Library")), Ui.IconButton("Close", "", () => Ask("Delete this session?", "Its graphs are removed too. This cannot be undone.", "Delete", () => { _app.Store.DeleteSession(s.Id); Refresh(); })).Name("Delete session"));
        ((Button)buttons.Children[1]).Padding = new Thickness(12, 0, 12, 0);
        Put(buttons, 5);
        var wrap = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = g };
        wrap.Res(Border.BorderBrushProperty, "Line");
        return wrap;
    }

    private void AddPastSession(Game game)
    {
        var date = new TextBox { Text = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), Width = 160, HorizontalAlignment = HorizontalAlignment.Left }.Name("Date, day month year");
        var hours = new TextBox { Text = "1", Width = 80, MaxLength = 3 }.Name("Hours");
        var minutes = new TextBox { Text = "0", Width = 80, MaxLength = 2 }.Name("Minutes");
        var error = Ui.Label("", 13, "Red");
        Modal(Ui.Col(12, Ui.H2("Add a past session"), Ui.Soft("For time you played before Gamer Buddy, or that it missed. It counts in your totals, with no graphs."),
            Ui.Faint("Date (DD/MM/YYYY)"), date,
            Ui.Faint("How long"), Ui.Row(8, hours, Ui.Soft("h"), minutes, Ui.Soft("min")).Align(HorizontalAlignment.Left),
            error,
            Ui.Row(8, Ui.Button("Cancel", CloseModal), Ui.Button("Add session", () =>
            {
                if (!DateTime.TryParseExact(date.Text.Trim(), ["d/M/yyyy", "dd/MM/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) || day > DateTime.Today) { error.Text = "Use a date like 24/11/2026, not in the future."; return; }
                if (!int.TryParse(hours.Text, out var h) || !int.TryParse(minutes.Text, out var m) || h < 0 || m is < 0 or > 59 || h * 60 + m == 0 || h > 48) { error.Text = "Type a length above zero."; return; }
                _app.Store.AddManualSession(game.Id, day.AddHours(20).ToUniversalTime(), TimeSpan.FromMinutes(h * 60 + m));
                CloseModal();
                Refresh();
            }, true))), 460);
    }

    // ---------- session report ----------
    private FrameworkElement Report(Session session)
    {
        var game = _app.Store.Games().FirstOrDefault(g => g.Id == session.GameId);
        var samples = _app.Store.Samples(session.Id);
        var markers = _app.Store.Markers(session.Id);
        var back = Ui.IconButton("Back", "Back to " + (game?.Name ?? "library"), () => { if (game != null) Go(() => GamePage(game), "Library"); else GoNamed("Library"); });
        back.HorizontalAlignment = HorizontalAlignment.Left;
        var labels = TimeLabels(samples);
        Border Graph(Metric m)
        {
            var chart = new ChartView(180) { ColorKey = m.Color, Unit = m.Unit, ShowAverage = true, YMin = m.YMin, YMax = m.YMax };
            if (m.Part is { } p && _app.Settings.Limits.TryGetValue(p, out var l)) chart.Limit = l.Warn;
            chart.Set(samples.Select(m.Pick), labels);
            chart.Empty = m.Id == "fps" ? "No FPS in this session. " + _app.Engine.Fps.Words : "No readings in this session.";
            return Ui.Card(Ui.Col(12, Ui.H2(m.Name), chart));
        }
        var metrics = Metrics().ToList();
        var head = Ui.Row(20, Ui.Mascot(session.ThrottleSeconds > 60 ? MascotMood.Worried : MascotMood.Cheering, 80),
            Ui.Col(4, Ui.Eyebrow("Session report"), Ui.Label(game?.Name ?? "Game", 28, "Text", true), Ui.Soft($"{When(session.StartUtc)} · {Text.Short(session.Duration)}" + (session.IdleSeconds > 60 ? $" · {Text.Short(TimeSpan.FromSeconds(session.IdleSeconds))} away, not counted" : ""))));
        var tiles = Ui.Grid12(
            (Ui.Stat("Average FPS", Text.Number(session.AvgFps), "1% low " + Text.Number(session.LowFps)), 3),
            (Ui.Stat("GPU max", Text.Number(session.MaxGpu, " °C"), "Average " + Text.Number(session.AvgGpu, " °C")), 3),
            (Ui.Stat("CPU max", Text.Number(session.MaxCpu, " °C"), "Average " + Text.Number(session.AvgCpu, " °C")), 3),
            (Ui.Stat("Slowdowns", session.ThrottleSeconds < 30 ? "None" : Text.Short(TimeSpan.FromSeconds(session.ThrottleSeconds)), session.ThrottleSeconds < 30 ? "Your PC kept its speed" : "Heat made it slow itself down", session.ThrottleSeconds < 30 ? "Green" : "Red"), 3));
        var markerCard = markers.Count == 0 ? null : Ui.Card(Ui.Col(8, Ui.H2("Your markers"), Ui.Col(0, markers.Select(m => (UIElement)Ui.Line(m.AtUtc.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture), Ui.Soft(m.Note))).ToArray())));
        var del = Ui.Button("Delete this session", () => Ask("Delete this session?", "Its graphs are removed too. This cannot be undone.", "Delete", () => { _app.Store.DeleteSession(session.Id); if (game != null) Go(() => GamePage(game), "Library"); else GoNamed("Library"); }));
        return Ui.Page(back, head, tiles,
            Ui.Grid12((Graph(metrics[0]), 12)),
            Ui.Grid12((Graph(metrics[1]), 6), (Graph(metrics[2]), 6)),
            Ui.Grid12((Graph(metrics[3]), 6), (Graph(metrics[4]), 6)),
            markerCard, del.Align());
    }
}
