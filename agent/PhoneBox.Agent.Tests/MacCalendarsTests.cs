using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>
/// The calendars of this Mac: the reader app is built once, always started through LaunchServices, asked for access only on the
/// settings page's click, and its events reach the calendar snapshot like a feed's. A fake runner stands in for the build tools and
/// for the reader itself.
/// </summary>
public sealed class MacCalendarsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pb-calendar-" + Guid.NewGuid());
    private readonly List<(string File, string[] Args)> _calls = [];
    private int _access = 0;         // what the reader answers: 0 allowed, 3 not allowed, 5 not decided yet
    private int _authorizeAnswer = 0; // what the person answers macOS's question
    private string? _swiftc = "/Library/Developer/CommandLineTools/usr/bin/swiftc";
    private object _calendars = new[] { new { id = "B", title = "Work", account = "Exchange", color = "#ff0000" }, new { id = "A", title = "Home", account = "iCloud", color = "#00ff00" } };
    private object _events = Array.Empty<object>();

    public MacCalendarsTests()
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(_dir);
        else Directory.CreateDirectory(_dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private static string After(IReadOnlyList<string> args, string flag) => args[args.ToList().IndexOf(flag) + 1];

    private Task<(int, string)> Run(string file, IReadOnlyList<string> args, string? stdin, TimeSpan timeout, CancellationToken ct)
    {
        _calls.Add((file, [.. args]));
        if (file == "/usr/bin/xcrun") { Directory.CreateDirectory(Path.GetDirectoryName(args[^1])!); File.WriteAllText(args[^1], "binary"); }
        if (file.EndsWith("/iconutil")) File.WriteAllText(args[^1], "icns");
        if (file == "/usr/bin/open")
        {
            int exit;
            if (args.Contains("--authorize")) { exit = _authorizeAnswer; if (exit == 0) _access = 0; }
            else
            {
                exit = _access;
                if (exit == 0) File.WriteAllText(After(args, "--out"), JsonSerializer.Serialize(args.Contains("--calendars") ? _calendars : _events));
            }
            File.WriteAllText(After(args, "--result"), exit.ToString());
        }
        return Task.FromResult((0, ""));
    }

    private MacCalendars Reader(bool supported = true) => new(_dir, Run, () => _swiftc, () => "// swift", () => [1, 2, 3], supported);

    private string[] Launches() => _calls.Where(c => c.File == "/usr/bin/open").Select(c => string.Join(' ', c.Args.SkipWhile(a => a != "--args").Skip(1).TakeWhile(a => !a.StartsWith("--out") && !a.StartsWith("--result")))).ToArray();

    [Fact]
    public void OnlyMacCalendarAddressesNameACalendar()
    {
        Assert.Equal("ABC-1", MacCalendarSource.IdOf("mac-calendar:ABC-1"));
        Assert.Equal("ABC-1", MacCalendarSource.IdOf("  MAC-CALENDAR: ABC-1 "));
        Assert.Null(MacCalendarSource.IdOf("mac-calendar:"));
        Assert.Null(MacCalendarSource.IdOf("https://example.com/mac-calendar:x.ics"));
        Assert.Null(MacCalendarSource.IdOf(null));
    }

    [Fact]
    public async Task TheCalendarsAreListedByAccountThroughLaunchServices()
    {
        var list = await Reader().ListAsync(ask: true, CancellationToken.None);
        Assert.Equal(MacCalendars.Allowed, list.State);
        Assert.Equal(["Work", "Home"], list.Calendars.Select(c => c.Title)); // by account: Exchange, then iCloud
        Assert.Equal("#00ff00", list.Calendars[1].Color);
        Assert.Contains(_calls, c => c.File == "/usr/bin/xcrun" && c.Args.Contains("swiftc"));
        var open = _calls.Single(c => c.File == "/usr/bin/open");
        Assert.Equal(["-W", "-n", "-a", Path.Combine(_dir, MacCalendars.AppName), "--args", "--calendars"], open.Args.Take(6));
        Assert.Empty(Directory.GetFiles(_dir, "*.json")); // the answer files are not left behind
        Assert.Empty(Directory.GetFiles(_dir, "*.result"));
    }

    [Fact]
    public async Task TheAppIsBuiltOnceAndAgainOnlyWhenItChanges()
    {
        var reader = Reader();
        await reader.ListAsync(ask: false, CancellationToken.None);
        await reader.ListAsync(ask: false, CancellationToken.None);
        Assert.Single(_calls, c => c.File == "/usr/bin/xcrun");
        Assert.Contains("NSCalendarsFullAccessUsageDescription", File.ReadAllText(Path.Combine(_dir, MacCalendars.AppName, "Contents", "Info.plist")));
        await new MacCalendars(_dir, Run, () => _swiftc, () => "// swift v2", () => [1, 2, 3], true).ListAsync(ask: false, CancellationToken.None);
        Assert.Equal(2, _calls.Count(c => c.File == "/usr/bin/xcrun"));
    }

    [Fact]
    public async Task MacOSAsksOnlyWhenTheSettingsPageAsks()
    {
        _access = 5;
        var quiet = await Reader().ListAsync(ask: false, CancellationToken.None);
        Assert.Equal(MacCalendars.Undecided, quiet.State);
        Assert.DoesNotContain("--authorize", Launches());
        var asked = await Reader().ListAsync(ask: true, CancellationToken.None);
        Assert.Equal(MacCalendars.Allowed, asked.State);
        Assert.Equal(["--calendars", "--calendars", "--authorize", "--calendars"], Launches());
    }

    [Fact]
    public async Task ARefusalSaysWhereToAllowIt()
    {
        _access = 5;
        _authorizeAnswer = 3;
        var list = await Reader().ListAsync(ask: true, CancellationToken.None);
        Assert.Equal(MacCalendars.NotAllowed, list.State);
        Assert.Contains("Privacy & Security", list.Why);
        Assert.Empty(list.Calendars);
    }

    [Fact]
    public async Task WithoutTheCompilerOrOutsideMacOSThereIsNothingToRead()
    {
        _swiftc = null;
        var noTools = await Reader().ListAsync(ask: true, CancellationToken.None);
        Assert.Equal(MacCalendars.Unavailable, noTools.State);
        Assert.Contains("command line tools", noTools.Why);
        var elsewhere = await Reader(supported: false).ListAsync(ask: true, CancellationToken.None);
        Assert.Equal("only on macOS", elsewhere.Why);
        Assert.DoesNotContain(_calls, c => c.File == "/usr/bin/open");
    }

    [Fact]
    public async Task EventsAreAskedForTheChosenCalendarsAndTheWindow()
    {
        _events = new object[] { new { calendar = "A", title = "Standup", start = 1000, end = 2000, allDay = false, location = "Room 1" } };
        var events = await Reader().EventsAsync(["A", "B"], 100, 900_000, CancellationToken.None);
        Assert.Equal("Standup", Assert.Single(events).Title);
        Assert.Equal(["--events 100 900000 A B"], Launches());
    }

    [Fact]
    public async Task EventsWithoutAccessFailWithTheReason()
    {
        _access = 3;
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Reader().EventsAsync(["A"], 0, 1, CancellationToken.None));
        Assert.Contains("System Settings", ex.Message);
        Assert.Empty(await Reader().EventsAsync([], 0, 1, CancellationToken.None)); // nothing chosen: the reader is not started
    }

    [Fact]
    public void AMacCalendarsEventsTakeTheSourcesNameAndColour()
    {
        var events = CalendarMonitor.MacEvents([
            new("A", "Standup", 1000, 2000, false, "Room 1"),
            new("B", "Other calendar", 1000, 2000, false, null),
            new("A", "Holiday", 0, 86_400_000, true, " "),
            new("A", "Broken", 2000, 1000, false, null),
        ], "A", "Work", "#123456", "src");
        Assert.Equal(["Standup", "Holiday"], events.Select(e => e.Title));
        Assert.All(events, e => { Assert.Equal("Work", e.Calendar); Assert.Equal("#123456", e.Color); Assert.Equal("src", e.Source); });
        Assert.Null(events[1].Location);
        Assert.True(events[1].AllDay);
    }

    [Fact]
    public async Task TheMonitorReadsTheMacCalendarsInOneRunAndKeepsTheLastGoodEventsOnAFailure()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _events = new object[] { new { calendar = "A", title = "Standup", start = now + 60_000, end = now + 120_000, allDay = false } };
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, """{"calendars":[{"name":"Work","url":"mac-calendar:A","color":"#123456"},{"name":"Home","url":"mac-calendar:B"}]}""");
        var cfg = new ConfigStore(path);
        using var monitor = new CalendarMonitor(cfg, NullLogger<CalendarMonitor>.Instance, Reader());
        await monitor.StartAsync(CancellationToken.None);
        await WaitFor(() => monitor.Snapshot().Updated > 0);
        var snap = monitor.Snapshot();
        Assert.Equal("Standup", Assert.Single(snap.Events).Title);
        Assert.Equal("Work", snap.Events[0].Calendar);
        Assert.Empty(snap.Errors);
        Assert.Single(Launches(), l => l.StartsWith("--events"));
        await monitor.StopAsync(CancellationToken.None);
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++) await Task.Delay(25);
        Assert.True(condition());
    }

    [Fact]
    public async Task EachAuthorizationHasItsOwnResultFile()
    {
        _access = 5;
        await Reader().ListAsync(ask: true, CancellationToken.None);
        _access = 5;
        await Reader().ListAsync(ask: true, CancellationToken.None);
        var files = _calls.Where(c => c.File == "/usr/bin/open" && c.Args.Contains("--authorize")).Select(c => After(c.Args, "--result")).ToList();
        Assert.Equal(2, files.Count);
        Assert.NotEqual(files[0], files[1]);
        Assert.Empty(Directory.GetFiles(_dir, "*.result"));
    }

    [Fact]
    public async Task AReadThatTimesOutEndsTheReaderItself()
    {
        var killed = new List<int>();
        Task<(int, string)> Hung(string file, IReadOnlyList<string> args, string? stdin, TimeSpan timeout, CancellationToken ct)
        {
            if (file != "/usr/bin/open") return Run(file, args, stdin, timeout, ct);
            File.WriteAllText(After(args, "--result") + ".pid", "4242"); // as the reader writes it when it starts
            throw new TimeoutException("open timed out");
        }
        var reader = new MacCalendars(_dir, Hung, () => _swiftc, () => "// swift", () => [1, 2, 3], true, killed.Add);
        await Assert.ThrowsAsync<TimeoutException>(() => reader.ListAsync(ask: false, CancellationToken.None));
        Assert.Equal([4242], killed);
        Assert.Empty(Directory.GetFiles(_dir, "*.pid"));
        Assert.Empty(Directory.GetFiles(_dir, "*.json"));
    }

    [Fact]
    public void ElsewhereTheSettingsPageIsToldOnlyOnMacOS()
    {
        Assert.Equal(MacCalendarSource.Unavailable, MacCalendarSource.NotHere.State);
        Assert.Empty(MacCalendarSource.NotHere.Calendars);
    }
}
