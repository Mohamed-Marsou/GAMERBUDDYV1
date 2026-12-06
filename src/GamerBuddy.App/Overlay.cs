using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using GamerBuddy.Core;

namespace GamerBuddy.App;

public abstract class FloatingWindow : Window
{
    protected FloatingWindow(bool clickThrough)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        SourceInitialized += (_, _) => Native.MakeOverlay(new WindowInteropHelper(this).Handle, clickThrough);
    }
}

/// <summary>Draws the stats. Used in the game, in the draggable preview and in the editor.</summary>
public static class OverlayContent
{
    public static readonly Sample Example = new()
    {
        GpuTemp = 62, GpuLoad = 97, GpuClock = 1905, GpuFan = 1650, CpuTemp = 58, CpuLoad = 44, CpuClock = 4450,
        VramUsed = 6.2, VramTotal = 12, RamUsed = 9.8, RamTotal = 16, Fps = 144, FpsLow = 98,
    };

    public static void Draw(Border back, Settings settings, OverlaySettings o, string game, TimeSpan played, Sample s)
    {
        var lines = new StackPanel();
        var normal = Theme.Brush(o.TextColor);

        Brush Heat(double? value, Part part) =>
            settings.Limits.TryGetValue(part, out var limit) ? SafeLimits.Check(value, limit) switch
            {
                Level.Critical => Theme.Brush(o.CriticalColor),
                Level.Warning => Theme.Brush(o.WarnColor),
                _ => normal,
            } : normal;

        void Line(string text, Brush? brush = null) => lines.Children.Add(new TextBlock
        {
            Text = text,
            Foreground = brush ?? normal,
            FontFamily = new FontFamily(o.Font),
            FontSize = o.FontSize,
            FontWeight = o.Bold ? FontWeights.Bold : FontWeights.Normal,
            Margin = new Thickness(0, 0, 0, o.LineGap),
            Effect = new DropShadowEffect { BlurRadius = 3, ShadowDepth = 1, Color = Colors.Black, Opacity = 1 },
        });

        if (o.ShowSentence) Line(Text.Sentence(o.Sentence, settings.Profile, game, played));
        if (o.ShowGpu) Line($"GPU   {Text.Number(s.GpuTemp, " °C")}   {Text.Number(s.GpuLoad, " %")}   {Text.Number(s.GpuClock, " MHz")}", Heat(s.GpuTemp, Part.Gpu));
        if (o.ShowFan) Line($"FAN   {Text.Number(s.GpuFan, " RPM")}");
        if (o.ShowCpu) Line($"CPU   {Text.Number(s.CpuTemp, " °C")}   {Text.Number(s.CpuLoad, " %")}   {Text.Number(s.CpuClock, " MHz")}", Heat(s.CpuTemp, Part.Cpu));
        if (o.ShowMemory)
        {
            Line($"VRAM  {Text.Number(s.VramUsed, "", "0.0")} / {Text.Number(s.VramTotal, " GB")}");
            Line($"RAM   {Text.Number(s.RamUsed, "", "0.0")} / {Text.Number(s.RamTotal, " GB")}", Heat(s.RamPercent, Part.Memory));
        }
        if (o.ShowFps) Line($"FPS   {Text.Number(s.Fps)}   1% low {Text.Number(s.FpsLow)}");

        back.Child = lines;
        back.CornerRadius = new CornerRadius(8);
        back.Padding = new Thickness(o.Padding);
        var color = Theme.Color(o.BackColor);
        color.A = (byte)(Math.Clamp(o.BackOpacity, 0, 1) * 255);
        back.Background = new SolidColorBrush(color);
        back.Opacity = Math.Clamp(o.Opacity, 0.2, 1);
        back.LayoutTransform = new ScaleTransform(o.StretchX, o.StretchY);
    }
}

/// <summary>The in-game stats. Clicks pass through to the game.</summary>
public sealed class OverlayWindow : FloatingWindow
{
    private readonly Border _back = new();
    private OverlaySettings _look = new();

    public OverlayWindow() : base(clickThrough: true)
    {
        Content = _back;
        SizeChanged += (_, _) => Place();
    }

    public void Render(Settings settings, OverlaySettings look, string game, TimeSpan played, Sample s)
    {
        _look = look;
        OverlayContent.Draw(_back, settings, look, game, played, s);
        Place();
    }

