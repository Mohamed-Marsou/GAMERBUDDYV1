using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GamerBuddy.Core;

namespace GamerBuddy.App;

/// <summary>Draws the buddy to pictures and icons: for the tray, the app icon files and the docs.</summary>
public static class MascotIcons
{
    public static BitmapSource Bitmap(MascotGender gender, MascotMood mood, int px)
    {
        var view = new MascotView { Gender = gender, Mood = mood, Size = px, Animate = false };
        view.Measure(new Size(px, px));
        view.Arrange(new Rect(0, 0, px, px));
        view.UpdateLayout();
        var bmp = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(view);
        bmp.Freeze();
        return bmp;
    }

    public static byte[] Png(BitmapSource source)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(source));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    /// <summary>An .ico file with one PNG picture per size.</summary>
    public static byte[] Ico(MascotGender gender, MascotMood mood, params int[] sizes)
    {
        var images = sizes.Select(s => (Size: s, Data: Png(Bitmap(gender, mood, s)))).ToList();
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)images.Count);
        var offset = 6 + 16 * images.Count;
        foreach (var (size, data) in images)
        {
            w.Write((byte)(size >= 256 ? 0 : size)); w.Write((byte)(size >= 256 ? 0 : size));
            w.Write((byte)0); w.Write((byte)0); w.Write((ushort)1); w.Write((ushort)32);
            w.Write(data.Length); w.Write(offset);
            offset += data.Length;
        }
        foreach (var (_, data) in images) w.Write(data);
        return ms.ToArray();
    }

    public static System.Drawing.Icon TrayIcon(MascotGender gender, MascotMood mood) =>
        new(new MemoryStream(Ico(gender, mood, 32)), 32, 32);

    /// <summary>Writes every picture of the buddy and the icon files. Used to prepare the app icon and for checking the art.</summary>
    public static int Export(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var g in Enum.GetValues<MascotGender>())
            foreach (var m in Enum.GetValues<MascotMood>())
            {
                var name = $"{MascotArt.Name(g).ToLowerInvariant()}-{g.ToString().ToLowerInvariant()}-{m.ToString().ToLowerInvariant()}";
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), Png(Bitmap(g, m, 256)));
                File.WriteAllText(Path.Combine(folder, name + ".svg"), MascotArt.ToSvg(g, m));
            }
        int[] sizes = [16, 24, 32, 48, 64, 128, 256];
        File.WriteAllBytes(Path.Combine(folder, "app.ico"), Ico(MascotGender.Female, MascotMood.Watching, sizes));
        File.WriteAllBytes(Path.Combine(folder, "app-male.ico"), Ico(MascotGender.Male, MascotMood.Watching, sizes));
        return 0;
    }
}
