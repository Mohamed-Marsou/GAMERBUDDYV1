using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GamerBuddy.Core;
using Forms = System.Windows.Forms;

namespace GamerBuddy.App;

public sealed partial class MainWindow
{
    private static readonly string[] Palette = ["#FFFFFF", "#35E6FF", "#34E39A", "#B6FF3D", "#FFD43B", "#FFB020", "#FF4D6A", "#FF5FD2", "#8F7BFF", "#3D8BFF", "#000000"];

    /// <summary>Picture of the result on top, then the controls. get/set point at the app's look or one game's look.</summary>
    private FrameworkElement OverlayEditor(Func<OverlaySettings> get, Action<OverlaySettings> set, long? gameId, string gameName)
    {
        var host = new ContentControl { Focusable = false };

        void Build()
        {
            var o = get();
            var sample = new Border { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            void Redraw() => OverlayContent.Draw(sample, _app.Settings, o, gameName, new TimeSpan(1, 24, 9), OverlayContent.Example);
            void Changed() { Redraw(); _app.Save(); }
            Redraw();
            var stage = new Border
            {
                CornerRadius = new CornerRadius(12), Padding = new Thickness(12), MinHeight = 190, ClipToBounds = true,
                Background = new LinearGradientBrush(Theme.Color("#1A0B45"), Theme.Color("#8A3470"), 80), Child = sample,
            };

            // Position: a small copy of the screen. Click or drag inside it.
            double screenW = SystemParameters.PrimaryScreenWidth, screenH = SystemParameters.PrimaryScreenHeight;
            const double mapWidth = 336;
            var scale = mapWidth / screenW;
            var map = new Canvas { Width = mapWidth, Height = screenH * scale, Cursor = Cursors.Hand, ClipToBounds = true }.Res(Panel.BackgroundProperty, "Card2");
            var box = new Border { Width = 76, Height = 44, CornerRadius = new CornerRadius(4) }.Res(Border.BackgroundProperty, "Accent");
            map.Children.Add(box);
            var where = Ui.Faint("");
            void PlaceBox()
            {
                var (left, top) = Placement.ToPoint(o.Corner, o.MarginX * scale, o.MarginY * scale, box.Width, box.Height, map.Width, map.Height);
                Canvas.SetLeft(box, left);
                Canvas.SetTop(box, top);
                where.Text = $"{Words(o.Corner)}, {o.MarginX:0} from the side, {o.MarginY:0} from the {(o.Corner is Corner.TopLeft or Corner.TopRight ? "top" : "bottom")}";
            }
            void Drag(MouseEventArgs e)
            {
                var p = e.GetPosition(map);
                var (corner, x, y) = Placement.From(p.X - box.Width / 2, p.Y - box.Height / 2, box.Width, box.Height, map.Width, map.Height);
                (o.Corner, o.MarginX, o.MarginY) = (corner, Math.Round(x / scale), Math.Round(y / scale));
                PlaceBox();
                Changed();
            }
            map.MouseLeftButtonDown += (_, e) => { map.CaptureMouse(); Drag(e); };
            map.MouseMove += (_, e) => { if (map.IsMouseCaptured) Drag(e); };
            map.MouseLeftButtonUp += (_, _) => map.ReleaseMouseCapture();
            PlaceBox();

            var corners = Ui.Row(6, new[] { Corner.TopLeft, Corner.TopRight, Corner.BottomLeft, Corner.BottomRight }
                .Select(c => (UIElement)Ui.Button(Words(c), () => { (o.Corner, o.MarginX, o.MarginY) = (c, 20, 20); PlaceBox(); Changed(); })).ToArray());

            // A slider with - and + buttons and its value.
            FrameworkElement Amount(string name, double value, double min, double max, double step, Action<double> apply, bool percent = false)
            {
                var shown = Ui.Soft("");
                shown.Width = 48;
                var slider = new Slider { Minimum = min, Maximum = max, Value = value, Width = 170, TickFrequency = step, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center };
                System.Windows.Automation.AutomationProperties.SetName(slider, name);
                void ShowValue() => shown.Text = percent ? $"{slider.Value * 100:0}%" : $"{slider.Value:0}";
                slider.ValueChanged += (_, _) => { apply(Math.Round(slider.Value, 2)); ShowValue(); Changed(); };
                ShowValue();
                return Ui.Line(name, Ui.Row(8, Ui.Button("−", () => slider.Value -= step), slider, Ui.Button("+", () => slider.Value += step), shown));
            }

            FrameworkElement Colour(string name, string current, Action<string> apply)
            {
                var row = new WrapPanel { MaxWidth = 460 };
                var swatches = new List<(Border Ring, string Hex)>();
                var chosen = current;
                void Mark()
                {
                    foreach (var (ring, hex) in swatches)
                        ring.BorderBrush = hex.Equals(chosen, StringComparison.OrdinalIgnoreCase) ? (Brush)FindResource("Cyan") : Brushes.Transparent;
                }
                void Pick(string hex) { chosen = hex; apply(hex); Mark(); Changed(); }
                foreach (var hex in Palette)
                {
                    var dot = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = Theme.Brush(hex), BorderThickness = new Thickness(1) }.Res(Border.BorderBrushProperty, "Line");
                    var ring = new Border { CornerRadius = new CornerRadius(15), BorderThickness = new Thickness(2), Padding = new Thickness(2), Child = dot, Background = Brushes.Transparent };
                    ring.Cursor = Cursors.Hand;
                    ring.ToolTip = hex;
                    ring.MouseLeftButtonUp += (_, _) => Pick(hex);
                    swatches.Add((ring, hex));
                    row.Children.Add(ring);
                }
                row.Children.Add(Ui.Button("More…", () =>
                {
                    var c = Theme.Color(chosen);
                    using var dialog = new Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B) };
                    if (dialog.ShowDialog() == Forms.DialogResult.OK) Pick($"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}");
                }));
                Mark();
                return Ui.Line(name, row);
            }

