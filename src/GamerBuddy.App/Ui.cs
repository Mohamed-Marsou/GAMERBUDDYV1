using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using GamerBuddy.Core;
using Microsoft.Win32;

namespace GamerBuddy.App;

/// <summary>The Gamer Buddy look: one set of tokens for dark and one for light, picked at run time.</summary>
public static class Theme
{
    public static bool Dark { get; private set; } = true;
    /// <summary>False when the player turned animations off, or Windows asks for less motion.</summary>
    public static bool Motion { get; set; } = true;
    public static bool CanAnimate => Motion && SystemParameters.ClientAreaAnimation;

    private static bool WindowsPrefersLight() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0) is 1;

    public static void Apply(AppTheme mode)
    {
        Dark = mode == AppTheme.Dark || (mode == AppTheme.System && !WindowsPrefersLight());
        var r = Application.Current.Resources;
        void Set(string key, string dark, string light) => r[key] = Brush(Dark ? dark : light);
        Set("Bg", "#0B0F1A", "#F3F5FA");
        Set("Side", "#121828", "#FFFFFF");
        Set("Card", "#121828", "#FFFFFF");
        Set("Card2", "#1A2236", "#EAEEF7");
        Set("Line", "#2B3554", "#C5CDE0");
        Set("Text", "#EEF2FF", "#111827");
        Set("Soft", "#A9B4D0", "#4B556F");
        Set("Faint", "#A9B4D0", "#4B556F");
        Set("Blue", "#4CC9FF", "#0B63E5");
        Set("Cyan", "#4CC9FF", "#0B63E5");
        Set("Green", "#3DDC97", "#0B7547");
        Set("Amber", "#FFB020", "#8F5200");
        Set("Red", "#FF6B81", "#BE1E3A");
        Set("Violet", "#A99BFF", "#5434D0");
        Set("OnAccent", "#031422", "#FFFFFF");
        Set("Accent", "#4CC9FF", "#0B63E5");
    }

    public static Color Color(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); }
        catch (FormatException) { return Colors.White; }
    }

    public static SolidColorBrush Brush(string hex)
    {
        var b = new SolidColorBrush(Color(hex));
        b.Freeze();
        return b;
    }

    /// <summary>A resource colour mixed into the card colour, for soft tinted backgrounds.</summary>
    public static Brush Tint(string key, double amount)
    {
        var c = ((SolidColorBrush)Application.Current.Resources[key]).Color;
        var bg = ((SolidColorBrush)Application.Current.Resources["Card"]).Color;
        byte M(byte a, byte b) => (byte)(b + (a - b) * amount);
        var b2 = new SolidColorBrush(System.Windows.Media.Color.FromRgb(M(c.R, bg.R), M(c.G, bg.G), M(c.B, bg.B)));
        b2.Freeze();
        return b2;
    }
}

/// <summary>Small builders so pages stay short. Spacing is always a multiple of 8.</summary>
public static class Ui
{
    public static readonly FontFamily Display = new("Bahnschrift, Segoe UI");

    public static T Res<T>(this T e, DependencyProperty p, string key) where T : FrameworkElement { e.SetResourceReference(p, key); return e; }
    public static T Margin<T>(this T e, double l, double t = 0, double r = 0, double b = 0) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
    public static T Name<T>(this T e, string name) where T : DependencyObject { System.Windows.Automation.AutomationProperties.SetName(e, name); return e; }
    public static T Align<T>(this T e, HorizontalAlignment h = HorizontalAlignment.Left, VerticalAlignment v = VerticalAlignment.Center) where T : FrameworkElement { e.HorizontalAlignment = h; e.VerticalAlignment = v; return e; }

    public static TextBlock Label(string text, double size = 14, string color = "Text", bool display = false, bool bold = false)
    {
        var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        if (display) { t.FontFamily = Display; t.FontWeight = FontWeights.SemiBold; }
        if (bold) t.FontWeight = FontWeights.SemiBold;
        return t.Res(TextBlock.ForegroundProperty, color);
    }

