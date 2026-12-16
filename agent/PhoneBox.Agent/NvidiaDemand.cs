using System.Globalization;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// When nvidia-smi may run (#1474). Every nvidia-smi call wakes a laptop's discrete GPU from runtime suspend (D3), and the
/// driver lets it sleep again only after it has had no client for a while (about 20 s on a GeForce laptop GPU), so the
/// one-second stream kept it awake for as long as the agent ran, drawing 10 W or more at 0 % load. nvidia-smi now runs
/// only while a panel reads the GPU, and on Linux, where the kernel tells a sleeping GPU from an awake one without
/// waking it, only while the GPU is awake anyway.
/// </summary>
internal static class NvidiaDemand
{
    /// <summary>The panel's GPU metrics (METRICS in main.js), as Stat, Chart, Gauge and the other metric widgets name them.</summary>
    private static readonly HashSet<string> GpuMetrics = new(StringComparer.Ordinal) { "gpu", "vram", "gputemp", "hotspot", "gpupower", "gpuclock" };

    /// <summary>A panel that streams gets a state every second and one that polls asks every one or two: a state read
    /// this recently means a panel is still there.</summary>
    public static readonly TimeSpan ReadWindow = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Whether an enabled page (or an enabled Smart Stack child) shows GPU data: the GPU and Meters widgets, the Pet while
    /// it reacts to the computer (it pulls a face at a hot GPU), the Games widget while its hardware section is on,
    /// and any widget whose metric or metrics name a GPU metric.
    /// </summary>
    public static bool WidgetShown(AgentConfig cfg) => cfg.Widgets(enabledPagesOnly: true).Any(w =>
        w.Type is "gpu" or "meters"
        || (w.Type == "pet" && w.Bool("reactPc") != false)
        || (w.Type == "games" && w.Bool("hardware") != false)
        || NamesGpuMetric(w.Opt("metric")) || NamesGpuMetric(w.Opt("metrics")));

    private static bool NamesGpuMetric(JsonElement? value) => value switch
    {
        { ValueKind: JsonValueKind.String } v => GpuMetrics.Contains(v.GetString()!),
        { ValueKind: JsonValueKind.Array } v => v.EnumerateArray().Any(e => NamesGpuMetric(e)),
        _ => false,
    };

    // ---------------------------------------------------------------- Linux runtime power management

    /// <summary>
    /// The NVIDIA display controllers' runtime power management from sysfs (<c>/sys/bus/pci/devices/*/power</c>). The
    /// kernel answers these from its own bookkeeping: reading them, unlike asking the driver, never wakes the GPU.
    /// Empty off Linux and without an NVIDIA GPU.
    /// </summary>
    public static List<NvidiaPm> ReadPm(string pciRoot = "/sys/bus/pci/devices")
    {
        var list = new List<NvidiaPm>();
        if (!OperatingSystem.IsLinux() && pciRoot == "/sys/bus/pci/devices") return list;
        if (!Directory.Exists(pciRoot)) return list;
        foreach (var dev in Directory.GetDirectories(pciRoot).Order(StringComparer.Ordinal))
        {
            // 0x10de is NVIDIA; class 0x03xxxx a display controller (VGA or 3D), not the card's HDMI audio function
            if (Read(dev, "vendor") != "0x10de" || Read(dev, "class") is not { } cls || !cls.StartsWith("0x03", StringComparison.Ordinal)) continue;
            var device = Read(dev, "device") is { } d && uint.TryParse(d.StartsWith("0x", StringComparison.Ordinal) ? d[2..] : d,
                NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var id) ? id : 0;
            list.Add(new NvidiaPm(Path.GetFileName(dev), device, Read(dev, "power/control"), Read(dev, "power/runtime_status")));
        }
        return list;
    }

    /// <summary>
    /// Asleep when every NVIDIA GPU is suspended (or suspending); Awake when one of them isn't. Unmanaged when the kernel
    /// doesn't put them to sleep at all (no NVIDIA GPU in sysfs, runtime power management off as on most desktops, or
    /// a status it can't give): nvidia-smi then runs as before, since it can't keep awake a GPU that never sleeps.
    /// </summary>
    public static GpuSleep SleepOf(IReadOnlyList<NvidiaPm> cards)
    {
        if (cards.Count == 0 || cards.Any(c => c.Control != "auto" || c.Status is not ("active" or "resuming" or "suspended" or "suspending")))
            return GpuSleep.Unmanaged;
        return cards.All(c => c.Status is "suspended" or "suspending") ? GpuSleep.Asleep : GpuSleep.Awake;
    }

    /// <summary>
    /// The cards while they sleep: the last reading's names and fixed facts (power limit, driver) without the live values,
    /// which a sleeping card has none of and asking for would wake it; load 0 %. The memory size goes too, or the panel
    /// would read "0 / 6 GB" as memory in use; the GPU tile shows the card's name instead. Before any reading, the names
    /// come from pci.ids.
    /// </summary>
    public static List<GpuInfo> Asleep(IReadOnlyList<GpuInfo>? last, IReadOnlyList<NvidiaPm> cards, string? pciIds = null)
    {
        if (last is { Count: > 0 })
            return [.. last.Select(g => g with
            {
                Util = 0, Temp = null, Power = null, VramUsed = null, VramTotal = null, Fan = null, Clock = null, HotSpot = null, MemTemp = null,
                MemClock = null, PowerPct = null, FanRpm = null, Source = "sysfs",
            })];
        return [.. cards.Select(c => new GpuInfo(NameOf(c, pciIds), Util: 0, Temp: null, Power: null, PowerLimit: null,
            VramUsed: null, VramTotal: null, Fan: null, Clock: null, Vendor: "nvidia", Source: "sysfs"))];
    }

