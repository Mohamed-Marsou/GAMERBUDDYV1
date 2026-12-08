using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using GamerBuddy.Core;
using LibreHardwareMonitor.Hardware;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;
using Microsoft.Win32;

namespace GamerBuddy.App;

/// <summary>Reads sensors. Opened only while a game runs or the hardware page is shown.</summary>
public sealed class Sensors : IDisposable
{
    private Computer? _pc;
    private readonly Lock _lock = new();
    public bool IsOpen => _pc != null;

    public static string CpuName =>
        Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "")?.ToString()?.Trim() ?? "";
    public string GpuName { get; private set; } = "";
    public string BoardName { get; private set; } = "";

    public Sample Read(double? fps = null, double? low = null)
    {
        lock (_lock)
        {
            if (_pc == null)
            {
                var pc = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true, IsMotherboardEnabled = true, IsStorageEnabled = true };
                pc.Open();
                _pc = pc;
            }
            var all = new List<(IHardware Hw, ISensor S)>();
            foreach (var hw in _pc.Hardware) Collect(hw, hw, all);
            BoardName = _pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Motherboard)?.Name ?? "";

            // With two graphics chips, read the dedicated card.
            var gpu = _pc.Hardware.Where(h => h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
                .OrderBy(h => h.HardwareType == HardwareType.GpuIntel ? 1 : 0).FirstOrDefault();
            GpuName = gpu?.Name ?? "";

            double? Pick(Func<IHardware, bool> hardware, SensorType type, params string[] names)
            {
                var found = all.Where(x => hardware(x.Hw) && x.S.SensorType == type && x.S.Value is > 0 or 0 && !(type == SensorType.Temperature && IsThreshold(x.S.Name))).ToList();
                foreach (var n in names)
                {
                    var hit = found.FirstOrDefault(x => x.S.Name.Contains(n, StringComparison.OrdinalIgnoreCase));
                    if (hit.S != null) return hit.S.Value;
                }
                return names.Length == 0 && found.Count > 0 ? found.Max(x => x.S.Value) : null;
            }
            static double? Positive(double? v) => v is > 0 ? v : null;
            bool Cpu(IHardware h) => h.HardwareType == HardwareType.Cpu;
            bool Gpu(IHardware h) => h == gpu;
            bool Ram(IHardware h) => h.HardwareType == HardwareType.Memory && !h.Name.Contains("Virtual", StringComparison.OrdinalIgnoreCase);

            var used = Pick(Ram, SensorType.Data, "Memory Used");
            var free = Pick(Ram, SensorType.Data, "Memory Available");
            var clocks = all.Where(x => Cpu(x.Hw) && x.S.SensorType == SensorType.Clock && x.S.Name.StartsWith("Core") && x.S.Value > 0).Select(x => (double)x.S.Value!.Value).ToList();

            return new Sample
            {
                CpuTemp = Positive(Pick(Cpu, SensorType.Temperature, "Tctl", "Package", "Core")),
                CpuLoad = Pick(Cpu, SensorType.Load, "Total"),
                CpuClock = clocks.Count > 0 ? clocks.Max() : null,
                GpuTemp = Positive(Pick(Gpu, SensorType.Temperature, "Core", "GPU")),
                GpuLoad = Pick(Gpu, SensorType.Load, "GPU Core", "D3D 3D"),
                GpuClock = Pick(Gpu, SensorType.Clock, "Core"),
                GpuFan = Pick(Gpu, SensorType.Fan, "Fan"),
                VramUsed = Pick(Gpu, SensorType.SmallData, "GPU Memory Used", "D3D Dedicated Memory Used") / 1024,
                VramTotal = Pick(Gpu, SensorType.SmallData, "GPU Memory Total") / 1024,
                RamUsed = used,
                RamTotal = used + free,
                DiskTemp = Positive(Pick(h => h.HardwareType == HardwareType.Storage, SensorType.Temperature)),
                BoardTemp = Positive(Pick(h => h.HardwareType is HardwareType.Motherboard or HardwareType.SuperIO, SensorType.Temperature, "System", "Motherboard")),
                Fps = fps,
                FpsLow = low,
            };
        }
    }

    private static bool IsThreshold(string name) =>
        new[] { "warning", "critical", "limit", "threshold", "resolution", "low ", "high " }.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));

    private static void Collect(IHardware root, IHardware hw, List<(IHardware, ISensor)> into)
    {
        try { hw.Update(); } catch (Exception e) { App.Log(e); return; }
        into.AddRange(hw.Sensors.Select(s => (root, s)));
        foreach (var sub in hw.SubHardware) Collect(root, sub, into);
    }

    public void Close()
    {
        lock (_lock)
        {
            try { _pc?.Close(); } catch (Exception e) { App.Log(e); }
            _pc = null;
        }
    }

    public void Dispose() => Close();
}

public enum FpsState { Off, Starting, Receiving, NoFrames, NeedsRights, Error }

/// <summary>Counts frames from Windows event tracing. Needs administrator rights, or membership of "Performance Log Users". Nothing is injected into the game.</summary>
public sealed class FpsMeter : IDisposable
{
    private static readonly Guid Dxgi = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    private static readonly Guid D3D9 = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");
    private TraceEventSession? _session;
    private readonly List<double> _times = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private volatile int _pid;
    private double _startedAt;
    private (double Wall, double Event) _lastSeen;

