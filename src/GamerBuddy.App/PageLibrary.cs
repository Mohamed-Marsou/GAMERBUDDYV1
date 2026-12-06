using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using GamerBuddy.Core;
using Microsoft.Win32;

namespace GamerBuddy.App;

public sealed partial class MainWindow
{
    private string _filter = "all";
    private string _query = "";

    private FrameworkElement LibraryPage()
    {
        var games = _app.Store.Games();
        var sessions = _app.Store.Sessions();
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(Ui.Col(4, Ui.Title("Library"), Ui.Soft("Only the games you add are tracked.")));
        var actions = Ui.Row(12, Ui.Button("Import from Steam", ImportSteam), Ui.IconButton("Plus", "Add game", AddGame, true));
        Grid.SetColumn(actions, 1);
        actions.VerticalAlignment = VerticalAlignment.Top;
        header.Children.Add(actions);

        var search = new TextBox { Text = _query, MinWidth = 320, MaxWidth = 420, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = "Search your games" };
        search.Name("Search games");
        _search = search;
        var hint = new TextBlock { Text = "Search your games  ( / )", IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0), Visibility = _query.Length == 0 ? Visibility.Visible : Visibility.Collapsed };
        hint.Res(TextBlock.ForegroundProperty, "Soft");
        var searchBox = new Grid { MinWidth = 320, MaxWidth = 420, HorizontalAlignment = HorizontalAlignment.Left, Children = { search, hint } };
        var host = new ContentControl { Focusable = false };
        void Fill()
        {
            var found = games.Where(g => g.Name.Contains(_query, StringComparison.OrdinalIgnoreCase))
                .Where(g => _filter == "all" || (_filter == "fav" && g.Favorite) || (_filter == "recent" && sessions.Any(s => s.GameId == g.Id))).ToList();
            host.Content = found.Count > 0
                ? Ui.Grid12([.. found.Select(g => ((UIElement)GameCard(g, sessions), 3))])
                : Ui.Card(Ui.Row(24, Ui.Mascot(MascotMood.Sleeping, 96), Ui.Col(8, Ui.H2(games.Count == 0 ? "Nothing here yet" : "No games match"), Ui.Soft(games.Count == 0 ? "Add a game with its .exe file, or import from Steam." : "Try another word or filter."))), 32);
        }
        search.TextChanged += (_, _) => { _query = search.Text; hint.Visibility = _query.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Fill(); };
        Fill();