            FrameworkElement Toggle(string name, bool value, Action<bool> apply) => Ui.Line(name, Ui.Switch(value, v => { apply(v); Changed(); }, name));

            void Apply(Action<OverlaySettings> change)
            {
                change(o);
                _app.Save();
                Build();
            }
            var styles = Ui.Row(6,
                Ui.Button("Classic white", () => Apply(x => { x.TextColor = "#FFFFFF"; x.BackOpacity = 0; x.Font = "Bahnschrift"; x.Bold = true; x.Opacity = 1; })),
                Ui.Button("Neon", () => Apply(x => { x.TextColor = "#35E6FF"; x.BackColor = "#000000"; x.BackOpacity = 0.35; x.Font = "Bahnschrift"; x.Bold = true; x.Opacity = 1; })),
                Ui.Button("Dark box", () => Apply(x => { x.TextColor = "#FFFFFF"; x.BackColor = "#000000"; x.BackOpacity = 0.7; x.Padding = 12; x.Opacity = 1; })),
                Ui.Button("Small and quiet", () => Apply(x => { x.TextColor = "#FFFFFF"; x.BackOpacity = 0; x.FontSize = 13; x.Bold = false; x.Opacity = 0.7; x.ShowSentence = false; })),
                Ui.Button("Reset", () => { set(new OverlaySettings { AutoShow = o.AutoShow }); _app.Save(); Build(); }));

            var sizes = Ui.Row(6, new (string Name, double Size)[] { ("Small", 13), ("Medium", 18), ("Large", 24), ("Huge", 32) }
                .Select(x => (UIElement)Ui.Button(x.Name, () => Apply(v => v.FontSize = x.Size), o.FontSize == x.Size)).ToArray());

            var sentence = new TextBox { Text = o.Sentence, MaxLength = 120 };
            sentence.TextChanged += (_, _) => { o.Sentence = sentence.Text; Changed(); };

            var advanced = new Expander { Header = "More options", Margin = new Thickness(0, 8, 0, 0) }.Res(Control.ForegroundProperty, "Text");
            advanced.Content = Ui.Col(4,
                Amount("Width stretch", o.StretchX, 0.5, 2, 0.05, v => o.StretchX = v, percent: true),
                Amount("Height stretch", o.StretchY, 0.5, 2, 0.05, v => o.StretchY = v, percent: true),
                Amount("Line spacing", o.LineGap, 0, 20, 1, v => o.LineGap = v),
                Ui.Faint("Sentence. Words you can use: {title} {first} {last} {game} {time}"), sentence);