    private static string NameOf(NvidiaPm card, string? pciIds)
    {
        try
        {
            if (card.Device != 0 && Gpus.PciName(0x10de, card.Device, pciIds) is { Length: > 0 } name)
                return name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ? name : "NVIDIA " + name;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // pci.ids supplies the label only. Sleep reporting can continue without it.
        }
        return "NVIDIA GPU";
    }

    private static string? Read(string dir, string file)
    {
        try { return File.ReadAllText(Path.Combine(dir, file)).Trim(); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }
}

/// <summary>An NVIDIA display controller's runtime power management: <c>power/control</c> ("auto" lets the kernel suspend
/// it) and <c>power/runtime_status</c> ("active", "suspended", …).</summary>
internal readonly record struct NvidiaPm(string Address, uint Device, string? Control, string? Status);

public enum GpuSleep { Unmanaged, Awake, Asleep }

/// <summary>
/// When to stop nvidia-smi on an awake GPU that may be awake only because nvidia-smi asks it every second: after
/// <c>idleReadings</c> readings in a row with every card at 0 % load, the stream stops and the driver can suspend the
/// GPU. One that stays awake has another client (a game, CUDA, a screen on its port); the stream then goes on for
/// <c>retryAfter</c> before the next try, so its readings aren't paused every few seconds.
/// </summary>
internal sealed class NvidiaIdle(int idleReadings = 10, TimeSpan? retryAfter = null)
{
    private readonly long _retryMs = (long)(retryAfter ?? TimeSpan.FromMinutes(5)).TotalMilliseconds;
    private int _idle;
    private long _notBefore = long.MinValue;

    /// <summary>One reading at <paramref name="nowMs"/>: true when the stream should stop now so the GPU can sleep. A
    /// card without a load reading counts as idle: it could otherwise keep the GPU awake for good.</summary>
    public bool Reading(IReadOnlyCollection<GpuInfo> cards, long nowMs)
    {
        _idle = cards.Count > 0 && cards.All(g => g.Util is null or <= 0d) ? _idle + 1 : 0;
        return _idle >= idleReadings && nowMs >= _notBefore;
    }

    /// <summary>The stream stopped and the GPU didn't fall asleep: something else holds it.</summary>
    public void StayedAwake(long nowMs) { _idle = 0; _notBefore = nowMs + _retryMs; }

    /// <summary>A new stream starts counting from zero.</summary>
    public void Restart() => _idle = 0;
}

/// <summary>
/// When nvidia-smi is tried again after a failed start (#1620). On a computer without it (no NVIDIA driver: Process.Start
/// fails with "file not found") each try costs a search of every PATH folder and two exceptions, so it waits
/// <see cref="MissingMs"/> instead of <see cref="FailedMs"/>; an NVIDIA adapter showing up in the OS's own GPU list (an
/// eGPU plugged in, a driver installed) makes it try again at once. A running agent keeps the PATH it started with, so a
/// PATH change is not watched. Any other failure keeps the short wait.
/// </summary>
internal sealed class NvidiaRetry(Func<long>? clock = null)
{
    public const long FailedMs = 10_000;
    public const long MissingMs = 600_000;
    private readonly Func<long> _now = clock ?? (() => Environment.TickCount64);
    private long _notBefore = long.MinValue;
    private bool _missing;
    private bool _sawNvidia;

    /// <summary>Whether to start nvidia-smi now; <paramref name="nvidiaListed"/>: the OS lists an NVIDIA adapter now.</summary>
    public bool Due(bool nvidiaListed)
    {
        // only an adapter that appeared after the miss counts: one listed all along didn't help nvidia-smi start
        var appeared = nvidiaListed && !_sawNvidia;
        _sawNvidia = nvidiaListed;
        if (_missing && appeared) { _missing = false; _notBefore = long.MinValue; }
        return _now() >= _notBefore;
    }

    /// <summary>nvidia-smi could not start, or it stopped: <paramref name="error"/> is why (null when it just ended).</summary>
    public void Failed(Exception? error)
    {
        _missing = IsMissing(error);
        _notBefore = _now() + (_missing ? MissingMs : FailedMs);
    }

    /// <summary>nvidia-smi gave a reading: a later failure starts from the short wait again.</summary>
    public void Succeeded() { _missing = false; _notBefore = long.MinValue; }

    public bool Missing => _missing;

    /// <summary>The start failed because there is no such program (ERROR_FILE_NOT_FOUND on Windows, ENOENT elsewhere).</summary>
    internal static bool IsMissing(Exception? error) =>
        error is System.ComponentModel.Win32Exception { NativeErrorCode: 2 };
}
