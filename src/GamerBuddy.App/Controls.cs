using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Path = System.Windows.Shapes.Path;
using GamerBuddy.Core;

namespace GamerBuddy.App;

/// <summary>The buddy: a girl or a boy, drawn from the shared art data, with a gentle animation for each mood.</summary>
public sealed class MascotView : Border
{
    private static readonly Dictionary<string, Geometry> Cache = [];
    private MascotMood _mood = MascotMood.Watching;
    private MascotGender _gender = MascotGender.Female;
    private double _size = 96;
    private bool _animate = true;
    private readonly Canvas _canvas = new() { Width = MascotArt.Box, Height = MascotArt.Box, RenderTransformOrigin = new Point(0.5, 0.5) };

    public MascotMood Mood { get => _mood; set { _mood = value; Rebuild(); } }
    public MascotGender Gender { get => _gender; set { _gender = value; Rebuild(); } }
    public double Size { get => _size; set { _size = value; Width = Height = value; } }
    public bool Animate { get => _animate; set { _animate = value; Rebuild(); } }

    public MascotView()
    {
        Width = Height = _size;
        Child = new Viewbox { Child = _canvas, Stretch = Stretch.Uniform };
        System.Windows.Automation.AutomationProperties.SetName(this, "");
        Rebuild();
    }

    private static Geometry Geo(string data)
    {
        if (!Cache.TryGetValue(data, out var g)) { g = Geometry.Parse(data); g.Freeze(); Cache[data] = g; }
        return g;
    }

    private void Rebuild()
    {
        _canvas.Children.Clear();
        _canvas.BeginAnimation(UIElement.OpacityProperty, null);
        foreach (var l in MascotArt.Layers(_gender, _mood))
        {
            var path = new Path { Data = Geo(l.Data), Opacity = l.Opacity, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            if (l.Fill != null) path.Fill = Theme.Brush(l.Fill);
            if (l.Stroke != null) { path.Stroke = Theme.Brush(l.Stroke); path.StrokeThickness = l.Width; }
            _canvas.Children.Add(path);
        }
        var mood = _mood switch { MascotMood.Cheering => "cheering", MascotMood.Worried => "worried", MascotMood.Sleeping => "sleeping", _ => "watching" };
        System.Windows.Automation.AutomationProperties.SetName(this, $"{MascotArt.Name(_gender)}, your buddy, {mood}");
        if (_animate) Loaded += (_, _) => Start();
        if (IsLoaded) Start();
    }

    private void Start()
    {
        if (!_animate || !Theme.CanAnimate) { _canvas.RenderTransform = Transform.Identity; return; }
        var ease = new SineEase { EasingMode = EasingMode.EaseInOut };
        TimeSpan T(double s) => TimeSpan.FromSeconds(s);
        switch (_mood)
        {
            case MascotMood.Cheering:
                var up = new TranslateTransform();
                _canvas.RenderTransform = up;
                up.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -8, T(0.45)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = ease });
                break;
            case MascotMood.Worried:
                var rot = new RotateTransform();
                _canvas.RenderTransform = rot;
                rot.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-3, 3, T(0.3)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = ease });
                break;
            case MascotMood.Sleeping:
                var scale = new ScaleTransform(1, 1);
                _canvas.RenderTransform = scale;
                var breathe = new DoubleAnimation(1, 1.04, T(2)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = ease };
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, breathe);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, breathe);
                break;
            default:
                var bob = new TranslateTransform();
                _canvas.RenderTransform = bob;
                bob.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -4, T(1.6)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = ease });
                break;
        }
    }
}

public enum ChartKind { Area, Line, Bars }

