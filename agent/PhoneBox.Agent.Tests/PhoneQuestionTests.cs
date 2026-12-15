using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

[Collection("Approval request expiry")] // Other approval tests also change the process-wide phone heartbeat.
public sealed class PhoneQuestionTests : IDisposable
{
    private sealed class Clock : TimeProvider
    {
        public long Milliseconds;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Milliseconds;
    }

    private readonly Clock _clock = new();
    private readonly PhoneQuestions _questions;
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pb-questions-" + Guid.NewGuid().ToString("N"));
    private readonly ConfigStore _cfg;
    private readonly PushStore _push;
    private readonly ApprovalStore _cards;
    private readonly long _oldSeen;
    private static JsonElement Json(string text) => JsonSerializer.Deserialize<JsonElement>(text);
    private static readonly JsonElement Choice = Json("""{"question":"Which layout?","options":["A","Б"]}""");

    public PhoneQuestionTests()
    {
        _questions = new PhoneQuestions(_clock);
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, """{"claude":{"phoneApprovals":true,"timeoutSec":30}}""");
        _cfg = new ConfigStore(path);
        _push = new PushStore(NullLogger<PushStore>.Instance, Path.Combine(_dir, "push.json"));
        _cards = new ApprovalStore(_push, NullLogger<ApprovalStore>.Instance);
        _oldSeen = Interlocked.Exchange(ref ApprovalStore.PhoneLastSeen, long.MaxValue);
    }

    private Task<string?> Ask(JsonElement value, CancellationToken ct = default) =>
        _questions.AskAsync(value, _cfg, _cards, ct);

    private Task<IResult> Send(HttpRequest req) => _questions.HandleAsync(req, 9876, _cfg, _cards);

    private static HttpRequest Request(string? query = null)
    {
        var ctx = new DefaultHttpContext();
        ctx.Connection.LocalPort = 9876;
        ctx.Connection.RemoteIpAddress = System.Net.IPAddress.Loopback;
        ctx.Request.Method = "POST";
        ctx.Request.Host = new HostString("127.0.0.1", 9876);
        ctx.Request.ContentType = "application/json";
        ctx.Request.QueryString = new QueryString(query);
        ctx.Request.Body = new MemoryStream("""{"jsonrpc":"2.0","method":"tools/list","id":1}"""u8.ToArray());
        return ctx.Request;
    }

    private static HttpRequest Settings()
    {
        var req = Request();
        req.Headers["Sec-Fetch-Site"] = "same-origin";
        req.Headers["Sec-Fetch-Mode"] = "cors";
        req.Headers["Sec-Fetch-Dest"] = "empty";
        req.Headers.Origin = $"http://{req.Host}";
        return req;
    }

    private static int? Status(IResult result) => Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode;

    private static Uri Copy(ConfigStore cfg)
    {
        string? address = null;
        Assert.Equal(204, Status(PhoneQuestions.CopyAddress(Settings(), 9876, cfg, (value, sensitive) =>
        {
            Assert.True(sensitive);
            address = value;
        })));
        return new Uri(Assert.IsType<string>(address));
    }

    [Fact]
    public void OnlySavedOptInAndTheSettingsPageCanIssueAnAddress()
    {
        var c = _cfg.Get().Claude;
        int? TryCopy(HttpRequest req) => Status(PhoneQuestions.CopyAddress(req, 9876, _cfg, (_, _) => Assert.Fail()));
        Assert.Equal(404, TryCopy(Settings()));
        c.CodexQuestions = true;
        c.PhoneApprovals = false;
        Assert.Equal(404, TryCopy(Settings()));
        c.PhoneApprovals = true;
        Assert.Equal(404, TryCopy(Request()));
        var foreign = Settings();
        foreign.Headers.Origin = "https://example.org";
        Assert.Equal(404, TryCopy(foreign));
        var phone = Settings();
        phone.HttpContext.Connection.LocalPort++;
        Assert.Equal(404, TryCopy(phone));
        var path = Path.Combine(_dir, "codex-mcp.key");
        Assert.False(File.Exists(path));
        File.WriteAllText(path, "broken");
        Assert.Equal(500, TryCopy(Settings()));
        Assert.Equal("broken", File.ReadAllText(path));
    }

    [Fact]
    public void FailedKeyPublicationLeavesNoPartialFileAndCopyCanRetry()
    {
        _cfg.Get().Claude.CodexQuestions = true;
        var path = Path.Combine(_dir, "codex-mcp.key");
        Directory.CreateDirectory(path); // Block the final rename after the private file was written.
        Assert.Equal(500, Status(PhoneQuestions.CopyAddress(Settings(), 9876, _cfg, (_, _) => Assert.Fail())));
        Assert.Empty(Directory.EnumerateFiles(_dir, "codex-mcp.key*"));
        Directory.Delete(path);
        var address = Copy(_cfg);
        Assert.Equal(address.Query[5..], File.ReadAllText(path));
        Assert.Single(Directory.EnumerateFiles(_dir, "codex-mcp.key*"));
    }

    [Fact]
    public void NewKeyIsPrivateEvenInASharedConfigDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            var dir = new DirectoryInfo(_dir);
            var acl = dir.GetAccessControl();
            acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null),
                FileSystemRights.Read, InheritanceFlags.ObjectInherit, PropagationFlags.InheritOnly, AccessControlType.Allow));
            dir.SetAccessControl(acl);
        }

        _cfg.Get().Claude.CodexQuestions = true;
        var address = Copy(_cfg);
        var key = new FileInfo(Path.Combine(_dir, "codex-mcp.key"));
        // A concurrent creator that also saw a missing key must not replace the first one.
        Assert.Throws<IOException>(() => AppPaths.CreateNewPrivate(key.FullName).Dispose());
        Assert.Equal(address, Copy(_cfg));
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(key.FullName));
            return;
        }

        using var user = WindowsIdentity.GetCurrent();
        var security = key.GetAccessControl();
        Assert.True(security.AreAccessRulesProtected);
        Assert.Equal(user.User, security.GetOwner(typeof(SecurityIdentifier)));
        var rule = Assert.Single(security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>());
        Assert.Equal(user.User, rule.IdentityReference);
        Assert.Equal(AccessControlType.Allow, rule.AccessControlType);
    }

    [Fact]
    public async Task KeyStaysLocalAndSurvivesRestartWithoutChangingTheConfig()
    {
        _cfg.Get().Claude.CodexQuestions = true;
        var original = File.ReadAllText(_cfg.Path);
        var address = Copy(_cfg);
        Assert.Equal("http://127.0.0.1:9876/api/codex/mcp", address.GetLeftPart(UriPartial.Path));
        Assert.Matches(@"^\?key=[a-zA-Z0-9_-]{43}$", address.Query);
        Assert.Equal(original, File.ReadAllText(_cfg.Path));
        var restart = new ConfigStore(_cfg.Path);
        restart.Get().Claude.CodexQuestions = true;
        Assert.Equal(address, Copy(restart));
        Assert.DoesNotContain(address.Query[5..], JsonSerializer.Serialize(_cfg.Get()));
        var panel = JsonSerializer.Serialize(_cfg.Get().ToPublic());
        Assert.DoesNotContain(address.Query[5..], panel);
        Assert.DoesNotContain("codexQuestions", panel, StringComparison.OrdinalIgnoreCase);
        var other = Directory.CreateDirectory(Path.Combine(_dir, "other"));
        var fresh = new ConfigStore(Path.Combine(other.FullName, "config.json"));
        fresh.Get().Claude.PhoneApprovals = fresh.Get().Claude.CodexQuestions = true;
        var otherKey = Copy(fresh).Query;
        Assert.NotEqual(address.Query, otherKey);
        foreach (var query in new[] { "", "?key=", otherKey, address.Query + "&" + address.Query[1..] })
            Assert.Equal(404, Status(await Send(Request(query))));
        Assert.IsAssignableFrom<IValueHttpResult>(await _questions.HandleAsync(Request(address.Query), 9876, restart, _cards));
        Assert.Empty(_cards.Snapshot());
    }

    private static byte[] CallBody(JsonElement args) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        jsonrpc = "2.0", id = "call-1", method = "tools/call",
        @params = new { name = "ask_on_phone", arguments = args }
    });

    private Uri RotateKey()
    {
        _cfg.Get().Claude.CodexQuestions = false;
        File.Delete(Path.Combine(_dir, "codex-mcp.key"));
        _cfg.Get().Claude.CodexQuestions = true;
        return Copy(_cfg);
    }

    [Fact]
    public async Task BearerRequiresOneCredentialAndTheSameLocalChecks()
    {
        _cfg.Get().Claude.CodexQuestions = true;
        var address = Copy(_cfg);
        var bearer = "Bearer " + address.Query[5..];
        HttpRequest WithHeader(string header, string? query = null)
        {
            var req = Request(query);
            req.Headers.Authorization = header;
            return req;
        }

        Assert.IsAssignableFrom<IValueHttpResult>(await Send(WithHeader(bearer)));
        var duplicate = WithHeader(bearer);
        duplicate.Headers.Append("Authorization", bearer);
        var remote = WithHeader(bearer);
        remote.HttpContext.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("192.0.2.1");
        foreach (var req in new[] { duplicate, remote, WithHeader("Bearer wrong"), WithHeader("Basic " + address.Query[5..]),
            WithHeader(bearer, address.Query), WithHeader("Bearer wrong", address.Query), WithHeader(bearer, "?key=") })
            Assert.Equal(404, Status(await Send(req)));
        var browser = WithHeader(bearer);
        browser.Headers.Origin = "http://127.0.0.1:9876";
        Assert.Equal(403, Status(await Send(browser)));
        RotateKey();
        Assert.Equal(404, Status(await Send(WithHeader(bearer))));
    }

    private HttpRequest AuthenticatedRequest(bool bearer)
    {
        var query = Copy(_cfg).Query;
        if (!bearer) return Request(query);
        var request = Request();
        request.Headers.Authorization = "Bearer " + query[5..];
        return request;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KeyRotationWhileReadingTheBodyPreventsTheCard(bool bearer)
    {
        _cfg.Get().Claude.CodexQuestions = true;
        var req = AuthenticatedRequest(bearer);
        var pipe = new System.IO.Pipelines.Pipe();
        await using var body = pipe.Reader.AsStream();
        req.Body = body;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        req.HttpContext.RequestAborted = timeout.Token;
        var pending = Send(req);
        Assert.False(pending.IsCompleted);
        var current = RotateKey();
        await pipe.Writer.WriteAsync(CallBody(Choice));
        await pipe.Writer.CompleteAsync();

        Assert.Equal(404, Status(await pending));
        Assert.Empty(_cards.Snapshot());
        Assert.IsAssignableFrom<IValueHttpResult>(await Send(Request(current.Query)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KeyIsProtectedThroughPublicationButCanRotateWhileWaitingForTheAnswer(bool bearer)
    {
        _cfg.Get().Claude.CodexQuestions = true;
        var req = AuthenticatedRequest(bearer);
        req.Body = new MemoryStream(CallBody(Choice));
        // The event runs synchronously while the agent publishes the card.
        Exception? duringPublish = null;
        void TryDelete() => duringPublish = Record.Exception(() => File.Delete(Path.Combine(_dir, "codex-mcp.key")));
        if (OperatingSystem.IsWindows()) _push.Emitted += TryDelete;
        var pending = Send(req);
        _push.Emitted -= TryDelete;
        var card = Assert.Single(_cards.Snapshot());
        RotateKey();
        Assert.True(_cards.Decide(card.Id, "answer", "Б"));
        Assert.Equal(404, Status(await pending));
        Assert.Empty(_cards.Snapshot());
        if (OperatingSystem.IsWindows()) Assert.IsType<IOException>(duringPublish);
    }

    [Theory]
    [InlineData(false, "Б")]
    [InlineData(true, "Свой ответ")]
    public async Task McpCallReturnsJustTheAnswerToItsRequest(bool typed, string answer)
    {
        _cfg.Get().Claude.CodexQuestions = true;
        _cfg.Get().Claude.CodexTypedAnswers = typed;
        var req = Request(Copy(_cfg).Query);
        req.Body = new MemoryStream(CallBody(typed ? Json("""{"question":"Name?"}""") : Choice));
        var pending = Send(req);
        Assert.True(_cards.Decide(Assert.Single(_cards.Snapshot()).Id, "answer", answer));
        var response = JsonSerializer.SerializeToElement(Assert.IsAssignableFrom<IValueHttpResult>(await pending).Value);
        Assert.Equal("call-1", response.GetProperty("id").GetString());
        var result = response.GetProperty("result");
        Assert.False(result.GetProperty("isError").GetBoolean());
        var text = Assert.Single(result.GetProperty("content").EnumerateArray()).GetProperty("text").GetString();
        var reply = Assert.Single(Json(text!).EnumerateObject());
        Assert.Equal("answer", reply.Name);
        Assert.Equal(answer, reply.Value.GetString());
    }

    [Fact]
    public async Task ChoiceTrimsTheLabelButReturnsTheExactValue()
    {
        _cfg.Get().Claude.CodexQuestions = true;
        var pending = Ask(Json("""{"question":"Which?","options":[" A ","B"]}"""));
        var card = Assert.Single(_cards.Snapshot());
        var option = card.Options![0];
        Assert.Equal("A", option.Label);
        Assert.False(_cards.Decide(card.Id, "answer", option.Label));
        Assert.True(_cards.Decide(card.Id, "answer", option.Value));
        Assert.Equal(" A ", await pending);
    }

    [Fact]
    public async Task ExistingPhonePromptsDoNotEnableMcpOrFreeText()
    {
        var claude = _cfg.Get().Claude;
        claude.AnswerQuestions = claude.TypedAnswers = true;
        var result = await Send(Request());
        Assert.Equal(404, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
        Assert.False(claude.CodexTypedAnswers);
        claude.CodexQuestions = true;
        claude.PhoneApprovals = false;
        Assert.Null(await Ask(Choice));
        Assert.Empty(_cards.Snapshot());
    }

    [Fact]
    public async Task OptInAndCardTypeAreEnforced()
    {
        Assert.Null(await Ask(Choice));
        _cfg.Get().Claude.CodexQuestions = true;
        var task = Ask(Choice);
        var card = Assert.Single(_cards.Snapshot());
        Assert.Equal("question", card.Kind);
        Assert.Equal("Local MCP", card.Source);
        Assert.Equal("Question only", card.Project);
        Assert.True(card.Reply);
        Assert.False(card.Always);
        Assert.False(card.Custom);
        Assert.False(_cards.Decide(card.Id, "answer", "other"));
        Assert.False(_cards.Decide(card.Id, "allow"));
        Assert.False(_cards.Decide(card.Id, "deny"));
        Assert.True(_cards.Decide(card.Id, "answer", "Б"));
        Assert.Equal("Б", await task);
        Assert.False(_cards.Decide(card.Id, "answer", "A"));
        Assert.Empty(_cards.Snapshot());
    }

    [Fact]
    public async Task OnlyOneClientCanAskAndCancellationReleasesTheSlot()
    {
        _cfg.Get().Claude.CodexQuestions = true;
        using var cts = new CancellationTokenSource();
        var first = Ask(Choice, cts.Token);
        var id = Assert.Single(_cards.Snapshot()).Id;
        Assert.Null(await Ask(Choice));
        Assert.Equal(id, Assert.Single(_cards.Snapshot()).Id);
        Assert.False(first.IsCompleted);
        cts.Cancel();
        Assert.Null(await first);
        Assert.False(_cards.Decide(id, "answer", "Б"));
        var next = Ask(Choice);
        var other = Assert.Single(_cards.Snapshot()).Id;
        Assert.NotEqual(id, other);
        Assert.True(_cards.Decide(other, "answer", "A"));
        Assert.Equal("A", await next);
        Assert.Empty(_cards.Snapshot());
    }

    [Fact]
    public async Task TypedAnswerNeedsBothSwitchesEvenWhenAlreadyDisplayed()
    {
        var c = _cfg.Get().Claude;
        var open = Json("""{"question":"Name?"}""");
        c.CodexQuestions = true;
        Assert.Null(await Ask(open));
        c.CodexTypedAnswers = true;
        var first = Ask(open);
        Assert.True(_cards.Decide(Assert.Single(_cards.Snapshot()).Id, "answer", "  Привет! "));
        Assert.Equal("Привет!", await first);
        var second = Ask(Choice);
        c.CodexTypedAnswers = false;
        Assert.True(_cards.Decide(Assert.Single(_cards.Snapshot()).Id, "answer", "custom"));
        Assert.Null(await second);
        var third = Ask(Choice);
        c.CodexQuestions = false;
        Assert.True(_cards.Decide(Assert.Single(_cards.Snapshot()).Id, "answer", "A"));
        Assert.Null(await third);
    }

    [Fact]
    public async Task SkippingPausesNewQuestionsWithoutExtendingThePauseOnRetry()
    {
        _cfg.Get().Claude.CodexQuestions = true;
        var first = Ask(Choice);
        _clock.Milliseconds += 15_000;
        Assert.True(_cards.Decide(Assert.Single(_cards.Snapshot()).Id, "skip"));
        Assert.Null(await first);
        _clock.Milliseconds += 9_999;
        var retry = Ask(Choice);
        Assert.Empty(_cards.Snapshot());
        Assert.Null(await retry);
        _clock.Milliseconds++;
        var next = Ask(Choice);
        Assert.True(_cards.Decide(Assert.Single(_cards.Snapshot()).Id, "answer", "A"));
        Assert.Equal("A", await next);
    }

    [Fact]
    public async Task NoImplicitAnswers()
    {
        _cfg.Get().Claude.CodexQuestions = true;
        Interlocked.Exchange(ref ApprovalStore.PhoneLastSeen, 0);
        Assert.Null(await Ask(Choice));
        Assert.Empty(_cards.Snapshot());
        Interlocked.Exchange(ref ApprovalStore.PhoneLastSeen, long.MaxValue);
        var t = Ask(Choice);
        Assert.True(_cards.Decide(Assert.Single(_cards.Snapshot()).Id, "skip"));
        Assert.Null(await t);
    }

    [Theory]
    [InlineData("""{"question":"Which\u200B?","options":["A"]}""")]
    [InlineData("""{"question":"Which?","topic":"One\u200E","options":["A"]}""")]
    [InlineData("""{"question":"Which?","options":["A\u200F"]}""")]
    [InlineData("""{"question":"Which?","options":["\u061CA"]}""")]
    [InlineData("""{"question":"Which?","options":[" A ","a"]}""")]
    [InlineData("""{"question":"Which?","options":["x"],"multiSelect":true}""")]
    [InlineData("""{"question":"Which?","question":"Other?","options":["x"]}""")]
    [InlineData("""{"question":"Which?","options":["x"],"cmd":"unused"}""")]
    [InlineData("""{"question":"Which?","options":["x"],"isSecret":true}""")]
    [InlineData("""{"question":" ","options":["x"]}""")]
    [InlineData("""{"question":"What?","options":[]}""")]
    [InlineData("""{"question":"What?","options":["1","2","3","4","5","6","7"]}""")]
    [InlineData("""{"question":"What?","options":[1]}""")]
    public async Task InvalidInputDoesNotCreateACard(string payload)
    {
        _cfg.Get().Claude.CodexQuestions = true;
        var result = Ask(Json(payload));
        Assert.Empty(_cards.Snapshot());
        Assert.Null(await result);
    }

    [Fact]
    public async Task RejectsPhonePortsRemoteHostsAndBrowsersEvenWithTheKey()
    {
        _cfg.Get().Claude.CodexQuestions = true;
        var key = Copy(_cfg).Query;
        foreach (var path in new[] { PhoneQuestions.Endpoint, PhoneQuestions.Endpoint + "/copy" })
        {
            Assert.False(Lan.AllowedOverLan(path));
            Assert.False(UsbLink.Allowed("POST", path));
        }
        foreach (Action<HttpRequest> change in new Action<HttpRequest>[] {
            r => r.HttpContext.Connection.LocalPort++,
            r => r.HttpContext.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("192.0.2.1"),
            r => r.Host = new HostString("example.org", 9876),
            r => r.Host = new HostString("127.0.0.1", 9875) })
        {
            var req = Request(key);
            change(req);
            Assert.Equal(404, Status(await Send(req)));
        }
        var browser = Request(key);
        browser.Headers.Origin = "http://127.0.0.1:9876";
        Assert.Equal(403, Status(await Send(browser)));
        browser.Headers.Remove("Origin");
        browser.Headers["Sec-Fetch-Site"] = "same-origin";
        Assert.Equal(403, Status(await Send(browser)));
        Assert.Empty(_cards.Snapshot());
    }

    [Fact]
    public async Task SixSingleChoicesRespectTheTimeoutCapAndNoPhoneAsksInChat()
    {
        _cfg.Get().Claude.CodexQuestions = true;
        _cfg.Get().Claude.TimeoutSec = 120;
        var args = Json("""{"question":"Which?","options":["1","2","3","4","5","6"]}""");
        var active = Ask(args);
        var card = Assert.Single(_cards.Snapshot());
        Assert.Equal(50_000, card.ExpiresAt - card.CreatedAt);
        Assert.False(_cards.Decide(card.Id, "answer", "1,2"));
        Assert.True(_cards.Decide(card.Id, "answer", "6"));
        Assert.Equal("6", await active);

        Interlocked.Exchange(ref ApprovalStore.PhoneLastSeen, 0);
        var req = Request(Copy(_cfg).Query);
        req.Body = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new
        {
            jsonrpc = "2.0", id = 1, method = "tools/call", @params = new { name = "ask_on_phone", arguments = args }
        }));
        var result = await Send(req);
        var reply = JsonSerializer.SerializeToElement(Assert.IsAssignableFrom<IValueHttpResult>(result).Value).GetProperty("result");
        Assert.True(reply.GetProperty("isError").GetBoolean());
        Assert.Contains("Please ask in the chat", reply.GetProperty("content")[0].GetProperty("text").GetString());
        Assert.Empty(_cards.Snapshot());
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref ApprovalStore.PhoneLastSeen, _oldSeen);
        _push.Dispose();
        Directory.Delete(_dir, true);
    }
}
