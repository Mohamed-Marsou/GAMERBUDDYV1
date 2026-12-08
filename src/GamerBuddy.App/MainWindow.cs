using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using GamerBuddy.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace GamerBuddy.App;

/// <summary>
/// The window. The screens are the approved design, drawn by WebView2 from files shipped with the app.
/// They only talk to this program: no page from the internet is ever loaded.
/// Closing the window frees all of it, so nothing but the small watcher stays while you play.
/// </summary>
public sealed partial class MainWindow : Window
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly App _app;
    private readonly WebView2 _web = new() { DefaultBackgroundColor = System.Drawing.Color.FromArgb(7, 8, 12) };
    private readonly Views _views;
    private readonly string? _route;
    private bool _ready, _closed;

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public MainWindow(App app, string? route)
    {
        _app = app;
        _route = route;
        _views = new Views(app);
        Title = "Gamer Buddy";
        Width = Math.Min(1440, SystemParameters.WorkArea.Width);
        Height = Math.Min(920, SystemParameters.WorkArea.Height);
        MinWidth = 1040;
        MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(7, 8, 12));
        Icon = MascotIcons.Bitmap(App.MascotGender, MascotMood.Watching, 64);
        Content = _web;
        // For automated checks: the window renders off screen and never takes focus.
        if (Environment.GetEnvironmentVariable("GAMERBUDDY_DEV") == "1" && Environment.GetEnvironmentVariable("GAMERBUDDY_OFFSCREEN") == "1")
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            (Left, Top, ShowActivated, ShowInTaskbar) = (-6000, 0, false, false);
        }
        SourceInitialized += (_, _) => TitleBar();
        Loaded += async (_, _) => await Start();
        Closing += OnClosing;
        Closed += (_, _) => { _closed = true; _web.Dispose(); };
        StateChanged += (_, _) => _app.Engine.Watching = WindowState != WindowState.Minimized;
    }

    /// <summary>With "run in the background" off, closing the window quits the app.</summary>
    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_app.Quitting) return;
        if (!_app.Settings.RunInBackground)
        {
            e.Cancel = true;
            Dispatcher.BeginInvoke(_app.Quit);
            return;
        }
        if (_app.Settings.BackgroundNoticeSeen) return;
        _app.Settings.BackgroundNoticeSeen = true;
        _app.Save();
        _app.Toast("Still running", "Gamer Buddy keeps watching from the tray. Right-click its icon and choose Quit to stop it.", MascotMood.Watching, 10);
    }

    private void TitleBar()
    {
        var dark = _app.DarkTheme ? 1 : 0;
        _ = DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref dark, sizeof(int));
    }

    private async Task Start()
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(App.DataFolder, "webview"));
            if (_closed) return;
            await _web.EnsureCoreWebView2Async(env);
            if (_closed) return;
        }
        catch (Exception e) when (e is WebView2RuntimeNotFoundException or COMException or UnauthorizedAccessException)
        {
            App.Log(e);
            MessageBox.Show("Gamer Buddy needs the free Microsoft Edge WebView2 Runtime to draw its screens.\nInstall it from https://developer.microsoft.com/microsoft-edge/webview2 and start Gamer Buddy again.", "Gamer Buddy");
            return;
        }
        _web.AllowExternalDrop = false;
        var core = _web.CoreWebView2;
        core.SetVirtualHostNameToFolderMapping(Views.AppHost, Path.Combine(AppContext.BaseDirectory, "ui"), CoreWebView2HostResourceAccessKind.DenyCors);
        core.SetVirtualHostNameToFolderMapping(Views.CoverHost, _app.Store.CoverFolder, CoreWebView2HostResourceAccessKind.DenyCors);
        core.SetVirtualHostNameToFolderMapping(Views.ProfileHost, App.ProfileFolder, CoreWebView2HostResourceAccessKind.DenyCors);
        var dev = Environment.GetEnvironmentVariable("GAMERBUDDY_DEV") == "1";
        core.Settings.AreDevToolsEnabled = dev;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.Settings.IsGeneralAutofillEnabled = false;
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.Settings.IsSwipeNavigationEnabled = false;
        core.NavigationStarting += (_, e) => { if (!Ours(e.Uri)) e.Cancel = true; };
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.ProcessFailed += (_, e) => App.Log(new InvalidOperationException("WebView2 " + e.ProcessFailedKind));
        core.WebMessageReceived += OnMessage;
        _ready = true;
        core.Navigate($"https://{Views.AppHost}/index.html" + (_route == null ? "" : "#" + _route));
    }

    private static bool Ours(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == "https" && u.Host == Views.AppHost;

    public void Push(string name, object? data = null)
    {
        if (!_ready || _closed || _web.CoreWebView2 == null) return;
        if (name == "changed") TitleBar();
        _web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { @event = name, data }, Json));
    }

    public void Live(Sample s)
    {
        if (!IsVisible || WindowState == WindowState.Minimized) return;
        Push("live", new
        {
            gpu = s.GpuTemp is { } g ? (int?)Math.Round(g) : null,
            cpu = s.CpuTemp is { } c ? (int?)Math.Round(c) : null,
            ram = s.RamUsed is { } r ? (double?)Math.Round(r, 1) : null,
            ramTotal = s.RamTotal is { } t ? (int?)Math.Round(t) : null,
            playing = _app.Engine.Current is { } now ? new { id = now.Id, seconds = (int)_app.Engine.Played.TotalSeconds } : null,
            timer = new { gameId = _app.Engine.TimerGameId, remaining = (int)Math.Ceiling(_app.Engine.Timer.Remaining), total = _app.Engine.Timer.TotalSeconds, armed = _app.Engine.Timer.Armed, running = _app.Engine.Timer.Armed && _app.Engine.Current != null, done = _app.Engine.Timer.Done },
        });
    }

    private async void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!Ours(e.Source)) return;
        int id = 0;
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement.Clone();
            id = root.GetProperty("id").GetInt32();
            var cmd = root.GetProperty("cmd").GetString() ?? "";
            var args = root.TryGetProperty("args", out var a) ? a : default;
            // Dialogs and message loops must not run inside the browser's own event.
            await Task.Yield();
            var result = await Handle(cmd, args);
            Reply(new { id, data = result });
        }
        catch (Exception ex)
        {
            App.Log(ex);
            Reply(new { id, error = "That did not work. The details are in errors.log." });
        }
    }

    private void Reply(object message)
    {
        if (!_closed && _web.CoreWebView2 != null) _web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message, Json));
    }
}
