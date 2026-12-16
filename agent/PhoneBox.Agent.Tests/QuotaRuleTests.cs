using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>The quota rules: what is left of a window, a card with an error, and a reading that stopped updating.</summary>
public sealed class QuotaRuleTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonebox-quota-rules-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    private (RuleEngine Engine, PushStore Push) Engine(string config, QuotaMonitor quotas)
    {
        var path = Path.Combine(_dir, $"config-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, config);
        var cfg = new ConfigStore(path);
        var push = new PushStore(NullLogger<PushStore>.Instance, Path.Combine(_dir, $"data-{Guid.NewGuid():N}.json"));
        var engine = new RuleEngine(cfg, push,
            new SessionMonitor(NullLogger<SessionMonitor>.Instance),
            new MediaMonitor(NullLogger<MediaMonitor>.Instance),
            new SystemMonitor(NullLogger<SystemMonitor>.Instance),
            new PrivacyMonitor(NullLogger<PrivacyMonitor>.Instance),
            new CalendarMonitor(cfg, NullLogger<CalendarMonitor>.Instance),
            new ObsMonitor(cfg, NullLogger<ObsMonitor>.Instance),
            quotas,
            new GitHubMonitor(NullLogger<GitHubMonitor>.Instance),
            new BatteryMonitor(NullLogger<BatteryMonitor>.Instance),
            new PingMonitor(),
            new AudioControl(),
            NullLogger<RuleEngine>.Instance);
        return (engine, push);
    }

    private static QuotaProvider Card(string id, string name, double percent, string? error = null) =>
        new(id, name, "Pro", [new QuotaLimit("5-hour session", percent, null, 18000, "normal")], null, Now, error);

    [Fact]
    public void QuotaBelowFiresWhenTheShareLeftIsAtMostTheLimit()
    {
        var quotas = new QuotaMonitor(NullLogger<QuotaMonitor>.Instance);
        quotas.SetStateForTest(claude: Card("claude", "Claude", 92), grok: Card("grok", "Grok", 50));
        var (engine, push) = Engine("""
            {"rules":[
              {"id":"low-claude","name":"Claude low","when":"quota-below","match":"claude","value":10,"then":"push","key":"q_low","pushValue":"{detail}","whileActive":true},
              {"id":"low-grok","name":"Grok low","when":"quota-below","match":"grok","value":10,"then":"push","key":"q_low_grok","pushValue":"{detail}","whileActive":true}
            ]}
            """, quotas);

        engine.Evaluate();

        Assert.Contains("low-claude", engine.Active());
        Assert.DoesNotContain("low-grok", engine.Active());
        Assert.True(push.Snapshot().ContainsKey("q_low"));
        Assert.False(push.Snapshot().ContainsKey("q_low_grok"));
    }

    [Fact]
    public void QuotaErrorFiresForACardWithAnErrorAndSkipsAHealthyOne()
    {
        var quotas = new QuotaMonitor(NullLogger<QuotaMonitor>.Instance);
        quotas.SetStateForTest(
            claude: Card("claude", "Claude", 92, "Could not fetch quota (HTTP 500)"),
            grok: Card("grok", "Grok", 40));
        var (engine, push) = Engine("""
            {"rules":[
              {"id":"err-claude","name":"Claude error","when":"quota-error","match":"claude","then":"push","key":"q_err","pushValue":"{detail}","whileActive":true},
              {"id":"err-grok","name":"Grok error","when":"quota-error","match":"grok","then":"push","key":"q_err_grok","pushValue":"{detail}","whileActive":true}
            ]}
            """, quotas);

        engine.Evaluate();

        Assert.Contains("err-claude", engine.Active());
        Assert.DoesNotContain("err-grok", engine.Active());
        Assert.True(push.Snapshot().ContainsKey("q_err"));
        Assert.False(push.Snapshot().ContainsKey("q_err_grok"));
    }

    [Fact]
    public void QuotaStaleFiresOnlyForAnOldReadingOfAProviderAPageShows()
    {
        var old = Now - 2 * 3_600_000;
        var quotas = new QuotaMonitor(NullLogger<QuotaMonitor>.Instance);
        quotas.SetStateForTest(
            claude: new QuotaProvider("claude", "Claude", "Pro", [new QuotaLimit("5-hour session", 40, null, 18000, "normal")], null, old, null),
            grok: new QuotaProvider("grok", "Grok", "Pro", [new QuotaLimit("Weekly", 40, null, 604800, "normal")], null, Now, null),
            zai: new QuotaProvider("zai", "Z.ai", "Pro", [new QuotaLimit("5-hour session", 40, null, 18000, "normal")], null, old, null));
        var (engine, push) = Engine("""
            {"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["claude","grok"]}}]}],
             "rules":[
              {"id":"stale-claude","name":"Claude stale","when":"quota-stale","match":"claude","value":10,"then":"push","key":"s_claude","pushValue":"{detail}","whileActive":true},
              {"id":"stale-grok","name":"Grok fresh","when":"quota-stale","match":"grok","value":10,"then":"push","key":"s_grok","pushValue":"{detail}","whileActive":true},
              {"id":"stale-zai","name":"Z.ai hidden","when":"quota-stale","match":"zai","value":10,"then":"push","key":"s_zai","pushValue":"{detail}","whileActive":true}
            ]}
            """, quotas);

        engine.Evaluate();

        Assert.Contains("stale-claude", engine.Active());
        Assert.DoesNotContain("stale-grok", engine.Active());
        Assert.DoesNotContain("stale-zai", engine.Active());
        Assert.True(push.Snapshot().ContainsKey("s_claude"));
        Assert.False(push.Snapshot().ContainsKey("s_grok"));
        Assert.False(push.Snapshot().ContainsKey("s_zai"));
    }
    [Fact]
    public void QuotaStaleFiresOnAnOldReadingWhoseLastRefreshFailed()
    {
        var old = Now - 2 * 3_600_000;
        var quotas = new QuotaMonitor(NullLogger<QuotaMonitor>.Instance);
        quotas.SetStateForTest(
            commandCode: new QuotaProvider("commandcode", "Command Code", "Pro", [new QuotaLimit("Weekly", 40, null, 604800, "normal")], null, old, "HTTP 500"));
        var (engine, push) = Engine("""
            {"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["commandcode"]}}]}],
             "rules":[{"id":"stale-cc","name":"Command Code stale","when":"quota-stale","match":"commandcode","value":10,"then":"push","key":"s_cc","pushValue":"{detail}","whileActive":true}]}
            """, quotas);

        engine.Evaluate();

        Assert.Contains("stale-cc", engine.Active());
        Assert.True(push.Snapshot().ContainsKey("s_cc"));
    }

    [Fact]
    public void ShowsQuotaMatchesAnAccountIdAndTheDefaultRingProvider()
    {
        var path = Path.Combine(_dir, "shows.json");
        File.WriteAllText(path, """{"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["zai@work"]}},{"id":"r","type":"quotaring","enabled":true,"options":{}}]}]}""");
        var c = new ConfigStore(path).Get();
        Assert.True(c.ShowsQuota("zai@work"));
        Assert.False(c.ShowsQuota("zai"));
        Assert.True(c.ShowsQuota("claude")); // a ring with no provider is Claude
    }

    [Fact]
    public void ShowsQuotaDoesNotMatchAnotherAccountOfTheSameProvider()
    {
        var path = Path.Combine(_dir, "shows-other.json");
        File.WriteAllText(path, """{"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["zai@other"]}}]}]}""");
        var c = new ConfigStore(path).Get();
        // a widget set to another account of Z.ai shows only that account, like quotaWanted in main.js
        Assert.False(c.ShowsQuota("zai@work"));
        Assert.False(c.ShowsQuota("zai"));
        Assert.True(c.ShowsQuota("zai@other"));

        var path2 = Path.Combine(_dir, "shows-provider.json");
        File.WriteAllText(path2, """{"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["zai"]}}]}]}""");
        var c2 = new ConfigStore(path2).Get();
        // a widget set to the provider itself shows its accounts too
        Assert.True(c2.ShowsQuota("zai@work"));
        Assert.True(c2.ShowsQuota("zai"));
    }

    [Fact]
    public void QuotaStaleFiresForAnAccountTheWidgetSelectsById()
    {
        var old = Now - 2 * 3_600_000;
        var quotas = new QuotaMonitor(NullLogger<QuotaMonitor>.Instance);
        quotas.SetStateForTest(external: [new QuotaProvider("zai@work", "Z.ai · work", "Pro", [new QuotaLimit("5-hour", 40, null, 18000, "normal")], null, old, null)]);
        var (engine, push) = Engine("""
            {"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["zai@work"]}}]}],
             "rules":[{"id":"stale-account","name":"Account stale","when":"quota-stale","match":"zai@work","value":10,"then":"push","key":"s_acc","pushValue":"{detail}","whileActive":true}]}
            """, quotas);

        engine.Evaluate();

        Assert.Contains("stale-account", engine.Active());
        Assert.True(push.Snapshot().ContainsKey("s_acc"));
    }

    [Fact]
    public void AStaleRuleKeepsAMinutesValueAboveOneHundred()
    {
        var path = Path.Combine(_dir, "stale-rule.json");
        File.WriteAllText(path, """{"rules":[{"id":"s","name":"S","when":"quota-stale","value":120,"then":"notify"}]}""");
        Assert.Equal(120, new ConfigStore(path).Get().Rules[0].Value);
        Assert.Null(new ConfigStore(path).Save("""{"rules":[{"id":"s","name":"S","when":"quota-stale","value":120,"then":"notify"}]}"""));
        Assert.Equal(120, new ConfigStore(path).Get().Rules[0].Value);
    }
}