    public static TextBlock Title(string text) => Label(text, 32, "Text", true);
    public static TextBlock H2(string text) => Label(text, 20, "Text", true);
    public static TextBlock Soft(string text) => Label(text, 14, "Soft");
    public static TextBlock Faint(string text) => Label(text, 13, "Soft");
    public static TextBlock Eyebrow(string text) { var t = Label(text.ToUpperInvariant(), 12, "Soft", false, true); t.FontWeight = FontWeights.Bold; return t; }

    public static Button Button(string text, Action click, bool primary = false)
    {
        var b = new Button { Content = text, VerticalAlignment = VerticalAlignment.Center };
        b.Res(FrameworkElement.StyleProperty, primary ? "Primary" : "Btn");
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Button with an icon in front of the text.</summary>
    public static Button IconButton(string icon, string text, Action click, bool primary = false)
    {
        var b = Button(text, click, primary);
        b.Content = Row(8, Icon(icon), new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        return b;
    }

    /// <summary>A pill that is "on" or not. Used for filters, lengths and graph choices.</summary>
    public static Button Chip(string text, bool on, Action click)
    {
        var b = new Button { Content = text, Tag = on ? "on" : null };
        b.Res(FrameworkElement.StyleProperty, "Chip");
        b.Click += (_, _) => click();
        System.Windows.Automation.AutomationProperties.SetItemStatus(b, on ? "selected" : "not selected");
        return b;
    }

    public static WrapPanel Chips(IEnumerable<(string Text, bool On, Action Click)> items)
    {
        var p = new WrapPanel();
        foreach (var (text, on, click) in items) p.Children.Add(Chip(text, on, click).Margin(0, 0, 8, 8));
        return p;
    }

    public static CheckBox Switch(bool on, Action<bool> changed, string name)
    {
        var c = new CheckBox { IsChecked = on, VerticalAlignment = VerticalAlignment.Center };
        c.Res(FrameworkElement.StyleProperty, "Switch");
        System.Windows.Automation.AutomationProperties.SetName(c, name);
        c.Click += (_, _) => changed(c.IsChecked == true);
        return c;
    }

    /// <summary>A row of choices, one selected.</summary>
    public static WrapPanel Choice<T>(IEnumerable<(string Text, T Value)> options, T selected, Action<T> pick)
    {
        var panel = new WrapPanel();
        var buttons = new List<(Button B, T V)>();
        void Paint(T current) { foreach (var (b, v) in buttons) b.Tag = Equals(v, current) ? "on" : null; }
        foreach (var (text, value) in options)
        {
            var b = new Button { Content = text, Margin = new Thickness(0, 2, 8, 6) };
            b.Res(FrameworkElement.StyleProperty, "Chip");
            b.Click += (_, _) => { Paint(value); pick(value); };
            buttons.Add((b, value));
            panel.Children.Add(b);
        }
        Paint(selected);
        return panel;
    }

    public static StackPanel Col(double gap, params UIElement?[] children) => Stack(Orientation.Vertical, gap, children);
    public static StackPanel Row(double gap, params UIElement?[] children) => Stack(Orientation.Horizontal, gap, children);

    private static StackPanel Stack(Orientation o, double gap, UIElement?[] children)
    {
        var p = new StackPanel { Orientation = o };
        foreach (var child in children.OfType<FrameworkElement>())
        {
            if (p.Children.Count > 0)
                child.Margin = o == Orientation.Vertical
                    ? new Thickness(child.Margin.Left, child.Margin.Top + gap, child.Margin.Right, child.Margin.Bottom)
                    : new Thickness(child.Margin.Left + gap, child.Margin.Top, child.Margin.Right, child.Margin.Bottom);
            p.Children.Add(child);
        }
        return p;
    }

    /// <summary>The 12-column grid of the design: every card spans whole columns, with 24 px between them.</summary>
    public static Grid Grid12(params (UIElement Element, int Span)[] items)
    {
        var g = new Grid { Margin = new Thickness(-12, 0, -12, -24) };
        for (var i = 0; i < 12; i++) g.ColumnDefinitions.Add(new ColumnDefinition());
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        int col = 0, row = 0;
        foreach (var (element, span) in items)
        {
            if (col + span > 12) { col = 0; row++; g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); }
            Grid.SetRow(element, row);
            Grid.SetColumn(element, col);
            Grid.SetColumnSpan(element, span);
            if (element is FrameworkElement f) { f.Margin = new Thickness(12, 0, 12, 24); f.VerticalAlignment = VerticalAlignment.Stretch; }
            g.Children.Add(element);
            col += span;
        }
        return g;
    }

    /// <summary>A vertical page of rows, 32 px apart.</summary>
    public static StackPanel Page(params UIElement?[] rows) => Col(32, rows);

    /// <summary>Text on the left, a control on the right.</summary>
    public static Grid Line(string text, UIElement right, string? hint = null)
    {
        var g = new Grid { MinHeight = 48 };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = hint == null ? (UIElement)Label(text, 15) : Col(0, Label(text, 15), Faint(hint));
        g.Children.Add(left);
        Grid.SetColumn(right, 1);
        if (right is FrameworkElement f) f.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(right);
        return g;
    }

    public static Border Card(UIElement child, double padding = 24)
    {
        var b = new Border { Child = child, CornerRadius = new CornerRadius(16), Padding = new Thickness(padding), BorderThickness = new Thickness(1) };
        b.Res(Border.BackgroundProperty, "Card");
        return b.Res(Border.BorderBrushProperty, "Line");
    }

    public static Border Divider() => new Border { Height = 1, Margin = new Thickness(0, 8, 0, 8) }.Res(Border.BackgroundProperty, "Line");

    /// <summary>A status word on a soft tinted pill. The word always says it, the colour only helps.</summary>
    public static Border Pill(string text, string colorKey)
    {
        var t = Label(text, 12, colorKey, false, true);
        t.FontWeight = FontWeights.Bold;
        var b = new Border { Child = t, CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 4, 10, 4), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
        b.Background = Theme.Tint(colorKey, 0.16);
        return b;
    }

    public static Border Stat(string label, string value, string note = "", string noteColor = "Soft") =>
        Card(Col(0, Label(label, 13, "Soft", false, true), Label(value, 32, "Text", true), Label(note, 13, noteColor, false, noteColor != "Soft")));

    public static FrameworkElement Icon(string name, double size = 20)
    {
        var data = name switch
        {
            "Home" => "M3,11 L12,3 L21,11 M5,9.5 V20 H19 V9.5",
            "Library" => "M4,4 H10 V20 H4 Z M14,4 H20 V20 H14 Z",
            "Health" => "M3,12 H7 L10,4 L14,20 L17,12 H21",
            "Shortcuts" => "M3,6 H21 V18 H3 Z M7,10 H7.5 M11,10 H11.5 M15,10 H15.5 M7,14 H17",
            "Settings" => "M4,6 H20 M4,12 H20 M4,18 H20 M9,4 V8 M15,10 V14 M8,16 V20",
            "Sun" => "M12,8 A4,4 0 1 0 12,16 A4,4 0 1 0 12,8 M12,2 V4 M12,20 V22 M4.9,4.9 L6.3,6.3 M17.7,17.7 L19.1,19.1 M2,12 H4 M20,12 H22 M4.9,19.1 L6.3,17.7 M17.7,6.3 L19.1,4.9",
            "Moon" => "M21,13 A9,9 0 1 1 11,3 A7,7 0 0 0 21,13 Z",
            "Play" => "M7,4 L20,12 L7,20 Z",
            "Warn" => "M12,3 L22,21 H2 Z M12,10 V15 M12,18 H12.1",
            "Search" => "M11,4 A7,7 0 1 0 11,18 A7,7 0 1 0 11,4 M21,21 L16,16",
            "Chevron" => "M9,6 L15,12 L9,18",
            "Back" => "M15,6 L9,12 L15,18",
            "Clock" => "M12,7 V12 L15,14 M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3",
            "Download" => "M12,3 V15 M12,15 L8,11 M12,15 L16,11 M4,21 H20",
            "Plus" => "M12,5 V19 M5,12 H19",
            "Close" => "M6,6 L18,18 M18,6 L6,18",
            "Check" => "M5,12 L10,17 L19,7",
            _ => "M4,12 H20",
        };
        var path = new Path { Data = Geometry.Parse(data), StrokeThickness = 2, Width = 24, Height = 24, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        path.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("(TextElement.Foreground)") { RelativeSource = System.Windows.Data.RelativeSource.Self });
        if (name == "Play") path.SetBinding(Shape.FillProperty, new System.Windows.Data.Binding("(TextElement.Foreground)") { RelativeSource = System.Windows.Data.RelativeSource.Self });
        var box = new Viewbox { Child = path, Width = size, Height = size };
        return box;
    }

    /// <summary>A ring from 0 to 1, with text in the middle.</summary>
    public static Grid Ring(double fraction, string color, double size, UIElement center, double thickness = 10)
    {
        var radius = size / 2 - thickness / 2;
        var turn = Math.Clamp(fraction, 0, 1) * 2 * Math.PI * 0.9999;
        var figure = new PathFigure { StartPoint = new Point(size / 2, size / 2 - radius) };
        figure.Segments.Add(new ArcSegment(new Point(size / 2 + radius * Math.Sin(turn), size / 2 - radius * Math.Cos(turn)), new Size(radius, radius), 0, turn > Math.PI, SweepDirection.Clockwise, true));
        var track = new Ellipse { StrokeThickness = thickness, Margin = new Thickness(thickness / 2) }.Res(Shape.StrokeProperty, "Line");
        var g = new Grid { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center };
        g.Children.Add(track);
        if (fraction > 0.001)
            g.Children.Add(new Path { Data = new PathGeometry([figure]), StrokeThickness = thickness, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }.Res(Shape.StrokeProperty, color));
        if (center is FrameworkElement f) { f.HorizontalAlignment = HorizontalAlignment.Center; f.VerticalAlignment = VerticalAlignment.Center; }
        g.Children.Add(center);
        return g;
    }

    /// <summary>Segments of one ring: each item is a share from 0 to 1 and a colour key.</summary>
    public static Grid Donut(IReadOnlyList<(double Share, string Color)> parts, double size, UIElement center, double thickness = 16)
    {
        var g = new Grid { Width = size, Height = size };
        var radius = size / 2 - thickness / 2;
        double start = 0;
        g.Children.Add(new Ellipse { StrokeThickness = thickness, Margin = new Thickness(thickness / 2) }.Res(Shape.StrokeProperty, "Line"));
        Point At(double a) => new(size / 2 + radius * Math.Sin(a), size / 2 - radius * Math.Cos(a));
        foreach (var (share, color) in parts)
        {
            if (share < 0.004) continue;
            var a0 = start * 2 * Math.PI;
            var a1 = Math.Min(0.9999, start + share) * 2 * Math.PI;
            var fig = new PathFigure { StartPoint = At(a0) };
            fig.Segments.Add(new ArcSegment(At(a1), new Size(radius, radius), 0, a1 - a0 > Math.PI, SweepDirection.Clockwise, true));
            g.Children.Add(new Path { Data = new PathGeometry([fig]), StrokeThickness = thickness }.Res(Shape.StrokeProperty, color));
            start += share;
        }
        if (center is FrameworkElement f) { f.HorizontalAlignment = HorizontalAlignment.Center; f.VerticalAlignment = VerticalAlignment.Center; }
        g.Children.Add(center);
        return g;
    }

    /// <summary>One square per day, brighter for more hours. Weeks run left to right.</summary>
    public static FrameworkElement PlayMap(IReadOnlyDictionary<DateTime, double> hours, int weeks = 26)
    {
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Rows = 7, Columns = weeks };
        var today = DateTime.Today;
        var first = today.AddDays(-(((int)today.DayOfWeek + 6) % 7) - 7 * (weeks - 1));
        var max = Math.Max(1, hours.Values.DefaultIfEmpty(0).Max());
        for (var day = 0; day < 7; day++)
            for (var week = 0; week < weeks; week++)
            {
                var date = first.AddDays(week * 7 + day);
                var h = hours.GetValueOrDefault(date);
                var cell = new Border { CornerRadius = new CornerRadius(4), Margin = new Thickness(2), Height = 16, ToolTip = $"{date:ddd d MMM}: {h:0.0} h", Opacity = date > today ? 0.25 : 1 };
                if (h > 0) { cell.Res(Border.BackgroundProperty, "Cyan"); cell.Opacity = date > today ? 0.25 : 0.3 + 0.7 * Math.Min(1, h / max); }
                else cell.Res(Border.BackgroundProperty, "Card2");
                grid.Children.Add(cell);
            }
        grid.Name("Calendar of the days you played in the last six months");
        return grid;
    }

