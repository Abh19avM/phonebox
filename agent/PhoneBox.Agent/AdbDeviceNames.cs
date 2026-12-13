using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace PhoneBox.Agent;

/// <summary>One phone for Settings › Phone connection: every adb serial it is listed under, what to call it, and its serial number.</summary>
/// <param name="Serial">The serial a choice is saved under: the saved one when it is among <paramref name="Serials"/>, else the address form.</param>
/// <param name="Name">The name set on the phone, else its model; null until it has been read.</param>
internal sealed record DeviceEntry(string Serial, string[] Serials, string? Name, string? Model, string? Hw);

/// <summary>
/// The names of the attached adb devices for the settings page (#951): the name set on the phone (Settings › About
/// phone › Device name), else its model, and its serial number (<c>ro.serialno</c>), which ties a phone adb lists twice
/// (by its IP address and port, and by its mDNS name) together. Read over adb in the background, one shell call per device,
/// only while the settings page asks (<see cref="Observe"/>), never in the connection rounds and never awaited by a
/// request: the page shows the serial alone until the name is there. A name is read again after <see cref="RefreshMs"/>,
/// a device that does not answer after a growing wait (<see cref="AdbReverse.HwReadFailed"/>), and what was read is
/// dropped when adb stops listing the serial (a Wi-Fi address can pass to another phone).
/// </summary>
internal sealed partial class AdbDeviceNames(Func<string, string, CancellationToken, Task<string>>? read = null, Func<long>? clock = null)
{
    internal readonly record struct Info(string? Name, string? Model, string? Hw);
    private sealed record Entry(Info Info, long At);

    internal const long RefreshMs = 30 * 60_000;
    private const int MaxNameLength = 40;

    /// <summary>One adb shell call: the serial number, the model, then the name set on the phone (the literal "null", or nothing, when none is).</summary>
    internal const string ReadScript = "getprop ro.serialno; getprop ro.product.model; settings get global device_name 2>/dev/null";

    private readonly Func<string, string, CancellationToken, Task<string>> _read = read
        ?? ((adb, serial, ct) => AdbReverse.Adb(adb, ["-s", serial, "shell", ReadScript], ct, anyExit: true));
    private readonly Func<long> _clock = clock ?? (() => AdbReverse.Clock());
    private readonly ConcurrentDictionary<string, Entry> _known = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (int Failures, long NextAt)> _retry = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private int _running;
    private Task _worker = Task.CompletedTask;

    /// <summary>What was read so far, by adb serial.</summary>
    public IReadOnlyDictionary<string, Info> Snapshot() =>
        _known.ToDictionary(p => p.Key, p => p.Value.Info, StringComparer.Ordinal);

    /// <summary>Waits for the background read that is running now (tests).</summary>
    internal Task Idle() { lock (_gate) return _worker; }

    /// <summary>
    /// Forgets what was read for serials adb no longer lists, also those a read is still out for (a Wi-Fi address can pass to
    /// another phone). No adb call: the connection rounds run it, whether or not a settings page is open.
    /// </summary>
    public void Retain(IReadOnlyCollection<string> serials)
    {
        lock (_gate)
        {
            _listed = new HashSet<string>(serials, StringComparer.Ordinal);
            foreach (var gone in _known.Keys.Where(k => !_listed.Contains(k)).ToList()) _known.TryRemove(gone, out _);
            foreach (var gone in _retry.Keys.Where(k => !_listed.Contains(k)).ToList()) _retry.Remove(gone);
        }
    }

    private HashSet<string> _listed = [];

    /// <summary>
    /// Forgets the serials adb no longer lists (<see cref="Retain"/>) and starts reading the ones that are due, in the
    /// background. Returns at once.
    /// </summary>
    public void Observe(string? adb, IReadOnlyCollection<string> serials)
    {
        Retain(serials);
        lock (_gate)
        {
            if (adb is null || AdbReverse.SessionEnding || Due(serials).Length == 0) return;
            if (Interlocked.Exchange(ref _running, 1) == 1) return;
            _worker = Task.Run(() => Loop(adb, serials));
        }
    }

    private string[] Due(IReadOnlyCollection<string> serials)
    {
        var now = _clock();
        // only what adb still lists (Retain may have dropped some since the read began)
        return serials.Where(s => _listed.Contains(s) && (!_known.TryGetValue(s, out var e) || now - e.At >= RefreshMs)
            && AdbReverse.HwReadDue(s, _retry, now)).ToArray();
    }