        var chips = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (id, text) in new[] { ("all", "All games"), ("fav", "Favourites"), ("recent", "Recently played") })
        {
            var chip = Ui.Chip(text, _filter == id, () => { _filter = id; Refresh(); });
            chip.Margin = new Thickness(chips.Children.Count == 0 ? 0 : 8, 0, 0, 0);
            chips.Children.Add(chip);
        }
        var bar = new Grid();
        bar.ColumnDefinitions.Add(new ColumnDefinition());
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.Children.Add(searchBox);
        Grid.SetColumn(chips, 1);
        bar.Children.Add(chips);

        var steam = Ui.Card(Ui.Row(24, Ui.Col(4, Ui.H2("Add your whole Steam library at once"), Ui.Soft("Gamer Buddy finds installed games from Steam's own files. Nothing leaves this PC.")).Align(HorizontalAlignment.Left), Ui.Button("Import from Steam", ImportSteam, true)));
        return Ui.Page(header, bar, host, games.Count > 0 ? steam : null);
    }

    private static Grid ButtonPair(Button a, Button b)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(b, 2);
        g.Children.Add(a);
        g.Children.Add(b);
        return g;
    }

    private FrameworkElement GameCard(Game g, List<Session> sessions)
    {
        var mine = sessions.Where(s => s.GameId == g.Id).ToList();
        var cover = Ui.Cover(g, 150, false);
        cover.CornerRadius = new CornerRadius(16, 16, 0, 0);
        var open = new Button { Content = cover, Padding = new Thickness(0) };
        open.Res(StyleProperty, "Row");
        open.Padding = new Thickness(0);
        open.Name("Open " + g.Name);
        open.Click += (_, _) => Go(() => GamePage(g), "Library");
        var info = Ui.Col(12,
            Ui.Col(0, Ui.Label((g.Favorite ? "♥ " : "") + g.Name, 17, "Text", true), Ui.Faint($"{(g.Genre.Length > 0 ? g.Genre + " · " : "")}{(mine.Count == 0 ? "Not played yet" : Text.Short(PlayStats.From(mine).Total))}")),
            ButtonPair(Ui.IconButton("Play", "Play", () => _app.Launch(g), true), Ui.Button("Open page", () => Go(() => GamePage(g), "Library"))));
        info.Margin = new Thickness(20, 16, 20, 20);
        var card = Ui.Card(Ui.Col(0, open, info), 0);
        card.ClipToBounds = true;
        return card;
    }

    // ---------- add a game ----------
    private async void AddGame()
    {
        var dialog = new OpenFileDialog { Filter = "Game or app (*.exe)|*.exe", Title = "Pick the game's .exe file" };
        if (dialog.ShowDialog(this) != true) return;
        var path = dialog.FileName;
        if (_app.Store.FindByExe(path) is { } known) { Go(() => GamePage(known), "Library"); return; }

        var cancel = new CancellationTokenSource();
        var names = Catalog.Candidates(path);
        Modal(Ui.Col(16, Ui.H2("Looking for game details"), Ui.Soft("Trying: " + string.Join(", then ", names)),
            new ProgressBar { IsIndeterminate = true, Height = 6 }, Ui.Button("Skip", () => { cancel.Cancel(); }).Align()));
        var game = new Game { ExePath = path, Name = names.LastOrDefault() ?? Path.GetFileNameWithoutExtension(path) };
        try
        {
            var catalog = _app.Catalog;
            if (await catalog.FindAsync(path, cancel.Token) is { } info) await Fill(game, info, catalog, cancel.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { App.Log(e); }
        Confirm(game, 0);
    }

    private async Task Fill(Game game, GameInfo info, Catalog catalog, CancellationToken ct)
    {
        game.Name = info.Name;
        game.Genre = info.Genre;
        game.Developer = info.Developer;
        game.Released = info.Released;
        game.Description = info.Description;
        game.Source = info.Source;
        game.Cover = await catalog.DownloadCoverAsync(info.CoverUrl, _app.Store.CoverFolder, ct);
    }

    private string PickPicture(string title, string folder)
    {
        var dialog = new OpenFileDialog { Filter = "Picture (*.jpg;*.jpeg;*.png;*.webp;*.bmp)|*.jpg;*.jpeg;*.png;*.webp;*.bmp", Title = title };
        if (dialog.ShowDialog(this) != true || new FileInfo(dialog.FileName).Length > 20_000_000) return "";
        Directory.CreateDirectory(folder);
        var copy = Path.Combine(folder, Guid.NewGuid().ToString("N") + Path.GetExtension(dialog.FileName).ToLowerInvariant());
        File.Copy(dialog.FileName, copy);
        return copy;
    }

    private string PickCover() => PickPicture("Pick a cover picture", _app.Store.CoverFolder);

    private void Confirm(Game game, double hoursBefore)
    {
        var name = new TextBox { Text = game.Name, MaxLength = 100 }.Name("Game name");
        var hours = new TextBox { Text = hoursBefore > 0 ? hoursBefore.ToString("0.#", CultureInfo.InvariantCulture) : "", MaxLength = 6, Width = 120, HorizontalAlignment = HorizontalAlignment.Left }.Name("Hours already played");
        var process = new TextBox { Text = game.ProcessName, MaxLength = 80 }.Name("Real game process name");
        var found = game.Source.Length > 0;
        void Keep() { game.Name = name.Text.Trim().Length > 0 ? name.Text.Trim() : game.Name; game.ProcessName = process.Text.Trim().Replace(".exe", "", StringComparison.OrdinalIgnoreCase); double.TryParse(hours.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out hoursBefore); }
        Modal(Ui.Col(12,
            Ui.H2(found ? "Is this the game?" : "No details found"),
            Ui.Cover(game, 180),
            Ui.Soft(found ? $"Found on {game.Source}. {game.Genre}" : "A generic page will be used. You can add a cover, or just add it."),
            Ui.Faint("Name"), name,
            Ui.Faint("Hours you already played (optional)"), hours,
            Ui.Faint("Started by a launcher? Type the real game's process name (optional)"), process,
            Ui.Faint(game.ExePath),
            Ui.Row(8,
                Ui.Button("Search this name", async () =>
                {
                    Keep();
                    var catalog = _app.Catalog;
                    var info = await catalog.SearchAsync(game.Name);
                    if (info != null) await Fill(game, info, catalog, CancellationToken.None);
                    Confirm(game, hoursBefore);
                }),
                Ui.Button("Add a cover", () => { var c = PickCover(); if (c.Length > 0) { Keep(); game.Cover = c; Confirm(game, hoursBefore); } })),
            Ui.Row(8, Ui.Button("Cancel", CloseModal), Ui.Button("Add to library", () =>
            {
                Keep();
                _app.Store.Save(game);
                if (hoursBefore > 0) _app.Store.AddManualSession(game.Id, DateTime.UtcNow.AddDays(-1).AddHours(-hoursBefore), TimeSpan.FromHours(hoursBefore));
                CloseModal();
                Go(() => GamePage(game), "Library");
            }, true))));
    }

    // ---------- steam ----------
    private static string? SteamRoot()
    {
        var reg = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        foreach (var c in new[] { reg?.Replace('/', '\\'), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam") })
            if (!string.IsNullOrEmpty(c) && Directory.Exists(c)) return c;
        return null;
    }

    private async void ImportSteam()
    {
        var root = SteamRoot();
        if (root == null) { Notice("Steam was not found", "Gamer Buddy could not find Steam on this PC. You can still add games by picking their .exe file."); return; }
        Modal(Ui.Col(16, Ui.H2("Looking at your Steam library"), new ProgressBar { IsIndeterminate = true, Height = 6 }));
        var found = await Task.Run(() => Steam.Scan(root));
        var known = _app.Store.Games().Select(g => g.ExePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var fresh = found.Where(f => !known.Contains(f.Exe)).OrderBy(f => f.Game.Name).ToList();
        if (fresh.Count == 0) { Notice("Nothing new to add", found.Count == 0 ? "No installed Steam games were found." : "All your installed Steam games are already in the library."); return; }
        var chosen = fresh.ToDictionary(f => f.Exe, _ => true);
        var rows = Ui.Col(0, fresh.Select(f => (UIElement)Ui.Line(f.Game.Name, Ui.Switch(true, on => chosen[f.Exe] = on, "Add " + f.Game.Name), Path.GetFileName(f.Exe))).ToArray());
        Modal(Ui.Col(16,
            Ui.H2($"Found {fresh.Count} games"), Ui.Soft("Pick the ones to add. If a game starts through a launcher, you can fix it later on its page."),
            rows,
            Ui.Row(8, Ui.Button("Cancel", CloseModal), Ui.Button("Add games", async () =>
            {
                var picked = fresh.Where(f => chosen[f.Exe]).ToList();
                var added = new List<(Game, string)>();
                foreach (var (game, exe) in picked)
                {
                    var g = new Game { Name = game.Name, ExePath = exe, Source = "Steam" };
                    _app.Store.Save(g);
                    added.Add((g, game.AppId));
                }
                CloseModal();
                GoNamed("Library");
                var catalog = _app.Catalog;
                foreach (var (g, appId) in added)
                {
                    g.Cover = await catalog.DownloadCoverAsync($"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/header.jpg", _app.Store.CoverFolder);
                    if (g.Cover.Length > 0) _app.Store.Save(g);
                }
                if (_pageName == "Library") Refresh();
            }, true))), 640);
    }

    // ---------- edit and remove ----------
    private void EditGame(Game game)
    {
        var name = new TextBox { Text = game.Name, MaxLength = 100 }.Name("Game name");
        var exe = new TextBox { Text = game.ExePath, MaxLength = 400 }.Name("Game file path");
        var process = new TextBox { Text = game.ProcessName, MaxLength = 80 }.Name("Real game process name");
        var error = Ui.Label("", 13, "Red");
        void Pick()
        {
            var d = new OpenFileDialog { Filter = "Game or app (*.exe)|*.exe", Title = "Pick the game's .exe file" };
            if (d.ShowDialog(this) == true) exe.Text = d.FileName;
        }
        Modal(Ui.Col(12,
            Ui.H2("Edit game"),
            Ui.Faint("Name"), name,
            Ui.Faint("Game file"), exe, Ui.Button("Browse…", Pick).Align(),
            Ui.Faint("Started by a launcher? Real game process name (optional)"), process,
            Ui.Row(8, Ui.Button("Change cover", () => { var c = PickCover(); if (c.Length > 0) { game.Cover = c; _app.Store.Save(game); EditGame(game); } }),
                Ui.Button("Use generic cover", () => { game.Cover = ""; _app.Store.Save(game); EditGame(game); })),
            error,
            Ui.Row(8, Ui.Button("Cancel", CloseModal), Ui.Button("Save", () =>
            {
                if (name.Text.Trim().Length == 0 || exe.Text.Trim().Length == 0) { error.Text = "Name and file are needed."; return; }
                var other = _app.Store.FindByExe(exe.Text.Trim());
                if (other != null && other.Id != game.Id) { error.Text = "Another game already uses this file."; return; }
                game.Name = name.Text.Trim();
                game.ExePath = exe.Text.Trim();
                game.ProcessName = process.Text.Trim().Replace(".exe", "", StringComparison.OrdinalIgnoreCase);
                _app.Store.Save(game);
                CloseModal();
                Go(() => GamePage(game), "Library");
            }, true))));
    }

    private void RemoveGame(Game game) =>
        Ask("Remove " + game.Name + "?", "Its history and graphs are deleted from Gamer Buddy. The game itself stays on your PC. This cannot be undone.", "Remove", () =>
        {
            _app.Store.DeleteGame(game.Id);
            _app.Settings.Games.Remove(game.Id);
            _app.Save();
            GoNamed("Library");
        });
}
