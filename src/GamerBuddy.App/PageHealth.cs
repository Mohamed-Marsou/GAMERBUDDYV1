using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using GamerBuddy.Core;
using Microsoft.Win32;

namespace GamerBuddy.App;

public sealed partial class MainWindow
{
    private long _healthGame;
    private string _range = "12w";
    private string _idleMetric = "cpu";

    private FrameworkElement HealthPage(Game? _)
    {
        var games = _app.Store.Games();
        var sessionsAll = _app.Store.Sessions();
        var limits = _app.Settings.Limits;
        var gpuWarn = limits.TryGetValue(Part.Gpu, out var gl) ? gl.Warn : 83;
        if (games.Count > 0 && games.All(g => g.Id != _healthGame))
            _healthGame = sessionsAll.GroupBy(s => s.GameId).OrderByDescending(x => x.Sum(s => s.Duration.Ticks)).Select(x => x.Key).FirstOrDefault(games[0].Id);
        var game = games.FirstOrDefault(g => g.Id == _healthGame);
        var sessions = game == null ? [] : _app.Store.Sessions(game.Id);
        var events = _app.Store.Events(game?.Id);

        // ----- header
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(Ui.Col(4, Ui.Title("PC health"), Ui.Soft("How your PC changes over time, and what it does while you are away.")));
        var export = Ui.Button("Export health report", () => ExportReport(game, sessions, events), true);
        Grid.SetColumn(export, 1);
        export.VerticalAlignment = VerticalAlignment.Top;
        header.Children.Add(export);

        var gameChips = games.Count > 1 ? Ui.Chips(games.Take(8).Select(g => (g.Name, g.Id == _healthGame, (Action)(() => { _healthGame = g.Id; Refresh(); })))) : null;

        // ----- heat trend
        var (weeks, byDay) = _range switch { "4w" => (28, true), "6m" => (26, false), _ => (12, false) };
        var points = Health.Weekly(sessions, weeks, DateTime.Now, byDay);
        var withTemp = points.Where(p => p.Temp.HasValue).ToList();
        var heat = new ChartView(280) { ColorKey = "Amber", Unit = " °C", Limit = gpuWarn, Empty = "Play a few sessions and the heat trend appears here." };
        heat.Set(withTemp.Select(p => p.Temp), withTemp.Count == 0 ? null : EvenLabels(withTemp.Select(p => p.WeekStart).ToList(), byDay ? "d MMM" : "d MMM"));
        heat.Name("Average graphics card temperature over time");
        var rangeChips = Ui.Chips([("4 weeks", _range == "4w", () => { _range = "4w"; Refresh(); }), ("12 weeks", _range == "12w", () => { _range = "12w"; Refresh(); }), ("6 months", _range == "6m", () => { _range = "6m"; Refresh(); })]);
        var heatHead = new Grid();
        heatHead.ColumnDefinitions.Add(new ColumnDefinition());
        heatHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heatHead.Children.Add(Ui.Col(0, Ui.H2(game == null ? "Graphics card heat" : $"Graphics card heat in {game.Name}"), Ui.Soft($"Average temperature per {(byDay ? "day" : "week")}")));
        Grid.SetColumn(rangeChips, 1);
        heatHead.Children.Add(rangeChips);
        var heatCard = Ui.Card(Ui.Col(16, heatHead, heat));

        // ----- verdict
        var newest = sessions.ToList();
        var trend = Health.Trend(newest);
        GameEvent? best = null;
        Comparison? cmp = null;
        foreach (var e in events)
            if (Health.BeforeAfter(sessions, e.AtUtc) is { } c && Math.Abs(c.Delta) >= Health.MinChange) { best = e; cmp = c; break; }
        cmp ??= events.Select(e => (e, c: Health.BeforeAfter(sessions, e.AtUtc))).Where(x => x.c != null).Select(x => { best = x.e; return x.c; }).FirstOrDefault();
        var verdict = Health.Verdict(cmp, trend, game?.Name ?? "Your game", best?.Title, best?.AtUtc.ToLocalTime());
        var mood = cmp is { Delta: <= -Health.MinChange } || trend.Direction == TrendDirection.Cooler ? MascotMood.Cheering
            : cmp is { Delta: >= Health.MinChange } || trend.Direction == TrendDirection.Hotter ? MascotMood.Worried
            : trend.Direction == TrendDirection.NotEnough ? MascotMood.Sleeping : MascotMood.Watching;
        var verdictCard = Ui.Card(Ui.Col(16, Ui.Mascot(mood, 112).Align(HorizontalAlignment.Left, VerticalAlignment.Top),
            Ui.Eyebrow($"{MascotArt.Name(App.MascotGender)}'s verdict"), Ui.Label(verdict, 20, "Text", true),
            Ui.Faint(sessions.Count == 0 ? "No sessions yet." : $"Based on {sessions.Count} sessions. {Health.Caveat}")));

        // ----- before and after, events
        FrameworkElement ba;
        if (cmp != null && best != null)
        {
            var max = Math.Max(cmp.Before, cmp.After) * 1.1;
            UIElement Bar(string label, double v, string color)
            {
                var track = new Border { Height = 16, CornerRadius = new CornerRadius(8) }.Res(Border.BackgroundProperty, "Card2");
                var fill = new Border { Height = 16, CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Left }.Res(Border.BackgroundProperty, color);
                var g = new Grid();
                g.Children.Add(track);
                g.Children.Add(fill);
                g.SizeChanged += (_, e) => fill.Width = e.NewSize.Width * v / max;
                var head = new Grid();
                head.ColumnDefinitions.Add(new ColumnDefinition());
                head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                head.Children.Add(Ui.Soft(label));
                var val = Ui.Label($"{v:0} °C", 14, "Text", false, true);
                Grid.SetColumn(val, 1);
                head.Children.Add(val);
                return Ui.Col(6, head, g);
            }
            var delta = cmp.Delta;
            ba = Ui.Col(16,
                Ui.Soft($"Average graphics card temperature around \"{best.Title}\" on {best.AtUtc.ToLocalTime():d MMM}."),
                Bar($"Before · {cmp.BeforeCount} sessions", cmp.Before, "Amber"), Bar($"After · {cmp.AfterCount} sessions", cmp.After, delta <= 0 ? "Green" : "Red"),
                Ui.Row(12, Ui.Label($"{(delta <= 0 ? "−" : "+")}{Math.Abs(delta):0} °C", 28, delta <= 0 ? "Green" : "Red", true), Ui.Soft(delta <= 0 ? "cooler" : "hotter").Align(HorizontalAlignment.Left, VerticalAlignment.Bottom)));
        }
        else ba = Ui.Col(8, Ui.Soft("Log something you changed, like cleaning your PC, then play at least three sessions before and after it. Axo compares them for you."));
        var baCard = Ui.Card(Ui.Col(16, Ui.H2("Before and after"), ba));

        var eventList = events.Count == 0 ? (UIElement)Ui.Soft("No events yet.") : Ui.Col(8, events.Take(6).Select(e => (UIElement)EventRow(e)).ToArray());
        var evHead = new Grid();
        evHead.ColumnDefinitions.Add(new ColumnDefinition());
        evHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        evHead.Children.Add(Ui.H2("Events you logged"));
        var addEvent = Ui.IconButton("Plus", "Add event", () => AddEvent(game));
        Grid.SetColumn(addEvent, 1);
        evHead.Children.Add(addEvent);
        var evCard = Ui.Card(Ui.Col(16, evHead, eventList));

        // ----- slowdowns and calendar
        var slowWeeks = Health.Weekly(sessions, 12, DateTime.Now);
        var slow = new ChartView(200) { Kind = ChartKind.Bars, ColorKey = "Red", Unit = " min", LabelEvery = 3, Highlight = slowWeeks.Count > 0 && slowWeeks.Max(w => w.ThrottleMinutes) > 0 ? slowWeeks.IndexOf(slowWeeks.MaxBy(w => w.ThrottleMinutes)!) : -1 }
            .Set(slowWeeks.Select(w => (double?)Math.Round(w.ThrottleMinutes, 1)), slowWeeks.Select(w => w.WeekStart.ToString("d MMM", CultureInfo.InvariantCulture)));
        slow.Name("Minutes per week when heat made your PC slow itself down");
        var slowCard = Ui.Card(Ui.Col(16, Ui.Col(0, Ui.H2("Slowdowns per week"), Ui.Soft("Minutes when heat made your PC slow itself down.")), slow));
        var map = Ui.PlayMap(sessionsAll.GroupBy(s => s.StartUtc.ToLocalTime().Date).ToDictionary(g => g.Key, g => g.Sum(s => s.Duration.TotalHours)));
        var mapCard = Ui.Card(Ui.Col(16, Ui.H2("Play days, last 6 months"), map));

        // ----- while you were away
        var away = AwayCard();

        // ----- parts table
        var since = DateTime.UtcNow.AddDays(-30);
        var recent = sessions.Where(s => s.StartUtc > since).ToList();
        var lastSession = sessionsAll.FirstOrDefault();
        var lastSamples = lastSession == null ? [] : _app.Store.Samples(lastSession.Id);
        string Dash(double? v, string unit = " °C") => v is { } x ? x.ToString("0", CultureInfo.InvariantCulture) + unit : "–";
        (string, string, string, string, string, string) Row(string name, Func<Sample, double?> pick, string unit, double? avg, double? peak, string trendText, string tone)
        {
            var now = lastSamples.Select(pick).OfType<double>().LastOrDefault();
            return (name, now == 0 ? "–" : Dash(now == default ? null : now, unit), Dash(avg, unit), Dash(peak, unit), trendText, tone);
        }
        var gpuTrend = TrendWords(trend);
        var parts = new[]
        {
            Row("Graphics card", s => s.GpuTemp, " °C", recent.Count == 0 ? null : recent.Average(s => s.AvgGpu ?? s.MaxGpu ?? 0), recent.Max(s => s.MaxGpu), gpuTrend.Text, gpuTrend.Tone),
            Row("Processor", s => s.CpuTemp, " °C", recent.Count == 0 ? null : recent.Average(s => s.AvgCpu ?? s.MaxCpu ?? 0), recent.Max(s => s.MaxCpu), "–", "Soft"),
            Row("Storage", s => s.DiskTemp, " °C", lastSamples.Select(s => s.DiskTemp).OfType<double>().DefaultIfEmpty().Average() is var a1 and > 0 ? a1 : null, lastSamples.Select(s => s.DiskTemp).OfType<double>().DefaultIfEmpty().Max() is var p1 and > 0 ? p1 : null, "–", "Soft"),
            Row("Motherboard", s => s.BoardTemp, " °C", lastSamples.Select(s => s.BoardTemp).OfType<double>().DefaultIfEmpty().Average() is var a2 and > 0 ? a2 : null, lastSamples.Select(s => s.BoardTemp).OfType<double>().DefaultIfEmpty().Max() is var p2 and > 0 ? p2 : null, "–", "Soft"),
            Row("Memory", s => s.RamUsed, " GB", lastSamples.Select(s => s.RamUsed).OfType<double>().DefaultIfEmpty().Average() is var a3 and > 0 ? a3 : null, recent.Count == 0 ? null : recent.Max(s => s.MaxRam), "–", "Soft"),
        };
        var table = Ui.Col(0, PartRow("Part", "Now", "30-day average", "Peak", "Trend", "Soft", true));
        foreach (var p in parts) table.Children.Add(PartRow(p.Item1, p.Item2, p.Item3, p.Item4, p.Item5, p.Item6, false));
        var partsCard = Ui.Card(Ui.Col(16, Ui.H2("Every part at a glance"), table));

        return Ui.Page(header, gameChips,
            Ui.Grid12((heatCard, 8), (verdictCard, 4)),
            Ui.Grid12((baCard, 6), (evCard, 6)),
            Ui.Grid12((slowCard, 4), (mapCard, 8)),
            away, partsCard);
    }

