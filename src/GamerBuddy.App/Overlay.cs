using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using GamerBuddy.Core;
using Path = System.Windows.Shapes.Path;

namespace GamerBuddy.App;

/// <summary>The buddy mark, drawn with Windows shapes for the pop-ups and the icons.</summary>
public static class MascotShape
{
    private static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    public static Viewbox Create(MascotGender gender, MascotMood mood, double size)
    {
        var canvas = new Canvas { Width = MascotArt.Box, Height = MascotArt.Box };
        foreach (var l in MascotArt.Layers(gender, mood))
        {
            var path = new Path { Data = Geometry.Parse(l.Data), Opacity = l.Opacity, StrokeLineJoin = PenLineJoin.Round };
            if (l.Fill != null)
                path.Fill = l.Fill2 == null ? new SolidColorBrush(Hex(l.Fill)) : new LinearGradientBrush(
                    [new GradientStop(Hex(l.Fill), 0.15), new GradientStop(Hex(l.Fill2), 0.9)], new Point(0, 0), new Point(0, 1));
            if (l.Stroke != null) { path.Stroke = new SolidColorBrush(Hex(l.Stroke)); path.StrokeThickness = l.Width; }
            canvas.Children.Add(path);
        }
        var box = new Viewbox { Child = canvas, Width = size, Height = size };
        System.Windows.Automation.AutomationProperties.SetName(box, $"Gamer Buddy, {mood.ToString().ToLowerInvariant()}");
        return box;
    }
}

public abstract class FloatingWindow : Window
{
    /// <summary>For automated checks: everything is drawn far to the left of the screen.</summary>
    protected static readonly double Shift = Environment.GetEnvironmentVariable("GAMERBUDDY_DEV") == "1" && Environment.GetEnvironmentVariable("GAMERBUDDY_OFFSCREEN") == "1" ? -8000 : 0;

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

/// <summary>The in-game stats. Clicks pass through to the game.</summary>
public sealed class OverlayWindow : FloatingWindow
{
    private readonly Border _back = new() { CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 12, 14, 12) };
    private OverlaySettings _look = new();

    public OverlayWindow() : base(clickThrough: true)
    {
        Content = _back;
        SizeChanged += (_, _) => Place();
    }

    public void Render(Settings settings, OverlaySettings look, TimeSpan played, Sample s)
    {
        _look = look;
        var text = (Color)ColorConverter.ConvertFromString(look.Color);
        var normal = new SolidColorBrush(text);
        var label = new SolidColorBrush(text) { Opacity = 0.75 };
        var red = new SolidColorBrush(Color.FromRgb(0xFF, 0x65, 0x77));

        Brush Heat(double? value, Part part) =>
            look.RedWhenHot && settings.Limits.TryGetValue(part, out var limit) && SafeLimits.Check(value, limit) != Level.Ok ? red : normal;

        TextBlock Block(string value, Brush brush) => new()
        {
            Text = value, Foreground = brush, FontFamily = new FontFamily(look.Font), FontSize = look.Size, FontWeight = FontWeights.Bold,
            Effect = new DropShadowEffect { BlurRadius = 3, ShadowDepth = 1, Color = Colors.Black, Opacity = 1 },
        };

        var slim = look.Layout == "slim";
        var panel = new StackPanel { Orientation = slim ? Orientation.Horizontal : Orientation.Vertical };
        foreach (var item in look.Visible())
        {
            var (name, value, brush) = item switch
            {
                "fps" => ("FPS", Text.Number(s.Fps), (Brush)normal),
                "low" => ("1% low", Text.Number(s.FpsLow), normal),
                "gpu" => ("GPU", $"{Text.Number(s.GpuTemp, "°")}  {Text.Number(s.GpuLoad, "%")}", Heat(s.GpuTemp, Part.Gpu)),
                "cpu" => ("CPU", $"{Text.Number(s.CpuTemp, "°")}  {Text.Number(s.CpuLoad, "%")}", Heat(s.CpuTemp, Part.Cpu)),
                "ram" => ("RAM", Text.Number(s.RamUsed, " GB", "0.0"), Heat(s.RamPercent, Part.Memory)),
                "vram" => ("VRAM", Text.Number(s.VramUsed, " GB", "0.0"), normal),
                _ => ("Time", Text.Clock(played), normal),
            };
            var row = new DockPanel { Margin = new Thickness(0, 0, slim ? 16 : 0, 0) };
            var key = Block(name, label);
            key.Margin = new Thickness(0, 0, slim ? 6 : 14, 0);
            var v = Block(value, brush);
            v.HorizontalAlignment = HorizontalAlignment.Right;
            DockPanel.SetDock(key, Dock.Left);
            row.Children.Add(key);
            row.Children.Add(v);
            panel.Children.Add(row);
        }
        _back.Child = panel;
        _back.Background = new SolidColorBrush(Color.FromArgb((byte)(Math.Clamp(look.Back, 0, 0.9) * 255), 6, 8, 14));
        Place();
    }

