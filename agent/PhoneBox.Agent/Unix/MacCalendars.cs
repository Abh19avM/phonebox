using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhoneBox.Agent;

/// <summary>
/// Reads the calendars of this Mac through "PhoneBox Calendar.app", a small program the agent builds with Apple's Swift compiler the
/// first time a calendar of this Mac is wanted (Xcode or the command line tools), as it builds the notifier. It reads the events
/// of the calendars the person picked with EventKit, so calendars that cannot be published as an iCalendar address (a company's
/// Exchange calendar, say) reach the Agenda widget and the calendar rules too. Nothing is downloaded, and the calendars are only read.
/// macOS asks the person once whether PhoneBox may read them; elsewhere there is nothing to read.
/// </summary>
public sealed class MacCalendars : IMacCalendars
{
    public const string AppName = "PhoneBox Calendar.app";
    public const string ExeName = "PhoneBoxCalendar";
    public const string BundleId = "net.oxog.phonebox.calendar";
    public const string Allowed = MacCalendarSource.Allowed, NotAllowed = MacCalendarSource.NotAllowed,
        Undecided = MacCalendarSource.Undecided, Unavailable = MacCalendarSource.Unavailable;

    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan AuthorizeTimeout = TimeSpan.FromSeconds(180); // the person has to answer macOS's question
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { NumberHandling = JsonNumberHandling.AllowReadingFromString };

    private readonly string _dir;
    private readonly MacAppNotifier.Run _run;
    private readonly Func<string?> _swiftc;
    private readonly Func<string?> _source;
    private readonly Func<byte[]?> _icon;
    private readonly bool _supported;
    private readonly Action<int> _kill;
    private readonly SemaphoreSlim _build = new(1, 1);

    internal MacCalendars(string dir, MacAppNotifier.Run run, Func<string?> swiftc, Func<string?> source, Func<byte[]?> icon, bool supported,
        Action<int>? kill = null)
    {
        _kill = kill ?? KillHelper;
        _dir = dir;
        _run = run;
        _swiftc = swiftc;
        _source = source;
        _icon = icon;
        _supported = supported;
    }

    public static MacCalendars Create(string dir) =>
        new(dir, MacAppNotifier.RunTool, MacAppNotifier.FindSwiftc, EmbeddedSource, () => MacAppNotifier.EmbeddedInputs()?.Icon, OperatingSystem.IsMacOS());

