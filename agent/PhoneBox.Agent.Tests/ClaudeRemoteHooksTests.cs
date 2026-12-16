using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>
/// Claude Code on other machines (Settings › AI approvals): each machine has a named key of its own, which opens only the
/// three Claude Code hook endpoints on the Wi-Fi port, only in the Authorization header, and only while the switch is on.
/// The card names the machine from the key that matched. The phone's key, the webhook key and no key never open them.
/// </summary>
[Collection("Approval request expiry")] // shares the static PhoneLastSeen with ApprovalExpiryTests
public sealed class ClaudeRemoteHooksTests : IDisposable
{
    private const string PhoneKey = "phone-key-0123456789abcdefghijklmnopqrstuvwxyz";
    private const string WebhookKey = "webhook-key-0123456789abcdefghijklmnopqrstuvwxyz";
    private const string NasKey = "nas-key-0123456789abcdefghijklmnopqrstuvwxyz_AB";
    private const string VmKey = "vm-key-0123456789abcdefghijklmnopqrstuvwxyz-ABCD";
    private static readonly string[] HookPaths = [ClaudeHook.Endpoint, ClaudeHook.StopEndpoint, ClaudeHook.ContinuedEndpoint];

    private static LanConfig Lan_(bool enabled = true) => new() { Enabled = enabled, Port = 8766, Token = PhoneKey, WebhookToken = WebhookKey };

    private static ClaudeConfig Claude(bool on = true, params ClaudeRemoteMachine[] machines) =>
        new() { RemoteHooks = on, RemoteMachines = [.. machines] };

    private static ClaudeRemoteMachine Nas() => new() { Id = "aaaaaaaaaaaa", Name = "nas", Key = NasKey };
    private static ClaudeRemoteMachine Vm() => new() { Id = "bbbbbbbbbbbb", Name = "vm", Key = VmKey };

    private readonly long _phone = Interlocked.Read(ref ApprovalStore.PhoneLastSeen);
    private readonly string _dir = Directory.CreateTempSubdirectory("pb-claude-remote-").FullName;
    private readonly PushStore _events;
    private readonly ApprovalStore _store;

