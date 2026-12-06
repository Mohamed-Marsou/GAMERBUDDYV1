using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GamerBuddy.Core;

namespace GamerBuddy.App;

public sealed partial class MainWindow
{
    private FrameworkElement ShortcutsPage()
    {
        var s = _app.Settings;
        void All(bool on) { foreach (var d in Shortcuts.All) Shortcuts.SetOn(s, d.Id, on); _app.Save(); _app.ApplyHotkeys(); Refresh(); }
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(Ui.Col(4, Ui.Title("Shortcuts and tour"), Ui.Soft("Control Gamer Buddy without leaving your game. Switch any shortcut off, or change its keys.")));
        var buttons = Ui.Row(12, Ui.Button("Turn all off", () => All(false)), Ui.Button("Turn all on", () => All(true), true));
        Grid.SetColumn(buttons, 1);
        buttons.VerticalAlignment = VerticalAlignment.Top;
        header.Children.Add(buttons);

        var list = Ui.Col(0,
            Ui.H2("Anywhere, even over your game"),
            Ui.Faint("These work while a game is in front. Use borderless or windowed mode.").Margin(0, 4, 0, 8));
        foreach (var d in Shortcuts.All.Where(d => d.Scope == ShortcutScope.Global)) list.Children.Add(ShortcutRow(d));
        list.Children.Add(Ui.H2("Inside Gamer Buddy").Margin(0, 24, 0, 8));
        foreach (var d in Shortcuts.All.Where(d => d.Scope == ShortcutScope.App)) list.Children.Add(ShortcutRow(d));
        var left = Ui.Card(list);

        var steps = new (string Title, string Text)[]
        {
            ("Add your games", "Import from Steam or pick a game file. Covers and hours come with it."),
            ("Just play", "Stats show over the game. Your buddy keeps watch from the tray."),
            ("Use shortcuts", "Mute an alert or start a timer without leaving the game."),
            ("Check your PC health", "See if your PC runs hotter over time, and what helped."),
        };
        var tour = Ui.Card(Ui.Col(16,
            Ui.Row(16, Ui.Mascot(MascotMood.Watching, 72), Ui.Col(0, Ui.H2("Quick tour"), Ui.Soft("About two minutes"))),
            Ui.Col(16, steps.Select((st, i) => (UIElement)TourStep(i + 1, st.Title, st.Text)).ToArray()),
            Ui.Button("Replay the tour", () => ShowTour(), true)));
        var tip = Ui.Card(Ui.Col(8, Ui.Label("Good to know", 16, "Text", true), Ui.Soft("If a shortcut clashes with a game, switch it off here or change its keys. Muted alerts come back at the next session.")));
        return Ui.Page(header, Ui.Grid12((left, 8), (Ui.Col(24, tour, tip), 4)));
    }

