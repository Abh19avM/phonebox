using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>The Codex reading from a session log of the test's own, never the real ~/.codex.</summary>
public sealed class CodexQuotaTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("phonebox-codex-").FullName;
    private readonly string _homes = Directory.CreateTempSubdirectory("phonebox-codex-homes-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
        try { Directory.Delete(_homes, recursive: true); } catch (IOException) { }
    }

    private QuotaMonitor Agent() => new(NullLogger<QuotaMonitor>.Instance) { CodexSessionsRoot = _root };

    private static string Reading(int percent) =>
        """{"timestamp":"2026-11-16T10:00:00Z","type":"event_msg","payload":{"type":"token_count","rate_limits":{"primary":{"used_percent":"""
        + percent + ""","window_minutes":300,"resets_at":4102444800},"secondary":{"used_percent":3,"window_minutes":10080,"resets_at":4102444800}}}}""";

    private string Log(params string[] lines)
    {
        var dir = Path.Combine(_root, "2026", "11", "16");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "rollout-2026-11-16T10-00-00-test.jsonl");
        File.WriteAllText(path, string.Join("\n", lines));
        return path;
    }

    private static QuotaProvider Codex(QuotaMonitor agent) => Assert.Single(agent.Snapshot(), p => p.Id == "codex");

    [Fact]
    public void ACompleteLastReadingIsUsed()
    {
        Log("{\"type\":\"session_meta\"}", Reading(12) + "\n");
        var agent = Agent();
        agent.CodexTick();
        Assert.Null(Codex(agent).Error);
        Assert.Equal(12, Codex(agent).Limits[0].Percent);
    }

    [Fact]
    public void ALastLineCutOffMidWriteFallsBackToTheReadingBeforeIt()
    {
        // Codex was stopped, or PhoneBox read the file, while the newest reading was half written
        var torn = Reading(55);
        Log("{\"type\":\"session_meta\"}", Reading(12), torn[..(torn.Length / 2 + 40)]);
        var agent = Agent();
        agent.CodexTick();
        Assert.Null(Codex(agent).Error);
        Assert.Equal(12, Codex(agent).Limits[0].Percent);
    }

    [Fact]
    public async Task LiveQuotaOverridesLocalQuotaAndRetainsSessionDetails()
    {
        Log(Reading(12), """{"type":"turn_context","payload":{"model":"test-model","effort":"medium"}}""");
        var agent = Agent();
        agent.CodexTick();
        var live = new QuotaProvider("codex", "Codex", "Plus", [new("5-hour", 82, null, 18000, "warning")], null, 1000, null, Source: "codex-app-server");
        await agent.RefreshCodexOnceAsync(() => "fake", (_, _) => Task.FromResult(live), default);
        var result = agent.CodexSnapshot(1001)!;
        Assert.Equal(82, result.Limits[0].Percent);
        Assert.Equal("test-model", result.Codex!.Model);
        var external = live with { Source = "codexbar", Limits = [new("5-hour", 90, null, 18000, "warning")] };
        Assert.Equal(90, agent.CodexSnapshot(1001, external)!.Limits[0].Percent);
        Assert.Equal("test-model", agent.CodexSnapshot(1001, external)!.Codex!.Model);
        Assert.Equal(82, agent.CodexSnapshot(1001, external with { Error = "failed" })!.Limits[0].Percent);
        Assert.Equal(82, agent.CodexSnapshot(1001, external with { UpdatedAt = -600000 })!.Limits[0].Percent);
        await agent.RefreshCodexOnceAsync(() => "fake", (_, _) => throw new IOException("offline"), default);
        Assert.Equal(12, agent.CodexSnapshot(1002)!.Limits[0].Percent);
        Assert.Contains("local session snapshot", agent.CodexSnapshot(1002)!.Error);
        Assert.Equal("test-model", agent.CodexSnapshot(1002)!.Codex!.Model);
        Assert.Null(agent.CodexSnapshot(1002, external)!.Error);
        await agent.RefreshCodexOnceAsync(() => null, (_, _) => throw new Exception("must not run"), default);
        Assert.Equal(12, agent.CodexSnapshot(1003)!.Limits[0].Percent);
        Assert.Contains("not installed", agent.CodexSnapshot(1003)!.Error);
    }

    /// <summary>A Codex home of the test's own with a recorded reading, as an extra profile.</summary>
    private string Home(string name, int? percent)
    {
        var home = Path.Combine(_homes, name);
        var dir = Path.Combine(home, "sessions", "2026", "11", "16");
        Directory.CreateDirectory(dir);
        if (percent is { } p) File.WriteAllText(Path.Combine(dir, "rollout-2026-11-16T10-00-00-test.jsonl"), Reading(p) + "\n");
        return home;
    }

    [Fact]
    public void ExtraCodexHomesGetACardEachAndAMissingOneSaysSoOnItsOwn()
    {
        Log(Reading(12) + "\n");
        var agent = Agent();
        ClaudeCredentialDir[] homes =
        [
            new() { Label = "work", Dir = Home("work", 42) },
            new() { Label = "typo", Dir = Path.Combine(_homes, "missing") },
        ];
        agent.CodexTick();
        agent.ExtraCodexTick(homes);

        var cards = agent.Snapshot();
        Assert.Equal(12, Codex(agent).Limits.Single(l => l.Label == "5-hour").Percent); // the default card reads ~/.codex's as before
        Assert.Null(Codex(agent).Error);
        var work = Assert.Single(cards, p => p.Id == "codex@work" && p.Name == "Codex · work");
        Assert.Equal(42, work.Limits.Single(l => l.Label == "5-hour").Percent);
        var typo = Assert.Single(cards, p => p.Id == "codex@typo");
        Assert.NotNull(typo.Error);
        Assert.Empty(typo.Limits); // never another profile's reading
        Assert.DoesNotContain(_homes, JsonSerializer.Serialize(cards));

        agent.ExtraCodexTick([]);
        Assert.DoesNotContain(agent.Snapshot(), p => p.Id.StartsWith("codex@"));
    }

    [Fact]
    public async Task TheLiveLookupOfAnExtraHomeRunsWithItsOwnCodexHomeAndFailsOnItsOwnCard()
    {
        Log(Reading(12) + "\n");
        var agent = Agent();
        var workHome = Home("work", null);
        var brokenHome = Home("broken", null);
        agent.CodexTick();
        agent.ExtraCodexTick([new() { Label = "work", Dir = workHome }, new() { Label = "broken", Dir = brokenHome }]);
        var before = Environment.GetEnvironmentVariable("CODEX_HOME");
        var asked = new List<string?>();
        Task<QuotaProvider> Read(System.Diagnostics.ProcessStartInfo start, CancellationToken ct)
        {
            var home = start.Environment["CODEX_HOME"];
            asked.Add(home);
            if (home != workHome) throw new IOException("signed out");
            return Task.FromResult(new QuotaProvider("codex", "Codex", "Pro", [new("5-hour", 82, null, 18000, "warning")], null,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), null, Source: "codex-app-server"));
        }

        await agent.ExtraCodexLiveTickAsync(() => "codex", Read, 1_000_000, default);
        Assert.Equal([workHome, brokenHome], asked);
        Assert.Equal(before, Environment.GetEnvironmentVariable("CODEX_HOME")); // set for the child process only

        var cards = agent.Snapshot();
        Assert.Equal(82, Assert.Single(cards, p => p.Id == "codex@work").Limits.Single().Percent);
        var broken = Assert.Single(cards, p => p.Id == "codex@broken");
        Assert.Contains("Live Codex quota unavailable", broken.Error);
        Assert.Empty(broken.Limits); // neither work's live reading nor the default one stands in
        Assert.Equal(12, Codex(agent).Limits.Single(l => l.Label == "5-hour").Percent);
        Assert.Null(Codex(agent).Error); // and the default card doesn't carry another profile's failure

        // each home keeps its own schedule: the failed one is retried after its back-off, the good one after 3 minutes
        await agent.ExtraCodexLiveTickAsync(() => "codex", Read, 1_000_000 + 60_000, default);
        Assert.Equal(2, asked.Count);
        await agent.ExtraCodexLiveTickAsync(() => "codex", Read, 1_000_000 + QuotaMonitor.CodexLiveBackoffMs(1), default);
        Assert.Equal([workHome, brokenHome, brokenHome], asked);
        await agent.ExtraCodexLiveTickAsync(() => "codex", Read, 1_000_000 + QuotaMonitor.CodexLiveIntervalMs, default);
        Assert.Equal([workHome, brokenHome, brokenHome, workHome], asked);
        // a refresh from the phone re-reads every home at once, back-off or not
        await agent.ExtraCodexLiveTickAsync(() => "codex", Read, 1_000_000 + QuotaMonitor.CodexLiveIntervalMs, default, woken: true);
        Assert.Equal([workHome, brokenHome, brokenHome, workHome, workHome, brokenHome], asked);

        // a home removed after a good reading doesn't keep showing that reading
        Directory.Delete(workHome, true);
        agent.ExtraCodexTick([new() { Label = "work", Dir = workHome }, new() { Label = "broken", Dir = brokenHome }]);
        await agent.ExtraCodexLiveTickAsync(() => "codex", Read, 1_000_000 + QuotaMonitor.CodexLiveIntervalMs, default, woken: true);
        var gone = Assert.Single(agent.Snapshot(), p => p.Id == "codex@work");
        Assert.Empty(gone.Limits);
        Assert.NotNull(gone.Error);
    }

    [Fact]
    public void ALockedLogKeepsTheLastReading()
    {
        if (!OperatingSystem.IsWindows()) return; // FileShare.None only locks other readers on Windows
        var path = Log("{\"type\":\"session_meta\"}", Reading(12) + "\n");
        var agent = Agent();
        agent.CodexTick();
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            agent.CodexTick();
        Assert.Equal(12, Codex(agent).Limits[0].Percent);
    }
}
