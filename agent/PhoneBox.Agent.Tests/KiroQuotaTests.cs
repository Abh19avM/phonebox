using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>Kiro's plan usage, from the usage answer the Kiro IDE writes to its own client log.</summary>
public sealed class KiroQuotaTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pb-kiroq-" + Guid.NewGuid());

    public void Dispose()
    {
        try { Directory.Delete(_root, true); } catch (IOException) { }
    }

    // shaped like the IDE's own log line (q-client.log)
    private const string Answer = "{\"clientName\":\"CodeWhispererRuntimeClient\",\"commandName\":\"GetUsageLimitsCommand\","
        + "\"input\":{\"profileArn\":\"arn:aws:codewhisperer:eu-central-1:1:profile/X\",\"origin\":\"AI_EDITOR\",\"resourceType\":\"AGENTIC_REQUEST\"},"
        + "\"output\":{\"nextDateReset\":\"2027-01-01T00:00:00.000Z\",\"usageBreakdownList\":[{\"currentUsage\":1154,\"currentOverages\":0,\"usageLimit\":5000,"
        + "\"overageCharges\":0,\"currency\":\"USD\",\"resourceType\":\"CREDIT\",\"displayName\":\"Credit\",\"displayNamePlural\":\"Credits\","
        + "\"currentUsageWithPrecision\":1154.02,\"currentOveragesWithPrecision\":0,\"usageLimitWithPrecision\":5000,\"unit\":\"INVOCATIONS\","
        + "\"overageRate\":0.04,\"nextDateReset\":\"2027-01-01T00:00:00.000Z\",\"overageCap\":10000,\"bonuses\":[],\"overageCredits\":[]}],"
        + "\"subscriptionInfo\":{\"type\":\"Q_DEVELOPER_STANDALONE_PRO_MAX\",\"subscriptionTitle\":\"KIRO PRO MAX\"},"
        + "\"overageConfiguration\":{\"overageStatus\":\"DISABLED\"},\"userInfo\":{\"userId\":\"d-1.2\"}}}";

    private string Log(string session, string window, params string[] lines)
    {
        var dir = Path.Combine(_root, session, window, "exthost", "kiro.kiroAgent");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "q-client.log");
        File.WriteAllLines(path, lines);
        return path;
    }

    [Fact]
    public void TheCreditsUsedOfTheLimitAreTheShareAndThePlanIsNamed()
    {
        var r = KiroQuota.Parse(Answer, 123);
        Assert.NotNull(r);
        var limit = Assert.Single(r!.Value.Limits);
        Assert.Equal("Credits", limit.Label);
        Assert.Equal(23.1, limit.Percent);
        Assert.Equal(DateTimeOffset.Parse("2027-01-01T00:00:00Z").ToUnixTimeMilliseconds(), limit.ResetsAt);
        Assert.Equal("normal", limit.Severity);
        Assert.Equal("KIRO PRO MAX", r.Value.Plan);
        Assert.Equal("1154 / 5000 credits", r.Value.Extra);
        Assert.Equal(123, r.Value.FetchedAt);
    }

    [Fact]
    public void AnAnswerWithoutUsageOrPlanIsNotAReading()
    {
        Assert.Null(KiroQuota.Parse("{\"commandName\":\"GetUsageLimitsCommand\",\"output\":{}}", 0));
        Assert.Null(KiroQuota.Parse("not json", 0));
    }

    [Fact]
    public void TheNewestAnswerOfTheNewestIdeStartIsUsed()
    {
        Log("20261214T090000", "window1", "2026-12-14 09:10:00.000 [info] " + Answer.Replace("1154.02", "900"));
        Log("20261215T170359", "window1",
            "2026-12-15 17:04:38.685 [info] {\"commandName\":\"ListAvailableModelsCommand\",\"output\":{}}",
            "2026-12-15 17:04:39.303 [info] " + Answer.Replace("1154.02", "1100"));
        Log("20261215T170359", "window2", "2026-12-15 18:04:41.848 [info] " + Answer);

        var latest = KiroQuota.FindLatest(_root);
        Assert.NotNull(latest);
        Assert.Contains("1154.02", latest!.Value.Json);
        Assert.Equal(new DateTimeOffset(new DateTime(2026, 12, 15, 18, 4, 41, 848, DateTimeKind.Local)).ToUnixTimeMilliseconds(), latest.Value.At);
    }

    [Fact]
    public void AnAnswerStillBeingWrittenIsSkippedForThePreviousCompleteOne()
    {
        // the IDE is in the middle of writing the newest line: its JSON is cut short
        var path = Log("20261215T170359", "window1",
            "2026-12-15 17:04:39.303 [info] " + Answer.Replace("1154.02", "1100"),
            "2026-12-15 18:04:41.848 [info] " + Answer[..(Answer.Length / 2)]);

        var line = KiroQuota.LastLine(path);
        Assert.NotNull(line);
        Assert.Contains("1100", line!.Value.Json);
        Assert.Equal(new DateTimeOffset(new DateTime(2026, 12, 15, 17, 4, 39, 303, DateTimeKind.Local)).ToUnixTimeMilliseconds(), line.Value.At);
        Assert.NotNull(KiroQuota.Parse(line.Value.Json, line.Value.At));
    }

    [Fact]
    public void ALogWithOnlyACutAnswerHasNoReading()
    {
        var path = Log("20261215T170359", "window1", "2026-12-15 18:04:41.848 [info] " + Answer[..(Answer.Length - 3)]);
        Assert.Null(KiroQuota.LastLine(path));
    }

    [Fact]
    public async Task AWindowThatResetDropsTheCreditsLineWithIt()
    {
        // the reading is from before the reset: the credits used were of the window that is over
        Log("20261215T170359", "window1", "2026-12-15 18:04:41.848 [info] " + Answer);
        var monitor = new QuotaMonitor(NullLogger<QuotaMonitor>.Instance) { KiroLogsRoot = _root };
        await monitor.KiroTickAsync(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), CancellationToken.None);
        var afterReset = DateTimeOffset.Parse("2027-01-01T00:00:01Z").ToUnixTimeMilliseconds();

        var kiro = Assert.Single(monitor.Snapshot(afterReset), p => p.Id == "kiro");
        var limit = Assert.Single(kiro.Limits);
        Assert.Equal(0, limit.Percent);
        Assert.Null(limit.ResetsAt);
        Assert.Null(kiro.Extra);
        Assert.Equal("KIRO PRO MAX", kiro.Plan);
    }

    [Fact]
    public void NoLogsMeansNoReading() => Assert.Null(KiroQuota.FindLatest(Path.Combine(_root, "missing")));

    [Fact]
    public async Task TheMonitorShowsTheKiroCardFromTheLog()
    {
        Log("20261215T170359", "window1", "2026-12-15 18:04:41.848 [info] " + Answer);
        var monitor = new QuotaMonitor(NullLogger<QuotaMonitor>.Instance) { KiroLogsRoot = _root };
        await monitor.KiroTickAsync(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), CancellationToken.None);
        var kiro = Assert.Single(monitor.Snapshot(), p => p.Id == "kiro");
        Assert.Equal("Kiro", kiro.Name);
        Assert.Equal("KIRO PRO MAX", kiro.Plan);
        Assert.Null(kiro.Error);
        Assert.Single(kiro.Limits);
    }

    [Fact]
    public async Task WithoutALogTheCardSaysWhy()
    {
        var monitor = new QuotaMonitor(NullLogger<QuotaMonitor>.Instance) { KiroLogsRoot = Path.Combine(_root, "none") };
        await monitor.KiroTickAsync(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), CancellationToken.None);
        var kiro = Assert.Single(monitor.Snapshot(), p => p.Id == "kiro");
        Assert.NotNull(kiro.Error);
        Assert.Empty(kiro.Limits);
    }
}
