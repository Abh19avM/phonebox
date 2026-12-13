using System.Text;
using Microsoft.Extensions.Logging;
using PhoneBox.Agent;
using Xunit;

/// <summary>
/// A damaged browsers.json (#1656 review) must never stop the agent or a request: it is logged once, read as "no paired
/// browsers", kept aside as browsers.json.bad, and the next pairing is saved to a fresh file.
/// </summary>
public sealed class BrowserSessionsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pb-browser-store-" + Guid.NewGuid());
    private string File_ => Path.Combine(_dir, "browsers.json");

    public BrowserSessionsStoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private sealed class Capture : ILogger
    {
        public readonly List<string> Warnings = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Warning) Warnings.Add(formatter(state, exception));
        }
    }

    private static string Good(string id, string key, string name = "Tablet") =>
        "{\"id\":\"" + id + "\",\"name\":\"" + name + "\",\"created\":1,\"lastSeen\":2,\"keyHash\":\"" + BrowserSessions.Hash(key) + "\"}";

    public static TheoryData<string, string> WholeFileBad => new()
    {
        { "empty", "" },
        { "whitespace", "  \r\n " },
        { "not json", "{ this is not json" },
        { "truncated", "[{\"id\":\"a\",\"keyHash\":" },
        { "null", "null" },
        { "object not list", "{\"id\":\"a\"}" },
        { "string", "\"browsers\"" },
        { "number", "42" },
        { "binary", "\u0000\u0001\u0002\uFFFD" },
    };

    [Theory]
    [MemberData(nameof(WholeFileBad))]
    public void AFileThatIsNotAListOfBrowsersMeansNoBrowsersAndKeepsTheFileAside(string name, string content)
    {
        _ = name;
        File.WriteAllText(File_, content);
        var log = new Capture();
        var sessions = new BrowserSessions(File_, log);
        Assert.Equal(0, sessions.Count);
        Assert.Single(log.Warnings);
        Assert.Equal(content, File.ReadAllText(File_ + ".bad"));
        Assert.False(File.Exists(File_));
        Assert.Null(sessions.Find("anything", 5));
        Assert.False(sessions.Revoke("a"));
        Assert.Empty(sessions.List());
        AssertSavingWorks(sessions);
        Assert.Equal(content, File.ReadAllText(File_ + ".bad"));
    }

    private void AssertSavingWorks(BrowserSessions sessions)
    {
        var (id, key) = sessions.Add("New", 10);
        var again = new BrowserSessions(File_);
        Assert.Equal(id, again.Find(key, 11));
    }

    [Fact]
    public void AnOversizedFileIsNotReadAndIsKeptAside()
    {
        File.WriteAllText(File_, "[" + new string(' ', (int)BrowserSessions.MaxFileBytes + 10) + "]");
        var log = new Capture();
        var sessions = new BrowserSessions(File_, log);
        Assert.Equal(0, sessions.Count);
        Assert.Single(log.Warnings);
        Assert.True(File.Exists(File_ + ".bad"));
        AssertSavingWorks(sessions);
    }

    [Fact]
    public void AFileThatCannotBeReadMeansNoBrowsersAndNeverStopsTheAgent()
    {
        // A locked file: it can be neither read nor moved aside. Nothing throws, and nothing overwrites it.
        File.WriteAllText(File_, "[" + Good("a", "k") + "]");
        var log = new Capture();
        using (new FileStream(File_, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            if (!OperatingSystem.IsWindows()) return; // Unix has advisory locks only: this shape is Windows-specific
            var sessions = new BrowserSessions(File_, log);
            Assert.Equal(0, sessions.Count);
            Assert.Single(log.Warnings);
            var (_, key) = sessions.Add("Tablet", 5);
            Assert.NotNull(sessions.Find(key, 6)); // works in memory for this run
            Assert.Single(log.Warnings); // and logs nothing more: saving is off, not failing
        }
        Assert.Contains("\"id\":\"a\"", File.ReadAllText(File_));
    }

    [Fact]
    public void AFileThatIsADirectoryMeansNoBrowsers()
    {
        Directory.CreateDirectory(File_);
        var sessions = new BrowserSessions(File_, new Capture());
        Assert.Equal(0, sessions.Count);
        Assert.Null(sessions.Find("x", 1));
        AssertSavingWorks(sessions);
        Assert.True(Directory.Exists(File_ + ".bad"));
    }

    [Theory]
    [InlineData("\"keyHash\":null")]
    [InlineData("\"id\":null")]
    [InlineData("\"id\":\"\"")]
    [InlineData("\"id\":\"" + "x123456789x123456789x123456789x123" + "\"")] // 34 chars
    [InlineData("\"keyHash\":\"short\"")]
    [InlineData("\"id\":5")]
    [InlineData("\"created\":\"yesterday\"")]
    [InlineData("\"lastSeen\":{}")]
    [InlineData("\"name\":[1]")]
    public void OneBadEntryIsDroppedTheGoodOnesStayAndTheOriginalIsKept(string badField)
    {
        var key = "good-key";
        var bad = "{\"id\":\"bad\",\"name\":\"x\",\"created\":1,\"lastSeen\":2,\"keyHash\":\"" + BrowserSessions.Hash("other") + "\"," + badField + "}";
        // A later duplicate field wins in System.Text.Json, so the bad value is what is read.
        var content = "[" + Good("good", key) + "," + bad + ",null,7,\"s\",[]]";
        File.WriteAllText(File_, content);
        var log = new Capture();
        var sessions = new BrowserSessions(File_, log);
        Assert.Equal("good", sessions.Find(key, 5));
        Assert.Equal(1, sessions.Count);
        Assert.Single(log.Warnings);
        Assert.Equal(content, File.ReadAllText(File_ + ".bad"));
        // The cleaned list was written once, so the next start is quiet and does not copy again.
        var quiet = new Capture();
        Assert.Equal("good", new BrowserSessions(File_, quiet).Find(key, 6));
        Assert.Empty(quiet.Warnings);
        Assert.Single(Directory.GetFiles(_dir, "browsers.json.bad*"));
    }

    [Fact]
    public void AnEarlierBadFileIsNeverOverwritten()
    {
        File.WriteAllText(File_ + ".bad", "first");
        File.WriteAllText(File_, "garbage");
        _ = new BrowserSessions(File_, new Capture());
        Assert.Equal("first", File.ReadAllText(File_ + ".bad"));
        Assert.Equal("garbage", File.ReadAllText(File_ + ".bad.2"));
    }

    [Fact]
    public void MoreThanTheLimitKeepsTheFirstOnesAndTheOriginal()
    {
        var entries = Enumerable.Range(0, BrowserSessions.MaxBrowsers + 3).Select(i => Good("id" + i, "key" + i));
        var content = "[" + string.Join(",", entries) + "]";
        File.WriteAllText(File_, content);
        var sessions = new BrowserSessions(File_, new Capture());
        Assert.Equal(BrowserSessions.MaxBrowsers, sessions.Count);
        Assert.Equal(content, File.ReadAllText(File_ + ".bad"));
    }

    [Fact]
    public void DuplicateIdsKeepTheFirst()
    {
        File.WriteAllText(File_, "[" + Good("same", "k1") + "," + Good("same", "k2") + "]");
        var sessions = new BrowserSessions(File_, new Capture());
        Assert.Equal(1, sessions.Count);
        Assert.Equal("same", sessions.Find("k1", 1));
        Assert.Null(sessions.Find("k2", 1));
    }

    [Fact]
    public void AGoodFileWithABomAndNoLoggerLoadsAndIsNotMovedAside()
    {
        File.WriteAllBytes(File_, [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes("[" + Good("a", "k") + "]")]);
        var log = new Capture();
        var sessions = new BrowserSessions(File_, log);
        Assert.Equal("a", sessions.Find("k", 1));
        Assert.Empty(log.Warnings);
        Assert.False(File.Exists(File_ + ".bad"));
    }

    [Fact]
    public void AFailingSaveNeverThrowsAndLogsOnce()
    {
        var log = new Capture();
        var failing = new BrowserSessions(Path.Combine(_dir, "no-such-dir", "browsers.json"), log);
        var (id, key) = failing.Add("A", 1);
        failing.Add("B", 2);
        Assert.Equal(id, failing.Find(key, 3));
        Assert.True(failing.Revoke(id));
        Assert.Single(log.Warnings);
    }

    [Fact]
    public void ARevokeSignalsOpenStreamsSoTheRevokedOneEndsAtOnce()
    {
        var (id, _) = new BrowserSessions(Path.Combine(_dir, "signal.json"), new Capture()).Add("A", 1);
        var sessions = new BrowserSessions(Path.Combine(_dir, "signal.json"), new Capture());
        var poked = 0;
        void On() => Interlocked.Increment(ref poked);
        StateSignal.Changed += On;
        try
        {
            var before = StateSignal.Version;
            Assert.True(sessions.Revoke(id));
            Assert.True(poked >= 1);
            Assert.True(StateSignal.Version > before);
        }
        finally { StateSignal.Changed -= On; }
    }
}