    private void Place()
    {
        var (left, top) = Placement.ToPoint(_look.PosX, _look.PosY, ActualWidth, ActualHeight, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
        (Left, Top) = (left + Shift, top);
    }
}

/// <summary>A pop-up over the game, in the same look as the app's own. It never takes focus.</summary>
public sealed class ToastWindow : FloatingWindow
{
    private static readonly List<ToastWindow> Shown = [];
    private readonly Action _accept;

    public ToastWindow(App app, string title, string message, MascotMood mood, IReadOnlyList<(string Text, Action Click)> actions, int seconds) : base(clickThrough: false)
    {
        var dark = app.DarkTheme;
        SolidColorBrush B(string d, string l) => new((Color)ColorConverter.ConvertFromString(dark ? d : l));
        var solid = B("#11141E", "#FFFFFF");
        var raise = B("#191D2A", "#F0F2F8");
        var line = B("#2EFFFFFF", "#3D0E1220");
        var ink = B("#F3F5FB", "#0E1220");
        var soft = B("#9CA5BD", "#4B546D");
        var volt = new SolidColorBrush(Color.FromRgb(0xC8, 0xFF, 0x3D));
        var voltText = new SolidColorBrush(Color.FromRgb(0x0F, 0x14, 0x00));
        var display = new FontFamily("Bahnschrift, Segoe UI");

        var head = new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold, FontFamily = display, TextWrapping = TextWrapping.Wrap, Foreground = ink };
        var text = new TextBlock { Text = message, FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), Foreground = soft };
        var buttons = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        for (var i = 0; i < actions.Count; i++)
        {
            var (label, click) = actions[i];
            var b = new Button
            {
                Content = label, Focusable = false, Background = i == 0 ? volt : raise, Foreground = i == 0 ? voltText : ink, BorderBrush = i == 0 ? volt : line,
                FontFamily = display, FontWeight = FontWeights.SemiBold, FontSize = 13, Margin = new Thickness(0, 0, 8, 0),
            };
            b.SetResourceReference(StyleProperty, "ToastButton");
            b.Click += (_, _) => { click(); Close(); };
            buttons.Children.Add(b);
        }
        var body = new StackPanel { Children = { head, text, buttons } };
        var grid = new Grid { Margin = new Thickness(16, 16, 16, 18) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var mark = MascotShape.Create(App.MascotGender, mood, 52);
        mark.VerticalAlignment = VerticalAlignment.Top;
        mark.Margin = new Thickness(0, 0, 14, 0);
        Grid.SetColumn(body, 1);
        grid.Children.Add(mark);
        grid.Children.Add(body);
        var layers = new Grid { Children = { grid } };
        var life = new Rectangle { Height = 3, Fill = volt, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(18, 0, 18, 0), RenderTransformOrigin = new Point(0, 0.5) };
        if (seconds > 0) layers.Children.Add(life);
        Content = new Border
        {
            Width = 390, Margin = new Thickness(18), CornerRadius = new CornerRadius(18), Background = solid, BorderBrush = line, BorderThickness = new Thickness(1), Child = layers,
            Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 10, Opacity = 0.5, Color = Colors.Black },
        };
        // The newest pop-up's first button, for the dismiss shortcut.
        _accept = Close;
        Loaded += (_, _) =>
        {
            Arrange();
            if (app.CanAnimate)
            {
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280)));
                if (seconds > 0)
                {
                    var drain = new ScaleTransform(1, 1);
                    life.RenderTransform = drain;
                    drain.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0, TimeSpan.FromSeconds(seconds)));
                }
            }
        };
        Closed += (_, _) => { Shown.Remove(this); Arrange(); };
        if (seconds > 0)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            timer.Tick += (_, _) => { timer.Stop(); Close(); };
            timer.Start();
        }
        Shown.Add(this);
    }

    private static void Arrange()
    {
        double bottom = SystemParameters.WorkArea.Bottom - 6;
        foreach (var w in Shown.Where(w => w.IsLoaded).Reverse().Take(3))
        {
            bottom -= w.ActualHeight - 24;
            w.Left = SystemParameters.WorkArea.Right - w.ActualWidth - 6 + Shift;
            w.Top = bottom - 18;
        }
    }

    public static void AcceptNewest() => Shown.LastOrDefault()?._accept();
    public static void CloseAll() { foreach (var w in Shown.ToList()) w.Close(); }
}
