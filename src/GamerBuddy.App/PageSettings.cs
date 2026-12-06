using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using GamerBuddy.Core;
using Microsoft.Win32;

namespace GamerBuddy.App;

public sealed partial class MainWindow
{
    private TextBox Number(double value, double min, double max, Action<double> set)
    {
        var box = new TextBox { Text = value.ToString("0", CultureInfo.InvariantCulture), Width = 88, MaxLength = 4, TextAlignment = TextAlignment.Center };
        box.LostFocus += (_, _) =>
        {
            if (double.TryParse(box.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out var v)) { v = Math.Clamp(v, min, max); set(v); _app.Save(); box.Text = v.ToString("0", CultureInfo.InvariantCulture); }
            else box.Text = value.ToString("0", CultureInfo.InvariantCulture);
        };
        box.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) box.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next)); };
        return box;
    }

    private FrameworkElement SettingsPage()
    {
        var s = _app.Settings;
        FrameworkElement Toggle(string name, string hint, bool value, Action<bool> set) => Ui.Line(name, Ui.Switch(value, v => { set(v); _app.Save(); }, name), hint.Length > 0 ? hint : null);

        var profile = Ui.Card(Ui.Row(20, ProfileAvatar(72), Ui.Col(2, Ui.Label(s.Profile.DisplayName, 22, "Text", true), Ui.Soft(s.Profile.Bio.Length > 0 ? s.Profile.Bio : "Your name, photo, cover and details live on your profile.")).Align(HorizontalAlignment.Left),
            Ui.Button("Open my profile", () => Go(ProfilePage, ""), true)));

        var appearance = Section("Appearance",
            Ui.Chips([("Follow Windows", s.Theme == AppTheme.System, () => { s.Theme = AppTheme.System; Theme.Apply(s.Theme); _app.Save(); Build(); }),
                ("Dark", s.Theme == AppTheme.Dark, () => { s.Theme = AppTheme.Dark; Theme.Apply(s.Theme); _app.Save(); Build(); }),
                ("Light", s.Theme == AppTheme.Light, () => { s.Theme = AppTheme.Light; Theme.Apply(s.Theme); _app.Save(); Build(); })]),
            Toggle("Animations", "Gentle movement. Turn off if you prefer a still app.", !s.ReduceMotion, v => s.ReduceMotion = !v));

        var background = Section("Background",
            Toggle("Keep running in the background", "Closing the window hides it to the tray and Gamer Buddy keeps watching. Only Quit in the tray menu stops it.", s.RunInBackground, v => s.RunInBackground = v),
            Toggle("Keep watching while idle", "Every 30 seconds it reads temperatures and speeds when no game runs, and reports a program that wastes your PC while you are away.", s.IdleWatch, v => s.IdleWatch = v),
            Toggle("Start with Windows", "Starts quietly in the tray when you sign in.", s.StartWithWindows, v => { s.StartWithWindows = v; App.SetAutostart(v); }),
            Ui.Faint("Windows may hide the tray icon behind the ^ arrow. Drag it out to keep it visible."),
            s.IgnoredPrograms.Count == 0 ? null : Ui.Line("Ignored: " + string.Join(", ", s.IgnoredPrograms), Ui.Button("Clear", () => { s.IgnoredPrograms.Clear(); _app.Save(); Refresh(); })));

        var rows = s.Limits.OrderBy(x => x.Key).Select(x => (UIElement)Ui.Line($"{SafeLimits.Name(x.Key)} ({SafeLimits.Unit(x.Key)})",
            Ui.Row(8, Ui.Label("Warn", 13, "Amber", false, true), Number(x.Value.Warn, 30, 110, v => { x.Value.Warn = v; x.Value.Critical = Math.Max(x.Value.Critical, v); }).Name($"{SafeLimits.Name(x.Key)} warning limit"),
                Ui.Label("Critical", 13, "Red", false, true), Number(x.Value.Critical, 30, 115, v => x.Value.Critical = Math.Max(v, x.Value.Warn)).Name($"{SafeLimits.Name(x.Key)} critical limit")))).ToArray();
        var limits = Section("Safe limits",
            Ui.Soft("Suggested from your parts. Check them against your maker's figures."),
            Ui.Col(0, rows),
            Ui.Line("Wait this many seconds before alerting", Number(s.AlertAfterSeconds, 3, 120, v => s.AlertAfterSeconds = (int)v)),
            Toggle("Alert sound", "A short sound with heat alerts.", s.AlertSound, v => s.AlertSound = v),
            Ui.Button("Reset to automatic", () => { s.Limits = SafeLimits.For(Sensors.CpuName, _app.Engine.Sensors.GpuName.Length > 0 ? _app.Engine.Sensors.GpuName : "NVIDIA"); _app.Save(); Refresh(); }).Align());

        var reminders = Section("Take care of yourself",
            Ui.Soft("Gentle pop-ups, counted only while a game runs."),
            Ui.Col(0, s.Reminders.Select(r => (UIElement)Ui.Line(r.Name,
                Ui.Row(12, Ui.Label(r.Once ? "after" : "every", 13, "Soft"), Number(r.Minutes, 1, 600, v => r.Minutes = (int)v).Name(r.Name + " minutes"), Ui.Label("min", 13, "Soft"), Ui.Switch(r.On, on => { r.On = on; _app.Save(); }, r.Name)))).ToArray()),
            Ui.Faint($"\"{s.Profile.DisplayName}, water time.\""));

        var look = Section("Stats on screen (all games)",
            Ui.Faint("A game can have its own look: open its page, then Game settings."),
            Toggle("Show automatically when a game starts", "", s.Overlay.AutoShow, v => s.Overlay.AutoShow = v),
            OverlayEditor(() => s.Overlay, v => s.Overlay = v, null, "Neon Drift"));

        var fps = _app.Engine.Fps;
        var rights = Section("FPS and sensors",
            Ui.Row(12, Ui.Pill(FpsMeter.Elevated ? "Administrator" : "Normal rights", FpsMeter.Elevated ? "Green" : "Amber")),
            Ui.Soft(fps.Words),
            Ui.Soft("Processor temperature also needs the free PawnIO driver, which you install yourself from its own site."),
            Ui.Row(8, FpsMeter.Elevated ? null : Ui.Button("Restart as administrator", RestartElevated), Ui.Button("Open pawnio.eu", () => App.Open("https://pawnio.eu/"))));

        var data = Section("Your data",
            Ui.Soft("Stored on this PC only. Nothing is tracked or sent. Adding a game sends its name to the Steam store search to find a cover."),
            Ui.Row(8, Ui.Button("Back up", BackupNow), Ui.Button("Restore a backup", RestoreBackup)),
            Ui.Row(8, Ui.Button("Export as JSON", () =>
            {
                var d = new SaveFileDialog { FileName = "gamer-buddy-export.json", Filter = "JSON|*.json" };
                if (d.ShowDialog(this) == true) _app.Store.Export(d.FileName);
            }), Ui.Button("Open data folder", () => App.Open(App.DataFolder))),
            Ui.Row(8, Ui.Button("Send feedback file", FeedbackFile), Ui.Button("Delete all history", () => Ask("Delete all history?", "Every session, graph, alert and idle report is deleted. Your games and profile stay. This cannot be undone.", "Delete", () => { _app.Store.DeleteHistory(); Refresh(); }))));

        var about = Ui.Card(Ui.Row(16, Ui.Mascot(MascotMood.Watching, 56), Ui.Col(2, Ui.Label("Gamer Buddy " + (typeof(App).Assembly.GetName().Version?.ToString(3) ?? "1.0.0"), 16, "Text", false, true),
            Ui.Faint("No telemetry. To stop the app completely, right-click its tray icon and choose Quit."))), 20);

        return Ui.Page(Ui.Title("Settings"), profile,
            Ui.Grid12((appearance, 6), (background, 6)),
            Ui.Grid12((limits, 6), (reminders, 6)),
            look,
            Ui.Grid12((rights, 6), (data, 6)),
            about);
    }

    private void BackupNow()
    {
        var d = new SaveFileDialog { FileName = $"gamer-buddy-backup-{DateTime.Now:yyyy-MM-dd}.zip", Filter = "Backup|*.zip" };
        if (d.ShowDialog(this) != true) return;
        try { Backup.Create(_app.Store, d.FileName); Notice("Backup saved", "Your games, history, settings, profile details and covers are in one file. Keep it somewhere safe."); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Log(e); Notice("Could not save", "Windows would not let Gamer Buddy write there. Try another folder."); }
    }

    private void RestoreBackup()
    {
        var d = new OpenFileDialog { Filter = "Backup|*.zip", Title = "Pick a Gamer Buddy backup" };
        if (d.ShowDialog(this) != true) return;
        if (!Backup.IsBackup(d.FileName)) { Notice("Not a backup", "This file is not a Gamer Buddy backup."); return; }
        var file = d.FileName;
        Ask("Restore this backup?", "Everything now in Gamer Buddy is replaced by the backup, and the app restarts. Make a backup first if you want to keep today's data.", "Restore", () => { Backup.Stage(App.DataFolder, file); _app.Restart(); });
    }

    /// <summary>A zip with the error log and basic facts, so a friend can send it when something goes wrong. No game history inside.</summary>
    private void FeedbackFile()
    {
        var d = new SaveFileDialog { FileName = "gamer-buddy-feedback.zip", Filter = "Zip|*.zip" };
        if (d.ShowDialog(this) != true) return;
        try
        {
            if (File.Exists(d.FileName)) File.Delete(d.FileName);
            using var zip = ZipFile.Open(d.FileName, ZipArchiveMode.Create);
            var info = zip.CreateEntry("info.txt");
            using (var w = new StreamWriter(info.Open()))
                w.Write($"Gamer Buddy {typeof(App).Assembly.GetName().Version}\nWindows {Environment.OSVersion.VersionString}\nProcessor {Sensors.CpuName}\nGraphics {_app.Engine.Sensors.GpuName}\nBoard {_app.Engine.Sensors.BoardName}\nAdministrator {FpsMeter.Elevated}\nFPS {_app.Engine.Fps.State}: {_app.Engine.Fps.Words}\nIdle watch {_app.Settings.IdleWatch}, background {_app.Settings.RunInBackground}\nDatabase version {_app.Store.UserVersion()}\n");
            var log = Path.Combine(App.DataFolder, "errors.log");
            if (File.Exists(log)) zip.CreateEntryFromFile(log, "errors.log");
            Notice("Feedback file saved", "Send this small file to whoever gave you Gamer Buddy. It has no game history.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Log(e); }
    }

    private void RestartElevated()
    {
        try
        {
            // The helper waits for this copy to close, then starts the elevated one.
            var exe = Environment.ProcessPath!.Replace("'", "''");
            var command = $"Wait-Process -Id {Environment.ProcessId} -ErrorAction SilentlyContinue; Start-Process -FilePath '{exe}'";
            var shell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            Process.Start(new ProcessStartInfo(shell, $"-NoProfile -WindowStyle Hidden -Command \"{command}\"") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
            _app.Quit();
        }
        catch (System.ComponentModel.Win32Exception e) { App.Log(e); } // the user said no to the Windows prompt
    }

    // ---------- first run ----------
    private FrameworkElement Welcome()
    {
        var p = _app.Settings.Profile;
        var first = new TextBox { Text = p.FirstName, MaxLength = 40 }.Name("First name");
        var last = new TextBox { Text = p.LastName, MaxLength = 40 }.Name("Last name");
        var birthday = new TextBox { Text = "", MaxLength = 10 }.Name("Birthday, day month year, optional");
        var gender = Gender.Unspecified;
        var error = Ui.Label("", 13, "Red");
        var background = true;
        var autostart = true;
        var preview = new ContentControl { Focusable = false, HorizontalAlignment = HorizontalAlignment.Center };
        var chooser = new ContentControl { Focusable = false };
        void Redraw()
        {
            var g = MascotArt.GenderFor(gender);
            preview.Content = Ui.Mascot(MascotMood.Cheering, 140, g);
            chooser.Content = Ui.Chips([("Female", gender == Gender.Female, () => { gender = Gender.Female; Redraw(); }), ("Male", gender == Gender.Male, () => { gender = Gender.Male; Redraw(); }), ("Prefer not to say", gender == Gender.Unspecified, () => { gender = Gender.Unspecified; Redraw(); })]);
        }
        Redraw();
        var form = Ui.Col(12,
            Ui.Faint("Your first name"), first, Ui.Faint("Last name (optional)"), last,
            Ui.Faint("Who is playing? This picks your buddy: a pink girl or a blue boy."), chooser,
            Ui.Faint("Birthday (DD/MM/YYYY, optional)"), birthday,
            Ui.Line("Start with Windows", Ui.Switch(true, v => autostart = v, "Start with Windows")),
            Ui.Line("Keep running in the tray when closed", Ui.Switch(true, v => background = v, "Keep running in the background")),
            error,
            Ui.Button("Create my profile", () =>
            {
                var date = Text.ParseBirthday(birthday.Text);
                if (first.Text.Trim().Length == 0) { error.Text = "Please type your first name."; return; }
                if (birthday.Text.Trim().Length > 0 && date == null) { error.Text = "Birthday looks wrong. Use DD/MM/YYYY."; return; }
                p.FirstName = first.Text.Trim(); p.LastName = last.Text.Trim(); p.Birthday = date; p.Gender = gender;
                _app.Settings.StartWithWindows = autostart;
                _app.Settings.RunInBackground = background;
                _app.Save();
                App.SetAutostart(autostart);
                _app.UpdateTray();
                Build();
                if (!_app.Settings.TourSeen) ShowTour();
            }, true).Name("Create my profile"));
        var card = Ui.Card(form, 28);
        card.Width = 520;
        var title = Ui.Title("Hey, I am your Gamer Buddy");
        title.TextAlignment = TextAlignment.Center;
        var sub = Ui.Soft("Let's make your profile. It stays on this PC.");
        sub.TextAlignment = TextAlignment.Center;
        var col = Ui.Col(12, preview, title, sub, card);
        col.HorizontalAlignment = HorizontalAlignment.Center;
        col.VerticalAlignment = VerticalAlignment.Center;
        var host = new Grid { Children = { new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = col, Padding = new Thickness(16) }, _modal } };
        _modal.Background = Theme.Brush("#CC03050B");
        return host;
    }
}