    private async Task Loop(string adb, IReadOnlyCollection<string> serials)
    {
        try
        {
            while (!AdbReverse.SessionEnding)
            {
                string[] due;
                lock (_gate) due = Due(serials);
                if (due.Length == 0) break;
                foreach (var serial in due)
                {
                    Info? info = null;
                    try { info = Parse(await _read(adb, serial, CancellationToken.None)); }
                    catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException) { }
                    lock (_gate)
                    {
                        if (!_listed.Contains(serial)) continue; // unplugged while it was being read
                        if (info is { } read) { _known[serial] = new Entry(read, _clock()); _retry.Remove(serial); }
                        else AdbReverse.HwReadFailed(serial, _retry, _clock());
                    }
                }
            }
        }
        finally { Volatile.Write(ref _running, 0); }
    }

    /// <summary>The three lines of <see cref="ReadScript"/>; null when the phone told us nothing.</summary>
    internal static Info? Parse(string output)
    {
        var lines = output.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        string? Line(int i) => i < lines.Length ? Clean(lines[i]) : null;
        var hw = Line(0);
        var name = Line(2);
        var info = new Info(name is null || name.Equals("null", StringComparison.OrdinalIgnoreCase) ? null : name, Line(1),
            AdbAutoConnect.IsHwSerial(hw) && !Placeholder(hw!) ? hw : null);
        return info.Name is null && info.Model is null && info.Hw is null ? null : info;
    }

    /// <summary>A serial number that many phones share (a placeholder some builds report): it must not make two phones one entry.</summary>
    private static bool Placeholder(string serial) =>
        serial.Equals("unknown", StringComparison.OrdinalIgnoreCase) || serial.Equals("null", StringComparison.OrdinalIgnoreCase)
        || serial.All(c => c is '0' or '?' or '*') || serial.Equals("0123456789ABCDEF", StringComparison.OrdinalIgnoreCase);

    /// <summary>Printable ASCII and letters only, trimmed and cut (the text ends up in the settings page); null when nothing is left.</summary>
    private static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var kept = new string(text.Where(c => !char.IsControl(c) && c != '<' && c != '>').Take(MaxNameLength).ToArray()).Trim();
        return kept.Length == 0 ? null : kept;
    }

    /// <summary>The serial number inside a service name adb found by mDNS (<c>adb-R58M12345-AbCdEf._adb-tls-connect._tcp</c>), or null.</summary>
    internal static string? MdnsSerialNumber(string serial)
    {
        var m = MdnsName().Match(serial);
        return m.Success && AdbAutoConnect.IsHwSerial(m.Groups["hw"].Value) ? m.Groups["hw"].Value : null;
    }

    [GeneratedRegex(@"^adb-(?<hw>.+)-[A-Za-z0-9]+\._adb-tls-connect\._tcp\.?$", RegexOptions.CultureInvariant)]
    private static partial Regex MdnsName();

    /// <summary>
    /// One entry per phone: the Wi-Fi serials that belong to the same phone (its address and its mDNS name, by their serial
    /// number) are one entry. A USB serial is always an entry of its own, also next to the same phone's Wi-Fi one: choosing a
    /// transport is a choice (see <see cref="AgentConfig.UsesUsbDevice"/>, which matches a saved serial exactly). The entry's
    /// serial is the saved one when it is among the entry's, else the address form, else the first.
    /// </summary>
    internal static DeviceEntry[] Group(IEnumerable<string> devices, IReadOnlyDictionary<string, Info> names, string? saved)
    {
        var groups = new List<(string Key, List<string> Members)>();
        foreach (var d in devices.Distinct(StringComparer.Ordinal))
        {
            names.TryGetValue(d, out var info);
            var hw = AgentConfig.IsNetworkSerial(d) ? MdnsSerialNumber(d) ?? info.Hw : null;
            var key = hw is null ? "serial:" + d : "wifi:" + hw;
            var group = groups.FirstOrDefault(g => g.Key == key);
            if (group.Members is null) groups.Add((key, [d]));
            else group.Members.Add(d);
        }
        return groups.Select(g =>
        {
            var serial = !string.IsNullOrEmpty(saved) && g.Members.Contains(saved) ? saved
                : g.Members.FirstOrDefault(m => MdnsSerialNumber(m) is null) ?? g.Members[0];
            string? Pick(Func<Info, string?> field) => g.Members.Select(m => names.TryGetValue(m, out var i) ? field(i) : null).FirstOrDefault(v => v is not null);
            return new DeviceEntry(serial, [.. g.Members], Pick(i => i.Name) ?? Pick(i => i.Model), Pick(i => i.Model),
                Pick(i => i.Hw) ?? g.Members.Select(MdnsSerialNumber).FirstOrDefault(h => h is not null));
        }).ToArray();
    }
}