    public ClaudeRemoteHooksTests()
    {
        _events = new PushStore(NullLogger<PushStore>.Instance, Path.Combine(_dir, "events.json"));
        _store = new ApprovalStore(_events, NullLogger<ApprovalStore>.Instance);
        Interlocked.Exchange(ref ApprovalStore.PhoneLastSeen, long.MaxValue);
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref ApprovalStore.PhoneLastSeen, _phone);
        _events.Dispose();
        Directory.Delete(_dir, recursive: true);
    }

    private static Lan.LanAccess Access(string method, string path, string? header, string? query = null, ClaudeConfig? claude = null,
        LanConfig? lan = null, string origin = "") =>
        Lan.AuthorizeRequest(lan ?? Lan_(), method, new PathString(path), origin, header, query, claude ?? Claude(true, Nas(), Vm()));

    // ------------------------------------------------------------------ who opens what

    [Fact]
    public void EachMachineKeyOpensTheThreeHookEndpointsAndNothingElse()
    {
        foreach (var key in new[] { NasKey, VmKey })
        {
            foreach (var path in HookPaths)
                Assert.Equal(Lan.LanAccess.RemoteHook, Access("POST", path, $"Bearer {key}"));
            foreach (var path in new[] { "/api/state", "/api/push/ci", "/api/notify", "/api/settings", "/api/hooks/codex/permission",
                "/api/hooks/claude/permission/x", "/api/claude/remote", "/api/workbuddy/hook", "/api/ai/activity" })
                Assert.Equal(Lan.LanAccess.Denied, Access("POST", path, $"Bearer {key}"));
            Assert.Equal(Lan.LanAccess.Denied, Access("GET", "/api/state", $"Bearer {key}"));
        }
    }

    [Fact]
    public void TheMachineIsTheOneWhoseKeyMatched()
    {
        var claude = Claude(true, Nas(), Vm());
        Assert.Equal("nas", Lan.RemoteHookMachine(Lan_(), claude, "POST", ClaudeHook.Endpoint, "", $"Bearer {NasKey}")?.Name);
        Assert.Equal("vm", Lan.RemoteHookMachine(Lan_(), claude, "POST", ClaudeHook.Endpoint, "", $"Bearer {VmKey}")?.Name);
        Assert.Null(Lan.RemoteHookMachine(Lan_(), claude, "POST", ClaudeHook.Endpoint, "", "Bearer " + NasKey[..^1]));
    }

    [Fact]
    public void NoOtherKeyAndNoKeyOpenTheHookEndpoints()
    {
        foreach (var path in HookPaths)
        {
            Assert.Equal(Lan.LanAccess.Denied, Access("POST", path, $"Bearer {PhoneKey}"));
            Assert.Equal(Lan.LanAccess.Denied, Access("POST", path, $"Bearer {WebhookKey}"));
            Assert.Equal(Lan.LanAccess.Denied, Access("POST", path, null, WebhookKey));
            Assert.Equal(Lan.LanAccess.Denied, Access("POST", path, null, NasKey)); // URLs end up in logs
            Assert.Equal(Lan.LanAccess.Denied, Access("POST", path, null));
            Assert.Equal(Lan.LanAccess.Denied, Access("POST", path, "Bearer "));
            // no machine at all: nothing opens them either
            Assert.Equal(Lan.LanAccess.Denied, Access("POST", path, $"Bearer {PhoneKey}", claude: Claude(true)));
            Assert.Equal(Lan.LanAccess.Denied, Access("POST", path, $"Bearer {WebhookKey}", claude: Claude(false)));
        }
        // a caller that passes no Claude Code settings (the old signature) gets nothing on them
        Assert.Equal(Lan.LanAccess.Denied, Lan.AuthorizeRequest(Lan_(), "POST", new PathString(ClaudeHook.Endpoint), "", $"Bearer {NasKey}", null));
        // and the other keys keep working as before
        Assert.Equal(Lan.LanAccess.Phone, Access("GET", "/api/state", $"Bearer {PhoneKey}"));
        Assert.Equal(Lan.LanAccess.Webhook, Access("POST", "/api/push/ci", $"Bearer {WebhookKey}"));
    }

    [Fact]
    public void AMachineKeyIsRefusedOffTheSwitchFromABrowserWithAnotherMethodOrWithoutBearer()
    {
        Assert.Equal(Lan.LanAccess.Denied, Access("POST", ClaudeHook.Endpoint, $"Bearer {NasKey}", claude: Claude(false, Nas())));
        Assert.Equal(Lan.LanAccess.Denied, Access("POST", ClaudeHook.Endpoint, $"Bearer {NasKey}", origin: "https://evil.example"));
        Assert.Equal(Lan.LanAccess.Denied, Access("GET", ClaudeHook.Endpoint, $"Bearer {NasKey}"));
        Assert.Equal(Lan.LanAccess.Denied, Access("POST", ClaudeHook.Endpoint, NasKey));
        Assert.Equal(Lan.LanAccess.Denied, Access("POST", ClaudeHook.Endpoint, $"Bearer {NasKey}", lan: Lan_(enabled: false)));
    }

    [Fact]
    public void ARemovedMachineOpensNothing()
    {
        Assert.Equal(Lan.LanAccess.Denied, Access("POST", ClaudeHook.Endpoint, $"Bearer {NasKey}", claude: Claude(true, Vm())));
        Assert.Equal(Lan.LanAccess.RemoteHook, Access("POST", ClaudeHook.Endpoint, $"Bearer {VmKey}", claude: Claude(true, Vm())));
    }

    // a hand-edited config read without Normalize: a key two machines share, or that is another key, or that is weak, opens nothing
    [Fact]
    public void ASharedOrWeakKeyOpensNothing()
    {
        var twin = new ClaudeRemoteMachine { Id = "cccccccccccc", Name = "twin", Key = NasKey };
        Assert.Equal(Lan.LanAccess.Denied, Access("POST", ClaudeHook.Endpoint, $"Bearer {NasKey}", claude: Claude(true, Nas(), twin)));
        var phone = new ClaudeRemoteMachine { Id = "cccccccccccc", Name = "p", Key = PhoneKey };
        Assert.Equal(Lan.LanAccess.Denied, Access("POST", ClaudeHook.Endpoint, $"Bearer {PhoneKey}", claude: Claude(true, phone)));
        var hook = new ClaudeRemoteMachine { Id = "cccccccccccc", Name = "w", Key = WebhookKey };
        Assert.Equal(Lan.LanAccess.Denied, Access("POST", ClaudeHook.Endpoint, $"Bearer {WebhookKey}", claude: Claude(true, hook)));
        var weak = new ClaudeRemoteMachine { Id = "cccccccccccc", Name = "weak", Key = "a" };
        Assert.Equal(Lan.LanAccess.Denied, Access("POST", ClaudeHook.Endpoint, "Bearer a", claude: Claude(true, weak)));
        var unnamed = new ClaudeRemoteMachine { Id = "cccccccccccc", Name = "", Key = VmKey };
        Assert.Equal(Lan.LanAccess.Denied, Access("POST", ClaudeHook.Endpoint, $"Bearer {VmKey}", claude: Claude(true, unnamed)));
    }

    // ------------------------------------------------------------------ the settings

    [Fact]
    public void ANewConfigHasTheSwitchOffAndNoMachine()
    {
        var c = new ConfigStore(Path.Combine(_dir, "config.json")).Get();
        Assert.False(c.Claude.RemoteHooks);
        Assert.Empty(c.Claude.RemoteMachines);
    }

    [Fact]
    public void NormalizeNamesIdsAndKeysTheMachines()
    {
        var lan = Lan_();
        var list = ConfigStore.NormalizeRemoteMachines(
        [
            new() { Id = "aaaaaaaaaaaa", Name = "  nas​ ", Key = NasKey },          // kept, name cleaned
            new() { Id = "", Name = "vm", Key = "" },                                    // new id, new key
            new() { Id = "x", Name = "NAS", Key = VmKey },                               // same name in other case: dropped
            new() { Id = "aaaaaaaaaaaa", Name = "pi", Key = NasKey },                    // same id and key as nas: new id, new key
            new() { Id = "dddddddddddd", Name = "phone", Key = PhoneKey },               // the phone's key: replaced
            new() { Id = "eeeeeeeeeeee", Name = "short", Key = "short'; rm -rf ~ #" },   // weak: replaced
            new() { Id = "ffffffffffff", Name = "   ", Key = VmKey },                    // no name: dropped
            null,
        ], lan);
        Assert.Equal(["nas", "vm", "pi", "phone", "short"], list.Select(m => m.Name));
        Assert.Equal(NasKey, list[0].Key);
        Assert.Equal("aaaaaaaaaaaa", list[0].Id);
        Assert.All(list, m => Assert.True(ClaudeRemoteMachine.ValidId(m.Id)));
        Assert.All(list, m => Assert.True(ClaudeRemoteMachine.StrongKey(m.Key)));
        Assert.Equal(list.Count, list.Select(m => m.Id).Distinct().Count());
        Assert.Equal(list.Count, list.Select(m => m.Key).Distinct().Count());
        Assert.DoesNotContain(list, m => m.Key == PhoneKey || m.Key == WebhookKey);
        Assert.NotEqual("aaaaaaaaaaaa", list[2].Id);
    }

    [Fact]
    public void NormalizeKeepsAtMostTwentyMachinesAndCleansNames()
    {
        var many = Enumerable.Range(0, 30).Select(i => new ClaudeRemoteMachine { Name = $"m{i}" });
        Assert.Equal(ClaudeRemoteMachine.Max, ConfigStore.NormalizeRemoteMachines(many, Lan_()).Count);
        Assert.Equal("a-name", ClaudeRemoteMachine.CleanName("‮a-\u0000name‍"));
        Assert.Equal(ClaudeRemoteMachine.MaxName, ClaudeRemoteMachine.CleanName(new string('x', 100)).Length);
    }

    [Fact]
    public void AMachineMadeInTheFileGetsItsKeyWrittenOnce()
    {
        var file = Path.Combine(_dir, "config.json");
        File.WriteAllText(file, """{"claude":{"remoteHooks":true,"remoteMachines":[{"name":"nas"}]}}""");
        var store = new ConfigStore(file);
        store.PersistGenerated();
        var key = store.Get().Claude.RemoteMachines.Single().Key;
        Assert.True(ClaudeRemoteMachine.StrongKey(key));
        Assert.Equal(key, new ConfigStore(file).Get().Claude.RemoteMachines.Single().Key);
    }

    [Fact]
    public void MachineKeysAreSecretsOfTheSettings()
    {
        var settings = JsonNode.Parse($$$"""{"claude":{"remoteHooks":true,"remoteMachines":[{"id":"aaaaaaaaaaaa","name":"nas","key":"{{{NasKey}}}"}]}}""")!.AsObject();
        SettingsSecrets.Redact(settings);
        var m = settings["claude"]!["remoteMachines"]![0]!;
        Assert.Null(m["key"]);
        Assert.Equal("nas", (string)m["name"]!);
        Assert.Equal("aaaaaaaaaaaa", (string)m["id"]!);

        // a save without the key keeps the stored key of the same id, and only that id's
        var stored = new AgentConfig { Claude = Claude(true, Nas(), Vm()) };
        var proposed = new AgentConfig
        {
            Claude = Claude(true,
                new ClaudeRemoteMachine { Id = "aaaaaaaaaaaa", Name = "nas", Key = null },
                new ClaudeRemoteMachine { Id = "zzzzzzzzzzzz", Name = "new", Key = null },
                new ClaudeRemoteMachine { Id = "bbbbbbbbbbbb", Name = "vm", Key = "" }),
        };
        Assert.True(SettingsSecrets.Keep(proposed, stored, "{}"));
        Assert.Equal(NasKey, proposed.Claude.RemoteMachines[0].Key);
        Assert.Null(proposed.Claude.RemoteMachines[1].Key); // an unknown id gets no one's key
        Assert.Equal("", proposed.Claude.RemoteMachines[2].Key); // New key: made on save
    }

    // ------------------------------------------------------------------ the cards

    private Task<string?> Ask(string id, string session, ClaudeRemoteMachine? machine, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return _store.AskAsync(new Approval(id, "Claude Code", session, "p", "/work/p", "Run a command", "ls", null, now, now + 60_000,
            Machine: machine?.Name, MachineId: machine?.Id), ct);
    }

    private static JsonElement Event(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public async Task AMachineWithdrawsOnlyItsOwnCards()
    {
        using var abort = new CancellationTokenSource();
        // the same session id on this computer and on two other machines
        var local = Ask("local", "s1", null, abort.Token);
        var nas = Ask("nas", "s1", Nas(), abort.Token);
        var vm = Ask("vm", "s1", Vm(), abort.Token);
        var prompt = Event("""{"hook_event_name":"UserPromptSubmit","session_id":"s1"}""");

        // another machine given the name "nas" does not own nas's card: the id decides
        Assert.Equal(0, ClaudeHook.Continued(prompt, _store, new ClaudeRemoteMachine { Id = "cccccccccccc", Name = "nas", Key = NasKey }));
        // nas renamed while its card waits still withdraws it
        Assert.Equal(1, ClaudeHook.Continued(prompt, _store, new ClaudeRemoteMachine { Id = Nas().Id, Name = "server", Key = NasKey }));
        Assert.Null(await nas.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(["local", "vm"], _store.Snapshot().Select(a => a.Id).Order());
        // this computer's hook withdraws only this computer's card
        Assert.Equal(1, ClaudeHook.Continued(prompt, _store));
        Assert.Null(await local.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(["vm"], _store.Snapshot().Select(a => a.Id));
        abort.Cancel();
        await vm.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task AMachineHasAtMostTwentyCardsWaiting()
    {
        using var abort = new CancellationTokenSource();
        var waiting = Enumerable.Range(0, ApprovalStore.MaxPerMachine).Select(i => Ask($"nas{i}", $"s{i}", Nas(), abort.Token)).ToList();
        Assert.Equal(ApprovalStore.MaxPerMachine, _store.Snapshot().Count);
        // one more from that machine gets no decision at once, so Claude Code asks there
        Assert.Null(await Ask("nas-over", "x", Nas(), abort.Token).WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.DoesNotContain(_store.Snapshot(), a => a.Id == "nas-over");
        // another machine and this computer are not held back by it
        var vm = Ask("vm", "x", Vm(), abort.Token);
        var local = Ask("local", "x", null, abort.Token);
        Assert.Contains(_store.Snapshot(), a => a.Id == "vm");
        Assert.Contains(_store.Snapshot(), a => a.Id == "local");
        abort.Cancel();
        await Task.WhenAll(waiting.Append(vm).Append(local)).WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void TheCardCarriesTheMachineNameToThePhoneButNotItsId()
    {
        var a = new Approval("1", "Claude Code", "s", "p", "/w", "t", "d", null, 0, 1, Machine: "nas", MachineId: "aaaaaaaaaaaa");
        var json = JsonSerializer.Serialize(a, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Contains("\"machine\":\"nas\"", json);
        Assert.Contains("\"source\":\"Claude Code\"", json);
        Assert.DoesNotContain("aaaaaaaaaaaa", json);
    }

    [Fact]
    public void AnAnswerGoesBackOnlyWhileTheMachineStillHasItsKey()
    {
        var asked = Nas();
        Assert.True(ClaudeHook.StillAllowed(asked, Claude(true, Nas(), Vm())));
        Assert.False(ClaudeHook.StillAllowed(asked, Claude(false, Nas())));          // switched off
        Assert.False(ClaudeHook.StillAllowed(asked, Claude(true, Vm())));            // removed
        Assert.False(ClaudeHook.StillAllowed(asked, Claude(true,                     // new key
            new ClaudeRemoteMachine { Id = asked.Id, Name = "nas", Key = VmKey })));
    }

    // ------------------------------------------------------------------ what goes on the other machine

    [Fact]
    public void TheHooksToCopyHoldThePinButNoKey()
    {
        using var rsa = RSA.Create(2048);
        using var cert = new CertificateRequest("CN=test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var pin = ClaudeHook.PublicKeyPin(cert);
        Assert.StartsWith("sha256//", pin);
        Assert.Equal(Convert.ToBase64String(SHA256.HashData(cert.PublicKey.ExportSubjectPublicKeyInfo())), pin["sha256//".Length..]);

        var snippet = ClaudeHook.RemoteHooksSnippet("192.168.1.121", 8766, pin, 120);
        var text = snippet.ToJsonString();
        Assert.DoesNotContain("Bearer", text);
        Assert.DoesNotContain("X-PhoneBox-Machine", text); // the name comes from the key, not from the request
        var hooks = snippet["hooks"]!.AsObject();
        Assert.Equal(["PermissionRequest", "PostToolUse", "UserPromptSubmit", "Stop"], hooks.Select(p => p.Key));
        var commands = hooks.SelectMany(p => p.Value!.AsArray()).SelectMany(g => g!["hooks"]!.AsArray())
            .Select(h => (string)h!["command"]!).ToList();
        Assert.Equal(5, commands.Count);
        foreach (var cmd in commands)
        {
            Assert.Contains($"--pinnedpubkey '{pin}'", cmd);
            Assert.Contains("-H @\"$HOME/.claude/phonebox-hook.key\"", cmd);
            Assert.StartsWith("curl -s --noproxy '*'", cmd);
            Assert.EndsWith(" || exit 0", cmd);
            Assert.Contains("https://192.168.1.121:8766/api/hooks/claude/", cmd);
        }
        var permission = hooks["PermissionRequest"]![0]!;
        Assert.Equal("*", (string)permission["matcher"]!);
        Assert.Equal(135, (int)permission["hooks"]![0]!["timeout"]!);
        Assert.Contains(ClaudeHook.Endpoint, (string)permission["hooks"]![0]!["command"]!);
        Assert.Equal(10, (int)hooks["PostToolUse"]![0]!["hooks"]![0]!["timeout"]!);
        Assert.Contains(ClaudeHook.StopEndpoint, (string)hooks["Stop"]![1]!["hooks"]![0]!["command"]!);

        Assert.Contains("https://[fd7a::1]:8766/", ClaudeHook.RemoteHookCommand("fd7a::1", 8766, pin, ClaudeHook.Endpoint, 3));
    }
}