    private static UIElement TourStep(int n, string title, string text)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        var ring = Ui.Ring(1, "Cyan", 36, Ui.Label(n.ToString(), 15, "Text", true), 3);
        ring.VerticalAlignment = VerticalAlignment.Top;
        var body = Ui.Col(0, Ui.Label(title, 15, "Text", false, true), Ui.Soft(text));
        body.Margin = new Thickness(14, 0, 0, 0);
        Grid.SetColumn(body, 1);
        g.Children.Add(ring);
        g.Children.Add(body);
        return g;
    }

    private UIElement ShortcutRow(ShortcutDef d)
    {
        var s = _app.Settings;
        var on = Shortcuts.IsOn(s, d);
        var keys = Shortcuts.KeysFor(s, d);
        var failed = _app.HotkeyFailed.Contains(d.Id);
        var g = new Grid { MinHeight = 64 };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = Ui.Col(0, Ui.Label(d.Name, 15, "Text", false, true), Ui.Faint(failed && on ? "Another program uses these keys. Change them." : d.Description));
        text.VerticalAlignment = VerticalAlignment.Center;
        var caps = Ui.Row(6, (d.Fixed ? d.DefaultKeys.Replace("1-5", "1–5").Split('+') : Shortcuts.Caps(keys)).Select(k => (UIElement)KeyCap(k)).ToArray());
        caps.Opacity = on ? 1 : 0.45;
        caps.VerticalAlignment = VerticalAlignment.Center;
        caps.Margin = new Thickness(16, 0, 16, 0);
        Grid.SetColumn(caps, 1);
        var change = Ui.Button("Change", () => ChangeKeys(d));
        change.IsEnabled = !d.Fixed;
        change.Margin = new Thickness(0, 0, 12, 0);
        change.Name("Change keys for " + d.Name);
        Grid.SetColumn(change, 2);
        var toggle = Ui.Switch(on, v => { Shortcuts.SetOn(s, d.Id, v); _app.Save(); _app.ApplyHotkeys(); Refresh(); }, $"{d.Name}: {(on ? "on" : "off")}");
        Grid.SetColumn(toggle, 3);
        g.Children.Add(text); g.Children.Add(caps); g.Children.Add(change); g.Children.Add(toggle);
        var wrap = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = g };
        wrap.Res(Border.BorderBrushProperty, "Line");
        return wrap;
    }

    private void ChangeKeys(ShortcutDef d)
    {
        var s = _app.Settings;
        string chosen = Shortcuts.KeysFor(s, d);
        var capsHost = new ContentControl { Focusable = false, HorizontalAlignment = HorizontalAlignment.Left };
        var error = Ui.Label("", 13, "Red");
        void Show() => capsHost.Content = Ui.Row(6, Shortcuts.Caps(chosen).Select(k => (UIElement)KeyCap(k)).ToArray());
        Show();
        var save = Ui.Button("Save keys", () =>
        {
            Shortcuts.SetKeys(s, d.Id, chosen == d.DefaultKeys ? null : chosen);
            _app.Save();
            _app.ApplyHotkeys();
            CloseModal();
            Refresh();
        }, true);
        Modal(Ui.Col(16, Ui.H2("Change keys"), Ui.Soft($"Press the keys you want for \"{d.Name}\"." + (d.Scope == ShortcutScope.Global ? " Use Ctrl, Shift or Alt with a letter, number or F-key." : "")),
            capsHost, error,
            Ui.Row(8, Ui.Button("Cancel", CloseModal), Ui.Button("Back to default", () => { chosen = d.DefaultKeys; error.Text = ""; Show(); }), save)), 520);
        _capturing = true;
        _modal.PreviewKeyDown += Capture;
        void Capture(object _, KeyEventArgs e)
        {
            if (_modal.Visibility != Visibility.Visible || !_capturing) { _modal.PreviewKeyDown -= Capture; return; }
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.Tab or Key.Enter or Key.Space) return;
            e.Handled = true;
            string? name = key switch
            {
                Key.Escape => "Esc", Key.Oem2 => "/",
                >= Key.A and <= Key.Z => key.ToString(),
                >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
                >= Key.F1 and <= Key.F12 => key.ToString(),
                _ => null,
            };
            if (name == null) { error.Text = "That key cannot be used."; return; }
            var m = Keyboard.Modifiers;
            var combo = Shortcuts.Format(m.HasFlag(ModifierKeys.Control), m.HasFlag(ModifierKeys.Shift), m.HasFlag(ModifierKeys.Alt), name);
            if (d.Scope == ShortcutScope.Global && !Shortcuts.ValidGlobal(combo)) { error.Text = "Add Ctrl, Shift or Alt, so it does not get in the way of typing in your game."; return; }
            if (Shortcuts.Conflict(s, d.Id, combo) is { } other) { error.Text = $"\"{other}\" already uses these keys."; return; }
            error.Text = "";
            chosen = combo;
            Show();
        }
    }

    // ---------- quick tour ----------
    private void ShowTour(int step = 0)
    {
        var steps = new (MascotMood Mood, string Title, string Text)[]
        {
            (MascotMood.Cheering, $"Hi {_app.Settings.Profile.DisplayName}, I am {MascotArt.Name(App.MascotGender)}!", "I am your gaming buddy. I watch your PC while you play, and I keep it all on this computer."),
            (MascotMood.Watching, "Add your games", "Import from Steam or pick a game's file in the Library. I notice the moment it runs."),
            (MascotMood.Watching, "Stats and timer", "Stats show over the game. On each game's page you can set a timer, and I tell you when time is up."),
            (MascotMood.Sleeping, "Shortcuts", "Mute an alert, start the timer or mark a moment without leaving the game. See them all on the Shortcuts page."),
            (MascotMood.Cheering, "Health and the tray", "The Health page shows if your PC runs hotter over time. Closing this window keeps me in the tray, and I also watch while you are away."),
        };
        step = Math.Clamp(step, 0, steps.Length - 1);
        var st = steps[step];
        var last = step == steps.Length - 1;
        Modal(Ui.Col(20,
            Ui.Mascot(st.Mood, 120, App.MascotGender).Align(HorizontalAlignment.Center),
            Ui.Label(st.Title, 24, "Text", true).Align(HorizontalAlignment.Center),
            Ui.Soft(st.Text),
            Ui.Faint($"Step {step + 1} of {steps.Length}"),
            Ui.Row(8, Ui.Button(step == 0 ? "Skip" : "Back", () => { if (step == 0) { _app.Settings.TourSeen = true; _app.Save(); CloseModal(); } else ShowTour(step - 1); }),
                Ui.Button(last ? "Let's go" : "Next", () => { if (last) { _app.Settings.TourSeen = true; _app.Save(); CloseModal(); } else ShowTour(step + 1); }, true))), 520);
    }
}