    public static string InfoPlist(string version) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0"><dict>
        <key>CFBundleExecutable</key><string>{ExeName}</string>
        <key>CFBundleIdentifier</key><string>{BundleId}</string>
        <key>CFBundleName</key><string>PhoneBox</string>
        <key>CFBundleDisplayName</key><string>PhoneBox</string>
        <key>CFBundleIconFile</key><string>PhoneBox</string>
        <key>CFBundlePackageType</key><string>APPL</string>
        <key>CFBundleVersion</key><string>{version}</string>
        <key>CFBundleShortVersionString</key><string>1.0</string>
        <key>LSUIElement</key><true/>
        <key>LSMinimumSystemVersion</key><string>11.0</string>
        <key>NSCalendarsUsageDescription</key><string>PhoneBox shows your upcoming events on your phone's Agenda widget and uses them in your rules. It only reads the calendars you pick.</string>
        <key>NSCalendarsFullAccessUsageDescription</key><string>PhoneBox shows your upcoming events on your phone's Agenda widget and uses them in your rules. It only reads the calendars you pick.</string>
        </dict></plist>
        """;

    /// <summary>Changes whenever the program, the icon, the Info.plist or the way it is built changes, so an old build is replaced.</summary>
    public static string Version(string swiftSource, byte[] iconPng)
    {
        var hash = SHA256.HashData([.. Encoding.UTF8.GetBytes(swiftSource + "\0" + InfoPlist("") + "\0" + NotifierBundle.BuildRecipe), 0, .. iconPng]);
        return Convert.ToHexString(hash)[..16].ToLowerInvariant();
    }

    /// <summary>
    /// The calendars of this Mac, for the settings page. <paramref name="ask"/> lets macOS ask the person for access when it has not
    /// been decided yet (only on the person's own click in the settings page, never from the background).
    /// </summary>
    public async Task<MacCalendarList> ListAsync(bool ask, CancellationToken ct)
    {
        if (await EnsureBuiltAsync(ct) is { } why) return new(Unavailable, why, []);
        var (exit, json) = await ReadAsync(["--calendars"], ct);
        if (exit == 5 && ask)
        {
            exit = await AuthorizeAsync(ct);
            if (exit == 0) (exit, json) = await ReadAsync(["--calendars"], ct);
        }
        if (exit != 0 || json is null) return new(StateOf(exit), WhyOf(exit), []);
        var calendars = JsonSerializer.Deserialize<List<MacCalendarInfo>>(json, Json) ?? [];
        return new(Allowed, null, calendars.OrderBy(c => c.Account, StringComparer.CurrentCultureIgnoreCase).ThenBy(c => c.Title, StringComparer.CurrentCultureIgnoreCase).ToList());
    }

    /// <summary>The events of these calendars between the two times (Unix milliseconds); throws with a message the settings page can show.</summary>
    public async Task<IReadOnlyList<MacCalendarEvent>> EventsAsync(IReadOnlyCollection<string> ids, long fromMs, long toMs, CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        if (await EnsureBuiltAsync(ct) is { } why) throw new InvalidOperationException(why);
        var (exit, json) = await ReadAsync(["--events", fromMs.ToString(), toMs.ToString(), .. ids], ct);
        if (exit != 0 || json is null) throw new InvalidOperationException(WhyOf(exit));
        return JsonSerializer.Deserialize<List<MacCalendarEvent>>(json, Json) ?? [];
    }

    private static string StateOf(int exit) => exit switch { 3 => NotAllowed, 5 => Undecided, _ => Unavailable };

    internal static string WhyOf(int exit) => exit switch
    {
        3 => "PhoneBox may not read the calendars: allow it in System Settings › Privacy & Security › Calendars",
        5 => "macOS has not been told yet whether PhoneBox may read the calendars: add a calendar of this Mac in Settings to be asked",
        _ => "the PhoneBox calendar reader did not answer",
    };

    /// <summary>Builds the program when it is missing or old; null when it is ready, otherwise why it is not.</summary>
    private async Task<string?> EnsureBuiltAsync(CancellationToken ct)
    {
        if (!_supported) return "only on macOS";
        await _build.WaitAsync(ct);
        try
        {
            if (_source() is not { } source || _icon() is not { } icon) return "its files are missing";
            var version = Version(source, icon);
            if (!MacHelperApp.PrepareDirectory(_dir)) return "its folder can be written by other users";
            if (MacHelperApp.IsBuilt(_dir, AppName, ExeName, version)) return null;
            if (_swiftc() is null) return "Xcode or the command line tools are not installed";
            return await MacHelperApp.BuildAsync(_run, _dir, AppName, ExeName, source, icon, InfoPlist(version), version, ct) ? null : "it could not be built";
        }
        finally { _build.Release(); }
    }

    /// <summary>
    /// Runs the program through LaunchServices, as macOS decides calendar access for the app it started (a program started straight
    /// from the agent would be refused without being asked); the answer and the exit code come back in files of their own.
    /// </summary>
    private async Task<(int Exit, string? Json)> ReadAsync(string[] args, CancellationToken ct)
    {
        var id = Guid.NewGuid().ToString("N");
        var output = Path.Combine(_dir, id + ".json");
        var result = Path.Combine(_dir, id + ".result");
        try
        {
            var exit = await LaunchAsync([.. args, "--out", output, "--result", result], result, ReadTimeout, ct);
            return (exit, exit == 0 && File.Exists(output) ? await File.ReadAllTextAsync(output, ct) : null);
        }
        finally { File.Delete(output); File.Delete(result); }
    }

    private async Task<int> AuthorizeAsync(CancellationToken ct)
    {
        // its own file, as for a read: two Settings tabs can ask at the same time
        var result = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".result");
        try { return await LaunchAsync(["--authorize", "--result", result], result, AuthorizeTimeout, ct); }
        finally { File.Delete(result); }
    }

    /// <summary>
    /// Runs the program and waits for it. A run that is cancelled or takes too long ends the program as well: LaunchServices starts it
    /// on its own, so killing <c>open</c> would leave it running (a macOS question still on screen, an answer written after the
    /// caller has gone). The program writes its process id next to its result file as it starts, for that.
    /// </summary>
    private async Task<int> LaunchAsync(string[] args, string result, TimeSpan timeout, CancellationToken ct)
    {
        var pid = result + ".pid";
        File.Delete(result);
        File.Delete(pid);
        try
        {
            await _run("/usr/bin/open", ["-W", "-n", "-a", Path.Combine(_dir, AppName), "--args", .. args], null, timeout, ct);
            return File.Exists(result) && int.TryParse((await File.ReadAllTextAsync(result, ct)).Trim(), out var exit) ? exit : -1;
        }
        catch (Exception ex) when (ex is OperationCanceledException or TimeoutException)
        {
            if (File.Exists(pid) && int.TryParse(File.ReadAllText(pid).Trim(), out var id)) _kill(id);
            throw;
        }
        finally { File.Delete(pid); }
    }

    /// <summary>Ends the calendar reader with this process id, and nothing else: the id is checked against the program's path.</summary>
    private void KillHelper(int pid)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(pid);
            var exe = Path.Combine(_dir, AppName, "Contents", "MacOS", ExeName);
            if (process.MainModule?.FileName is { } path && Path.GetFullPath(path) == Path.GetFullPath(exe)) process.Kill();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
    }

    private static string? EmbeddedSource()
    {
        using var swift = Assembly.GetExecutingAssembly().GetManifestResourceStream("calendar.swift");
        if (swift is null) return null;
        using var reader = new StreamReader(swift);
        return reader.ReadToEnd();
    }
}