/// <summary>
/// Area, line and bar charts with real axes: five value lines, time labels, a dashed limit line,
/// an average line and a marker on the peak. The same drawing rules as the design.
/// </summary>
public sealed class ChartView : FrameworkElement
{
    public IReadOnlyList<double> Values { get; set; } = [];
    public IReadOnlyList<string> Labels { get; set; } = [];
    public ChartKind Kind { get; set; } = ChartKind.Area;
    public string ColorKey { get; set; } = "Cyan";
    public double? Limit { get; set; }
    public string Unit { get; set; } = "";
    public bool Mini { get; set; }
    public bool ShowAverage { get; set; }
    public int Highlight { get; set; } = -1;
    public double? YMin { get; set; }
    public double? YMax { get; set; }
    public int LabelEvery { get; set; } = 1;
    public string Empty { get; set; } = "No readings yet";

    public ChartView(double height = 200, bool mini = false)
    {
        Height = height;
        Mini = mini;
        MinWidth = 80;
        ClipToBounds = false;
    }

    public ChartView Set(IEnumerable<double?> values, IEnumerable<string>? labels = null)
    {
        Values = values.OfType<double>().ToList();
        Labels = labels?.ToList() ?? [];
        System.Windows.Automation.AutomationProperties.SetName(this, Describe());
        InvalidateVisual();
        return this;
    }

    private string Describe() => Values.Count == 0 ? "Empty chart" : $"Chart from {Values.Min():0.#} to {Values.Max():0.#}{Unit}, average {Values.Average():0.#}{Unit}" + (Limit is { } l ? $", limit {l:0}{Unit}" : "");

    private FormattedText Text(string s, string colorKey, bool bold = false)
    {
        var brush = (Brush)FindResource(colorKey);
        return new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Medium, FontStretches.Normal), 11.5, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double W = ActualWidth, H = ActualHeight;
        if (W < 10 || H < 10) return;
        if (Values.Count == 0)
        {
            var t = Text(Empty, "Soft");
            dc.DrawText(t, new Point((W - t.Width) / 2, (H - t.Height) / 2));
            return;
        }
        var v = Values;
        var n = v.Count;
        double L = Mini ? 4 : 44, R = Mini ? 4 : 14, T = Mini ? 6 : 16, B = Mini ? 6 : 28;
        double iw = W - L - R, ih = H - T - B;
        var bars = Kind == ChartKind.Bars;
        var loR = YMin ?? Math.Min(v.Min(), Limit ?? double.MaxValue);
        var hiR = YMax ?? Math.Max(v.Max(), Limit ?? double.MinValue);
        if (bars && YMin == null) loR = 0;
        if (hiR <= loR) hiR = loR + 1;
        double lo = loR, hi = hiR, step = (hiR - loR) / 4;
        if (Mini) { var d = (hiR - loR) * 0.15; lo = loR - d; hi = hiR + d; }
        else
        {
            var mag = Math.Pow(10, Math.Floor(Math.Log10((hiR - loR) / 4)));
            foreach (var c in new[] { 1.0, 2, 2.5, 5, 10 })
            {
                step = c * mag;
                lo = YMin != null || bars ? loR : Math.Floor(loR / step + 1e-9) * step;
                if (lo + 4 * step >= hiR - 1e-9) break;
            }
            hi = lo + 4 * step;
        }
        double Y(double a) => T + ih - (a - lo) / (hi - lo) * ih;
        double X(int i) => L + (n > 1 ? i * iw / (n - 1) : iw / 2);
        string Fmt(double a) => step < 1 ? a.ToString("0.0", CultureInfo.InvariantCulture) : Math.Round(a, 1).ToString("0.#", CultureInfo.InvariantCulture);
        var color = (SolidColorBrush)FindResource(ColorKey);

        if (!Mini)
        {
            var grid = new Pen((Brush)FindResource("Line"), 1);
            for (var i = 0; i < 5; i++)
            {
                var val = lo + step * i;
                dc.DrawLine(grid, new Point(L, Y(val)), new Point(W - R, Y(val)));
                var t = Text(Fmt(val), "Soft");
                dc.DrawText(t, new Point(L - 8 - t.Width, Y(val) - t.Height / 2));
            }
        }