    private static readonly string[][] Covers =
    [
        ["#2A0F5E", "#C2338A"], ["#4A2307", "#D77A1F"], ["#052E33", "#17A68F"], ["#0B1E4F", "#3F78D8"], ["#3A0D16", "#B5384F"], ["#10300F", "#5BAE3E"],
    ];

    /// <summary>The game cover, or a coloured tile with the game's name.</summary>
    public static Border Cover(Game game, double height, bool showName = true)
    {
        var box = new Border { Height = height, CornerRadius = new CornerRadius(12), ClipToBounds = true };
        if (game.Cover.Length > 0 && File.Exists(game.Cover))
        {
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 920;
                image.UriSource = new Uri(game.Cover);
                image.EndInit();
                image.Freeze();
                box.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
                return box;
            }
            catch (Exception e) when (e is NotSupportedException or IOException or ArgumentException) { App.Log(e); }
        }
        var pair = Covers[(int)((uint)StableHash(game.Name) % Covers.Length)];
        box.Background = new LinearGradientBrush(Theme.Color(pair[0]), Theme.Color(pair[1]), 60);
        var sun = new Ellipse { Width = height * 0.4, Height = height * 0.4, Fill = Theme.Brush("#CCFFFFFF"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, height * 0.12, height * 0.14, 0) };
        var name = new TextBlock { Text = game.Name.ToUpperInvariant(), Foreground = Brushes.White, FontFamily = Display, FontSize = Math.Clamp(height / 8, 13, 22), FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(16, 0, 16, 14) };
        box.Child = new Grid { Children = { sun } };
        if (showName && height >= 120) ((Grid)box.Child).Children.Add(name);
        return box;
    }

    private static int StableHash(string s) { unchecked { var h = 17; foreach (var c in s) h = h * 31 + c; return h & 0x7FFFFFFF; } }

    public static MascotView Mascot(MascotMood mood, double size, MascotGender? gender = null) =>
        new() { Mood = mood, Size = size, Gender = gender ?? App.MascotGender };

    public static void FadeIn(FrameworkElement e)
    {
        if (!Theme.CanAnimate) return;
        var move = new TranslateTransform(0, 12);
        e.RenderTransform = move;
        var time = TimeSpan.FromMilliseconds(300);
        var ease = new CubicEase();
        move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, time) { EasingFunction = ease });
        e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, time) { EasingFunction = ease });
    }

    /// <summary>A soft glow that breathes around a call-to-action button.</summary>
    public static void Pulse(Button b)
    {
        if (!Theme.CanAnimate) return;
        var glow = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 0, Opacity = 0, Color = ((SolidColorBrush)Application.Current.Resources["Cyan"]).Color };
        b.Effect = glow;
        glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, new DoubleAnimation(0.15, 0.7, TimeSpan.FromMilliseconds(1200)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() });
    }
}
