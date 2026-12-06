using System.Globalization;
using System.Text;

namespace GamerBuddy.Core;

public enum MascotGender { Female, Male }
public enum MascotMood { Watching, Cheering, Worried, Sleeping }

/// <summary>One shape of the mascot: SVG path data plus how to paint it.</summary>
public sealed record MascotLayer(string Data, string? Fill, string? Stroke = null, double Width = 0, double Opacity = 1);

/// <summary>
/// The Gamer Buddy character. A girl (pink) for female profiles and a boy (blue) for male profiles,
/// drawn in the same style. Pure data, so the app, the icon export and the tests share it.
/// </summary>
public static class MascotArt
{
    public const double Box = 120;
    private const string Ink = "#2B1B3D";

    /// <summary>Female profiles get the girl. Male profiles get the boy. "Prefer not to say" gets the girl, the default.</summary>
    public static MascotGender GenderFor(Gender gender) => gender == Gender.Male ? MascotGender.Male : MascotGender.Female;

    public static string Name(MascotGender g) => g == MascotGender.Male ? "Max" : "Mia";

    private sealed record Palette(string Skin, string Hair, string Hoodie, string Headset, string Pad, string Blush);

    private static Palette For(MascotGender g) => g == MascotGender.Male
        ? new("#F6CFAE", "#1D4ED8", "#3B82F6", "#22D3EE", "#6366F1", "#F59E8B")
        : new("#FFDAC6", "#EF5BA1", "#FF9EC8", "#19B8E8", "#8B5CF6", "#FF7BA5");

    private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Ell(double cx, double cy, double rx, double ry) =>
        $"M{N(cx - rx)} {N(cy)} a{N(rx)} {N(ry)} 0 1 0 {N(2 * rx)} 0 a{N(rx)} {N(ry)} 0 1 0 {N(-2 * rx)} 0 Z";
    private static string Box_(double x, double y, double w, double h, double r) =>
        $"M{N(x + r)} {N(y)} H{N(x + w - r)} A{N(r)} {N(r)} 0 0 1 {N(x + w)} {N(y + r)} V{N(y + h - r)} A{N(r)} {N(r)} 0 0 1 {N(x + w - r)} {N(y + h)} H{N(x + r)} A{N(r)} {N(r)} 0 0 1 {N(x)} {N(y + h - r)} V{N(y + r)} A{N(r)} {N(r)} 0 0 1 {N(x + r)} {N(y)} Z";

