using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>The Kiro session reader, over files shaped like the ones Kiro writes under ~/.kiro.</summary>
public sealed class KiroSessionTests : IDisposable
{
    private readonly string _home = Path.Combine(Path.GetTempPath(), "pb-kiro-" + Guid.NewGuid());
    private readonly SessionMonitor _monitor = new(NullLogger<SessionMonitor>.Instance);
    private const string Id = "sess_53960cfb-5929-4048-956f-8b3204f08a30";

    public void Dispose()
    {
        try { Directory.Delete(_home, true); } catch (IOException) { }
    }

    private static string Iso(DateTimeOffset t) => t.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ");

    /// <summary>A session folder: its record, its log lines and, with a pid, the lease a running Kiro holds.</summary>
    private string Session(string id, string title, IEnumerable<string> lines, int? leasePid = 4242, string workspace = @"c:\Users\me\Code\phonebox", string model = "auto")
    {
        var dir = Path.Combine(_home, "sessions", "bcefc3c07c6827b8", id);
        Directory.CreateDirectory(dir);
        var now = DateTimeOffset.UtcNow;
        File.WriteAllText(Path.Combine(dir, "session.json"), JsonSerializer.Serialize(new
        {
            schemaVersion = "1.0.0",
            id,
            title,
            agentMode = "vibe",
            workspacePaths = new[] { workspace },
            createdAt = Iso(now.AddHours(-1)),
            lastModifiedAt = Iso(now.AddMinutes(-1)),
            modelId = model,
            status = "in_progress",
        }));
        File.WriteAllLines(Path.Combine(dir, "messages.jsonl"), lines);
        if (leasePid is { } pid)
        {
            Directory.CreateDirectory(Path.Combine(_home, "session-leases"));
            File.WriteAllText(Path.Combine(_home, "session-leases", id + ".lease"),
                "{\"v\":1,\"pid\":" + pid + ",\"parentPid\":1,\"instanceId\":\"x\",\"hostId\":\"H\",\"acquiredAt\":\"" + Iso(now) + "\",\"token\":\"secret-token\",\"clientName\":\"kiro-ide\"}");
        }
        return dir;
    }

    private static string Line(DateTimeOffset at, string payloadJson, string? id = null) =>
        "{\"id\":\"" + (id ?? Guid.NewGuid().ToString()) + "\",\"timestamp\":\"" + Iso(at) + "\",\"payload\":" + payloadJson + "}";

    private static string TurnStart(DateTimeOffset at) => Line(at, "{\"type\":\"turn_start\",\"executionId\":\"e1\",\"turnId\":\"e1\"}");
    private static string TurnEnd(DateTimeOffset at) => Line(at, "{\"type\":\"turn_end\",\"stopReason\":\"end_turn\",\"executionId\":\"e1\"}");
    private static string User(DateTimeOffset at, string text) => Line(at, "{\"type\":\"user\",\"content\":" + JsonSerializer.Serialize(text) + ",\"documents\":[],\"images\":[]}");
    private static string ToolCall(DateTimeOffset at, string callId, string tool, string argsJson) =>
        Line(at, "{\"type\":\"tool_call\",\"toolCallId\":\"" + callId + "\",\"toolName\":\"" + tool + "\",\"args\":" + argsJson + ",\"status\":\"pending\",\"title\":\"Run\"}");
    private static string Credits(DateTimeOffset at, double main) =>
        Line(at, "{\"type\":\"session_metadata\",\"key\":\"creditSplit\",\"value\":{\"main\":" + main.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"delegated\":1.5,\"auxiliary\":0.25},\"executionId\":\"\"}");
    private static string Context(DateTimeOffset at, double pct) =>
        Line(at, "{\"type\":\"session_metadata\",\"key\":\"contextUsage\",\"value\":{\"usagePercentage\":" + pct.ToString(System.Globalization.CultureInfo.InvariantCulture) + "},\"executionId\":\"e1\"}");
    private static string Pending(DateTimeOffset at, string callId) =>
        Line(at, "{\"type\":\"pending_interaction\",\"interactionType\":\"tool_approval\",\"toolCallId\":\"" + callId + "\",\"question\":\"run it?\",\"options\":[]}");
    private static string Resolved(DateTimeOffset at, string callId) =>
        Line(at, "{\"type\":\"interaction_resolved\",\"toolCallId\":\"" + callId + "\",\"outcome\":\"selected\",\"selectedOption\":\"accept\"}");

