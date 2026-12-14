using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>The phone's battery level as a rule condition (#943): below / above a percentage, from the app's own report.</summary>
public sealed class PhoneBatteryRuleTests : IDisposable
{
    private const long Now = 1_800_000_000_000;

    private static PhoneBatteryReport Report(int level, bool plugged = false, long ageMs = 0) => new(level, plugged, 30, Now - ageMs);

    [Theory]
    [InlineData(21, null, false)]
    [InlineData(20, null, true)]    // 20 % by default, the limit itself counts (like the device battery condition)
    [InlineData(5, null, true)]
    [InlineData(15, 15.0, true)]
    [InlineData(16, 15.0, false)]
    public void BelowHoldsAtOrUnderTheLimit(int level, double? limit, bool holds)
    {
        var (h, detail) = RuleEngine.PhoneBatteryBelow(Report(level), limit, Now);
        Assert.Equal(holds, h);
        Assert.Equal(holds ? $"Phone battery {level}%" : "", detail);
    }

    [Theory]
    [InlineData(79, null, false)]
    [InlineData(80, null, true)]    // 80 % by default
    [InlineData(100, null, true)]
    [InlineData(90, 90.0, true)]
    [InlineData(89, 90.0, false)]
    public void AboveHoldsAtOrOverTheLimit(int level, double? limit, bool holds)
    {
        var (h, detail) = RuleEngine.PhoneBatteryAbove(Report(level), limit, Now);
        Assert.Equal(holds, h);
        Assert.Equal(holds ? $"Phone battery {level}%" : "", detail);
    }

    [Fact]
    public void BelowDoesNotHoldWhileThePhoneIsCharging_AboveDoes()
    {
        Assert.False(RuleEngine.PhoneBatteryBelow(Report(10, plugged: true), null, Now).Holds);
        Assert.True(RuleEngine.PhoneBatteryAbove(Report(95, plugged: true), null, Now).Holds);
    }

    [Fact]
    public void AnOldOrMissingReportNeverHolds()
    {
        Assert.True(RuleEngine.PhoneBatteryBelow(Report(10, ageMs: RuleEngine.PhoneReportFreshMs - 1), null, Now).Holds);
        Assert.False(RuleEngine.PhoneBatteryBelow(Report(10, ageMs: RuleEngine.PhoneReportFreshMs), null, Now).Holds);
        Assert.False(RuleEngine.PhoneBatteryAbove(Report(95, ageMs: RuleEngine.PhoneReportFreshMs), null, Now).Holds);
        Assert.False(RuleEngine.PhoneBatteryBelow(null, null, Now).Holds);
        Assert.False(RuleEngine.PhoneBatteryAbove(null, null, Now).Holds);
    }

    [Fact]
    public void BothAreKnownRuleConditionsThatDoNotWait()
    {
        Assert.Contains("phone-battery-below", RuleConfig.Triggers);
        Assert.Contains("phone-battery-above", RuleConfig.Triggers);
        Assert.Equal(0, RuleEngine.SustainSec(new RuleConfig { When = "phone-battery-below" }));
    }

    // ---- through the rule engine: the condition inside a group, turned around, and the saved value kept in range

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"phonebox-phone-battery-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private long _ticks = 1_000_000;
    // the engine reads this instead of the shared ChargeGuard.LastReport, which other tests depend on
    private PhoneBatteryReport? _report;
    private void Reports(int level, bool plugged, double temp) =>
        _report = new PhoneBatteryReport(level, plugged, temp, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

    private RuleEngine Engine(string rulesJson, out PushStore push)
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, $"config-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, $$"""{ "rules": {{rulesJson}} }""");
        var cfg = new ConfigStore(path);
        push = new PushStore(NullLogger<PushStore>.Instance, Path.Combine(_dir, $"push-{Guid.NewGuid():N}.json"));
        var engine = new RuleEngine(cfg, push,
            new SessionMonitor(NullLogger<SessionMonitor>.Instance), new MediaMonitor(NullLogger<MediaMonitor>.Instance),
            new SystemMonitor(NullLogger<SystemMonitor>.Instance), new PrivacyMonitor(NullLogger<PrivacyMonitor>.Instance),
            new CalendarMonitor(cfg, NullLogger<CalendarMonitor>.Instance), new ObsMonitor(cfg, NullLogger<ObsMonitor>.Instance),
            new QuotaMonitor(NullLogger<QuotaMonitor>.Instance), new GitHubMonitor(NullLogger<GitHubMonitor>.Instance),
            new BatteryMonitor(NullLogger<BatteryMonitor>.Instance), new PingMonitor(), new AudioControl(),
            NullLogger<RuleEngine>.Instance);
        engine.Ticks = () => _ticks;
        engine.PhoneReport = () => _report;
        return engine;
    }

    private static bool Active(RuleEngine engine)
    {
        engine.Evaluate();
        return engine.Active().Contains("r");
    }

    [Theory]
    [InlineData(10, false, true)]    // low and not charging
    [InlineData(10, true, false)]    // charging: the phone is being looked after already
    [InlineData(60, false, false)]
    public void ARuleOnTheLevelFollowsTheLatestReport(int level, bool plugged, bool expected)
    {
        var engine = Engine("""[ { "id": "r", "when": "phone-battery-below", "value": 20, "then": "night" } ]""", out var push);
        using var _ = push;
        Reports(level, plugged, 30);
        Assert.Equal(expected, Active(engine));
    }

    [Fact]
    public void TheConditionWorksInsideAGroupAndWithNot()
    {
        // low battery, and the phone is not hot (not "temperature at or above 40")
        var engine = Engine("""
            [ { "id": "r", "when": "all", "then": "night", "conditions": [
                { "when": "phone-battery-below", "value": 30 },
                { "when": "phone-battery-temp-above", "value": 40, "not": true } ] } ]
            """, out var push);
        using var _ = push;
        Reports(25, false, 30);
        Assert.True(Active(engine));
        Reports(25, false, 41);
        Assert.True(Active(engine));                 // a rule lets go only after the usual release delay
        _ticks += RuleEngine.ReleaseSec * 1000L;
        Assert.False(Active(engine));
        Reports(25, false, 30);
        Assert.True(Active(engine));
        Reports(35, false, 30);
        Assert.True(Active(engine));
        _ticks += RuleEngine.ReleaseSec * 1000L;
        Assert.False(Active(engine));
    }

    [Fact]
    public void ASavedValueStaysBetween0And100()
    {
        var engine = Engine("""[ { "id": "r", "when": "phone-battery-above", "value": 250, "then": "night" } ]""", out var push);
        using var _ = push;
        Reports(99, true, 30);
        Assert.False(Active(engine));     // 250 is clamped to 100 when the settings are read
        Reports(100, true, 30);
        Assert.True(Active(engine));
    }
}