    private void Place() => (Left, Top) = Placement.ToPoint(_look.Corner, _look.MarginX, _look.MarginY, ActualWidth, ActualHeight,
        SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
}

/// <summary>The same stats on the desktop, which can be dragged to where they should sit.</summary>
public sealed class PreviewWindow : Window
{
    private readonly Border _back = new();
    private OverlaySettings _look = new();
    private bool _dragging;

    public event Action? Moved;

    public PreviewWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        // Almost invisible, but enough for the mouse to catch the whole box.
        Background = Theme.Brush("#02000000");
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Cursor = System.Windows.Input.Cursors.SizeAll;
        ToolTip = "Drag me to where the stats should sit";
        Content = new Border { BorderBrush = Theme.Brush("#35E6FF"), BorderThickness = new Thickness(1), Child = _back };
        SizeChanged += (_, _) => Place();
        MouseLeftButtonDown += (_, _) =>
        {
            _dragging = true;
            DragMove(); // returns when the button is released
            _dragging = false;
            var (corner, x, y) = Placement.From(Left, Top, ActualWidth, ActualHeight, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
            (_look.Corner, _look.MarginX, _look.MarginY) = (corner, x, y);
            Moved?.Invoke();
        };
    }

    public void Render(Settings settings, OverlaySettings look, string game)
    {
        _look = look;
        OverlayContent.Draw(_back, settings, look, game, new TimeSpan(1, 24, 9), OverlayContent.Example);
        Place();
    }

    private void Place()
    {
        if (_dragging) return;
        (Left, Top) = Placement.ToPoint(_look.Corner, _look.MarginX, _look.MarginY, ActualWidth, ActualHeight,
            SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
    }
}

/// <summary>A pop-up over the game. It never takes focus. The buddy shows the mood.</summary>
public sealed class ToastWindow : FloatingWindow
{
    private static readonly List<ToastWindow> Shown = [];

    public ToastWindow(string title, string message, string colorKey, MascotMood mood, IReadOnlyList<(string Text, Action Click, bool Primary)> actions, int seconds = 0) : base(clickThrough: false)
    {
        var res = Application.Current.Resources;
        var accent = (Brush)res[colorKey];
        var head = new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.Bold, FontFamily = Ui.Display, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)res["Text"] };
        var text = new TextBlock { Text = message, FontSize = 14, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), Foreground = (Brush)res["Soft"] };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        foreach (var (label, click, primary) in actions)
        {
            var b = Ui.Button(label, () => { click(); Close(); }, primary);
            b.Focusable = false;
            b.Margin = new Thickness(buttons.Children.Count == 0 ? 0 : 8, 0, 0, 0);
            buttons.Children.Add(b);
        }
        var hint = new TextBlock { Text = "Ctrl + Shift + O", FontSize = 12, Foreground = (Brush)res["Soft"], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 12, 0, 0) };
        var body = new StackPanel { Children = { head, text, buttons } };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var mascot = Ui.Mascot(mood, 64);
        mascot.VerticalAlignment = VerticalAlignment.Top;
        mascot.Margin = new Thickness(0, 0, 16, 0);
        Grid.SetColumn(body, 1);
        grid.Children.Add(mascot);
        grid.Children.Add(body);
        Content = new Border
        {
            Width = 420, Padding = new Thickness(20), CornerRadius = new CornerRadius(16),
            Background = (Brush)res["Card"], BorderBrush = accent, BorderThickness = new Thickness(2), Child = grid,
            Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Opacity = 0.45, Color = Colors.Black },
        };
        Ok = Close;
        Loaded += (_, _) => { Arrange(); Appear(); };
        Closed += (_, _) => { Shown.Remove(this); Arrange(); };
        if (seconds > 0)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            timer.Tick += (_, _) => { timer.Stop(); Close(); };
            timer.Start();
        }
        Shown.Add(this);
    }

    private void Appear()
    {
        if (!Theme.CanAnimate) return;
        var time = TimeSpan.FromMilliseconds(280);
        BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, time));
    }

    private Action Ok { get; }

    private static void Arrange()
    {
        double top = 24;
        foreach (var w in Shown.Where(w => w.IsLoaded).TakeLast(3))
        {
            w.Left = SystemParameters.PrimaryScreenWidth - w.ActualWidth - 24;
            w.Top = top;
            top += w.ActualHeight + 12;
        }
    }

    public static void AcceptNewest() => Shown.LastOrDefault()?.Ok();
    public static void CloseAll() { foreach (var w in Shown.ToList()) w.Close(); }
}