    [Fact]
    public void AnOpenTurnOfALeasedSessionIsWorking()
    {
        var now = DateTimeOffset.UtcNow;
        Session(Id, "Soporte nativo de Kiro", [
            User(now.AddMinutes(-3), "hola"),
            TurnStart(now.AddMinutes(-3)),
            ToolCall(now.AddMinutes(-2), "t1", "read_file", "{\"path\":\"a.cs\"}"),
            Credits(now.AddMinutes(-1), 88.07),
            Context(now.AddMinutes(-1), 37.5177),
        ]);

        var s = Assert.Single(_monitor.ReadKiro(_home, titles: true, isAlive: _ => true));
        Assert.Equal("kiro:" + Id, s.Id);
        Assert.Equal("kiro", s.Tool);
        Assert.Equal("busy", s.Status);
        Assert.Equal("Soporte nativo de Kiro", s.Title);
        Assert.Equal("phonebox", s.Project);
        Assert.Equal("read_file", s.LastTool);
        Assert.Equal(89.82, s.Credits); // main + delegated + auxiliary
        Assert.Equal(37.5, s.ContextPercent);
        Assert.Equal("Auto", s.Model);
        Assert.Equal(4242, s.Pid);
        Assert.NotNull(s.TurnStartedAt);
    }

    [Fact]
    public void APendingApprovalIsWaitingUntilItIsResolved()
    {
        var now = DateTimeOffset.UtcNow;
        Session(Id, "t", [TurnStart(now.AddMinutes(-2)), ToolCall(now.AddMinutes(-2), "t1", "execute_pwsh", "{\"command\":\"ls\"}"), Pending(now.AddMinutes(-1), "t1")]);
        var waiting = Assert.Single(_monitor.ReadKiro(_home, isAlive: _ => true));
        Assert.Equal("waiting", waiting.Status);
        Assert.Equal("approval", waiting.WaitingFor);

        var monitor = new SessionMonitor(NullLogger<SessionMonitor>.Instance);
        Session(Id, "t", [TurnStart(now.AddMinutes(-2)), Pending(now.AddMinutes(-1), "t1"), Resolved(now.AddSeconds(-30), "t1")]);
        Assert.Equal("busy", Assert.Single(monitor.ReadKiro(_home, isAlive: _ => true)).Status);
    }

    [Fact]
    public void AClosedTurnIsIdleAndAGoneProcessIsNeverBusy()
    {
        var now = DateTimeOffset.UtcNow;
        Session(Id, "t", [TurnStart(now.AddMinutes(-5)), TurnEnd(now.AddMinutes(-4))]);
        Assert.Equal("idle", Assert.Single(_monitor.ReadKiro(_home, isAlive: _ => true)).Status);

        // the log still has an open turn, but the Kiro that held the session is gone
        var monitor = new SessionMonitor(NullLogger<SessionMonitor>.Instance);
        Session(Id, "t", [TurnStart(now.AddMinutes(-1))]);
        var s = Assert.Single(monitor.ReadKiro(_home, isAlive: _ => false));
        Assert.Equal("idle", s.Status);
        Assert.Null(s.Pid);
    }