            var move = Ui.Button(_app.PreviewOn ? "Hide from screen" : "Move it on my screen", () =>
            {
                if (_app.PreviewOn) _app.ClosePreview();
                else _app.ShowPreview(gameId, gameName);
                Build();
            }, true);

            host.Content = Ui.Col(6,
                stage,
                Ui.Row(10, move, Centre(Ui.Faint(_app.PreviewOn ? "Drag the box on your screen to place it." : "Ctrl + Shift + H hides the stats in a game."))),
                Ui.H2("Ready-made styles"), styles,
                Ui.H2("Position"), Ui.Faint("Click or drag inside the small screen."), AlignLeft(map), where, corners,
                Ui.H2("Size"), Ui.Line("Quick size", sizes),
                Amount("Text size", o.FontSize, 9, 48, 1, v => o.FontSize = v),
                Amount("Padding", o.Padding, 0, 40, 1, v => o.Padding = v),
                Ui.Line("Font", Ui.Choice(new[] { "Bahnschrift", "Segoe UI", "Consolas", "Arial" }.Select(f => (f, f)), o.Font, v => { o.Font = v; Changed(); })),
                Toggle("Bold text", o.Bold, v => o.Bold = v),
                Ui.H2("Colours"),
                Colour("Text", o.TextColor, v => o.TextColor = v),
                Colour("Warning", o.WarnColor, v => o.WarnColor = v),
                Colour("Critical", o.CriticalColor, v => o.CriticalColor = v),
                Colour("Background", o.BackColor, v => o.BackColor = v),
                Amount("Background strength", o.BackOpacity, 0, 1, 0.05, v => o.BackOpacity = v, percent: true),
                Amount("Overall opacity", o.Opacity, 0.2, 1, 0.05, v => o.Opacity = v, percent: true),
                Ui.H2("What to show"),
                Toggle("Sentence with timer", o.ShowSentence, v => o.ShowSentence = v),
                Toggle("Graphics card", o.ShowGpu, v => o.ShowGpu = v),
                Toggle("Fan speed", o.ShowFan, v => o.ShowFan = v),
                Toggle("Processor", o.ShowCpu, v => o.ShowCpu = v),
                Toggle("RAM and VRAM", o.ShowMemory, v => o.ShowMemory = v),
                Toggle("FPS", o.ShowFps, v => o.ShowFps = v),
                advanced);
        }

        _editorRedraw = Build;
        Build();
        return host;
    }

    private static string Words(Corner c) => c switch { Corner.TopLeft => "Top left", Corner.TopRight => "Top right", Corner.BottomLeft => "Bottom left", _ => "Bottom right" };

    /// <summary>Switches and an optional own overlay look for one game.</summary>
    private FrameworkElement GameOptions(Game game)
    {
        var s = _app.Settings;
        var profile = s.ProfileFor(game.Id);
        FrameworkElement Toggle(string name, bool value, Action<GameProfile, bool> apply) =>
            Ui.Line(name, Ui.Switch(value, v => { apply(s.EditProfile(game.Id), v); _app.Save(); }, name));

        var features = Section($"When you play {game.Name}",
            Ui.Faint("Saved for this game only. Changes apply at once, also while it runs."),
            Toggle("Show the stats on screen", profile.ShowOverlay, (p, v) => { p.ShowOverlay = v; _app.SetOverlayShown(game.Id, v); }),
            Toggle("Heat alerts", profile.Alerts, (p, v) => p.Alerts = v),
            Toggle("Alert sound", profile.AlertSound, (p, v) => p.AlertSound = v),
            Toggle("Break and water reminders", profile.Reminders, (p, v) => p.Reminders = v),
            Toggle("Measure FPS", profile.CountFps, (p, v) => p.CountFps = v));

        var own = profile.Overlay != null;
        var look = Section("Stats look for this game",
            Ui.Line("Use its own position, size and colours", Ui.Switch(own, v =>
            {
                s.EditProfile(game.Id).Overlay = v ? s.OverlayFor(game.Id).Copy() : null;
                _app.ClosePreview();
                _app.Save();
                Refresh();
            }, "Own look")),
            own ? OverlayEditor(() => s.Games[game.Id].Overlay!, v => s.Games[game.Id].Overlay = v, game.Id, game.Name)
                : Ui.Soft("This game uses the look from Settings. Turn the switch on to give it its own."));
        return Ui.Col(16, features, look);
    }
}
