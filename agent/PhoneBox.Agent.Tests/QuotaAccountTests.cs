using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using PhoneBox.Agent;
using Xunit;

/// <summary>
/// The other accounts of the plans that are read with an API key (Z.ai, Ollama Cloud, the MiniMax Token Plan):
/// how they are saved, how a key survives a save that does not carry it, and how each of them is read.
/// These tests never call the network: every request goes to a script of the test's own.
/// </summary>
public sealed class QuotaAccountTests : IDisposable
{
    private const long Now = 1_800_000_000_000L;
    private const string WorkKey = "fixture-work-key";
    private const string PersonalKey = "fixture-personal-key";

    // The reply Z.ai's usage endpoint gives: one window and the plan level beside it.
    private const string Body = """
        {"data":{"limits":[{"unit":3,"number":5,"usage":42.5,"currentValue":42.5,"remaining":57.5,"percentage":42.5,"nextResetTime":1764859200000}],
                   "level":"pro"}}
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("phonebox-quota-accounts-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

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

    private (QuotaMonitor Agent, Script Http, ListLog Log) Agent()
    {
        var http = new Script();
        var log = new ListLog();
        return (new QuotaMonitor(log) { HttpHandler = http }, http, log);
    }

    private static AgentConfig SavedConfig(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), $"phonebox-quota-accounts-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{}");
            var store = new ConfigStore(path);
            Assert.Null(store.Save(json));
            return store.Get();
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".bak");
        }
    }

    [Fact]
    public void AnUnknownProviderIsNotAnAccount()
    {
        var c = SavedConfig("""{"quotaAccounts":[{"provider":"bogus","label":"work","apiKey":"k"}]}""");
        Assert.Empty(c.QuotaAccounts);
    }

    [Fact]
    public void AProviderIsLowercasedAndTheLabelIsTrimmed()
    {
        var c = SavedConfig("""{"quotaAccounts":[{"provider":" ZAI ","label":"  work  ","apiKey":" k "}]}""");
        var a = Assert.Single(c.QuotaAccounts);
        Assert.Equal("zai", a.Provider);
        Assert.Equal("work", a.Label);
        Assert.Equal("k", a.ApiKey);
    }

    [Fact]
    public void ALabelIsShortEnoughToBePartOfTheCardId()
    {
        var c = SavedConfig("""{"quotaAccounts":[{"provider":"zai","label":"a-label-longer-than-twenty"}]}""");
        Assert.Equal(QuotaAccount.MaxLabel, Assert.Single(c.QuotaAccounts).Label.Length);
    }

    [Fact]
    public void AnAccountWithoutALabelIsNamedAfterItsProvider()
    {
        var c = SavedConfig("""{"quotaAccounts":[{"provider":"zai"},{"provider":"zai"},{"provider":"ollama"}]}""");
        Assert.Equal(["Z.ai 2", "Z.ai 3", "Ollama 2"], c.QuotaAccounts.Select(a => a.Label));
    }

    [Fact]
    public void TheSameAccountIsKeptOnceWhenTheFileIsHandEdited()
    {
        var path = Path.Combine(_root, "hand-edited.json");
        File.WriteAllText(path, """{"quotaAccounts":[{"provider":"zai","label":"work","apiKey":"k"},{"provider":"ZAI","label":"Work"}]}""");
        var c = new ConfigStore(path).Get();
        Assert.Single(c.QuotaAccounts);
    }

    [Fact]
    public void TwoRowsWithTheSameLabelAreRefusedOnSave()
    {
        var path = Path.Combine(_root, "duplicate-labels.json");
        File.WriteAllText(path, "{}");
        var store = new ConfigStore(path);

        var error = store.Save("""{"quotaAccounts":[{"provider":"zai","label":"work","apiKey":"k"},{"provider":"zai","label":"Work","apiKey":"k2"}]}""");

        Assert.NotNull(error);
        Assert.Contains("another label", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TwoRowsThatShareAnIdGetTheirOwn()
    {
        var c = SavedConfig("""{"quotaAccounts":[{"provider":"zai","label":"work","id":"same"},{"provider":"zai","label":"personal","id":"same"}]}""");
        Assert.Equal("same", c.QuotaAccounts[0].Id);
        Assert.NotEqual(c.QuotaAccounts[0].Id, c.QuotaAccounts[1].Id);
    }

    [Fact]
    public void AQuotaRingSetToAnAccountKeepsItsProviderPolled()
    {
        var c = SavedConfig("""{"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotaring","enabled":true,"options":{"provider":"zai@work"}}]}]}""");
        Assert.True(c.ShowZaiQuota());
        Assert.False(c.ShowOllamaQuota());
    }

    [Fact]
    public void AtMostTenAccountsAreKept()
    {
        var many = string.Join(",", Enumerable.Range(1, 14).Select(i => $$"""{"provider":"zai","label":"account-{{i}}"}"""));
        var c = SavedConfig($$"""{"quotaAccounts":[{{many}}]}""");
        Assert.Equal(QuotaAccountsConfig.MaxAccounts, c.QuotaAccounts.Length);
    }

    [Fact]
    public void AKeyStaysWhenTheSaveDoesNotCarryIt()
    {
        var stored = new AgentConfig { QuotaAccounts = [new QuotaAccount { Provider = "zai", Label = "work", ApiKey = "secret" }] };
        var proposed = new AgentConfig { QuotaAccounts = [new QuotaAccount { Provider = "zai", Label = "work" }] };

        Assert.True(QuotaAccountsConfig.KeepApiKeys(proposed, stored));
        Assert.Equal("secret", proposed.QuotaAccounts[0].ApiKey);
    }

    [Fact]
    public void AKeyThePageDoesCarryIsTheOneThatCounts()
    {
        var stored = new AgentConfig { QuotaAccounts = [new QuotaAccount { Provider = "zai", Label = "work", ApiKey = "secret" }] };
        var proposed = new AgentConfig { QuotaAccounts = [new QuotaAccount { Provider = "zai", Label = "work", ApiKey = "new-key" }] };

        Assert.False(QuotaAccountsConfig.KeepApiKeys(proposed, stored));
        Assert.Equal("new-key", proposed.QuotaAccounts[0].ApiKey);
    }

    [Fact]
    public void AKeyOfAnotherAccountIsNeverGivenToThisOne()
    {
        var stored = new AgentConfig { QuotaAccounts = [new QuotaAccount { Provider = "zai", Label = "work", ApiKey = "secret" }] };
        var proposed = new AgentConfig { QuotaAccounts = [new QuotaAccount { Provider = "zai", Label = "personal" }] };

        Assert.False(QuotaAccountsConfig.KeepApiKeys(proposed, stored));
        Assert.Null(proposed.QuotaAccounts[0].ApiKey);
    }

    [Fact]
    public void EveryAccountGetsAnIdOfItsOwn()
    {
        var c = SavedConfig("""{"quotaAccounts":[{"provider":"zai","label":"work"},{"provider":"zai","label":"personal"}]}""");
        Assert.All(c.QuotaAccounts, a => Assert.NotEmpty(a.Id));
        Assert.NotEqual(c.QuotaAccounts[0].Id, c.QuotaAccounts[1].Id);
    }

    [Fact]
    public void AKeyDoesNotFollowARowToAnotherProvider()
    {
        var stored = new AgentConfig { QuotaAccounts = [new QuotaAccount { Id = "abcdef123456", Provider = "zai", Label = "work", ApiKey = "secret" }] };
        var proposed = new AgentConfig { QuotaAccounts = [new QuotaAccount { Id = "abcdef123456", Provider = "ollama", Label = "work" }] };

        Assert.False(QuotaAccountsConfig.KeepApiKeys(proposed, stored));
        Assert.Null(proposed.QuotaAccounts[0].ApiKey);
    }

    [Fact]
    public void TwoRowsThatShareAnIdDoNotBothTakeTheFirstKey()
    {
        var stored = new AgentConfig
        {
            QuotaAccounts =
            [
                new QuotaAccount { Id = "same", Provider = "zai", Label = "work", ApiKey = "a" },
                new QuotaAccount { Id = "same", Provider = "zai", Label = "personal", ApiKey = "b" },
            ],
        };
        var proposed = new AgentConfig
        {
            QuotaAccounts =
            [
                new QuotaAccount { Id = "same", Provider = "zai", Label = "work" },
                new QuotaAccount { Id = "same", Provider = "zai", Label = "personal" },
            ],
        };

        Assert.True(QuotaAccountsConfig.KeepApiKeys(proposed, stored));
        Assert.Equal("a", proposed.QuotaAccounts[0].ApiKey);
        Assert.Equal("b", proposed.QuotaAccounts[1].ApiKey);
    }

    [Fact]
    public void ANullRowDoesNotStopTheOtherAccountsFromKeepingTheirKeys()
    {
        var stored = new AgentConfig { QuotaAccounts = [new QuotaAccount { Id = "abcdef123456", Provider = "zai", Label = "work", ApiKey = "secret" }] };
        var proposed = new AgentConfig { QuotaAccounts = [null!, new QuotaAccount { Id = "abcdef123456", Provider = "zai", Label = "work" }] };

        Assert.True(QuotaAccountsConfig.KeepApiKeys(proposed, stored));
        Assert.Equal("secret", proposed.QuotaAccounts[1]!.ApiKey);
    }

    [Fact]
    public void ARenamedAccountKeepsItsKey()
    {
        var stored = new AgentConfig { QuotaAccounts = [new QuotaAccount { Id = "abcdef123456", Provider = "zai", Label = "work", ApiKey = "secret" }] };
        var proposed = new AgentConfig { QuotaAccounts = [new QuotaAccount { Id = "abcdef123456", Provider = "zai", Label = "office" }] };

        Assert.True(QuotaAccountsConfig.KeepApiKeys(proposed, stored));
        Assert.Equal("secret", proposed.QuotaAccounts[0].ApiKey);
    }

    [Fact]
    public void AChangedProviderDoesNotTakeTheKeyOfAnotherAccountRenamedInTheSameSave()
    {
        var stored = new AgentConfig
        {
            QuotaAccounts =
            [
                new QuotaAccount { Id = "id-a", Provider = "zai", Label = "work", ApiKey = "ka" },
                new QuotaAccount { Id = "id-b", Provider = "ollama", Label = "personal", ApiKey = "kb" },
            ],
        };
        var proposed = new AgentConfig
        {
            QuotaAccounts =
            [
                new QuotaAccount { Id = "id-a", Provider = "ollama", Label = "personal" }, // changed provider
                new QuotaAccount { Id = "id-b", Provider = "ollama", Label = "renamed" },
            ],
        };

        Assert.True(QuotaAccountsConfig.KeepApiKeys(proposed, stored));
        Assert.Null(proposed.QuotaAccounts[0].ApiKey);
        Assert.Equal("kb", proposed.QuotaAccounts[1].ApiKey);
    }

    [Fact]
    public void TheSettingsPageNeverSeesTheKeys()
    {
        var root = JsonNode.Parse("""{"quotaAccounts":[{"provider":"zai","label":"work","apiKey":"secret"}]}""")!.AsObject();

        QuotaAccountsConfig.Redact(root);

        var account = root["quotaAccounts"]!.AsArray()[0]!.AsObject();
        Assert.Null(account["apiKey"]);
        Assert.True(account["apiKeySet"]!.GetValue<bool>());
    }

    [Fact]
    public async Task EachAccountIsAskedWithItsOwnKeyAndGetsACardOfItsOwn()
    {
        var (agent, http, log) = Agent();
        http.Reply = _ => Json(Body);

        await agent.ExtraAccountsTickAsync(
        [
            new QuotaAccount { Provider = "zai", Label = "work", ApiKey = WorkKey },
            new QuotaAccount { Provider = "zai", Label = "personal", ApiKey = PersonalKey },
        ], Now, default);

        var cards = agent.Snapshot(Now).Where(p => p.Id.Contains('@')).ToList();
        Assert.Equal(2, cards.Count);
        Assert.Contains(cards, c => c.Id == "zai@work" && c.Name == "Z.ai · work");
        Assert.Contains(cards, c => c.Id == "zai@personal" && c.Name == "Z.ai · personal");
        Assert.All(cards, c => Assert.Null(c.Error));
        Assert.Equal([WorkKey, PersonalKey], http.Tokens);

        var published = JsonSerializer.Serialize(agent.Snapshot(Now), ConfigStore.WriteOpts);
        Assert.DoesNotContain(WorkKey, published, StringComparison.Ordinal);
        Assert.DoesNotContain(PersonalKey, published, StringComparison.Ordinal);
        Assert.DoesNotContain(log.Lines, line => line.Contains(WorkKey, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARenamedAccountKeepsItsReaderAndItsRetryWindow()
    {
        var (agent, http, log) = Agent();
        http.Reply = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        await agent.ExtraAccountsTickAsync([new QuotaAccount { Id = "abcdef123456", Provider = "zai", Label = "work", ApiKey = WorkKey }], Now, default);
        Assert.Single(http.Urls);
        // the same account, renamed: its reader is the same one, so the refused key is not sent again at once
        await agent.ExtraAccountsTickAsync([new QuotaAccount { Id = "abcdef123456", Provider = "zai", Label = "office", ApiKey = WorkKey }], Now + 60_000, default);

        Assert.Single(http.Urls);
        var card = Assert.Single(agent.Snapshot(Now + 60_000), p => p.Id == "zai@office");
        Assert.NotNull(card.Error);
    }

    [Fact]
    public async Task AnAccountWithoutAKeyIsAskedNothingAndSaysSo()
    {
        var (agent, http, log) = Agent();

        await agent.ExtraAccountsTickAsync([new QuotaAccount { Provider = "zai", Label = "work" }], Now, default);

        Assert.Empty(http.Urls);
        var card = Assert.Single(agent.Snapshot(Now), p => p.Id == "zai@work");
        Assert.Equal("Z.ai · work", card.Name);
        Assert.Contains("no API key", card.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AnAccountOfAProviderThatNoPageShowsIsNotAsked()
    {
        var path = Path.Combine(_root, "config.json");
        // a page with a Quotas widget that shows Claude only: nothing asks Z.ai, not even its other accounts
        await File.WriteAllTextAsync(path, """{"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["claude"]}}]}]}""");
        var store = new ConfigStore(path);
        var http = new Script();
        var agent = new QuotaMonitor(store, new ListLog()) { HttpHandler = http };

        await agent.ExtraAccountsTickAsync([new QuotaAccount { Provider = "zai", Label = "work", ApiKey = WorkKey }], Now, default);

        Assert.Empty(http.Urls);
        Assert.DoesNotContain(agent.Snapshot(Now), p => p.Id == "zai@work");
    }

    [Fact]
    public async Task AnAccountRemovedWhileThePassWaitsOnAnEarlierOneIsNotAsked()
    {
        var path = Path.Combine(_root, "removed-mid-pass.json");
        var both = $$$"""{"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["zai"]}}]}],"quotaAccounts":[{"provider":"zai","label":"work","id":"acct-work","apiKey":"{{{WorkKey}}}"},{"provider":"zai","label":"personal","id":"acct-personal","apiKey":"{{{PersonalKey}}}"}]}""";
        await File.WriteAllTextAsync(path, both);
        var store = new ConfigStore(path);
        var accounts = store.Get().QuotaAccounts;
        var http = new Script();
        var agent = new QuotaMonitor(store, new ListLog()) { HttpHandler = http };
        http.Reply = _ =>
        {
            // while the first account's request is out, the second account is removed in Settings
            File.WriteAllText(path, $$$"""{"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["zai"]}}]}],"quotaAccounts":[{"provider":"zai","label":"work","id":"acct-work","apiKey":"{{{WorkKey}}}"}]}""");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));
            return Json(Body);
        };

        await agent.ExtraAccountsTickAsync(accounts, Now, default);

        Assert.Equal([WorkKey], http.Tokens);
    }

    [Fact]
    public async Task AnUnrelatedEditOfAFileWithoutAccountIdsDoesNotSkipAnAccount()
    {
        var path = Path.Combine(_root, "no-ids.json");
        // hand-edited rows without an id: each reload of the file generates new ids
        var rows = $$$"""{"provider":"zai","label":"work","apiKey":"{{{WorkKey}}}"},{"provider":"zai","label":"personal","apiKey":"{{{PersonalKey}}}"}""";
        await File.WriteAllTextAsync(path, $$$"""{"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["zai"]}}]}],"quotaAccounts":[{{{rows}}}]}""");
        var store = new ConfigStore(path);
        var accounts = store.Get().QuotaAccounts;
        var http = new Script();
        var agent = new QuotaMonitor(store, new ListLog()) { HttpHandler = http };
        http.Reply = _ =>
        {
            // an edit that has nothing to do with the accounts
            File.WriteAllText(path, $$$"""{"display":{"theme":"dark"},"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["zai"]}}]}],"quotaAccounts":[{{{rows}}}]}""");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));
            return Json(Body);
        };

        await agent.ExtraAccountsTickAsync(accounts, Now, default);

        Assert.Equal([WorkKey, PersonalKey], http.Tokens);
    }

    [Fact]
    public void AChangedProviderRowWithAnIdDoesNotGetTheStoredKeyBack()
    {
        var path = Path.Combine(_root, "changed-provider.json");
        File.WriteAllText(path, """{"quotaAccounts":[{"provider":"zai","label":"work","id":"acct-work","apiKey":"secret"}]}""");
        var store = new ConfigStore(path);
        var id = Assert.Single(store.Get().QuotaAccounts).Id;
        Assert.Equal("acct-work", id);

        // the page leaves the key out after the provider was switched: the row has the id, so it is a new row
        Assert.Null(store.Save("{\"quotaAccounts\":[{\"provider\":\"ollama\",\"label\":\"work\",\"id\":\"" + id + "\"}]}"));

        var saved = Assert.Single(store.Get().QuotaAccounts);
        Assert.Equal("ollama", saved.Provider);
        Assert.Null(saved.ApiKey);
    }

    [Fact]
    public void ANullIdIsTreatedAsNoIdAndDoesNotThrow()
    {
        var c = SavedConfig("""{"quotaAccounts":[{"provider":"zai","label":"work","id":null}]}""");
        Assert.Equal("work", Assert.Single(c.QuotaAccounts).Label);

        // with no id the label still restores the key of the same provider and label
        var stored = new AgentConfig { QuotaAccounts = [new QuotaAccount { Id = "acct-work", Provider = "zai", Label = "work", ApiKey = "secret" }] };
        var proposed = new AgentConfig { QuotaAccounts = [new QuotaAccount { Id = null!, Provider = "zai", Label = "work" }] };
        Assert.True(QuotaAccountsConfig.KeepApiKeys(proposed, stored));
        Assert.Equal("secret", proposed.QuotaAccounts[0].ApiKey);
    }

    [Fact]
    public void AWidgetThatPicksOnlyAnAccountKeepsItsProviderPolled()
    {
        var c = SavedConfig("""{"pages":[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"quotas","enabled":true,"options":{"providers":["zai@work"]}}]}]}""");
        Assert.True(c.ShowZaiQuota());
        Assert.False(c.ShowOllamaQuota());
    }
}
