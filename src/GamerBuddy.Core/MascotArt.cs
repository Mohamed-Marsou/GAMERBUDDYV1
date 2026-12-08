using System.Globalization;
using System.Text;

namespace GamerBuddy.Core;

public enum MascotGender { Female, Male }
public enum MascotMood { Watching, Cheering, Worried, Sleeping }

/// <summary>One shape of the mark: SVG path data plus how to paint it. Fill2 makes a top-to-bottom gradient from Fill to Fill2.</summary>
public sealed record MascotLayer(string Data, string? Fill, string? Stroke = null, double Width = 0, double Opacity = 1, string? Fill2 = null);

/// <summary>
/// The Gamer Buddy mark, "the split core": one solid core cut clean in two by your PC's heartbeat.
/// It is the logo and the buddy at once, and the shape of the cut says how your PC feels.
/// Male profiles get the Volt core (an angular hexagon), female profiles the Nova core (a soft diamond).
/// Pure data, so the app, the icon export, the web screens and the tests share it.
/// </summary>
public static class MascotArt
{
    public const double Box = 120;
    private const string Ink = "#0B0D14";
    /// <summary>Half the width of the cut.</summary>
    private const double Gap = 6.5;

    /// <summary>Female profiles and "prefer not to say" get Nova. Male profiles get Volt.</summary>
    public static MascotGender GenderFor(Gender gender) => gender == Gender.Male ? MascotGender.Male : MascotGender.Female;

    public static string Name(MascotGender g) => g == MascotGender.Male ? "Volt" : "Nova";

    private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>The heartbeat, from the left edge of the core to the right edge.</summary>
    private static (double X, double Y)[] Beat(MascotMood mood, double left, double right) => mood switch
    {
        MascotMood.Cheering => [(left, 68), (32, 68), (52, 40), (70, 80), (86, 54), (right, 54)],
        MascotMood.Worried => [(left, 64), (28, 64), (42, 48), (56, 76), (70, 48), (84, 76), (93, 64), (right, 64)],
        MascotMood.Sleeping => [(left, 62), (right, 62)],
        _ => [(left, 66), (36, 66), (53, 46), (69, 76), (84, 56), (right, 56)],
    };

    /// <summary>The same line moved up (negative) or down (positive), keeping an even width through the corners.</summary>
    private static List<(double X, double Y)> Offset((double X, double Y)[] line, double by)
    {
        (double X, double Y) Normal(int i)
        {
            double dx = line[i + 1].X - line[i].X, dy = line[i + 1].Y - line[i].Y, len = Math.Sqrt(dx * dx + dy * dy);
            return (-dy / len, dx / len);
        }
        var result = new List<(double, double)>();
        for (var i = 0; i < line.Length; i++)
        {
            var a = Normal(Math.Max(0, i - 1));
            var b = Normal(Math.Min(line.Length - 2, i));
            var k = by / Math.Max(0.45, 1 + a.X * b.X + a.Y * b.Y);
            // The two ends stay exactly on the edge of the core.
            var x = i == 0 || i == line.Length - 1 ? line[i].X : line[i].X + (a.X + b.X) * k;
            result.Add((x, line[i].Y + (a.Y + b.Y) * k));
        }
        return result;
    }

    /// <summary>The x of the diamond's right edge at a height: straight sides that meet in a point.</summary>
    private static double DiamondRight(double y) => 118 - Math.Abs(y - 60);

    public static IReadOnlyList<MascotLayer> Layers(MascotGender gender, MascotMood mood)
    {
        var male = gender == MascotGender.Male;
        var beat = Beat(mood, male ? 9 : 6.0, male ? 111 : 114);
        if (!male)
        {
            // The diamond's edge is slanted, so the cut ends where the edge is at that height.
            beat[0].X = 120 - DiamondRight(beat[0].Y);
            beat[^1].X = DiamondRight(beat[^1].Y);
        }
        var upper = Offset(beat, -Gap);
        var lower = Offset(beat, Gap);
        static string Along(IEnumerable<(double X, double Y)> p) => string.Join(" L", p.Select(q => N(q.X) + " " + N(q.Y)));

        // Each half runs along its side of the cut, then round the outline of the core.
        string top, bottom;
        if (male)
        {
            top = "M" + Along(upper) + " L111 41 Q111 32 103 27.5 L68 7.5 Q60 3 52 7.5 L17 27.5 Q9 32 9 41 Z";
            bottom = "M" + Along(lower) + " L111 79 Q111 88 103 92.5 L68 112.5 Q60 117 52 112.5 L17 92.5 Q9 88 9 79 Z";
        }
        else
        {
            upper[0] = (120 - DiamondRight(upper[0].Y), upper[0].Y);
            upper[^1] = (DiamondRight(upper[^1].Y), upper[^1].Y);
            lower[0] = (120 - DiamondRight(lower[0].Y), lower[0].Y);
            lower[^1] = (DiamondRight(lower[^1].Y), lower[^1].Y);
            top = "M" + Along(upper) + " L71 13 Q60 2 49 13 Z";
            bottom = "M" + Along(lower) + " L71 107 Q60 118 49 107 Z";
        }

        var dim = mood == MascotMood.Sleeping ? 0.55 : 1;
        var l = new List<MascotLayer>
        {
            new(top, male ? "#C8FF3D" : "#FF7BC8", Opacity: dim, Fill2: male ? "#97F58C" : "#E889DC"),
            new(bottom, male ? "#72E8C8" : "#CB8CEF", Opacity: dim, Fill2: male ? "#4FD8FF" : "#9F8BFF"),
        };
        if (mood == MascotMood.Cheering)
            l.Add(new("M100 3 L104 14 L115 18 L104 22 L100 33 L96 22 L85 18 L96 14 Z", "#FFFFFF", Ink, 3));
        if (mood == MascotMood.Worried)
        {
            l.Add(new("M98 3 a17 17 0 1 0 0.01 0 Z", "#FF8A3D", Ink, 4));
            l.Add(new("M98 11 V22", null, Ink, 5));
            l.Add(new("M98 26 V31", null, Ink, 5));
        }
        return l;
    }

    /// <summary>A standalone SVG, used by the screens, the docs and for checking the art outside the app.</summary>
    public static string ToSvg(MascotGender gender, MascotMood mood, int size = 256)
    {
        var sb = new StringBuilder($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 120 120\" width=\"{size}\" height=\"{size}\">");
        var n = 0;
        foreach (var layer in Layers(gender, mood))
        {
            var fill = layer.Fill ?? "none";
            if (layer.Fill2 != null)
            {
                var id = "g" + n++;
                sb.Append($"<defs><linearGradient id=\"{id}\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\"><stop offset=\"0.15\" stop-color=\"{layer.Fill}\"/><stop offset=\"0.9\" stop-color=\"{layer.Fill2}\"/></linearGradient></defs>");
                fill = $"url(#{id})";
            }
            sb.Append($"<path d=\"{layer.Data}\" fill=\"{fill}\"");
            if (layer.Stroke != null) sb.Append($" stroke=\"{layer.Stroke}\" stroke-width=\"{N(layer.Width)}\" stroke-linecap=\"butt\" stroke-linejoin=\"round\"");
            if (layer.Opacity < 1) sb.Append($" opacity=\"{N(layer.Opacity)}\"");
            sb.Append("/>");
        }
        return sb.Append("</svg>").ToString();
    }
}