    public static bool Elevated => TraceEventSession.IsElevated() == true;
    /// <summary>True when Windows refused the counter although the app has administrator rights.</summary>
    public bool Refused { get; private set; }
    public FpsState State { get; private set; } = FpsState.Off;
    public string Detail { get; private set; } = "";

    /// <summary>One plain sentence about why FPS shows or does not.</summary>
    public string Words => State switch
    {
        FpsState.Receiving => "FPS is working.",
        FpsState.Starting => "Waiting for the first frames from the game.",
        FpsState.NoFrames => "The trace is running but the game sends no frames we can see. Try borderless or windowed mode, or a DirectX game.",
        FpsState.NeedsRights when Refused => "Windows refused the frame counter, even with administrator rights. A security program on this PC may be blocking it.",
        FpsState.NeedsRights => "FPS needs administrator rights. Use the button in Settings to restart as administrator, or install Gamer Buddy with its setup program.",
        FpsState.Error => "FPS could not start: " + Detail,
        _ => "FPS is waiting for a game.",
    };

    public void Start(int pid)
    {
        Stop();
        _pid = pid;
        _startedAt = _clock.Elapsed.TotalMilliseconds;
        State = FpsState.Starting;
        try
        {
            // A new name every time: a trace left behind by a crash can no longer block the next start.
            var session = new TraceEventSession("GamerBuddyFps-" + Environment.ProcessId + "-" + pid) { StopOnDispose = true };
            session.EnableProvider(Dxgi, TraceEventLevel.Informational);
            session.EnableProvider(D3D9, TraceEventLevel.Informational);
            session.Source.AllEvents += e =>
            {
                if (e.ProcessID != _pid) return;
                var id = (int)e.ID;
                if (!(e.ProviderGuid == Dxgi && id == 42) && !(e.ProviderGuid == D3D9 && id == 1)) return;
                lock (_times)
                {
                    var now = _clock.Elapsed.TotalMilliseconds;
                    // Events arrive in batches, so keep the event's own time spacing.
                    _times.Add(e.TimeStampRelativeMSec);
                    _lastSeen = (now, e.TimeStampRelativeMSec);
                    var cut = e.TimeStampRelativeMSec - 15000;
                    if (_times[0] < cut - 2000) _times.RemoveAll(t => t < cut);
                }
            };
            _session = session;
            Refused = false;
            new Thread(() => { try { session.Source.Process(); } catch (Exception e) { App.Log(e); } }) { IsBackground = true }.Start();
        }
        catch (Exception e) when (e is UnauthorizedAccessException || e.Message.Contains("denied", StringComparison.OrdinalIgnoreCase) || e.Message.Contains("elevat", StringComparison.OrdinalIgnoreCase))
        {
            App.Log(e);
            State = FpsState.NeedsRights;
            Refused = Elevated;
            Stop(keepState: true);
        }
        catch (Exception e)
        {
            App.Log(e);
            State = FpsState.Error;
            Detail = e.Message;
            Stop(keepState: true);
        }
    }

    public (double? Fps, double? Low) Read()
    {
        lock (_times)
        {
            if (_session == null) return (null, null);
            var now = _clock.Elapsed.TotalMilliseconds;
            if (_times.Count == 0 || now - _lastSeen.Wall > 3000)
            {
                State = now - _startedAt > 15000 ? FpsState.NoFrames : FpsState.Starting;
                return (null, null);
            }
            State = FpsState.Receiving;
            return Frames.Compute(_times, _lastSeen.Event + 1);
        }
    }

    public void Stop(bool keepState = false)
    {
        try { _session?.Dispose(); } catch (Exception e) { App.Log(e); }
        _session = null;
        lock (_times) _times.Clear();
        if (!keepState) State = FpsState.Off;
    }

    public void Dispose() => Stop();
}

public static class Native
{
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr h, int index, int value);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr h, int command);

    /// <summary>Restores a minimised window and puts it in front.</summary>
    public static void BringForward(IntPtr window)
    {
        if (IsIconic(window)) ShowWindowAsync(window, 9);
        SetForegroundWindow(window);
    }
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);

    [StructLayout(LayoutKind.Sequential)] private struct LastInput { public uint Size; public uint Time; }

    /// <summary>How long since the last key press or mouse move.</summary>
    public static TimeSpan IdleTime()
    {
        var info = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        return GetLastInputInfo(ref info) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Time)) : TimeSpan.Zero;
    }

    public static string ProcessPath(int pid)
    {
        var h = OpenProcess(0x1000, false, pid);
        if (h == IntPtr.Zero) return "";
        try
        {
            var sb = new StringBuilder(1024);
            var size = sb.Capacity;
            return QueryFullProcessImageName(h, 0, sb, ref size) ? sb.ToString() : "";
        }
        finally { CloseHandle(h); }
    }

    public static int ForegroundProcess()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
        return pid;
    }

    /// <summary>Never takes focus; with clickThrough the mouse passes to the game.</summary>
    public static void MakeOverlay(IntPtr window, bool clickThrough)
    {
        const int exStyle = -20, noActivate = 0x08000000, toolWindow = 0x80, transparent = 0x20;
        SetWindowLong(window, exStyle, GetWindowLong(window, exStyle) | noActivate | toolWindow | (clickThrough ? transparent : 0));
    }
}
