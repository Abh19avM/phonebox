using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>
/// Rules with more than one condition (#943): not, all and any, nested up to three groups deep, a hold after the
/// condition ends, and a release value for pushed numbers (#242); old single-condition rules read as before.
/// </summary>
public sealed class RuleConditionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"phonebox-rule-cond-{Guid.NewGuid():N}");
    private readonly PushStore _push;
    private long _now = 1_000_000;

    public RuleConditionTests()
    {
        Directory.CreateDirectory(_dir);
        _push = new PushStore(NullLogger<PushStore>.Instance, Path.Combine(_dir, "push.json"));
    }

    public void Dispose()
    {
        _push.Dispose();
        Directory.Delete(_dir, true);
    }

    private ConfigStore Config(string rulesJson)
    {
        var path = Path.Combine(_dir, $"config-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, $$"""{ "rules": {{rulesJson}} }""");
        return new ConfigStore(path);
    }

    private RuleEngine Engine(ConfigStore cfg)
    {
        var engine = new RuleEngine(cfg, _push,
            new SessionMonitor(NullLogger<SessionMonitor>.Instance), new MediaMonitor(NullLogger<MediaMonitor>.Instance),
            new SystemMonitor(NullLogger<SystemMonitor>.Instance), new PrivacyMonitor(NullLogger<PrivacyMonitor>.Instance),
            new CalendarMonitor(cfg, NullLogger<CalendarMonitor>.Instance), new ObsMonitor(cfg, NullLogger<ObsMonitor>.Instance),
            new QuotaMonitor(NullLogger<QuotaMonitor>.Instance), new GitHubMonitor(NullLogger<GitHubMonitor>.Instance),
            new BatteryMonitor(NullLogger<BatteryMonitor>.Instance), new PingMonitor(), new AudioControl(),
            NullLogger<RuleEngine>.Instance);
        engine.Ticks = () => _now;
        return engine;
    }

    private void Set(string key, object? value)
    {
        if (value is null) _push.Remove(key);
        else _push.Set(key, JsonSerializer.SerializeToElement(value), null);
    }

    private bool Active(RuleEngine engine, string id = "r")
    {
        engine.Evaluate();
        return engine.Active().Contains(id);
    }

    private const string A = """{ "when": "push", "match": "a" }""";
    private const string B = """{ "when": "push", "match": "b" }""";

    [Theory]
    [InlineData("all", false, false, false, false)]
    [InlineData("all", true, false, false, false)]
    [InlineData("all", false, true, false, false)]
    [InlineData("all", true, true, false, true)]
    [InlineData("any", false, false, false, false)]
    [InlineData("any", true, false, false, true)]
    [InlineData("any", false, true, false, true)]
    [InlineData("any", true, true, false, true)]
    [InlineData("all", true, true, true, false)]     // not all
    [InlineData("all", true, false, true, true)]
    [InlineData("any", false, false, true, true)]    // not any = none of them
    [InlineData("any", true, false, true, false)]
    public void AllAnyAndNotFollowTheirTruthTables(string group, bool a, bool b, bool not, bool expected)
    {
        var engine = Engine(Config($$"""[ { "id": "r", "when": "{{group}}", "not": {{(not ? "true" : "false")}}, "conditions": [ {{A}}, {{B}} ], "then": "night" } ]"""));
        Set("a", a); Set("b", b);
        Assert.Equal(expected, Active(engine));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void NotTurnsASingleConditionAround(bool on, bool expected)
    {
        var engine = Engine(Config("""[ { "id": "r", "when": "push", "match": "a", "not": true, "then": "night" } ]"""));
        Set("a", on);
        Assert.Equal(expected, Active(engine));
    }

    [Theory]
    [InlineData(true, false, false, true)]   // a and (b or not c): c is off, so "not c" holds
    [InlineData(true, false, true, false)]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, false, false)]
    public void GroupsNest(bool a, bool b, bool c, bool expected)
    {
        var engine = Engine(Config($$"""
            [ { "id": "r", "when": "all", "then": "night", "conditions": [ {{A}},
                { "when": "any", "conditions": [ {{B}}, { "when": "push", "match": "c", "not": true } ] } ] } ]
            """));
        Set("a", a); Set("b", b); Set("c", c);
        Assert.Equal(expected, Active(engine));
    }

    [Fact]
    public void DetailJoinsTheConditionsThatHold()
    {
        var engine = Engine(Config($$"""
            [ { "id": "r", "when": "all", "then": "notify", "text": "{detail}", "whileActive": false,
                "conditions": [ { "when": "push", "match": "t", "op": ">", "arg": "30" }, { "when": "push", "match": "door" }, { "when": "push", "match": "x", "not": true } ] } ]
            """));
        Set("t", 31); Set("door", "open");
        var seq = _push.Seq;
        Assert.True(Active(engine));
        Assert.Equal("31 · open", _push.Since(seq).Single(e => e.Kind == "notify").Data!.Value.GetProperty("text").GetString());
    }

    [Fact]
    public void HoldKeepsTheRuleActiveAfterTheConditionEnds()
    {
        var engine = Engine(Config("""[ { "id": "r", "when": "push", "match": "a", "holdSec": 30, "then": "night" } ]"""));
        Set("a", true);
        Assert.True(Active(engine));
        Set("a", false);
        _now += 1000; Assert.True(Active(engine));
        _now += 28_000; Assert.True(Active(engine));     // 29 s after it ended
        Set("a", true);                                    // back during the hold: still the same activation
        _now += 1000; Assert.True(Active(engine));
        Set("a", false);
        _now += 1000; Assert.True(Active(engine));
        _now += 29_999; Assert.True(Active(engine));
        _now += 1; Assert.False(Active(engine));          // 30 s after it ended for good
    }

    [Fact]
    public void WithoutAHoldARuleEndsAfterTheUsualReleaseDelay()
    {
        var engine = Engine(Config("""[ { "id": "r", "when": "push", "match": "a", "then": "night" } ]"""));
        Set("a", true);
        Assert.True(Active(engine));
        Set("a", false);
        _now += 1000; Assert.True(Active(engine));
        _now += RuleEngine.ReleaseSec * 1000 - 1; Assert.True(Active(engine));
        _now += 1; Assert.False(Active(engine));
    }

    [Fact]
    public void AHoldShorterThanTheReleaseDelayChangesNothing()
    {
        Assert.Equal(RuleEngine.ReleaseSec * 1000L, RuleEngine.ReleaseMs(new RuleConfig { When = "push", HoldSec = 2 }));
        Assert.Equal(0, RuleEngine.ReleaseMs(new RuleConfig { When = "time" }));              // a time window ends on the minute
        Assert.Equal(60_000, RuleEngine.ReleaseMs(new RuleConfig { When = "time", HoldSec = 60 }));
    }

    [Fact]
    public void ReleaseValueKeepsTheRuleOnUntilTheValueComesBack()
    {
        var engine = Engine(Config("""[ { "id": "r", "when": "push", "match": "t", "op": ">", "arg": "35", "releaseArg": "32", "then": "night" } ]"""));
        Set("t", 34); Assert.False(Active(engine));
        Set("t", 35.5); Assert.True(Active(engine));      // above 35: on
        Set("t", 34.9);
        _now += 10_000; Assert.True(Active(engine));      // between the two: stays on
        Set("t", 32);
        _now += 10_000; Assert.True(Active(engine));      // at the release value: still on
        Set("t", 31.9);
        _now += 1000; Assert.True(Active(engine));        // below it: off, after the usual release delay
        _now += RuleEngine.ReleaseSec * 1000; Assert.False(Active(engine));
        Set("t", 34);
        _now += 1000; Assert.False(Active(engine));       // between the two again, from below: stays off
    }

    [Fact]
    public void ReleaseValueWorksDownwardsAndLetsGoWhenTheValueGoes()
    {
        var engine = Engine(Config("""[ { "id": "r", "when": "push", "match": "t", "op": "<", "arg": "10", "releaseArg": "12", "then": "night" } ]"""));
        Set("t", 9); Assert.True(Active(engine));
        Set("t", 11);
        _now += 10_000; Assert.True(Active(engine));
        Set("t", null);                                    // the value went away: the latch goes with it
        _now += 10_000; Assert.True(Active(engine));
        _now += RuleEngine.ReleaseSec * 1000; Assert.False(Active(engine));
        Set("t", 11);
        _now += 1000; Assert.False(Active(engine));
    }

    [Theory]
    [InlineData(">", "35", "32", 36, false, true)]
    [InlineData(">", "35", "32", 33, false, false)]
    [InlineData(">", "35", "32", 33, true, true)]
    [InlineData(">", "35", "32", 31, true, false)]
    [InlineData(">=", "35", null, 34, true, false)]   // no release value: a plain comparison
    [InlineData("<=", "10", "12", 12, true, true)]
    [InlineData("<=", "10", "12", 12.1, true, false)]
    [InlineData("=", "10", "12", 11, true, false)]
    public void HysteresisAtTheBoundaries(string op, string arg, string? release, double value, bool wasOn, bool expected) =>
        Assert.Equal(expected, RuleEngine.Hysteresis(JsonSerializer.SerializeToElement(value), op, arg, release, wasOn));

    [Fact]
    public void ReleaseValuesInsideAGroupKeepTheirOwnState()
    {
        var engine = Engine(Config("""
            [ { "id": "r", "when": "all", "then": "night", "conditions": [
                { "when": "push", "match": "t", "op": ">", "arg": "35", "releaseArg": "32" },
                { "when": "push", "match": "fan" } ] } ]
            """));
        Set("fan", false); Set("t", 36);
        Assert.False(Active(engine));                     // t crossed, the fan is off
        Set("t", 33); Set("fan", true);
        Assert.True(Active(engine));                      // t is still latched though "fan" decided the group late
    }

    [Fact]
    public void StaleWorksInsideAGroup()
    {
        var engine = Engine(Config("""
            [ { "id": "r", "when": "any", "then": "night", "conditions": [
                { "when": "push", "match": "sensor", "op": "stale", "arg": "60" }, { "when": "push", "match": "t", "op": ">=", "arg": "30" } ] } ]
            """));
        engine.StartedAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 3_600_000;
        Set("t", 20);
        Assert.True(Active(engine));                      // "sensor" was never pushed, an hour after the start
        Set("sensor", 1);
        _now += 10_000; Assert.True(Active(engine));
        _now += RuleEngine.ReleaseSec * 1000; Assert.False(Active(engine));
    }

    [Fact]
    public void CpuDefaultWaitAppliesToANestedCpuCondition()
    {
        var rule = new RuleConfig { When = "all", Conditions = [new() { When = "always" }, new() { When = "cpu-above" }] };
        Assert.Equal(15, RuleEngine.SustainSec(rule));
        Assert.Equal(0, RuleEngine.SustainSec(new RuleConfig { When = "any", Conditions = [new() { When = "always" }] }));
    }

    [Fact]
    public void NestedTriggersTurnTheirMonitorsOn()
    {
        var cfg = Config("""
            [ { "id": "r", "when": "all", "then": "night", "conditions": [ { "when": "always" },
                { "when": "any", "conditions": [ { "when": "mic-in-use" }, { "when": "cpu-temp-above", "not": true }, { "when": "trello-due" } ] } ] } ]
            """).Get();
        Assert.Equal((true, false), PrivacyMonitor.Wanted(cfg));
        Assert.True(SystemMonitor.TempWanted(cfg));
        Assert.True(TrelloMonitor.Wanted(cfg));
    }

    [Fact]
    public void NestedMailAndWebsiteConditionsPickTheirAccountsAndSites()
    {
        var rule = new RuleConfig { When = "any", Conditions = [
            new() { When = "always" },
            new() { When = "all", Conditions = [new() { When = "mail-unread", Match = "Work" }, new() { When = "website-down", Match = "blog", Not = true }] }] };
        var cfg = new AgentConfig
        {
            Mail = new MailConfig { Accounts = [new() { Name = "Home" }, new() { Name = "Work" }] },
            Websites = new WebsiteConfig { Sites = [new() { Id = "home", Name = "Home" }, new() { Id = "blog", Name = "Blog" }] },
            Rules = [rule],
        };
        Assert.Equal(["Work"], MailMonitor.InUse(cfg).Select(a => a.Name));
        Assert.Equal(["blog"], WebsiteMonitor.InUse(cfg).Select(s => s.Id));
        rule.Enabled = false;
        Assert.Empty(MailMonitor.InUse(cfg));
        Assert.Empty(WebsiteMonitor.InUse(cfg));
    }

    [Fact]
    public void OldSingleConditionRulesLoadUnchanged()
    {
        const string old = """
            [ { "id": "warm", "name": "Too warm", "enabled": true, "when": "push", "match": "temperature", "op": ">", "arg": "28",
                "then": "notify", "text": "It is {detail} °C", "level": "warn", "whileActive": false, "priority": 5, "forSec": 0, "cooldownMin": 60 },
              { "id": "away", "when": "idle", "value": 10, "then": "goto", "page": "home" } ]
            """;
        var rules = Config(old).Get().Rules;
        Assert.Equal(2, rules.Count);
        var warm = rules[0];
        Assert.Equal(("push", "temperature", ">", "28"), (warm.When, warm.Match, warm.Op, warm.Arg));
        Assert.True(warm.Enabled);
        Assert.False(warm.Not);
        Assert.Null(warm.Conditions);
        Assert.Null(warm.ReleaseArg);
        Assert.Equal(0, warm.HoldSec);
        // and they save without the new fields
        var json = JsonSerializer.Serialize(warm, ConfigStore.WriteOpts);
        Assert.DoesNotContain("\"not\"", json);
        Assert.DoesNotContain("\"conditions\"", json);
        Assert.DoesNotContain("\"holdSec\"", json);
        Assert.DoesNotContain("\"releaseArg\"", json);
        // in the order they were written before the condition fields moved to a base class
        Assert.Equal(["id", "name", "enabled", "when", "match", "then", "text", "level", "whileActive", "priority", "forSec", "cooldownMin", "op", "arg", "sound"],
            JsonDocument.Parse(json).RootElement.EnumerateObject().Select(p => p.Name));
    }

    // the rule the settings page's editor saves for "all of: temperature above 35 (released at 32), and any of: not away
    // for 5 minutes, Teams in front", held 20 s (tools/ui-tests/rule-conditions.spec.js builds the same one)
    private const string EditorRule = """
        { "id": "hot", "name": "Hot", "enabled": true, "when": "all", "then": "notify", "text": "{detail}", "whileActive": false, "holdSec": 20,
          "conditions": [
            { "when": "push", "match": "temp", "op": ">", "arg": "35", "releaseArg": "32" },
            { "when": "any", "conditions": [ { "when": "idle", "value": 5, "not": true }, { "when": "app-in-front", "match": "Teams" } ] } ] }
        """;

    [Fact]
    public void TheEditorsRuleRoundTrips()
    {
        var path = Path.Combine(_dir, "editor.json");
        var store = new ConfigStore(path);
        Assert.Null(store.Save($$"""{ "rules": [ {{EditorRule}} ] }"""));
        var r = new ConfigStore(path).Get().Rules.Single();
        Assert.True(r.Enabled);
        Assert.Equal(("all", 20), (r.When, r.HoldSec));
        Assert.Equal(2, r.Conditions!.Count);
        Assert.Equal(("push", "temp", ">", "35", "32"), (r.Conditions[0].When, r.Conditions[0].Match, r.Conditions[0].Op, r.Conditions[0].Arg, r.Conditions[0].ReleaseArg));
        var any = r.Conditions[1];
        Assert.Equal("any", any.When);
        Assert.Equal(("idle", 5.0, true), (any.Conditions![0].When, any.Conditions[0].Value!.Value, any.Conditions[0].Not));
        Assert.Equal(("app-in-front", "Teams", false), (any.Conditions[1].When, any.Conditions[1].Match, any.Conditions[1].Not));
        Assert.Null(r.Match);
    }

    private static string Nest(int groups) =>
        groups == 0 ? A : $$"""{ "when": "all", "conditions": [ {{B}}, {{Nest(groups - 1)}} ] }""";

    [Theory]
    [InlineData("""{ "id": "r", "when": "all", "conditions": [ { "when": "nope" } ], "then": "night" }""", "Rule 'r': unknown condition 'nope'")]
    [InlineData("""{ "id": "r", "when": "any", "conditions": [], "then": "night" }""", "Rule 'r': an all / any group has no conditions")]
    [InlineData("""{ "id": "r", "name": "Warm", "when": "all", "conditions": [ { "when": "any" } ], "then": "night" }""", "Rule 'Warm': an all / any group has no conditions")]
    [InlineData("""{ "id": "r", "when": "push", "match": "t", "op": ">", "arg": "35", "releaseArg": "36", "then": "night" }""", "Rule 'r': the release value must be at or below 35")]
    [InlineData("""{ "id": "r", "when": "push", "match": "t", "op": "<=", "arg": "10", "releaseArg": "9", "then": "night" }""", "Rule 'r': the release value must be at or above 10")]
    [InlineData("""{ "id": "r", "when": "push", "match": "t", "op": ">", "arg": "35", "releaseArg": "warm", "then": "night" }""", "Rule 'r': the release value must be a number")]
    [InlineData("""{ "id": "r", "when": "push", "match": "t", "op": "=", "arg": "35", "releaseArg": "30", "then": "night" }""", "Rule 'r': a release value needs above, at least, below or at most")]
    public void SaveRefusesConditionsThatCannotWork(string rule, string error)
    {
        var store = new ConfigStore(Path.Combine(_dir, $"save-{Guid.NewGuid():N}.json"));
        Assert.Equal(error, store.Save($$"""{ "rules": [ {{rule}} ] }"""));
    }

    [Fact]
    public void GroupsNestThreeDeepAndNoDeeper()
    {
        var store = new ConfigStore(Path.Combine(_dir, "depth.json"));
        Assert.Null(store.Save($$"""{ "rules": [ { "id": "r", "then": "night", {{Nest(3)[1..]}} ] }"""));
        Assert.Equal("Rule 'r': groups can be nested at most 3 deep",
            store.Save($$"""{ "rules": [ { "id": "r", "then": "night", {{Nest(4)[1..]}} ] }"""));
    }

    [Fact]
    public void SaveRefusesTooManyConditions()
    {
        var many = string.Join(", ", Enumerable.Repeat(A, RuleCondition.MaxConditions));
        var store = new ConfigStore(Path.Combine(_dir, "many.json"));
        Assert.Equal($"Rule 'r': a rule can have at most {RuleCondition.MaxConditions} conditions",
            store.Save($$"""{ "rules": [ { "id": "r", "when": "any", "conditions": [ {{many}} ], "then": "night" } ] }"""));
        var fewer = string.Join(", ", Enumerable.Repeat(A, RuleCondition.MaxConditions - 1));
        Assert.Null(store.Save($$"""{ "rules": [ { "id": "r", "when": "any", "conditions": [ {{fewer}} ], "then": "night" } ] }"""));
    }

    [Fact]
    public void AHandEditedRuleThatCannotWorkLoadsTurnedOffAndCleaned()
    {
        var rules = Config($$"""
            [ { "id": "deep", "then": "night", {{Nest(4)[1..]}},
              { "id": "odd", "when": "any", "conditions": [ { "when": "nope" }, {{A}} ], "then": "night" },
              { "id": "empty", "when": "all", "conditions": [], "then": "night" },
              { "id": "fine", "when": "any", "conditions": [ {{A}} ], "then": "night" } ]
            """).Get().Rules;
        Assert.Equal(["deep", "odd", "empty", "fine"], rules.Select(r => r.Id));
        Assert.Equal([false, false, false, true], rules.Select(r => r.Enabled));
        Assert.Equal("Rule 'odd': unknown condition 'nope'", rules[1].LoadProblem);   // for the log, once
        Assert.Null(rules[3].LoadProblem);
        // what is left can be evaluated safely: never deeper than allowed, no unknown triggers, no empty groups
        static int Depth(RuleCondition c) => c.IsGroup ? 1 + c.Conditions!.Select(Depth).DefaultIfEmpty(0).Max() : 0;
        Assert.All(rules, r => Assert.True(Depth(r) <= RuleCondition.MaxDepth));
        Assert.All(rules.SelectMany(r => r.Leaves()), l => Assert.Contains(l.When, RuleConfig.Triggers));
        Assert.Equal(["push"], rules[1].Conditions!.Select(c => c.When));
        Assert.Equal(("always", true), (rules[2].When, rules[2].Not));
    }

    [Fact]
    public void AReleaseValueOnTheWrongSideIsDroppedOnLoad()
    {
        var r = Config("""[ { "id": "r", "when": "push", "match": "t", "op": ">", "arg": "35", "releaseArg": "40", "then": "night" } ]""").Get().Rules.Single();
        Assert.False(r.Enabled);
        Assert.Null(r.ReleaseArg);
    }
}
