using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GamerBuddy.Core;

namespace GamerBuddy.App;

/// <summary>The shell: sidebar, page area, dialogs and the keyboard.</summary>
public sealed partial class MainWindow : Window
{
    private readonly App _app;
    private readonly Grid _root = new();
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(40, 32, 40, 40), Focusable = false };
    private readonly Grid _modal = new() { Visibility = Visibility.Collapsed };
    private readonly Dictionary<string, Button> _nav = [];
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private Func<FrameworkElement> _page = null!;
    private string _pageName = "Home";
    private Action<Sample>? _live;
    private Action? _second;
    private bool _capturing;
    private Action? _editorRedraw;
    private TextBox? _search;

    public MainWindow(App app)
    {
        _app = app;
        _app.PreviewMoved += OnPreviewMoved;
        Closed += (_, _) => { _app.PreviewMoved -= OnPreviewMoved; _app.ClosePreview(); _clock.Stop(); };
        Closing += OnClosing;
        Title = "Gamer Buddy";
        Width = 1360;
        Height = 900;
        MinWidth = 1080;
        MinHeight = 680;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        this.Res(BackgroundProperty, "Bg");
        _root.Res(Panel.BackgroundProperty, "Bg");
        Content = _root;
        PreviewKeyDown += OnKey;
        StateChanged += (_, _) => _app.Engine.Watching = _pageName == "Health" && WindowState != WindowState.Minimized;
        _clock.Tick += (_, _) => { if (IsVisible) _second?.Invoke(); };
        _clock.Start();
        Build();
    }

    /// <summary>With "run in the background" on, the window only hides. The tray menu's Quit is then the one way to stop the app.</summary>
    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_app.Quitting) return;
        if (_app.Settings.RunInBackground)
        {
            e.Cancel = true;
            Hide();
            _app.ClosePreview();
            if (!_app.Settings.BackgroundNoticeSeen)
            {
                _app.Settings.BackgroundNoticeSeen = true;
                _app.Save();
                _app.Toast("Still running", "Gamer Buddy keeps watching from the tray. Right-click its icon and choose Quit to stop it. You can change this in Settings.", "Cyan", MascotMood.Watching, 10);
            }
            return;
        }
        e.Cancel = true;
        _app.Quit();
    }

    /// <summary>A picture of one page, for checking the look. Used by the --shots switch.</summary>
    public BitmapSource Snapshot(string name)
    {
        Build();
        switch (name)
        {
            case "Profile": Go(ProfilePage, ""); break;
            case "Game": { var g = _app.Store.Games()[0]; Go(() => GamePage(g), "Library"); break; }
            case "Rich": { var g = _app.Store.Games().First(x => x.Name == "Hearts of Iron IV"); Task.Run(() => EnrichAsync(g)).GetAwaiter().GetResult(); Go(() => GamePage(g), "Library"); break; }
            case "Report": { var s = _app.Store.Sessions()[0]; Go(() => Report(s), "Library"); break; }
            default: GoNamed(name); break;
        }
        _live = null; _second = null;
        Height = 4000;
        UpdateLayout();
        if (_scroll.Content is FrameworkElement body)
        {
            body.Measure(new Size(Math.Max(400, ActualWidth - 248 - 80), double.PositiveInfinity));
            Height = Math.Clamp(body.DesiredSize.Height + 110, 700, 4000);
        }
        UpdateLayout();
        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(_root);
        bmp.Freeze();
        return bmp;
    }

    private void OnPreviewMoved() => _editorRedraw?.Invoke();

    // ---------- shell ----------
    private void Build()
    {
        _root.Children.Clear();
        _root.ColumnDefinitions.Clear();
        _nav.Clear();
        Icon = MascotIcons.Bitmap(App.MascotGender, _app.Mood, 64);
        if (_app.Settings.Profile.FirstName.Length == 0)
        {
            _root.Children.Add(Welcome());
            return;
        }
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(248) });
        _root.ColumnDefinitions.Add(new ColumnDefinition());

        var brand = Ui.Row(12, Ui.Mascot(MascotMood.Watching, 44), Ui.Label("Gamer Buddy", 20, "Text", true));
        brand.Margin = new Thickness(4, 0, 0, 0);
        var side = Ui.Col(4, brand.Margin(4, 0, 0, 24));
        foreach (var name in new[] { "Home", "Library", "Health", "Shortcuts", "Settings" })
        {
            var button = new Button { Content = Ui.Row(12, Ui.Icon(name), new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center }), HorizontalContentAlignment = HorizontalAlignment.Left };
            button.Res(StyleProperty, "Nav");
            button.Click += (_, _) => GoNamed(name);
            button.Name($"{name} page");
            _nav[name] = button;
            side.Children.Add(button);
        }

        var modeButton = Ui.IconButton(Theme.Dark ? "Sun" : "Moon", Theme.Dark ? "Light mode" : "Dark mode", ToggleTheme);
        modeButton.HorizontalContentAlignment = HorizontalAlignment.Left;
        modeButton.Name(Theme.Dark ? "Switch to light mode" : "Switch to dark mode");
        var profile = _app.Settings.Profile;
        var me = new Button { Content = Ui.Row(12, ProfileAvatar(40), Ui.Col(0, Ui.Label(profile.DisplayName, 15, "Text", false, true), Ui.Faint(_app.Engine.Current is { } g ? "Playing " + g.Name : "Watching for games"))), HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(12) };
        me.Res(StyleProperty, "Btn");
        me.Click += (_, _) => Go(ProfilePage, "");
        me.Name("Your profile");
        var bottom = Ui.Col(12, modeButton, me);
        bottom.VerticalAlignment = VerticalAlignment.Bottom;
        var sideGrid = new Grid { Margin = new Thickness(16, 24, 16, 16), Children = { side, bottom } };
        var sideBorder = new Border { Child = sideGrid, BorderThickness = new Thickness(0, 0, 1, 0) };
        sideBorder.Res(Border.BackgroundProperty, "Side").Res(Border.BorderBrushProperty, "Line");
        _root.Children.Add(sideBorder);

        Grid.SetColumn(_scroll, 1);
        _root.Children.Add(_scroll);
        Grid.SetColumnSpan(_modal, 2);
        _modal.Background = Theme.Brush("#CC03050B");
        _root.Children.Add(_modal);
        GoNamed(_pageName is "" or "Profile" ? "Home" : _pageName);
    }

    private FrameworkElement ProfileAvatar(double size) => ProfileArt.Avatar(_app.Settings.Profile, size, _app.Mood);

    private void ToggleTheme()
    {
        _app.Settings.Theme = Theme.Dark ? AppTheme.Light : AppTheme.Dark;
        Theme.Apply(_app.Settings.Theme);
        _app.Save();
        Build();
    }

    private void GoNamed(string name)
    {
        switch (name)
        {
            case "Library": Go(LibraryPage, name); break;
            case "Health": Go(() => HealthPage(null), name); break;
            case "Shortcuts": Go(ShortcutsPage, name); break;
            case "Settings": Go(SettingsPage, name); break;
            default: Go(Home, "Home"); break;
        }
    }

    public void Go(Func<FrameworkElement> page, string nav)
    {
        _app.ClosePreview();
        CloseModal();
        _page = page;
        _pageName = nav;
        _app.Engine.Watching = nav == "Health";
        foreach (var (name, button) in _nav) button.Tag = name == nav ? "on" : null;
        Refresh(animate: true);
        _scroll.ScrollToTop();
    }

    public void Refresh(bool animate = false)
    {
        if (_page == null || _app.Settings.Profile.FirstName.Length == 0) return;
        _live = null;
        _second = null;
        _editorRedraw = null;
        _search = null;
        var content = _page();
        content.MaxWidth = 1240;
        content.HorizontalAlignment = HorizontalAlignment.Stretch;
        _scroll.Content = content;
        if (animate) Ui.FadeIn(content);
    }

    public void Live(Sample sample)
    {
        if (IsVisible && WindowState != WindowState.Minimized) _live?.Invoke(sample);
    }

    // ---------- dialogs ----------
    private void Modal(UIElement content, double width = 560)
    {
        var card = Ui.Card(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 680 }, 28);
        card.Width = width;
        card.VerticalAlignment = VerticalAlignment.Center;
        card.HorizontalAlignment = HorizontalAlignment.Center;
        _modal.Children.Clear();
        _modal.Children.Add(card);
        _modal.Visibility = Visibility.Visible;
        Ui.FadeIn(card);
    }

    private void CloseModal()
    {
        _capturing = false;
        _modal.Children.Clear();
        _modal.Visibility = Visibility.Collapsed;
    }

    private void Notice(string title, string text) =>
        Modal(Ui.Col(16, Ui.H2(title), Ui.Soft(text), Ui.Button("OK", CloseModal, true).Align()));

    private void Ask(string title, string text, string yes, Action onYes) =>
        Modal(Ui.Col(16, Ui.H2(title), Ui.Soft(text), Ui.Row(8, Ui.Button("Cancel", CloseModal), Ui.Button(yes, () => { CloseModal(); onYes(); }, true))));

    public void ShowAlert(Alert alert)
    {
        if (_app.Settings.Profile.FirstName.Length == 0) return;
        var unit = SafeLimits.Unit(alert.Part);
        var game = _app.Store.Games().FirstOrDefault(g => g.Id == alert.GameId)?.Name ?? "your game";
        var chart = new ChartView(160) { ColorKey = "Amber", Limit = alert.Limit, Unit = " " + unit };
        var session = _app.Store.Sessions(alert.GameId).FirstOrDefault();
        if (session != null) chart.Set(_app.Store.Samples(session.Id).Select(s => s.Value(alert.Part)));
        Modal(Ui.Col(16,
            Ui.Row(16, Ui.Mascot(MascotMood.Worried, 72), Ui.Col(2, Ui.Eyebrow("While you were playing " + game), Ui.Label($"{SafeLimits.Name(alert.Part)} reached {alert.Peak:0} {unit}", 24, "Text", true))),
            chart,
            Ui.Soft($"Limit {alert.Limit:0} {unit}. Time above: {Text.Short(TimeSpan.FromSeconds(alert.Seconds))}."),
            Ui.Soft("Try first: clean dust filters, check that fans spin, set a frame rate limit."),
            Ui.Row(8, Ui.Button("See details", () => { CloseModal(); if (session != null) Go(() => Report(session), "Health"); }), Ui.Button("OK", () => { CloseModal(); GoNamed("Home"); }, true))), 640);
        Topmost = true;
        Topmost = false;
        Activate();
    }

    // ---------- keyboard ----------
    private void OnKey(object sender, KeyEventArgs e)
    {
        if (_capturing || _app.Settings.Profile.FirstName.Length == 0) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var typing = Keyboard.FocusedElement is TextBox or PasswordBox;
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        var alt = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);

        var s = _app.Settings;
        bool On(string id) => Shortcuts.IsOn(s, Shortcuts.Get(id));
        string Keys(string id) => Shortcuts.KeysFor(s, Shortcuts.Get(id));

        if (key == Key.Escape && On("esc"))
        {
            if (_modal.Visibility == Visibility.Visible) { CloseModal(); e.Handled = true; }
            else if (!typing && _pageName is "" or "Game") { GoNamed("Home"); e.Handled = true; }
            else if (typing) { Keyboard.ClearFocus(); FocusManager.SetFocusedElement(this, this); e.Handled = true; }
            return;
        }
        if (ctrl && !shift && !alt && On("nav") && key is >= Key.D1 and <= Key.D5)
        {
            GoNamed(new[] { "Home", "Library", "Health", "Shortcuts", "Settings" }[key - Key.D1]);
            e.Handled = true;
            return;
        }
        if (typing) return;
        string? name = key switch { Key.Oem2 => "/", >= Key.A and <= Key.Z => key.ToString(), >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(), _ => null };
        if (name == null) return;
        var combo = Shortcuts.Format(ctrl, shift, alt, name);
        if (On("find") && combo.Equals(Keys("find"), StringComparison.OrdinalIgnoreCase))
        {
            GoNamed("Library");
            _search?.Focus();
            e.Handled = true;
        }
        else if (On("help") && combo.Equals(Keys("help"), StringComparison.OrdinalIgnoreCase)) { GoNamed("Shortcuts"); e.Handled = true; }
    }

    private static string When(DateTime utc) => utc.ToLocalTime().ToString("ddd d MMM, HH:mm", System.Globalization.CultureInfo.InvariantCulture);

    private static Border Section(string title, params UIElement?[] children) => Ui.Card(Ui.Col(16, [Ui.H2(title), .. children]));

    private static T Centre<T>(T e) where T : FrameworkElement { e.VerticalAlignment = VerticalAlignment.Center; return e; }

    private static T AlignLeft<T>(T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }
}
