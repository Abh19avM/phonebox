using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace PhoneBox.Agent;

/// <summary>CPU, memory and temperature readings on Linux (/proc, /sys) and macOS (Mach, sysctl, vm_stat).</summary>
public static partial class UnixSystem
{
    /// <summary>Cumulative CPU ticks: (idle, total). The load is the change of busy ticks over the change of total ticks.</summary>
    public static (long Idle, long Total) CpuTimes()
    {
        if (OperatingSystem.IsMacOS())
        {
            var ticks = new int[4]; // user, system, idle, nice
            var count = 4;
            if (host_statistics(MacHost, 3 /* HOST_CPU_LOAD_INFO */, ticks, ref count) != 0) return (0, 0);
            return (ticks[2], (long)ticks[0] + ticks[1] + ticks[2] + ticks[3]);
        }
        var line = File.ReadLines("/proc/stat").First(); // cpu user nice system idle iowait irq softirq steal …
        var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Take(8).Select(long.Parse).ToArray();
        return (f[3] + f[4], f.Sum());
    }

    private static (double Used, double Total) _mem;
    private static long _memAt;
    private static ulong _macMemTotal;
    private static ulong _macPageSize;
    private static readonly Lock _macLock = new();

    /// <summary>(used, total) memory in bytes.</summary>
    public static (double Used, double Total) Memory()
    {
        if (OperatingSystem.IsMacOS())
        {
            lock (_macLock)
            {
                if (Environment.TickCount64 - _memAt < 5000 && _mem.Total > 0) return _mem;
                _memAt = Environment.TickCount64;
                var total = MacMemoryTotal();
                var info = new int[104]; // HOST_VM_INFO64_COUNT
                var count = info.Length;
                if (host_statistics64(MacHost, 4 /* HOST_VM_INFO64 */, info, ref count) == 0 && count > 35)
                {
                    if (_macPageSize == 0)
                        _macPageSize = host_page_size(MacHost, out var pageSize) == 0 && pageSize > 0 ? pageSize : 4096;
                    return _mem = (MacUsedMemoryBytes(
                        unchecked((uint)info[35]), unchecked((uint)info[22]), unchecked((uint)info[1]),
                        unchecked((uint)info[3]), unchecked((uint)info[32]), _macPageSize), total);
                }

                var vm = Sh.Run("vm_stat") ?? "";
                var page = PageSizeRe().Match(vm) is { Success: true } ps ? double.Parse(ps.Groups[1].Value) : 4096;
                double Pages(string name) => Regex.Match(vm, $@"{Regex.Escape(name)}:\s+(\d+)") is { Success: true } m ? double.Parse(m.Groups[1].Value) : 0;
                return _mem = (MacUsedMemoryBytes(
                    (uint)Pages("Anonymous pages"), (uint)Pages("Pages purgeable"), (uint)Pages("Pages active"),
                    (uint)Pages("Pages wired down"), (uint)Pages("Pages occupied by compressor"), (ulong)page), total);
            }
        }
        long Kb(string key) => File.ReadLines("/proc/meminfo").Where(l => l.StartsWith(key + ":"))
            .Select(l => long.Parse(l.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1])).FirstOrDefault() * 1024;
        var tot = Kb("MemTotal");
        return (tot - Kb("MemAvailable"), tot);
    }

    private static (double Used, double Total) _swap;
    private static long _swapAt;

    /// <summary>(used, total) swap in bytes; (0, 0) when the machine has none.</summary>
    public static (double Used, double Total) Swap()
    {
        if (OperatingSystem.IsMacOS())
        {
            lock (_macLock)
            {
                if (Environment.TickCount64 - _swapAt < 5000) return _swap;
                _swapAt = Environment.TickCount64;
                if (TryReadMacSwap(out var swap)) return _swap = swap;
                return _swap = ParseMacSwap(Sh.Run("sysctl", "-n", "vm.swapusage"));
            }
        }
        return ParseLinuxSwap(Sh.ReadFile("/proc/meminfo"));
    }

    internal static bool TryReadMacSwap(out (double Used, double Total) swap)
    {
        var size = (nuint)Marshal.SizeOf<XswUsage>();
        if (sysctlbyname("vm.swapusage", out XswUsage usage, ref size, IntPtr.Zero, 0) == 0
            && size >= (nuint)Marshal.SizeOf<XswUsage>())
        {
            swap = usage.Total > 0 ? (Math.Min((double)usage.Used, usage.Total), usage.Total) : (0, 0);
            return true;
        }
        swap = default;
        return false;
    }

    /// <summary>Linux: SwapTotal and SwapFree from /proc/meminfo (kB).</summary>
    internal static (double Used, double Total) ParseLinuxSwap(string? meminfo)
    {
        if (string.IsNullOrEmpty(meminfo)) return (0, 0);
        double Kb(string key) => Regex.Match(meminfo, $@"^{key}:\s+(\d+)", RegexOptions.Multiline) is { Success: true } m ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 1024 : 0;
        var total = Kb("SwapTotal");
        return total > 0 ? (Math.Max(0, total - Kb("SwapFree")), total) : (0, 0);
    }

    /// <summary>macOS: "total = 2048.00M  used = 1024.00M  free = 1024.00M  (encrypted)" from sysctl vm.swapusage.</summary>
    internal static (double Used, double Total) ParseMacSwap(string? text)
    {
        if (string.IsNullOrEmpty(text)) return (0, 0);
        double Bytes(string key)
        {
            var m = Regex.Match(text, $@"{key}\s*=\s*(\d+(?:[.,]\d+)?)([KMGT])", RegexOptions.CultureInvariant);
            if (!m.Success) return 0;
            var unit = m.Groups[2].Value[0] switch { 'K' => 1024d, 'M' => 1024d * 1024, 'G' => 1024d * 1024 * 1024, _ => 1024d * 1024 * 1024 * 1024 };
            return double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture) * unit;
        }
        var total = Bytes("total");
        return total > 0 ? (Math.Min(Bytes("used"), total), total) : (0, 0);
    }

    internal static double MacUsedMemoryBytes(
        uint internalPages, uint purgeablePages, uint activePages,
        uint wirePages, uint compressorPages, ulong pageSize)
    {
        var app = internalPages > 0 ? Math.Max(0.0, (double)internalPages - purgeablePages) : activePages;
        return (app + wirePages + compressorPages) * pageSize;
    }

    private static double MacMemoryTotal()
    {
        if (_macMemTotal > 0) return _macMemTotal;
        nuint size = sizeof(ulong);
        if (sysctlbyname("hw.memsize", out ulong total, ref size, IntPtr.Zero, 0) == 0 && size == sizeof(ulong) && total > 0)
            return _macMemTotal = total;
        return double.TryParse(Sh.Run("sysctl", "-n", "hw.memsize")?.Trim(), out var fallback) ? fallback : 0;
    }

    /// <summary>
    /// Seconds since the computer started, with the time it spent asleep, as uptime(1) counts them.
    /// Environment.TickCount64 stops during sleep on macOS (CLOCK_UPTIME_RAW) and during suspend on Linux
    /// (CLOCK_MONOTONIC), so a laptop that sleeps showed only the time it was awake: days instead of weeks.
    /// </summary>
    public static long UptimeSeconds()
    {
        // macOS: CLOCK_MONOTONIC is the time since kern.boottime and goes on while the Mac sleeps
        if (OperatingSystem.IsMacOS())
            return clock_gettime(6 /* CLOCK_MONOTONIC */, out var since) == 0 && since.Seconds > 0 ? since.Seconds : Environment.TickCount64 / 1000;
        return ParseLinuxUptime(Sh.ReadFile("/proc/uptime")) ?? Environment.TickCount64 / 1000;
    }

    /// <summary>Linux: the first figure of /proc/uptime ("351735.47 234388.90"), seconds since boot with suspend.</summary>
    internal static long? ParseLinuxUptime(string? text)
    {
        var first = text?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return double.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && seconds >= 0 && seconds < long.MaxValue
            ? (long)seconds : null;
    }

    public static string CpuName()
    {
        if (OperatingSystem.IsMacOS()) return Sh.Run("sysctl", "-n", "machdep.cpu.brand_string")?.Trim() is { Length: > 0 } n ? n : "CPU";
        var info = Sh.ReadFile("/proc/cpuinfo") ?? "";
        foreach (var key in new[] { "model name", "Model", "Hardware" })
            if (Regex.Match(info, $@"^{key}\s*:\s*(.+)$", RegexOptions.Multiline) is { Success: true } m) return m.Groups[1].Value.Trim();
        return "CPU";
    }

    /// <summary>CPU package temperature in °C from Linux hwmon (k10temp, zenpower, coretemp…) or the hottest core of
    /// an older Intel processor whose coretemp has no package sensor; null on macOS.</summary>
    public static double? CpuTemp()
    {
        if (!OperatingSystem.IsLinux() || !Directory.Exists("/sys/class/hwmon")) return null;
        string[] preferred = ["k10temp", "zenpower", "coretemp", "cpu_thermal", "soc_thermal", "acpitz"];
        var sensors = Directory.GetDirectories("/sys/class/hwmon")
            .Select(d => (Dir: d, Name: Sh.ReadFile(Path.Combine(d, "name"))?.Trim() ?? ""))
            .Where(s => preferred.Contains(s.Name))
            .OrderBy(s => Array.IndexOf(preferred, s.Name));
        foreach (var (dir, _) in sensors)
            if (ReadHwmonTemp(dir) is { } temp)
                return temp;
        return null;
    }

    /// <summary>
    /// One hwmon temperature in °C: the package reading when the driver has temp1_input (Intel Package id, AMD
    /// Tctl/Tdie, acpitz), otherwise the hottest temp*_input. Older Xeons report no package sensor at all: coretemp
    /// starts at temp2_input and labels each reading "Core N", the same case the LibreHardwareMonitor reader falls
    /// back for on Windows.
    /// </summary>
    internal static double? ReadHwmonTemp(string dir)
    {
        static double? Celsius(string file) =>
            double.TryParse(Sh.ReadFile(file)?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var milli)
                ? Math.Round(milli / 1000, 1) : null;

        if (Celsius(Path.Combine(dir, "temp1_input")) is { } package) return package;
        double? hottest = null;
        try
        {
            // EnumerateFiles is lazy, so the whole loop is guarded: a hwmon folder that vanishes (a module reload, a hot-unplug)
            // must give "no reading", not end the temperature loop, which has no restart.
            foreach (var file in Directory.EnumerateFiles(dir, "temp*_input"))
                if (Celsius(file) is { } temp && (hottest is null || temp > hottest))
                    hottest = temp;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // DirectoryNotFoundException is an IOException
        return hottest;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XswUsage
    {
        public ulong Total;
        public ulong Avail;
        public ulong Used;
        public uint PageSize;
        public int Encrypted;
    }

    private static readonly uint MacHost = OperatingSystem.IsMacOS() ? mach_host_self() : 0;

    [DllImport("/usr/lib/libSystem.dylib")] private static extern uint mach_host_self();
    [DllImport("/usr/lib/libSystem.dylib")] private static extern int host_statistics(uint host, int flavor, [In, Out] int[] info, ref int count);
    [DllImport("/usr/lib/libSystem.dylib")] private static extern int host_page_size(uint host, out nuint pageSize);
    [DllImport("/usr/lib/libSystem.dylib")] private static extern int host_statistics64(uint host, int flavor, [In, Out] int[] info, ref int count);
    [DllImport("/usr/lib/libSystem.dylib", SetLastError = true)]
    private static extern int sysctlbyname(string name, out ulong oldp, ref nuint oldlenp, IntPtr newp, nuint newlen);
    [DllImport("/usr/lib/libSystem.dylib", SetLastError = true)]
    private static extern int sysctlbyname(string name, out XswUsage oldp, ref nuint oldlenp, IntPtr newp, nuint newlen);
    [DllImport("/usr/lib/libSystem.dylib")] private static extern int clock_gettime(int clock, out Timespec time);

    [StructLayout(LayoutKind.Sequential)]
    private struct Timespec { public long Seconds, Nanoseconds; }

    [GeneratedRegex(@"page size of (\d+) bytes")] private static partial Regex PageSizeRe();
}

/// <summary>
/// Linux: the CPU package power in watts from RAPL's energy counter, averaged between two reads. Since the 2020 RAPL
/// fix (CVE-2020-8694) most distributions let only root read energy_uj, so for most agents this stays null.
/// </summary>
internal sealed class RaplPower(string zone = "/sys/class/powercap/intel-rapl:0")
{
    private (long Microjoules, long Timestamp)? _last;

    /// <summary>The watts since the previous read; null on the first read or when the counter can't be read.</summary>
    public double? Read(long timestamp)
    {
        if (!long.TryParse(Sh.ReadFile(Path.Combine(zone, "energy_uj"))?.Trim(), CultureInfo.InvariantCulture, out var uj))
        {
            _last = null;
            return null;
        }
        var last = _last;
        _last = (uj, timestamp);
        if (last is not { } before || timestamp <= before.Timestamp) return null;
        var used = uj - before.Microjoules;
        if (used < 0) // the counter wrapped around at max_energy_range_uj
        {
            if (!long.TryParse(Sh.ReadFile(Path.Combine(zone, "max_energy_range_uj"))?.Trim(), CultureInfo.InvariantCulture, out var range)) return null;
            used += range;
        }
        var seconds = (timestamp - before.Timestamp) / (double)System.Diagnostics.Stopwatch.Frequency;
        var watts = used / 1e6 / seconds;
        // A counter that was reset (after a resume, say) also reads lower than before, and taken for a wrap it gives a
        // spike of many kilowatts that would flatten the chart for its whole history: no CPU package draws that.
        return watts is >= 0 and <= 1000 ? Math.Round(watts, 1) : null;
    }
}