        if (bars)
        {
            var slot = iw / n;
            var bw = slot * 0.62;
            for (var i = 0; i < n; i++)
            {
                var top = Y(v[i]);
                var rect = new Rect(L + i * slot + (slot - bw) / 2, top, bw, Math.Max(1, T + ih - top));
                var brush = new SolidColorBrush(color.Color) { Opacity = i == Highlight ? 1 : 0.5 };
                dc.DrawRoundedRectangle(brush, null, rect, 4, 4);
            }
        }
        else
        {
            var line = new StreamGeometry();
            using (var g = line.Open())
            {
                g.BeginFigure(new Point(X(0), Y(v[0])), false, false);
                for (var i = 1; i < n; i++) g.LineTo(new Point(X(i), Y(v[i])), true, true);
            }
            line.Freeze();
            if (Kind == ChartKind.Area && n > 1)
            {
                var area = new StreamGeometry();
                using (var g = area.Open())
                {
                    g.BeginFigure(new Point(X(0), T + ih), true, true);
                    for (var i = 0; i < n; i++) g.LineTo(new Point(X(i), Y(v[i])), false, false);
                    g.LineTo(new Point(X(n - 1), T + ih), false, false);
                }
                var fill = new LinearGradientBrush(System.Windows.Media.Color.FromArgb(90, color.Color.R, color.Color.G, color.Color.B), System.Windows.Media.Color.FromArgb(0, color.Color.R, color.Color.G, color.Color.B), 90);
                dc.DrawGeometry(fill, null, area);
            }
            if (ShowAverage && !Mini)
            {
                var avg = v.Average();
                dc.DrawLine(new Pen((Brush)FindResource("Soft"), 1) { DashStyle = new DashStyle([2, 4], 0) }, new Point(L, Y(avg)), new Point(W - R, Y(avg)));
                var t = Text("avg " + Fmt(avg) + Unit, "Soft", true);
                dc.DrawText(t, new Point(L + 6, Y(avg) - t.Height - 3));
            }
        }

        if (Limit is { } lim && !Mini)
        {
            dc.DrawLine(new Pen((Brush)FindResource("Red"), 1.5) { DashStyle = new DashStyle([5, 4], 0) }, new Point(L, Y(lim)), new Point(W - R, Y(lim)));
            var t = Text("Limit " + Fmt(lim) + Unit, "Red", true);
            dc.DrawText(t, new Point(W - R - 2 - t.Width, Y(lim) - t.Height - 3));
        }

        if (!bars) dc.DrawGeometry(null, new Pen(color, Mini ? 2 : 2.5) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, BuildLine(v, X, Y));

        if (!bars && !Mini)
        {
            var mx = v.Max();
            var mi = v.ToList().IndexOf(mx);
            dc.DrawEllipse((Brush)FindResource("Card"), new Pen(color, 2.5), new Point(X(mi), Y(mx)), 4.5, 4.5);
            var t = Text(Fmt(mx) + Unit, "Text", true);
            var tx = Math.Clamp(X(mi) - t.Width / 2, L, W - R - t.Width);
            var ty = Y(mx) < T + 16 ? Y(mx) + 8 : Y(mx) - t.Height - 7;
            dc.DrawText(t, new Point(tx, ty));
        }

        if (!Mini && Labels.Count > 0)
        {
            for (var k = 0; k < Labels.Count; k++)
            {
                if (k % Math.Max(1, LabelEvery) != 0) continue;
                var t = Text(Labels[k], "Soft");
                var px = bars ? L + (k + 0.5) * (iw / n) : (Labels.Count > 1 ? L + k * iw / (Labels.Count - 1) : L);
                dc.DrawText(t, new Point(Math.Clamp(px - t.Width / 2, 0, W - t.Width), H - t.Height - 2));
            }
        }
    }

    private static Geometry BuildLine(IReadOnlyList<double> v, Func<int, double> X, Func<double, double> Y)
    {
        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            g.BeginFigure(new Point(X(0), Y(v[0])), false, false);
            for (var i = 1; i < v.Count; i++) g.LineTo(new Point(X(i), Y(v[i])), true, true);
        }
        line.Freeze();
        return line;
    }
}
