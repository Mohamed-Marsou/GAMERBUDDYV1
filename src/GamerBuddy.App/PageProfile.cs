using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GamerBuddy.Core;

namespace GamerBuddy.App;

/// <summary>Picture helpers for the profile: the round photo and the cover banner.</summary>
public static class ProfileArt
{
    private static ImageBrush? Load(string path, int width)
    {
        if (path.Length == 0 || !File.Exists(path)) return null;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = width;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        }
        catch (Exception e) when (e is NotSupportedException or IOException or ArgumentException) { App.Log(e); return null; }
    }

    /// <summary>The player's photo, or the buddy when there is none.</summary>
    public static FrameworkElement Avatar(Profile p, double size, MascotMood mood)
    {
        var ring = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), BorderThickness = new Thickness(Math.Max(2, size / 24)), BorderBrush = Theme.Brush(p.Color) };
        ring.ClipToBounds = true;
        if (Load(p.AvatarPath, (int)(size * 2)) is { } brush) ring.Background = brush;
        else
        {
            ring.Res(Border.BackgroundProperty, "Card2");
            ring.Child = new Viewbox { Child = Ui.Mascot(mood, size * 0.9), Margin = new Thickness(size * 0.04) };
        }
        System.Windows.Automation.AutomationProperties.SetName(ring, "Profile picture of " + p.DisplayName);
        return ring;
    }

    /// <summary>The cover banner: the chosen picture, or a soft gradient in the player's colour.</summary>
    public static Border Cover(Profile p, double height)
    {
        var cover = new Border { Height = height, CornerRadius = new CornerRadius(16), ClipToBounds = true };
        if (Load(p.CoverPath, 1800) is { } brush) cover.Background = brush;
        else
        {
            var c = Theme.Color(p.Color);
            cover.Background = new LinearGradientBrush(System.Windows.Media.Color.FromRgb((byte)(c.R / 5), (byte)(c.G / 5), (byte)(c.B / 5 + 30)), c, 20);
        }
        return cover;
    }
}

public sealed partial class MainWindow
{
    private static readonly string[] AccentChoices = ["#4CC9FF", "#A99BFF", "#3DDC97", "#FFB020", "#FF6B81", "#FF7BA5"];

    private string ProfileFolder => Path.Combine(App.DataFolder, "profile");

    private void SaveProfile() { _app.Save(); Build(); }