    [Fact]
    public void WithoutSharedTitlesNoTitleIsReadAndTheRowUsesTheFolderAndAShortId()
    {
        var now = DateTimeOffset.UtcNow;
        Session(Id, "A private chat title", [TurnStart(now), TurnEnd(now)]);
        var s = Assert.Single(_monitor.ReadKiro(_home, titles: false, isAlive: _ => true));
        Assert.Null(s.Title);
        Assert.Equal("phonebox-f08a30", s.Name);
        Assert.DoesNotContain("private", s.Name + s.Project, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ThePlaceholderTitleOfANewSessionIsNoTitle()
    {
        Session(Id, "New Session", []);
        Assert.Null(Assert.Single(_monitor.ReadKiro(_home, titles: true, isAlive: _ => true)).Title);
    }

    [Fact]
    public void AnOldSessionWithoutALeaseIsLeftOut()
    {
        var dir = Session(Id, "t", [], leasePid: null);
        var old = DateTime.UtcNow.AddDays(-2);
        File.SetLastWriteTimeUtc(Path.Combine(dir, "session.json"), old);
        File.SetLastWriteTimeUtc(Path.Combine(dir, "messages.jsonl"), old);
        Assert.Empty(_monitor.ReadKiro(_home, isAlive: _ => true));
    }

    [Fact]
    public void TheLeaseTokenIsNeverKept()
    {
        Session(Id, "t", []);
        var leases = SessionMonitor.KiroLeases(Path.Combine(_home, "session-leases"));
        Assert.Equal(4242, leases[Id]);
        var s = Assert.Single(_monitor.ReadKiro(_home, isAlive: _ => true));
        Assert.DoesNotContain("secret-token", JsonSerializer.Serialize(s));
    }

    [Fact]
    public void TheFolderOfAShownSessionIsKnownAndAnyOtherIdIsNot()
    {
        var dir = Session(Id, "t", []);
        _ = _monitor.ReadKiro(_home, isAlive: _ => true).ToList();
        Assert.Equal(dir, _monitor.KiroSessionDir(Id));
        Assert.Null(_monitor.KiroSessionDir("sess_00000000-0000-0000-0000-000000000000"));
        _monitor.ClearKiroCache();
        Assert.Null(_monitor.KiroSessionDir(Id));
    }

    [Fact]
    public void ALogWithoutTurnMarkersIsWorkingOnlyWhileItIsStillWritten()
    {
        var now = DateTimeOffset.UtcNow;
        var record = JsonSerializer.Serialize(new { id = Id, workspacePaths = new[] { @"c:\Code\phonebox" }, createdAt = Iso(now.AddHours(-1)) });
        var lastWrite = now.AddSeconds(-30).ToUnixTimeMilliseconds();
        var parsed = SessionMonitor.ParseKiro(record, [ToolCall(now.AddSeconds(-30), "t1", "read_file", "{\"path\":\"a.cs\"}")], titles: false, lastWrite);
        Assert.NotNull(parsed);
        Assert.Null(parsed!.TurnMarker);

        // the same cached parse answers differently as time goes on: the fallback is worked out at each poll
        Assert.True(parsed.TurnOpenAt(now.ToUnixTimeMilliseconds()));
        Assert.False(parsed.TurnOpenAt(now.AddMinutes(5).ToUnixTimeMilliseconds()));

        // with a marker, the marker decides whatever the clock says
        var closed = SessionMonitor.ParseKiro(record, [TurnStart(now.AddMinutes(-2)), TurnEnd(now.AddSeconds(-30))], titles: false, lastWrite);
        Assert.False(closed!.TurnOpenAt(now.ToUnixTimeMilliseconds()));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"yes\"")]
    [InlineData("{}")]
    public void ANullOrInvalidKiroSwitchReadsAsOff(string value)
    {
        var json = "{\"sessions\":" + value + ",\"shareSessionTitles\":" + value + ",\"shareConversation\":" + value + "}";
        var kiro = JsonSerializer.Deserialize<KiroConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(kiro);
        Assert.False(kiro!.Sessions);
        Assert.False(kiro.ShareSessionTitles);
        Assert.False(kiro.ShareConversation);

        var on = JsonSerializer.Deserialize<KiroConfig>("{\"sessions\":true,\"shareSessionTitles\":true,\"shareConversation\":true}",
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.True(on!.Sessions && on.ShareSessionTitles && on.ShareConversation);
    }

    [Fact]
    public void ALineTypeIsReadWithoutParsingTheLine()
    {
        var huge = Line(DateTimeOffset.UtcNow, "{\"type\":\"tool_result\",\"toolCallId\":\"t1\",\"content\":\"" + new string('x', 200_000) + "\"}");
        Assert.Equal("tool_result", SessionMonitor.KiroLineType(huge));
        Assert.Null(SessionMonitor.KiroLineType("not json at all"));
    }
}
