using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Security;
using System.Security.Principal;
using System.Text;
using GamerBuddy.Core;
using Microsoft.Win32;

namespace GamerBuddy.App;

/// <summary>
/// How the app starts, and how it looks for updates. An installed copy (under Program Files, where no ordinary program
/// can swap the file) runs with administrator rights, which FPS and processor temperature need. Setup makes two Windows
/// tasks for that, so the player is not asked again each time.
/// </summary>
public sealed partial class App
{
    private const string LogonTask = "GamerBuddy";
    private const string OpenTask = "GamerBuddy Open";
    /// <summary>Marks a copy a task already started, so it is never handed over a second time.</summary>
    private const string FromTask = "--elevated-start";

    private static bool Installed => Environment.ProcessPath!.StartsWith(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + @"\", StringComparison.OrdinalIgnoreCase);

    /// <summary>Starts an elevated copy in place of this one. False when this copy should just carry on.</summary>
    private static bool HandOver(string[] args)
    {
        if (!Installed || FpsMeter.Elevated || args.Contains(FromTask)) return false;
        if (!args.Contains("--tray") && Schtasks("/run", "/tn", OpenTask)) return true;
        try
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
            foreach (var a in args) start.ArgumentList.Add(a);
            Process.Start(start);
            return true;
        }
        catch (Win32Exception e) { Log(e); return false; } // the player said no; the app still works, without FPS
    }

    /// <summary>Run once by the setup program, with administrator rights.</summary>
    private static int SetupTasks(bool startWithWindows)
    {
        using (var store = new Store(DataFolder))
        {
            var settings = store.LoadSettings();
            settings.StartWithWindows = startWithWindows;
            store.SaveSettings(settings);
        }
        var made = CreateTask(OpenTask, atLogon: false);
        SetAutostart(startWithWindows);
        return made ? 0 : 1;
    }

    /// <summary>Run by the uninstaller.</summary>
    private static int RemoveTasks()
    {
        SetAutostart(false);
        Schtasks("/delete", "/tn", OpenTask, "/f");
        return 0;
    }

    public static void SetAutostart(bool on)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (Installed)
        {
            // The Run key cannot start an app with administrator rights, so a task does it.
            key.DeleteValue("GamerBuddy", false);
            if (!FpsMeter.Elevated) return;
            if (on) CreateTask(LogonTask, atLogon: true);
            else if (Schtasks("/query", "/tn", LogonTask)) Schtasks("/delete", "/tn", LogonTask, "/f");
        }
        // A copy outside Program Files leaves an installed copy's task alone.
        else if (!on) key.DeleteValue("GamerBuddy", false);
        else if (!Schtasks("/query", "/tn", LogonTask)) key.SetValue("GamerBuddy", $"\"{Environment.ProcessPath}\" --tray");
    }

    /// <summary>The task as Windows reads it. Its own defaults would stop the app after three days or on battery.</summary>
    internal static string TaskXml(string exe, string user, bool atLogon)
    {
        var id = SecurityElement.Escape(user);
        var trigger = atLogon ? $"<LogonTrigger><UserId>{id}</UserId></LogonTrigger>" : "";
        var arguments = atLogon ? FromTask + " --tray" : FromTask;
        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <Triggers>{trigger}</Triggers>
              <Principals><Principal id="Author"><UserId>{id}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
              <Settings>
                <MultipleInstancesPolicy>Parallel</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>5</Priority>
              </Settings>
              <Actions Context="Author"><Exec><Command>{SecurityElement.Escape(exe)}</Command><Arguments>{arguments}</Arguments></Exec></Actions>
            </Task>
            """;
    }

    private static bool CreateTask(string name, bool atLogon)
    {
        // Written beside the program, where only an administrator can change it before Windows reads it.
        var file = Path.Combine(AppContext.BaseDirectory, "task.xml");
        try
        {
            File.WriteAllText(file, TaskXml(Environment.ProcessPath!, WindowsIdentity.GetCurrent().User!.Value, atLogon), Encoding.Unicode);
            return Schtasks("/create", "/tn", name, "/xml", file, "/f");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log(e); return false; }
        finally { try { File.Delete(file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }

    private static bool Schtasks(params string[] args)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe")) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) start.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(start)!;
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            return p.WaitForExit(5000) && p.ExitCode == 0;
        }
        catch (Win32Exception e) { Log(e); return false; }
    }

    // ---------- updates ----------
    private bool _checking;
    private DateTime _updateLooked;

    /// <summary>Once a day, outside games: is there a newer version?</summary>
    private void CheckUpdatesDaily()
    {
        if (CustomData != null || !Settings.CheckUpdates || Engine.Current != null || Quiet) return;
        if (DateTime.UtcNow - _updateLooked < TimeSpan.FromHours(1) || DateTime.UtcNow - Settings.LastUpdateCheckUtc < TimeSpan.FromHours(20)) return;
        _updateLooked = DateTime.UtcNow;
        _ = CheckForUpdateAsync();
    }

    /// <summary>Asks the releases page. Returns a plain sentence about the answer.</summary>
    public async Task<string> CheckForUpdateAsync()
    {
        if (_checking) return "Already checking.";
        _checking = true;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Updates.Address);
            request.Headers.UserAgent.ParseAdd("GamerBuddy/" + Version);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await Http.SendAsync(request);
            if (!response.IsSuccessStatusCode) return "I could not reach the releases page. Try again later.";
            var update = Updates.Newer(Version, await response.Content.ReadAsStringAsync());
            Settings.LastUpdateCheckUtc = DateTime.UtcNow;
            Save();
            if (update == null) return $"You have the newest version ({Version}).";
            Toast($"Version {update.Version} is out", "Download it and run the setup. Your games and history stay.", MascotMood.Cheering, 0,
                ("Get it", () => Open(update.Page)), ("Later", () => { }));
            return $"Version {update.Version} is available.";
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { Log(e); return "No connection. Try again later."; }
        finally { _checking = false; }
    }
}
