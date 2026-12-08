using System.Diagnostics;
using System.Text.Json;
using GamerBuddy.Core;
using Microsoft.Win32;

namespace GamerBuddy.App;

/// <summary>
/// Everything a screen can ask for. The screens never send a program or a file path to run:
/// games are named by their id, and files come from Windows dialogs.
/// </summary>
public sealed partial class MainWindow
{
    private static string Str(JsonElement a, string name) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
    private static double Num(JsonElement a, string name, double fallback = 0) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : fallback;
    private static long Id(JsonElement a, string name = "id") => (long)Num(a, name);
    private static bool Flag(JsonElement a, string name) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
    private static List<string> Strings(JsonElement a, string name) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
        ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList() : [];
    private static string Cut(string s, int max) => s.Trim() is var t && t.Length > max ? t[..max] : s.Trim();

    private static readonly object Done = new { ok = true };
    private static object Fail(string message) => new { ok = false, message };

    private Game? Game(long id) => _app.Store.Games().FirstOrDefault(g => g.Id == id);

    private async Task<object?> Handle(string cmd, JsonElement a)
    {
        var s = _app.Settings;
        switch (cmd)
        {
            case "shell": return _views.Shell();
            case "view":
                return Str(a, "page") switch
                {
                    "home" => _views.Home(),
                    "library" => _views.Library(),
                    "game" => _views.GamePage(Id(a)),
                    "session" => _views.SessionPage(Id(a)),
                    "health" => _views.HealthPage((int)Num(a, "weeks", 12)),
                    "recap" => _views.Recap(Str(a, "month")),
                    "keys" => _views.Keys(),
                    "settings" => _views.SettingsPage(),
                    "profile" => _views.Profile(),
                    _ => null,
                };

            // ----- games -----
            case "play":
                if (Game(Id(a)) is not { } toPlay) return Fail("That game is not in your library.");
                if (_app.Resume(toPlay)) return new { ok = true, name = toPlay.Name, running = true };
                return _app.Launch(toPlay) is { } why ? Fail(why) : new { ok = true, name = toPlay.Name, running = false };
            case "favorite":
                if (Game(Id(a)) is { } fav) { fav.Favorite = Flag(a, "on"); _app.Store.Save(fav); }
                return Done;
            case "pickGame":
            {
                var dialog = new OpenFileDialog { Filter = "Game or shortcut (*.exe;*.lnk;*.url)|*.exe;*.lnk;*.url", Title = "Pick the game", Multiselect = true, DereferenceLinks = false };
                return dialog.ShowDialog(this) == true ? await AddFiles(dialog.FileNames) : null;
            }
            case "pickFolder": return await PickFolder();
            case "addFromFolder":
            {
                // The screen answers with a number only; the files stay on this side.
                var index = (int)Num(a, "index", -1);
                if (_folder is not { } waiting || index < 0 || index >= waiting.Files.Count) return null;
                _folder = null;
                return await AddFiles([waiting.Files[index]], waiting.Name);
            }
            case "browseFolder":
                return _folder is { } open ? await BrowseIn(open.Path, open.Name) : null;
            case "undoAdd":
                foreach (var added in a.GetProperty("ids").EnumerateArray()) _app.RemoveGame(added.GetInt64());
                return Done;
            case "scan":
            {
                var found = await _app.ScanAsync();
                // Folder guesses are only offered, never added by themselves.
                var added = _app.New(found).Where(f => f.Source != "Other").Select(_app.AddFound).ToList();
                return new { added = added.Select(g => new { id = g.Id, name = g.Name }), found = found.Count };
            }
            case "scanPreview":
            {
                var found = await _app.ScanAsync();
                return new
                {
                    games = _app.New(found, includeDismissed: true).Select(f => new { key = f.Exe, name = f.Name, source = f.Source, hours = f.Hours is { } h ? (double?)Math.Round(h, 1) : null }),
                    total = found.Count,
                };
            }
            case "addFound":
            {
                var wanted = Strings(a, "keys").ToHashSet(StringComparer.OrdinalIgnoreCase);
                var found = await _app.ScanAsync();
                var list = _app.New(found, includeDismissed: true).Where(f => wanted.Contains(f.Exe)).Select(_app.AddFound).ToList();
                return new { added = list.Count };
            }
            case "rename":
                if (Game(Id(a)) is { } renamed && Cut(Str(a, "name"), 100) is { Length: > 0 } newName)
                {
                    var changed = !newName.Equals(renamed.Name, StringComparison.Ordinal);
                    renamed.Name = newName;
                    renamed.ProcessName = Cut(Str(a, "process"), 80).Replace(".exe", "", StringComparison.OrdinalIgnoreCase);
                    // A new name means a new store lookup.
                    if (changed) renamed.Details = null;
                    _app.Store.Save(renamed);
                    if (changed) await _app.EnrichAsync(renamed.Id, force: true);
                }
                return Done;
            case "changeExe":
            {
                if (Game(Id(a)) is not { } moved) return Done;
                var dialog = new OpenFileDialog { Filter = "Game (*.exe)|*.exe", Title = "Pick the game's .exe file" };
                if (dialog.ShowDialog(this) != true) return Done;
                if (_app.Store.FindByExe(dialog.FileName) is { } other && other.Id != moved.Id) return Fail($"{other.Name} already uses that file.");
                moved.ExePath = dialog.FileName;
                _app.Store.Save(moved);
                return Done;
            }
            case "removeGame":
                _app.RemoveGame(Id(a));
                return Done;
            case "banner":
            {
                if (Game(Id(a)) is not { } g) return Done;
                var action = Str(a, "action");
                if (action is "upload" or "replace")
                {
                    var picked = PickPicture("Pick a banner picture (wide pictures work best)", _app.Store.CoverFolder);
                    if (picked.Length == 0) return Fail("");
                    DeleteOwned(g.Banner);
                    g.Banner = picked;
                }
                else
                {
                    DeleteOwned(g.Banner);
                    g.Banner = action == "default" ? "gb:default" : "";
                    if (action == "official") await _app.EnrichAsync(g.Id, force: g.Details?.Hero.Length is not > 0);
                    if (action == "official" && Game(g.Id) is { } fresh) g = fresh;
                    g.Banner = action == "default" ? "gb:default" : "";
                }
                _app.Store.Save(g);
                return Done;
            }
            case "closeApp":
            {
                var name = Str(a, "process");
                if (!Views.IsClosable(name)) return Fail("I only close the apps I list.");
                var asked = 0;
                // Asks the app to close, like clicking its X. Nothing is forced.
                foreach (var p in Process.GetProcessesByName(name))
                    using (p)
                        if (p.MainWindowHandle != IntPtr.Zero && p.CloseMainWindow()) asked++;
                return asked > 0 ? Done : Fail("It has no open window to close. You can close it from its tray icon.");
            }
            case "timer":
            {
                var gameId = Id(a);
                var timer = _app.Engine.Timer;
                var profile = s.EditProfile(gameId);
                var mine = _app.Engine.TimerGameId == gameId;
                switch (Str(a, "action"))
                {
                    case "set":
                        profile.TimerMinutes = (int)Math.Clamp(Num(a, "minutes", 60), 1, 1440);
                        timer.Set(profile.TimerMinutes);
                        break;
                    case "toggle":
                        if (!mine) timer.Set(profile.TimerMinutes);
                        timer.Toggle();
                        break;
                    case "reset": timer.Reset(); break;
                }
                _app.Engine.TimerGameId = gameId;
                _app.Save();
                return Done;
            }
            case "overlay":
            {
                var look = new OverlaySettings
                {
                    Layout = Str(a, "layout"), PosX = Num(a, "x"), PosY = Num(a, "y"), Items = Strings(a, "items"), Font = Str(a, "font"), Color = Str(a, "color"),
                    Size = Num(a, "size", 16), Back = Num(a, "back"), RedWhenHot = Flag(a, "red"), AutoShow = true,
                }.Clean();
                var profile = s.EditProfile(Id(a));
                profile.Overlay = look;
                profile.ShowOverlay = Flag(a, "show");
                _app.Save();
                return Done;
            }
            case "overlayDefault":
                s.EditProfile(Id(a)).Overlay = null;
                _app.Save();
                return Done;
            case "pastHours":
                s.EditProfile(Id(a)).PastHours = Math.Clamp(Math.Round(Num(a, "hours"), 1), 0, 50000);
                _app.Save();
                return Done;
            case "deleteSession":
                if (Id(a) != _app.Engine.SessionId) _app.Store.DeleteSession(Id(a));
                return Done;

            // ----- home and health -----
            case "budget":
                s.DailyBudgetMinutes = (int)Math.Clamp(Num(a, "minutes"), 0, 1440);
                s.BudgetNudgedOn = "";
                _app.Save();
                return Done;
            case "snooze":
                s.AdviceSnoozedUntilUtc = DateTime.UtcNow.AddDays(7);
                _app.Save();
                return Done;
            case "logEvent":
                if (Cut(Str(a, "title"), 60) is { Length: > 0 } what) _app.Store.AddEvent(DateTime.UtcNow, what, "Maintenance", null);
                return Done;
            case "deleteEvent":
                _app.Store.DeleteEvent(Id(a));
                return Done;
            case "step":
            {
                var step = Str(a, "step");
                var title = step switch { "dust" => "Cleaned dust", "fans" => "Checked fans", "paste" => "New thermal paste", _ => "" };
                if (title.Length == 0) return Done;
                if (Flag(a, "done"))
                {
                    s.DoneSteps[step] = DateTime.UtcNow;
                    _app.Store.AddEvent(DateTime.UtcNow, title, "Maintenance", null);
                }
                else
                {
                    s.DoneSteps.Remove(step);
                    var today = _app.Store.Events().FirstOrDefault(x => x.Title == title && x.AtUtc.ToLocalTime().Date == DateTime.Today);
                    if (today != null) _app.Store.DeleteEvent(today.Id);
                }
                _app.Save();
                return Done;
            }
            case "alert":
                _app.Store.SetAlertState(Id(a), Str(a, "state") == "solved" ? AlertState.Solved : AlertState.Ignored);
                _app.UpdateTray();
                return Done;
            case "dismissFinding":
                _app.Store.CloseFinding(Id(a));
                return Done;
            case "ignoreProgram":
                if (Str(a, "process") is { Length: > 0 } program && !s.IgnoredPrograms.Contains(program)) { s.IgnoredPrograms.Add(program); _app.Save(); }
                _app.Store.CloseFinding(Id(a));
                return Done;
            case "report":
                return SaveText("gamer-buddy-health-report.txt", _views.HealthReport());
            case "saveCard":
            {
                var data = Str(a, "png");
                const string head = "data:image/png;base64,";
                if (!data.StartsWith(head, StringComparison.Ordinal) || data.Length > 8_000_000) return Fail("The picture could not be made.");
                var dialog = new SaveFileDialog { FileName = "gamer-buddy-recap.png", Filter = "Picture|*.png" };
                if (dialog.ShowDialog(this) != true) return Fail("");
                await File.WriteAllBytesAsync(dialog.FileName, Convert.FromBase64String(data[head.Length..]));
                return Done;
            }

            // ----- shortcuts -----
            case "capture":
                _app.SetCapturing(Flag(a, "on"));
                return Done;
            case "shortcut":
                if (Shortcuts.All.Any(d => d.Id == Str(a, "key"))) { Shortcuts.SetOn(s, Str(a, "key"), Flag(a, "on")); _app.Save(); _app.ApplyHotkeys(); }
                return Done;
            case "shortcutKeys":
            {
                var def = Shortcuts.All.FirstOrDefault(d => d.Id == Str(a, "key"));
                var keys = Str(a, "keys");
                if (def == null) return Done;
                if (keys.Length > 0)
                {
                    if (Shortcuts.Parse(keys) == null) return Fail("That key cannot be a shortcut. Use a letter, a number or F1 to F12.");
                    if (def.Scope == ShortcutScope.Global && !Shortcuts.ValidGlobal(keys)) return Fail("Add Ctrl, Alt or Shift, so it cannot swallow normal typing in a game.");
                    if (Shortcuts.Conflict(s, def.Id, keys) is { } taken) return Fail($"\"{taken}\" already uses those keys.");
                }
                Shortcuts.SetKeys(s, def.Id, keys.Length > 0 ? keys : null);
                _app.Save();
                _app.SetCapturing(false);
                return _app.HotkeyFailed.Contains(def.Id) ? Fail("Another program already owns those keys.") : Done;
            }

            // ----- settings -----
            case "toggle":
            {
                var on = Flag(a, "on");
                switch (Str(a, "key"))
                {
                    case "background": s.RunInBackground = on; break;
                    case "startWithWindows": s.StartWithWindows = on; if (Environment.GetEnvironmentVariable("GAMERBUDDY_DATA") is not { Length: > 0 }) App.SetAutostart(on); break;
                    case "idleWatch": s.IdleWatch = on; break;
                    case "autoAdd": s.AutoAddGames = on; break;
                    case "eco": s.EcoMode = on; break;
                    case "motion": s.ReduceMotion = !on; break;
                    case "alertSound": s.AlertSound = on; break;
                    case "updates": s.CheckUpdates = on; break;
                    default: return Done;
                }
                _app.Save();
                return Done;
            }
            case "theme":
                s.Theme = Str(a, "mode") switch { "light" => AppTheme.Light, "system" => AppTheme.System, _ => AppTheme.Dark };
                _app.Save();
                TitleBar();
                return Done;
            case "limit":
                if (Enum.TryParse<Part>(Str(a, "part"), out var part) && s.Limits.TryGetValue(part, out var limit))
                {
                    var warn = Math.Clamp(Num(a, "value", limit.Warn), 30, 110);
                    limit.Critical = Math.Clamp(warn + Math.Max(3, limit.Critical - limit.Warn), warn, 115);
                    limit.Warn = warn;
                    _app.Save();
                }
                return Done;
            case "limitsAuto":
                s.Limits = SafeLimits.For(Sensors.CpuName, _app.Engine.Sensors.GpuName.Length > 0 ? _app.Engine.Sensors.GpuName : "NVIDIA");
                _app.Save();
                return Done;
            case "reminder":
                if (s.Reminders.FirstOrDefault(r => r.Name == Str(a, "name")) is { } reminder) { reminder.On = Flag(a, "on"); _app.Save(); }
                return Done;
            case "previewReminder":
                _app.PreviewReminder();
                return Done;
            case "clearIgnored":
                s.IgnoredPrograms.Clear();
                _app.Save();
                return Done;
            case "allowFps": return await AllowFps();
            case "getDriver":
                App.Open("https://pawnio.eu/");
                return Done;
            case "restartElevated":
                RestartElevated();
                return Done;
            case "backup":
            {
                var dialog = new SaveFileDialog { FileName = $"gamer-buddy-backup-{DateTime.Now:yyyy-MM-dd}.zip", Filter = "Backup|*.zip" };
                if (dialog.ShowDialog(this) != true) return Fail("");
                try { Backup.Create(_app.Store, dialog.FileName); return Done; }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Log(e); return Fail("Windows would not let me write there. Try another folder."); }
            }
            case "restore":
            {
                var dialog = new OpenFileDialog { Filter = "Backup|*.zip", Title = "Pick a Gamer Buddy backup" };
                if (dialog.ShowDialog(this) != true) return Fail("");
                if (!Backup.IsBackup(dialog.FileName)) return Fail("That file is not a Gamer Buddy backup.");
                Backup.Stage(App.DataFolder, dialog.FileName);
                _ = Dispatcher.BeginInvoke(_app.Restart);
                return Done;
            }
            case "checkUpdate":
                return new { ok = true, message = await _app.CheckForUpdateAsync() };
            case "openFolder":
                App.Open(App.DataFolder);
                return Done;
            case "deleteHistory":
                _app.Engine.Forget();
                _app.Store.DeleteHistory();
                _app.UpdateTray();
                return Done;

            // ----- profile and first run -----
            case "profile":
            {
                var name = Cut(Str(a, "name"), 40);
                if (name.Length == 0) return Fail("Please type your name.");
                var p = s.Profile;
                if (p.FirstName.Length == 0) p.FirstName = name;
                else if (name != p.DisplayName) p.Nickname = name;
                p.Bio = Cut(Str(a, "bio"), 160);
                if (Str(a, "gender") is "Male" or "Female") p.Gender = Str(a, "gender") == "Male" ? Gender.Male : Gender.Female;
                _app.Save();
                _app.UpdateTray();
                Icon = MascotIcons.Bitmap(App.MascotGender, MascotMood.Watching, 64);
                return Done;
            }
            case "welcome":
            {
                var name = Cut(Str(a, "name"), 40);
                if (name.Length == 0) return Fail("Please type your name.");
                if (name != s.Profile.DisplayName) (s.Profile.FirstName, s.Profile.Nickname) = (name, "");
                s.Profile.Gender = Str(a, "gender") == "Female" ? Gender.Female : Gender.Male;
                _app.Save();
                _app.UpdateTray();
                Icon = MascotIcons.Bitmap(App.MascotGender, MascotMood.Watching, 64);
                return Done;
            }
            case "picture":
            {
                var cover = Str(a, "kind") == "cover";
                var p = s.Profile;
                var picked = Flag(a, "remove") ? "" : PickPicture(cover ? "Pick a cover picture" : "Pick your photo", App.ProfileFolder);
                if (!Flag(a, "remove") && picked.Length == 0) return Fail("");
                DeleteOwned(cover ? p.CoverPath : p.AvatarPath);
                if (cover) p.CoverPath = picked; else p.AvatarPath = picked;
                _app.Save();
                return Done;
            }
            case "extra":
            {
                var extras = s.Profile.Extras;
                var index = (int)Num(a, "index", -1);
                if (Flag(a, "remove")) { if (index >= 0 && index < extras.Count) extras.RemoveAt(index); }
                else
                {
                    var label = Cut(Str(a, "label"), 30);
                    var value = Cut(Str(a, "value"), 80);
                    if (label.Length == 0 || value.Length == 0) return Fail("Fill in both.");
                    if (index >= 0 && index < extras.Count) extras[index] = new(label, value); else extras.Add(new(label, value));
                }
                _app.Save();
                return Done;
            }
            default: return Fail("Unknown request.");
        }
    }

    // ---------- helpers ----------
    private (string Path, string Name, List<string> Files)? _folder;

    /// <summary>The player picks a game's folder; the likely game files in it are offered, best first.</summary>
    private async Task<object?> PickFolder()
    {
        var folder = DevPick;
        if (folder == null)
        {
            var dialog = new OpenFolderDialog { Title = "Pick the game's folder" };
            if (dialog.ShowDialog(this) != true) return null;
            folder = dialog.FolderName;
        }
        var name = Launchers.NameFromFolder(folder);
        var found = await Task.Run(() => ExePicker.Rank(name, ExePicker.Read(folder)));
        // Nothing to offer: let the player point at the file.
        if (found.Count == 0) return await BrowseIn(folder, name);
        _folder = (folder, name, found.Select(f => f.Path).ToList());
        return new { choose = new { name, folder, files = found.Select(f => new { file = Path.GetFileName(f.Path), size = Math.Max(1, (long)Math.Round(f.Size / 1048576.0)) }) } };
    }

    /// <summary>A folder given by an automated check, in place of the Windows dialog.</summary>
    private static string? DevPick => Environment.GetEnvironmentVariable("GAMERBUDDY_DEV") == "1" && !FpsMeter.Elevated
        ? Environment.GetEnvironmentVariable("GAMERBUDDY_PICK") : null;

    private async Task<object?> BrowseIn(string folder, string name)
    {
        var dialog = new OpenFileDialog { Filter = "Game (*.exe)|*.exe", Title = "Pick the game's .exe file", InitialDirectory = folder };
        if (dialog.ShowDialog(this) != true) return null;
        _folder = null;
        // The folder's name only fits a file from that folder.
        var inside = dialog.FileName.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        return await AddFiles([dialog.FileName], inside ? name : null);
    }

    private async Task<object> AddFiles(IEnumerable<string> paths, string? name = null)
    {
        var added = new List<object>();
        var messages = new List<string>();
        long open = 0;
        foreach (var path in paths.Take(12))
        {
            var (game, isNew, message) = await _app.AddFileAsync(path, name);
            if (isNew && game != null) added.Add(new { id = game.Id, name = game.Name });
            else messages.Add(message);
            if (game != null) open = game.Id;
        }
        return new { added, messages, open };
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

    /// <summary>Deletes a picture only when it is a copy inside the app's own folder.</summary>
    private static void DeleteOwned(string path)
    {
        try
        {
            if (path.Length > 0 && Path.GetFullPath(path).StartsWith(App.DataFolder + "\\", StringComparison.OrdinalIgnoreCase) && File.Exists(path)) File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { App.Log(e); }
    }

    private object SaveText(string name, string text)
    {
        var dialog = new SaveFileDialog { FileName = name, Filter = "Text|*.txt" };
        if (dialog.ShowDialog(this) != true) return Fail("");
        File.WriteAllText(dialog.FileName, text);
        return Done;
    }

    private static string PowerShellPath => Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");

    /// <summary>
    /// Adds this Windows user to "Performance Log Users", so frames can be counted without running the app as
    /// administrator. Windows asks the player first, and it takes effect after signing out once.
    /// </summary>
    private async Task<object> AllowFps()
    {
        var user = System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value;
        var script = $"try {{ Add-LocalGroupMember -SID 'S-1-5-32-559' -Member '{user}' -ErrorAction Stop; exit 0 }} catch {{ if ($_.FullyQualifiedErrorId -like 'MemberExists*') {{ exit 0 }}; exit 1 }}";
        var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
        try
        {
            using var p = Process.Start(new ProcessStartInfo(PowerShellPath, "-NoProfile -WindowStyle Hidden -EncodedCommand " + encoded) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
            if (p == null) return Fail("Windows did not run the change.");
            await p.WaitForExitAsync();
            if (p.ExitCode != 0) return Fail("Windows refused the change.");
            _app.Store.Put("fps-allowed", "yes");
            return Done;
        }
        catch (System.ComponentModel.Win32Exception e) { App.Log(e); return Fail("You said no to the Windows question, so nothing changed."); }
    }

    private void RestartElevated()
    {
        try
        {
            // The helper waits for this copy to close, then starts the elevated one.
            var exe = Environment.ProcessPath!.Replace("'", "''");
            var command = $"Wait-Process -Id {Environment.ProcessId} -ErrorAction SilentlyContinue; Start-Process -FilePath '{exe}'";
            Process.Start(new ProcessStartInfo(PowerShellPath, $"-NoProfile -WindowStyle Hidden -Command \"{command}\"") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
            _ = Dispatcher.BeginInvoke(_app.Quit);
        }
        catch (System.ComponentModel.Win32Exception e) { App.Log(e); } // the player said no to the Windows prompt
    }
}