    private FrameworkElement ProfilePage()
    {
        var p = _app.Settings.Profile;
        var sessions = _app.Store.Sessions();
        var games = _app.Store.Games();
        var stats = PlayStats.From(sessions);

        // ----- cover and photo
        var cover = ProfileArt.Cover(p, 220);
        var coverButtons = Ui.Row(8, Ui.Button(p.CoverPath.Length == 0 ? "Add cover" : "Change cover", () => ChangePicture(true)),
            p.CoverPath.Length == 0 ? null : Ui.Button("Remove cover", () => RemovePicture(true)));
        coverButtons.HorizontalAlignment = HorizontalAlignment.Right;
        coverButtons.VerticalAlignment = VerticalAlignment.Top;
        coverButtons.Margin = new Thickness(0, 16, 16, 0);
        var banner = new Grid { Children = { cover, coverButtons } };

        var avatar = ProfileArt.Avatar(p, 120, _app.Mood);
        avatar.HorizontalAlignment = HorizontalAlignment.Left;
        avatar.Margin = new Thickness(32, -60, 0, 0);
        var photoButtons = Ui.Row(8, Ui.Button(p.AvatarPath.Length == 0 ? "Add photo" : "Change photo", () => ChangePicture(false)),
            p.AvatarPath.Length == 0 ? null : Ui.Button("Use my buddy", () => RemovePicture(false)));
        var full = $"{p.FirstName} {p.LastName}".Trim();
        var since = sessions.Count > 0 ? sessions[^1].StartUtc.ToLocalTime().ToString("MMMM yyyy", CultureInfo.InvariantCulture) : DateTime.Now.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(168) });
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(avatar);
        var who = Ui.Col(2, Ui.Label(p.DisplayName, 32, "Text", true),
            p.DisplayName != full && full.Length > 0 ? Ui.Soft(full) : null,
            p.Bio.Length > 0 ? Ui.Label(p.Bio, 15, "Text").Margin(0, 8, 0, 0) : Ui.Faint("Add a short line about you with Edit profile."),
            Ui.Faint($"Playing with Gamer Buddy since {since}").Margin(0, 4, 0, 0));
        who.Margin = new Thickness(0, 16, 0, 0);
        Grid.SetColumn(who, 1);
        var actions = Ui.Col(8, Ui.Button("Edit profile", EditProfile, true), photoButtons);
        actions.Margin = new Thickness(0, 16, 0, 0);
        Grid.SetColumn(actions, 2);
        head.Children.Add(who);
        head.Children.Add(actions);

        // ----- numbers
        var tiles = Ui.Grid12(
            (Ui.Stat("Hours played", stats.Total.TotalHours.ToString("0.#", CultureInfo.InvariantCulture), "all games"), 3),
            (Ui.Stat("Games", games.Count.ToString(), "in your library"), 3),
            (Ui.Stat("Sessions", stats.Sessions.ToString(), sessions.Count == 0 ? "" : "Average " + Text.Short(stats.Average)), 3),
            (Ui.Stat("Longest streak", stats.Streak + (stats.Streak == 1 ? " day" : " days"), "in a row"), 3));

        // ----- extras (create, read, update, delete)
        var extraRows = Ui.Col(0);
        if (p.Extras.Count == 0) extraRows.Children.Add(Ui.Soft("Nothing yet. Add details like your console, main game or favourite genre.").Margin(0, 0, 0, 8));
        for (var i = 0; i < p.Extras.Count; i++)
        {
            var index = i;
            var extra = p.Extras[i];
            var row = new Grid { MinHeight = 56 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var label = Ui.Label(extra.Label, 13, "Soft", false, true);
            var value = Ui.Label(extra.Value, 15, "Text", false, true);
            Grid.SetColumn(value, 1);
            var edit = Ui.Button("Edit", () => EditExtra(index)).Name("Edit " + extra.Label);
            edit.Margin = new Thickness(0, 0, 8, 0);
            Grid.SetColumn(edit, 2);
            var del = Ui.IconButton("Close", "", () => { p.Extras.RemoveAt(index); _app.Save(); Refresh(); }).Name("Delete " + extra.Label);
            del.Padding = new Thickness(12, 0, 12, 0);
            Grid.SetColumn(del, 3);
            row.Children.Add(label); row.Children.Add(value); row.Children.Add(edit); row.Children.Add(del);
            var wrap = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = row };
            wrap.Res(Border.BorderBrushProperty, "Line");
            extraRows.Children.Add(wrap);
        }
        var extraHead = new Grid();
        extraHead.ColumnDefinitions.Add(new ColumnDefinition());
        extraHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        extraHead.Children.Add(Ui.H2("About me"));
        var add = Ui.IconButton("Plus", "Add detail", () => EditExtra(-1));
        Grid.SetColumn(add, 1);
        extraHead.Children.Add(add);
        var extrasCard = Ui.Card(Ui.Col(12, extraHead, extraRows));

        // ----- badges
        var warn = _app.Settings.Limits.TryGetValue(Part.Gpu, out var gl) ? gl.Warn : 83;
        var late = sessions.Count(s => s.StartUtc.ToLocalTime().Hour is >= 22 or < 5);
        var cool = sessions.Count(s => s.MaxGpu is { } m && m < warn);
        (string Name, string How, bool Got)[] badges =
        [
            ("Night owl", "10 late sessions", late >= 10), ("Cool runner", "10 sessions in the safe zone", cool >= 10),
            ("Collector", "5 games added", games.Count >= 5), ("Marathon", "a 3 hour session", sessions.Any(s => s.Duration.TotalHours >= 3)),
        ];
        var badgeCards = Ui.Grid12([.. badges.Select(b => ((UIElement)BadgeCard(b), 3))]);
        var badgeSection = Ui.Col(16, Ui.H2("Badges"), badgeCards);

        var pc = Ui.Card(Ui.Col(8, Ui.H2("This PC"),
            Ui.Line("Processor", Ui.Label(Sensors.CpuName, 14, "Text", false, true)),
            Ui.Line("Graphics", Ui.Label(_app.Engine.Sensors.GpuName.Length > 0 ? _app.Engine.Sensors.GpuName : "Read while a game runs", 14, "Text", false, true)),
            Ui.Line("System", Ui.Label(Environment.OSVersion.VersionString, 14, "Text", false, true))));

        return Ui.Page(Ui.Col(0, banner, head), tiles, Ui.Grid12((extrasCard, 7), (pc, 5)), badgeSection);
    }

    private FrameworkElement BadgeCard((string Name, string How, bool Got) b)
    {
        var card = Ui.Card(Ui.Row(12, Ui.Mascot(b.Got ? MascotMood.Cheering : MascotMood.Sleeping, 48, App.MascotGender),
            Ui.Col(0, Ui.Label(b.Name, 15, "Text", false, true), Ui.Faint(b.Got ? "Earned" : b.How))), 16);
        card.Opacity = b.Got ? 1 : 0.6;
        card.Name($"{b.Name} badge, {(b.Got ? "earned" : "not yet: " + b.How)}");
        return card;
    }

    private void ChangePicture(bool cover)
    {
        var p = _app.Settings.Profile;
        var picked = PickPicture(cover ? "Pick a cover picture" : "Pick your profile photo", ProfileFolder);
        if (picked.Length == 0) return;
        DeleteFile(cover ? p.CoverPath : p.AvatarPath);
        if (cover) p.CoverPath = picked; else p.AvatarPath = picked;
        SaveProfile();
        Go(ProfilePage, "");
    }

    private void RemovePicture(bool cover)
    {
        var p = _app.Settings.Profile;
        DeleteFile(cover ? p.CoverPath : p.AvatarPath);
        if (cover) p.CoverPath = ""; else p.AvatarPath = "";
        SaveProfile();
        Go(ProfilePage, "");
    }

    private static void DeleteFile(string path)
    {
        try { if (path.Length > 0 && File.Exists(path)) File.Delete(path); }
        catch (IOException e) { App.Log(e); }
    }

    private void EditExtra(int index)
    {
        var p = _app.Settings.Profile;
        var label = new TextBox { Text = index >= 0 ? p.Extras[index].Label : "", MaxLength = 30 }.Name("Label");
        var value = new TextBox { Text = index >= 0 ? p.Extras[index].Value : "", MaxLength = 80 }.Name("Value");
        var error = Ui.Label("", 13, "Red");
        var suggestions = Ui.Chips(new[] { "Platform", "Console", "Main game", "Favourite genre", "Controller", "Setup" }.Select(t => (t, false, (Action)(() => label.Text = t))));
        Modal(Ui.Col(12, Ui.H2(index >= 0 ? "Edit detail" : "Add a detail"), Ui.Soft("A line that shows on your profile."),
            Ui.Faint("Label"), label, suggestions, Ui.Faint("Value"), value, error,
            Ui.Row(8, Ui.Button("Cancel", CloseModal), Ui.Button("Save", () =>
            {
                if (label.Text.Trim().Length == 0 || value.Text.Trim().Length == 0) { error.Text = "Fill in both."; return; }
                var item = new ProfileExtra(label.Text.Trim(), value.Text.Trim());
                if (index >= 0) p.Extras[index] = item; else p.Extras.Add(item);
                _app.Save();
                CloseModal();
                Refresh();
            }, true))), 520);
        (index >= 0 ? value : label).Focus();
    }

    private void EditProfile()
    {
        var p = _app.Settings.Profile;
        var first = new TextBox { Text = p.FirstName, MaxLength = 40 }.Name("First name");
        var last = new TextBox { Text = p.LastName, MaxLength = 40 }.Name("Last name");
        var nick = new TextBox { Text = p.Nickname, MaxLength = 30 }.Name("Nickname, what the buddy calls you");
        var bio = new TextBox { Text = p.Bio, MaxLength = 160, TextWrapping = TextWrapping.Wrap, AcceptsReturn = false, MinHeight = 72, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(12, 8, 12, 8) }.Name("Short bio");
        var birthday = new TextBox { Text = p.Birthday?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "", MaxLength = 10, Width = 160, HorizontalAlignment = HorizontalAlignment.Left }.Name("Birthday, day month year");
        var gender = p.Gender;
        var color = p.Color;
        var error = Ui.Label("", 13, "Red");
        var chooser = new ContentControl { Focusable = false };
        void Redraw()
        {
            var g = MascotArt.GenderFor(gender);
            chooser.Content = Ui.Col(12,
                Ui.Row(16, Ui.Mascot(MascotMood.Cheering, 84, g), Ui.Col(2, Ui.Label(MascotArt.Name(g), 18, "Text", true), Ui.Soft(g == MascotGender.Male ? "The blue boy buddy" : "The pink girl buddy")).Align(HorizontalAlignment.Left)),
                Ui.Chips([("Female", gender == Gender.Female, () => { gender = Gender.Female; Redraw(); }), ("Male", gender == Gender.Male, () => { gender = Gender.Male; Redraw(); }), ("Prefer not to say", gender == Gender.Unspecified, () => { gender = Gender.Unspecified; Redraw(); })]),
                Ui.Chips(AccentChoices.Select(c => (c, color == c, (Action)(() => { color = c; Redraw(); })))));
        }
        Redraw();
        Modal(Ui.Col(12, Ui.H2("Edit profile"),
            Ui.Faint("First name"), first, Ui.Faint("Last name"), last, Ui.Faint("Nickname (what your buddy calls you)"), nick,
            Ui.Faint("About you"), bio, Ui.Faint("Birthday (DD/MM/YYYY, optional)"), birthday,
            Ui.Faint("Buddy and colour. Female gets the pink girl, male gets the blue boy."), chooser, error,
            Ui.Row(8, Ui.Button("Cancel", CloseModal), Ui.Button("Save profile", () =>
            {
                var date = Text.ParseBirthday(birthday.Text);
                if (first.Text.Trim().Length == 0) { error.Text = "Please type your first name."; return; }
                if (birthday.Text.Trim().Length > 0 && date == null) { error.Text = "Birthday looks wrong. Use DD/MM/YYYY."; return; }
                p.FirstName = first.Text.Trim(); p.LastName = last.Text.Trim(); p.Nickname = nick.Text.Trim(); p.Bio = bio.Text.Trim();
                p.Birthday = date; p.Gender = gender; p.Color = color;
                _app.Save();
                _app.UpdateTray();
                CloseModal();
                Build();
                Go(ProfilePage, "");
            }, true))), 560);
        first.Focus();
    }
}
