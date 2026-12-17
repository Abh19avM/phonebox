using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PhoneBox.Agent;
using Xunit;

/// <summary>OpenCode Go usage from fixture JSON. These tests never read OPENCODE_GO_API_KEY or call the network.</summary>
public sealed class OpenCodeQuotaTests
{
    private const string Key = "fixture-opencodego-key";
    private const long Now = 1_800_000_000_000L;

    // The reply the usage endpoint gives: one entry per window.
    private const string Body = """
        {"usage":{"rolling":{"status":"ok","percent":5,"resetsAt":"2026-12-14T17:01:54Z"},
                  "weekly":{"status":"ok","percent":7,"resetsAt":"2026-12-21T00:00:00Z"},
                  "monthly":{"status":"ok","percent":33,"resetsAt":"2026-12-24T11:02:43Z"}}}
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
        public List<string> Tokens { get; } = [];
        public Func<HttpRequestMessage, HttpResponseMessage> Reply { get; set; } = static _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Urls.Add(request.RequestUri!.AbsoluteUri);
            Tokens.Add(request.Headers.Authorization?.Parameter ?? "");
            return Task.FromResult(Reply(request));
        }
    }

    private sealed class ListLog : ILogger<QuotaMonitor>
    {
        public List<string> Lines { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Lines.Add(formatter(state, exception));
    }

    private (QuotaMonitor Agent, Script Http, ListLog Log) Agent(string? key = Key)
    {
        var http = new Script();
        var log = new ListLog();
        return (new QuotaMonitor(log) { OpenCodeGoKeySource = () => key, HttpHandler = http }, http, log);
    }

    [Fact]
    public void TheWindowsGiveTheShareAlreadyUsed()
    {
        var reading = OpenCodeQuota.Parse(Body);
        Assert.NotNull(reading);
        Assert.Collection(reading!.Value.Limits,
            rolling =>
            {
                Assert.Equal("5-hour", rolling.Label);
                Assert.Equal(5, rolling.Percent, 6);
                Assert.Equal(1797267714000L, rolling.ResetsAt);
                Assert.Equal(5 * 3600L, rolling.WindowSec);
            },
            weekly =>
            {
                Assert.Equal("Weekly", weekly.Label);
                Assert.Equal(7, weekly.Percent, 6);
                Assert.Equal(1797811200000L, weekly.ResetsAt);
                Assert.Equal(7 * 86400L, weekly.WindowSec);
            },
            monthly =>
            {
                Assert.Equal("Monthly", monthly.Label);
                Assert.Equal(33, monthly.Percent, 6);
                Assert.Equal(1798110163000L, monthly.ResetsAt);
                Assert.Equal(30 * 86400L, monthly.WindowSec);
            });
    }

    [Fact]
    public void BadBodiesAreNotReadings()
    {
        Assert.Null(OpenCodeQuota.Parse("not json"));
        Assert.Null(OpenCodeQuota.Parse("[]"));
        Assert.Null(OpenCodeQuota.Parse("{}"));
        Assert.Null(OpenCodeQuota.Parse("""{"usage":{}}"""));
        Assert.Null(OpenCodeQuota.Parse("""{"usage":{"rolling":{"status":"ok"}}}"""));
    }

    [Fact]
    public void AWindowWithoutAResetHasNoResetTime()
    {
        var reading = OpenCodeQuota.Parse("""{"usage":{"rolling":{"status":"ok","percent":10}}}""");
        var limit = Assert.Single(reading!.Value.Limits);
        Assert.Null(limit.ResetsAt);
        Assert.Equal(5 * 3600L, limit.WindowSec);
    }

    [Fact]
    public async Task AKeyPublishesTheUsageAndNeverTheKey()
    {
        var (agent, http, log) = Agent();
        http.Reply = _ => Json(Body);
        await agent.OpenCodeGoTickAsync(Now, default);

        var card = Assert.Single(agent.Snapshot(Now), p => p.Id == "opencodego");
        Assert.Equal("OpenCode Go", card.Name);
        Assert.Null(card.Error);
        Assert.Equal(3, card.Limits.Count);
        Assert.Equal(["https://opencode.ai/inference/go/v1/usage"], http.Urls);
        Assert.Equal([Key], http.Tokens);
        var published = JsonSerializer.Serialize(agent.Snapshot(Now), ConfigStore.WriteOpts);
        Assert.DoesNotContain(Key, published, StringComparison.Ordinal);
        Assert.DoesNotContain(log.Lines, line => line.Contains(Key, StringComparison.Ordinal));

        // Healthy: nothing more is asked for three minutes, as for the other providers.
        Assert.Equal(QuotaMonitor.GrokHealthyMs, QuotaMonitor.OpenCodeGoHealthyMs);
        await agent.OpenCodeGoTickAsync(Now + QuotaMonitor.OpenCodeGoHealthyMs - 1, default);
        Assert.Single(http.Urls);
        await agent.OpenCodeGoTickAsync(Now + QuotaMonitor.OpenCodeGoHealthyMs, default);
        Assert.Equal(2, http.Urls.Count);
    }

    [Fact]
    public void AKeyOfOnlySpacesIsNoKeyAndANonblankOneIsTrimmed()
    {
        var path = Path.Combine(Path.GetTempPath(), $"phonebox-opencodego-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{}");
            var store = new ConfigStore(path);

            Assert.Null(store.Save("""{"opencodeGo":{"apiKey":"   "}}"""));
            Assert.Null(store.Get().OpenCodeGo.ApiKey);
            Assert.Null(store.Save("""{"opencodeGo":{"apiKey":"  fixture-key  "}}"""));
            Assert.Equal("fixture-key", store.Get().OpenCodeGo.ApiKey);
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".bak");
        }
    }

    [Fact]
    public async Task AReadingComesBackWhenTheProviderIsSwitchedOnAgain()
    {
        var path = Path.Combine(Path.GetTempPath(), $"phonebox-opencodego-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{}");
            var store = new ConfigStore(path);
            const string enabled = """{"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["opencodego"]}}]}]}""";
            const string disabled = """{"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["claude"]}}]}]}""";
            Assert.Null(store.Save(enabled));
            var http = new Script();
            http.Reply = _ => Json(Body);
            var agent = new QuotaMonitor(store, new ListLog()) { OpenCodeGoKeySource = () => Key, HttpHandler = http };

            await agent.OpenCodeGoTickAsync(Now, default);
            Assert.Single(http.Urls);
            Assert.Contains(agent.Snapshot(Now), p => p.Id == "opencodego");

            Assert.Null(store.Save(disabled));
            await agent.OpenCodeGoTickAsync(Now + 60_000, default);
            Assert.Single(http.Urls);
            Assert.DoesNotContain(agent.Snapshot(Now + 60_000), p => p.Id == "opencodego");

            Assert.Null(store.Save(enabled));
            await agent.OpenCodeGoTickAsync(Now + 120_000, default); // before the three-minute deadline: nothing is sent or shown
            Assert.Single(http.Urls);
            Assert.DoesNotContain(agent.Snapshot(Now + 120_000), p => p.Id == "opencodego");
            await agent.OpenCodeGoTickAsync(Now + QuotaMonitor.OpenCodeGoHealthyMs, default);
            Assert.Equal(2, http.Urls.Count);
            var card = Assert.Single(agent.Snapshot(Now + QuotaMonitor.OpenCodeGoHealthyMs), p => p.Id == "opencodego");
            Assert.Equal(3, card.Limits.Count);
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".bak");
        }
    }

    [Fact]
    public async Task NoKeySaysHowToSetOneAndSendsNothing()
    {
        var (agent, http, _) = Agent(null);
        await agent.OpenCodeGoTickAsync(Now, default);

        Assert.Empty(http.Urls);
        var card = Assert.Single(agent.Snapshot(Now), p => p.Id == "opencodego");
        Assert.Contains("API key", card.Error!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARefusedKeyIsNotSentAgainForAWhile()
    {
        var (agent, http, _) = Agent();
        http.Reply = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);
        await agent.OpenCodeGoTickAsync(Now, default);

        var card = Assert.Single(agent.Snapshot(Now), p => p.Id == "opencodego");
        Assert.Contains("did not accept", card.Error!, StringComparison.Ordinal);
        await agent.OpenCodeGoTickAsync(Now + 60_000, default);
        Assert.Single(http.Urls);
    }
}