    private static List<string> EvenLabels(IReadOnlyList<DateTime> dates, string format)
    {
        if (dates.Count == 0) return [];
        var count = Math.Min(dates.Count, 7);
        return Enumerable.Range(0, count).Select(i => dates[(int)Math.Round(i * (dates.Count - 1) / (double)Math.Max(1, count - 1))].ToString(format, CultureInfo.InvariantCulture)).ToList();
    }

    private static (string Text, string Tone) TrendWords((TrendDirection Direction, double Delta) t) => t.Direction switch
    {
        TrendDirection.Cooler => ($"▼ Cooler by {Math.Abs(t.Delta):0} °C", "Green"),
        TrendDirection.Hotter => ($"▲ Hotter by {t.Delta:0} °C", "Red"),
        TrendDirection.Same => ("= No change", "Soft"),
        _ => ("Needs more sessions", "Soft"),
    };

    private UIElement PartRow(string a, string b, string c, string d, string e, string tone, bool head)
    {
        var g = new Grid { MinHeight = head ? 32 : 52 };
        foreach (var w in new[] { 2.0, 1, 1.4, 1, 1.6 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
        var texts = new[] { a, b, c, d, e };
        for (var i = 0; i < 5; i++)
        {
            var t = head ? Ui.Eyebrow(texts[i]) : Ui.Label(texts[i], 14, i == 4 ? tone : "Text", false, i is 0 or 4);
            Grid.SetColumn(t, i);
            g.Children.Add(t);
        }
        var wrap = new Border { BorderThickness = new Thickness(0, head ? 0 : 1, 0, 0), Child = g };
        wrap.Res(Border.BorderBrushProperty, "Line");
        return wrap;
    }

    private UIElement EventRow(GameEvent e)
    {
        var g = new Grid { MinHeight = 56 };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var date = Ui.Label(e.AtUtc.ToLocalTime().ToString("d MMM", CultureInfo.InvariantCulture), 13, "Soft", false, true);
        var title = Ui.Label(e.Title, 15, "Text", false, true);
        Grid.SetColumn(title, 1);
        var kind = Ui.Pill(e.Kind, "Cyan");
        kind.Margin = new Thickness(12, 0, 8, 0);
        Grid.SetColumn(kind, 2);
        var del = Ui.IconButton("Close", "", () => { _app.Store.DeleteEvent(e.Id); Refresh(); }).Name("Delete event " + e.Title);
        del.Padding = new Thickness(10, 0, 10, 0);
        Grid.SetColumn(del, 3);
        g.Children.Add(date); g.Children.Add(title); g.Children.Add(kind); g.Children.Add(del);
        var wrap = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(12, 0, 8, 0), Child = g };
        wrap.Res(Border.BorderBrushProperty, "Line");
        return wrap;
    }

    private void AddEvent(Game? game)
    {
        var title = new TextBox { MaxLength = 80, Text = "Cleaned dust filters" }.Name("What you changed");
        var date = new TextBox { Text = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), Width = 160, HorizontalAlignment = HorizontalAlignment.Left }.Name("Date, day month year");
        var kind = "Maintenance";
        var allGames = game == null;
        var error = Ui.Label("", 13, "Red");
        var host = new ContentControl { Focusable = false };
        void Chips()
        {
            host.Content = Ui.Col(12,
                Ui.Chips(new[] { "Maintenance", "Software", "Hardware", "Setting" }.Select(k => (k, kind == k, (Action)(() => { kind = k; Chips(); })))),
                game == null ? null : Ui.Chips([("Only " + game.Name, !allGames, () => { allGames = false; Chips(); }), ("All games", allGames, () => { allGames = true; Chips(); })]));
        }
        Chips();
        Modal(Ui.Col(12, Ui.H2("Log an event"), Ui.Soft("Something you changed that could affect heat. Axo compares your sessions before and after it."),
            Ui.Faint("What changed"), title, Ui.Faint("Date (DD/MM/YYYY)"), date, Ui.Faint("Kind"), host, error,
            Ui.Row(8, Ui.Button("Cancel", CloseModal), Ui.Button("Save event", () =>
            {
                if (title.Text.Trim().Length == 0) { error.Text = "Say what changed."; return; }
                if (!DateTime.TryParseExact(date.Text.Trim(), ["d/M/yyyy", "dd/MM/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) || day > DateTime.Today) { error.Text = "Use a date like 12/11/2026, not in the future."; return; }
                _app.Store.AddEvent(day.AddHours(12).ToUniversalTime(), title.Text.Trim(), kind, allGames ? null : game?.Id);
                CloseModal();
                Refresh();
            }, true))), 520);
    }

    // ---------- while you were away ----------
    private FrameworkElement AwayCard()
    {
        var on = _app.Settings.IdleWatch;
        var toggle = Ui.Switch(on, v => { _app.Settings.IdleWatch = v; _app.Save(); Refresh(); }, "Keep watching while idle");
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(Ui.Col(0, Ui.H2("While you were away"), Ui.Soft("Axo keeps reading temperatures and speeds when no game runs, and tells you if a program wastes your PC.")));
        Grid.SetColumn(toggle, 1);
        head.Children.Add(toggle);
        if (!on) return Ui.Card(Ui.Col(16, head, Ui.Soft("Idle watching is off. Turn it on to see what your PC does when nobody is using it.")));

        var samples = _app.Store.IdleSamples(DateTime.UtcNow.AddHours(-24));
        var (id, label, pick, unit, color) = _idleMetric switch
        {
            "gpu" => ("gpu", "GPU temp", (Func<Sample, double?>)(s => s.GpuTemp), " °C", "Amber"),
            "cpuload" => ("cpuload", "CPU load", s => s.CpuLoad, " %", "Cyan"),
            "ram" => ("ram", "Memory", s => s.RamPercent, " %", "Green"),
            _ => ("cpu", "CPU temp", s => s.CpuTemp, " °C", "Violet"),
        };
        var chart = new ChartView(200) { ColorKey = color, Unit = unit, Empty = "Idle readings appear here after a few minutes." };
        chart.Set(samples.Select(pick), TimeLabels(samples));
        chart.Name($"{label} over the last 24 hours while no game runs");
        var chips = Ui.Chips([("CPU temp", id == "cpu", () => { _idleMetric = "cpu"; Refresh(); }), ("GPU temp", id == "gpu", () => { _idleMetric = "gpu"; Refresh(); }), ("CPU load", id == "cpuload", () => { _idleMetric = "cpuload"; Refresh(); }), ("Memory", id == "ram", () => { _idleMetric = "ram"; Refresh(); })]);

        var findings = _app.Store.Findings();
        var list = findings.Count == 0
            ? (UIElement)Ui.Row(16, Ui.Mascot(MascotMood.Sleeping, 64), Ui.Soft("Nothing suspicious so far. A program is reported when it keeps the PC busy for minutes while you are away.")).Align()
            : Ui.Col(8, findings.Take(6).Select(f => (UIElement)FindingRow(f)).ToArray());
        return Ui.Card(Ui.Col(16, head, chips, chart, Ui.Divider(), Ui.Label("Reports", 15, "Text", false, true), list));
    }

    private UIElement FindingRow(Finding f)
    {
        var kindColor = f.Kind is "Sleep" ? "Cyan" : f.Open ? "Amber" : "Soft";
        var buttons = Ui.Row(8);
        if (f.Open) buttons.Children.Add(Ui.Button("Dismiss", () => { _app.Store.CloseFinding(f.Id); Refresh(); }));
        if (f.Open && f.Process.Length > 0)
            buttons.Children.Add(Ui.Button("Ignore " + f.Process, () => { _app.Settings.IgnoredPrograms.Add(f.Process); _app.Save(); _app.Store.CloseFinding(f.Id); Refresh(); }));
        var text = Ui.Col(2, Ui.Row(8, Ui.Pill(f.Kind, kindColor), Ui.Label(f.Title, 15, "Text", false, true)), Ui.Soft(f.Detail), Ui.Faint(When(f.AtUtc)));
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(text);
        Grid.SetColumn(buttons, 1);
        buttons.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(buttons);
        var wrap = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(16, 12, 12, 12), Child = grid };
        wrap.Res(Border.BorderBrushProperty, "Line");
        return wrap;
    }

    // ---------- export ----------
    private void ExportReport(Game? game, List<Session> sessions, List<GameEvent> events)
    {
        var dialog = new SaveFileDialog { FileName = "gamer-buddy-health-report.txt", Filter = "Text|*.txt" };
        if (dialog.ShowDialog(this) != true) return;
        var sb = new StringBuilder();
        var p = _app.Settings.Profile;
        sb.AppendLine("Gamer Buddy health report").AppendLine($"Made {DateTime.Now:d MMMM yyyy}").AppendLine();
        sb.AppendLine($"Processor: {Sensors.CpuName}").AppendLine($"Graphics: {_app.Engine.Sensors.GpuName}").AppendLine($"Board: {_app.Engine.Sensors.BoardName}").AppendLine($"System: {Environment.OSVersion.VersionString}").AppendLine();
        if (game != null)
        {
            var trend = Health.Trend(sessions);
            sb.AppendLine($"Game: {game.Name} ({sessions.Count} sessions)");
            sb.AppendLine("Verdict: " + Health.Verdict(events.Select(e => Health.BeforeAfter(sessions, e.AtUtc)).FirstOrDefault(c => c != null), trend, game.Name, events.FirstOrDefault()?.Title, events.FirstOrDefault()?.AtUtc.ToLocalTime()));
            sb.AppendLine(Health.Caveat).AppendLine();
            foreach (var e in events) sb.AppendLine($"Event {e.AtUtc.ToLocalTime():d MMM yyyy}: {e.Title} ({e.Kind})");
            sb.AppendLine();
            foreach (var s in sessions.Take(20)) sb.AppendLine($"{s.StartUtc.ToLocalTime():yyyy-MM-dd HH:mm}  {Text.Short(s.Duration),8}  FPS {Text.Number(s.AvgFps),4}  GPU peak {Text.Number(s.MaxGpu, " °C"),6}  slowdowns {s.ThrottleSeconds / 60:0} min");
        }
        foreach (var f in _app.Store.Findings().Take(10)) sb.AppendLine($"While away {f.AtUtc.ToLocalTime():d MMM HH:mm}: {f.Title}");
        File.WriteAllText(dialog.FileName, sb.ToString());
        Notice("Report saved", "The health report was saved. You can send it to someone who helps with your PC.");
    }
}