    public static IReadOnlyList<MascotLayer> Layers(MascotGender gender, MascotMood mood)
    {
        var p = For(gender);
        var female = gender == MascotGender.Female;
        var l = new List<MascotLayer>();
        void Add(string d, string? fill, string? stroke = null, double w = 0, double op = 1) => l.Add(new(d, fill, stroke, w, op));

        if (female)
        {
            Add(Ell(21, 78, 9, 17), p.Hair, Ink, 2.5);
            Add(Ell(99, 78, 9, 17), p.Hair, Ink, 2.5);
        }
        // hoodie and strings
        Add("M32 114 C32 94 44 86 60 86 C76 86 88 94 88 114 Z", p.Hoodie, Ink, 3);
        Add("M54 90 V100 M66 90 V100", null, "#FFFFFF", 2);
        // head
        Add(Ell(60, 54, 31, 28), p.Skin, Ink, 3);
        // hair on top
        Add(female
            ? "M29 54 C27 22 93 22 91 54 C88 46 84 42 80 40 C76 46 70 46 66 40 C62 46 56 46 52 40 C48 46 42 46 38 40 C34 42 31 46 29 54 Z"
            : "M29 54 C26 24 94 24 91 54 C90 44 86 40 82 38 L78 28 L70 37 L62 26 L54 37 L44 28 L40 38 C34 40 30 46 29 54 Z",
            p.Hair, Ink, 3);
        if (female)
        {
            Add(Ell(24, 62, 3.5, 3.5), "#FFD166", Ink, 1.8);
            Add(Ell(96, 62, 3.5, 3.5), "#FFD166", Ink, 1.8);
        }
        // headset
        Add("M26 52 C26 12 94 12 94 52", null, Ink, 10);
        Add("M26 52 C26 12 94 12 94 52", null, p.Headset, 5);
        Add(Box_(20, 45, 11, 21, 5.5), p.Headset, Ink, 2.5);
        Add(Box_(89, 45, 11, 21, 5.5), p.Headset, Ink, 2.5);
        Add("M25 64 Q28 80 45 74", null, Ink, 3);
        Add(Ell(47, 74, 3.5, 3.5), p.Headset, Ink, 2);
        // cheeks
        Add(Ell(44, 62, 5, 3), p.Blush, null, 0, 0.55);
        Add(Ell(76, 62, 5, 3), p.Blush, null, 0, 0.55);
        // face by mood
        string Dot(double x) => Ell(x, 52, 4, 4);
        switch (mood)
        {
            case MascotMood.Watching:
                Add(Dot(48), Ink, Ink, 3); Add(Dot(72), Ink, Ink, 3);
                Add(Ell(49.5, 50.5, 1.4, 1.4), "#FFFFFF"); Add(Ell(73.5, 50.5, 1.4, 1.4), "#FFFFFF");
                Add("M54 64 q6 5 12 0", null, Ink, 2.5);
                if (female) Add("M42 48 l-3 -3 M78 48 l3 -3", null, Ink, 2);
                break;
            case MascotMood.Cheering:
                Add("M43 53 q5 -7 10 0", null, Ink, 3); Add("M67 53 q5 -7 10 0", null, Ink, 3);
                Add("M52 63 q8 12 16 0 z", "#7A1F4B", Ink, 2.5);
                Add("M16 22 l2 5 l5 2 l-5 2 l-2 5 l-2 -5 l-5 -2 l5 -2 z", "#FFD166", Ink, 1.5);
                break;
            case MascotMood.Worried:
                Add(Dot(48), Ink, Ink, 3); Add(Dot(72), Ink, Ink, 3);
                Add(Ell(49.5, 50.5, 1.4, 1.4), "#FFFFFF"); Add(Ell(73.5, 50.5, 1.4, 1.4), "#FFFFFF");
                Add("M41 43 L54 46 M79 43 L66 46", null, Ink, 3);
                Add("M54 67 q6 -5 12 0", null, Ink, 2.5);
                Add("M94 30 q6 9 0 13 q-6 -4 0 -13 z", "#7FD8FF", Ink, 1.5);
                break;
            default:
                Add("M43 52 q5 5 10 0", null, Ink, 3); Add("M67 52 q5 5 10 0", null, Ink, 3);
                Add("M57 66 h6", null, Ink, 2.5);
                Add("M90 22 h8 l-8 9 h8", null, "#5C6BE8", 2.2);
                Add("M100 12 h6 l-6 7 h6", null, "#5C6BE8", 2);
                break;
        }
        // controller and hands
        Add(Box_(40, 92, 40, 19, 9.5), p.Pad, Ink, 2.5);
        Add("M49 96 V105 M44.5 100.5 H53.5", null, "#FFFFFF", 2.5);
        Add(Ell(68, 98, 1.9, 1.9), "#FFD166"); Add(Ell(73, 101.5, 1.9, 1.9), "#FF7BA5");
        Add(Ell(41, 100, 5.5, 5.5), p.Skin, Ink, 2.5);
        Add(Ell(79, 100, 5.5, 5.5), p.Skin, Ink, 2.5);
        return l;
    }

    /// <summary>A standalone SVG, for docs and for checking the art outside the app.</summary>
    public static string ToSvg(MascotGender gender, MascotMood mood, int size = 256)
    {
        var sb = new StringBuilder($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 120 120\" width=\"{size}\" height=\"{size}\">");
        foreach (var layer in Layers(gender, mood))
        {
            sb.Append($"<path d=\"{layer.Data}\" fill=\"{layer.Fill ?? "none"}\"");
            if (layer.Stroke != null) sb.Append($" stroke=\"{layer.Stroke}\" stroke-width=\"{N(layer.Width)}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"");
            if (layer.Opacity < 1) sb.Append($" opacity=\"{N(layer.Opacity)}\"");
            sb.Append("/>");
        }
        return sb.Append("</svg>").ToString();
    }
}
