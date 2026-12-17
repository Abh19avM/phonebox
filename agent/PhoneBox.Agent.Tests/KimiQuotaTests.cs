using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PhoneBox.Agent;
using Xunit;

/// <summary>Kimi for Coding usage from fixture JSON. These tests never call the network.</summary>
public sealed class KimiQuotaTests
{
    private const string Key = "fixture-kimi-key";
    private const long Now = 1_800_000_000_000L;

    private const string PoolsBody = """
        {"usages":{"limit_5h":{"used_ratio":0.25,"reset_time":"2026-12-14T17:00:00Z"},
                   "limit_7d":{"used_ratio":0.5,"reset_time":"2026-12-21T00:00:00Z"},
                   "limit_month_total":{"used_ratio":0.75,"reset_time":"2027-01-01T00:00:00Z"}},
         "user":{"membership":{"level":"LEVEL_INTERMEDIATE"}},"version":"GOODS_VERSION_V1"}
        """;

    private const string DetailBody = """
        {"usage":{"limit":"500","used":"125","reset_time":"2026-12-21T00:00:00Z"},
         "limits":[{"detail":{"limit":"100","remaining":"80","reset_time":"2026-12-14T17:00:00Z"}}]}
        """;

    private static HttpResponseMessage Json(string body)
    {
        var res = new HttpResponseMessage(HttpStatusCode.OK);
        res.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return res;
    }

    private sealed class Script : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];
        public Func<HttpRequestMessage, HttpResponseMessage> Reply { get; set; } = static _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Urls.Add(request.RequestUri!.AbsoluteUri);
            return Task.FromResult(Reply(request));
        }
    }

    private sealed class ListLog : ILogger<QuotaMonitor>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
    }

    private (QuotaMonitor Agent, Script Http) Agent(string? key = Key)
    {
        var http = new Script();
        return (new QuotaMonitor(new ListLog()) { KimiKeySource = () => key, HttpHandler = http }, http);
    }

    [Fact]
    public void ThePoolsGiveTheShareUsedAndThePlan()
    {
        var reading = KimiQuota.Parse(PoolsBody);
        Assert.NotNull(reading);
        Assert.Equal("Allegretto", reading!.Value.Plan);
        Assert.Collection(reading.Value.Limits,
            l => { Assert.Equal("5-hour", l.Label); Assert.Equal(25, l.Percent, 6); Assert.Equal(5 * 3600, l.WindowSec); Assert.NotNull(l.ResetsAt); },
            l => { Assert.Equal("Weekly", l.Label); Assert.Equal(50, l.Percent, 6); Assert.Equal(7 * 86400, l.WindowSec); },
            l => { Assert.Equal("Monthly", l.Label); Assert.Equal(75, l.Percent, 6); Assert.Equal(30 * 86400, l.WindowSec); });
    }

    [Fact]
    public void TheCountDetailsAreUsedWhenThereAreNoPools()
    {
        var reading = KimiQuota.Parse(DetailBody);
        Assert.NotNull(reading);
        Assert.Collection(reading!.Value.Limits,
            l => { Assert.Equal("5-hour", l.Label); Assert.Equal(20, l.Percent, 6); },
            l => { Assert.Equal("Weekly", l.Label); Assert.Equal(25, l.Percent, 6); });
    }

    [Fact]
    public void BadBodiesAreNotReadings()
    {
        Assert.Null(KimiQuota.Parse("not json"));
        Assert.Null(KimiQuota.Parse("[]"));
        Assert.Null(KimiQuota.Parse("{}"));
        Assert.Null(KimiQuota.Parse("""{"usages":{}}"""));
    }

    [Fact]
    public void TheSettingsPageNeverSeesTheKeyAndASaveWithoutItKeepsIt()
    {
        var stored = new AgentConfig { Kimi = new KimiConfig { ApiKey = "secret" } };
        var proposed = new AgentConfig { Kimi = new KimiConfig() };
        Assert.True(KimiConfig.KeepApiKey(proposed, stored.Kimi));
        Assert.Equal("secret", proposed.Kimi.ApiKey);

        var root = System.Text.Json.Nodes.JsonNode.Parse("""{"kimi":{"apiKey":"secret"}}""")!.AsObject();
        KimiConfig.Redact(root);
        Assert.Null(root["kimi"]!["apiKey"]);
        Assert.True(root["kimi"]!["apiKeySet"]!.GetValue<bool>());

        Assert.False(KimiConfig.KeepApiKey(new AgentConfig { Kimi = new KimiConfig { ApiKey = "" } }, stored.Kimi));
    }

    [Fact]
    public async Task AKeyPublishesTheCardAndNeverTheKey()
    {
        var (agent, http) = Agent();
        http.Reply = _ => Json(PoolsBody);
        await agent.KimiTickAsync(Now, default);

        var card = Assert.Single(agent.Snapshot(Now), p => p.Id == "kimi");
        Assert.Equal("Kimi", card.Name);
        Assert.Equal("Allegretto", card.Plan);
        Assert.Null(card.Error);
        Assert.Equal(3, card.Limits.Count);
        Assert.Equal(["https://api.kimi.com/coding/v1/usages"], http.Urls);
        var published = JsonSerializer.Serialize(agent.Snapshot(Now), ConfigStore.WriteOpts);
        Assert.DoesNotContain(Key, published, StringComparison.Ordinal);
    }

    [Fact]
    public void ABlankEnvironmentValueIsNoValue()
    {
        Assert.Equal("key", KimiQuota.FirstNonBlank("   ", "", " key "));
        Assert.Null(KimiQuota.FirstNonBlank(" ", null, ""));
    }

    [Fact]
    public async Task A429WaitsForItsRetryAfter()
    {
        var (agent, http) = Agent();
        http.Reply = _ =>
        {
            var res = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            res.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(120));
            return res;
        };
        await agent.KimiTickAsync(Now, default);
        await agent.KimiTickAsync(Now + 60_000, default);
        Assert.Single(http.Urls);
        await agent.KimiTickAsync(Now + 121_000, default);
        Assert.Equal(2, http.Urls.Count);
    }

    [Fact]
    public async Task NoKeySaysHowToSetOneAndSendsNothing()
    {
        var (agent, http) = Agent(null);
        await agent.KimiTickAsync(Now, default);
        Assert.Empty(http.Urls);
        var card = Assert.Single(agent.Snapshot(Now), p => p.Id == "kimi");
        Assert.Contains("API key", card.Error!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARefusedKeyIsNotSentAgainForAWhile()
    {
        var (agent, http) = Agent();
        http.Reply = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);
        await agent.KimiTickAsync(Now, default);
        var card = Assert.Single(agent.Snapshot(Now), p => p.Id == "kimi");
        Assert.Contains("did not accept", card.Error!, StringComparison.Ordinal);
        await agent.KimiTickAsync(Now + 60_000, default);
        Assert.Single(http.Urls);
    }
}
