using System.Net;
using System.Text;
using System.Text.Json;
using System.Net.Http.Json;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>Fake Home Assistant for the PhoneBox tap-to-talk conversation endpoint.</summary>
public sealed class HomeAssistantConversationTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "phonebox-ha-voice-" + Guid.NewGuid().ToString("N"));
    private readonly ConfigStore _store;
    private readonly FakeHomeAssistant _ha = new("ha-secret-token");
    private readonly FakeHomeAssistant _haB = new("ha-b-token");
    public int OutboundRequestCount { get; private set; }

    public HomeAssistantConversationTests()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{}");
        _store = new ConfigStore(path);
    }

    private void Configure(bool enabled = true, bool hiddenForPhone = false, FakeHomeAssistant? server = null, bool useHttp = false, bool? control = true)
    {
        var voiceOptions = new Dictionary<string, object?>
        {
            ["language"] = "en-US",
            ["tts"] = false
        };
        if (control is not null) voiceOptions["control"] = control.Value;
        var voiceWidget = new
        {
            id = "voice",
            type = HomeAssistant.VoiceWidgetType,
            x = 0,
            y = 0,
            w = 6,
            h = 4,
            options = voiceOptions
        };
        server ??= _ha;
        var configuredUrl = useHttp
            ? server.Url
            : server.Url.Replace("http://", "https://", StringComparison.OrdinalIgnoreCase);
        var error = _store.Save(JsonSerializer.Serialize(new
        {
            homeAssistant = new { url = configuredUrl, token = server.Token },
            phones = hiddenForPhone
                ? new object[] { new { id = "phone", name = "Phone", pages = new[] { "other" } } }
                : Array.Empty<object>(),
            pages = new object[]
            {
                new { id = "home", title = "Home", enabled, widgets = new object[] { voiceWidget } },
                new { id = "other", title = "Other", enabled = true, widgets = Array.Empty<object>() }
            }
        }));
        if (error is not null) throw new Exception(error);
    }

    private HomeAssistant Client(ListLogger<HomeAssistant>? log = null)
    {
        var ha = new HomeAssistant(_store, log ?? new ListLogger<HomeAssistant>());
        ha.SendAsync = async (request, completion, ct) =>
        {
            OutboundRequestCount++;
            var uri = request.RequestUri ?? throw new InvalidOperationException("request has no URI");
            var haA = new Uri(_ha.Url);
            var haB = new Uri(_haB.Url);
            var fake = uri.Host.Equals(haA.Host, StringComparison.OrdinalIgnoreCase) && uri.Port == haA.Port
                ? _ha
                : uri.Host.Equals(haB.Host, StringComparison.OrdinalIgnoreCase) && uri.Port == haB.Port
                    ? _haB
                    : throw new InvalidOperationException("unexpected Home Assistant destination");
            fake.Authorization = request.Headers.Authorization?.ToString() ?? "";
            fake.Path = request.RequestUri?.AbsolutePath ?? "";
            fake.RequestHost = uri.Host;
            fake.RequestPort = uri.Port;
            fake.RequestBody = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);

            if (fake.HoldResponse is { } hold)
                await hold.Task.WaitAsync(ct);

            string body;
            if (fake.Authorization != "Bearer " + fake.Token)
            {
                return new HttpResponseMessage(HttpStatusCode.Unauthorized)
                {
                    Content = new StringContent("{\"error\":\"unauthorized\"}", Encoding.UTF8, "application/json")
                };
            }
            if (fake.Status != HttpStatusCode.OK)
            {
                return new HttpResponseMessage(fake.Status)
                {
                    Content = new StringContent("{\"error\":\"private Home Assistant body\"}", Encoding.UTF8, "application/json")
                };
            }
            body = fake.RawResponse ?? JsonSerializer.Serialize(new
            {
                response = new
                {
                    speech = new
                    {
                        plain = new { speech = fake.Reply }
                    }
                }
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        };
        return ha;
    }

    [Fact]
    public async Task ProcessesTextWithTheSavedHomeAssistantTokenAndReturnsOnlySpeech()
    {
        Configure();
        _ha.Reply = "The kitchen light is on.";

        var result = await Client().ProcessVoiceAsync("phone", "home/voice", "Turn on the kitchen light", default);

        Assert.Equal(200, result.Status);
        Assert.Null(result.Error);
        Assert.Equal("The kitchen light is on.", result.Reply);
        Assert.Equal("Bearer " + _ha.Token, _ha.Authorization);
        Assert.Equal("/api/conversation/process", _ha.Path);
        using var body = JsonDocument.Parse(_ha.RequestBody);
        Assert.Equal("Turn on the kitchen light", body.RootElement.GetProperty("text").GetString());
        Assert.Equal("en-US", body.RootElement.GetProperty("language").GetString());
    }

    [Fact]
    public async Task RefusesMissingHiddenOrLongText()
    {
        Configure(hiddenForPhone: true);
        Assert.Equal(403, (await Client().ProcessVoiceAsync("phone", "home/voice", "hello", default)).Status);

        Configure();
        Assert.Equal(400, (await Client().ProcessVoiceAsync("phone", "home/voice", "  \n\t  ", default)).Status);
        Assert.Equal(413, (await Client().ProcessVoiceAsync("phone", "home/voice", new string('x', HomeAssistant.VoiceMaxTextChars * 2 + 1), default)).Status);
        Assert.Equal(0, OutboundRequestCount);
    }

    [Fact]
    public async Task SendsRecognizedFreeTextDirectly()
    {
        Configure();
        _ha.Reply = "The kitchen light is on.";

        var result = await Client().ProcessVoiceAsync("phone", "home/voice", "Turn off every light and unlock the door", default);

        Assert.Equal(200, result.Status);
        using var body = JsonDocument.Parse(_ha.RequestBody);
        Assert.Equal("Turn off every light and unlock the door", body.RootElement.GetProperty("text").GetString());
    }

    [Fact]
    public async Task SendsAnUnrelatedFreeConversationAction()
    {
        Configure();
        _ha.Reply = "I can help with that.";

        var result = await Client().ProcessVoiceAsync("phone", "home/voice", "What is on my shopping list?", default);

        Assert.Equal(200, result.Status);
        using var body = JsonDocument.Parse(_ha.RequestBody);
        Assert.Equal("What is on my shopping list?", body.RootElement.GetProperty("text").GetString());
    }

    [Theory]
    [InlineData(null, 403)]
    [InlineData(false, 403)]
    [InlineData(true, 200)]
    public async Task VoiceControlMustBeExplicitlyEnabled(bool? control, int expectedStatus)
    {
        Configure(control: control);

        var result = await Client().ProcessVoiceAsync("phone", "home/voice", "Turn on the kitchen light", default);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(control == true ? 1 : 0, OutboundRequestCount);
    }

    [Theory]
    [InlineData("application/json", true)]
    [InlineData("application/json; charset=utf-8", true)]
    [InlineData("application/vnd.home-assistant+json", true)]
    [InlineData("application/x-www-form-urlencoded", false)]
    [InlineData(null, false)]
    public void HomeAssistantVoiceAcceptsOnlyJsonContentTypes(string? contentType, bool accepted)
    {
        Assert.Equal(accepted, Program.IsHomeAssistantVoiceJsonContentType(contentType));
    }

    [Theory]
    [InlineData("application/json", "{\"text\":\"Turn on the kitchen light\"}", 200)]
    [InlineData("application/vnd.home-assistant+json", "{\"text\":\"Turn on the kitchen light\"}", 200)]
    [InlineData("application/x-www-form-urlencoded", "text=Turn+on+the+kitchen+light", 415)]
    [InlineData(null, "{\"text\":\"Turn on the kitchen light\"}", 415)]
    [InlineData("application/json", "{\"text\":", 400)]
    public async Task HomeAssistantVoiceRequestContentBinding(string? contentType, string requestBody, int expectedStatus)
    {
        var context = new DefaultHttpContext();
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(requestBody));
        context.Request.ContentLength = context.Request.Body.Length;
        context.Request.ContentType = contentType;

        var read = await Program.ReadHomeAssistantVoiceRequestAsync(context.Request, default);

        Assert.Equal(expectedStatus, read.Status);
        Assert.Equal(0, OutboundRequestCount);
        if (expectedStatus == 200)
        {
            Assert.Equal("Turn on the kitchen light", read.Body?.Text);
        }
        else
        {
            Assert.Null(read.Body);
        }
    }

    [Theory]
    [InlineData(null, 403)]
    [InlineData(false, 403)]
    [InlineData(true, 200)]
    public async Task NestedStackVoiceControlIsChecked(bool? control, int expectedStatus)
    {
        var voiceOptions = control is null
            ? new Dictionary<string, object?>()
            : new Dictionary<string, object?> { ["control"] = control.Value };
        var stack = new
        {
            id = "stack",
            type = "stack",
            x = 0,
            y = 0,
            w = 6,
            h = 4,
            options = new
            {
                widgets = new object[]
                {
                    new { id = "voice", type = "ha-voice", enabled = true, options = voiceOptions }
                }
            }
        };
        var error = _store.Save(JsonSerializer.Serialize(new
        {
            homeAssistant = new { url = _ha.Url, token = _ha.Token },
            pages = new object[]
            {
                new { id = "home", title = "Home", enabled = true, widgets = new object[] { stack } }
            }
        }));
        if (error is not null) throw new Exception(error);

        var result = await Client().ProcessVoiceAsync("phone", "home/stack:voice", "Turn on the kitchen light", default);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(control == true ? 1 : 0, OutboundRequestCount);
    }

    [Fact]
    public async Task RejectsVoiceForWidgetOnADisabledPage()
    {
        var path = Path.Combine(_dir, "config.json");
        var voice = """
            {"id":"voice","type":"ha-voice","x":0,"y":0,"w":6,"h":4,
             "options":{"control":true}}
            """;
        File.WriteAllText(path, $"{{\"homeAssistant\":{{\"url\":\"{_ha.Url}\",\"token\":\"{_ha.Token}\"}},\"pages\":[{{\"id\":\"off\",\"title\":\"Off\",\"enabled\":false,\"widgets\":[{voice}]}},{{\"id\":\"on\",\"title\":\"On\",\"enabled\":true,\"widgets\":[]}}]}}");

        var ha = Client();
        var result = await ha.ProcessVoiceAsync("phone", "off/voice", "Turn on the kitchen light", default);

        Assert.Equal(403, result.Status);
        Assert.Equal(0, OutboundRequestCount);
    }

    [Fact]
    public async Task SendsArbitraryRecognizedTextWithoutAnAllowlist()
    {
        Configure();
        var result = await Client().ProcessVoiceAsync("phone", "home/voice", "Turn off every light and unlock the door", default);
        Assert.Equal(200, result.Status);
        Assert.Equal(1, OutboundRequestCount);
    }

    [Fact]
    public async Task NormalizesWhitespaceBeforeApplyingTheTextLimit()
    {
        Configure();
        _ha.Reply = "ok";

        var result = await Client().ProcessVoiceAsync(
            "phone", "home/voice", "turn   on", default);

        Assert.Equal(200, result.Status);
        using var body = JsonDocument.Parse(_ha.RequestBody);
        Assert.Equal("turn on", body.RootElement.GetProperty("text").GetString());
    }

    [Fact]
    public async Task RejectsOverlongNormalizedTextInsteadOfMatchingAThousandCharacterPrefix()
    {
        Configure();

        var result = await Client().ProcessVoiceAsync(
            "phone", "home/voice", new string('x', HomeAssistant.VoiceMaxTextChars + 1), default);

        Assert.Equal(413, result.Status);
        Assert.Equal(0, OutboundRequestCount);
    }

    [Fact]
    public async Task RequiresConfiguredHttpHomeAssistant()
    {
        var path = Path.Combine(_dir, "config.json");
        var voice = "{\"id\":\"voice\",\"type\":\"ha-voice\",\"x\":0,\"y\":0,\"w\":6,\"h\":4,\"options\":{\"control\":true}}";
        File.WriteAllText(path, $"{{\"pages\":[{{\"id\":\"home\",\"title\":\"Home\",\"enabled\":true,\"widgets\":[{voice}]}}]}}");
        Assert.Equal(400, (await Client().ProcessVoiceAsync("phone", "home/voice", "hello", default)).Status);

        File.WriteAllText(path, $"{{\"homeAssistant\":{{\"url\":\"ftp://ha.local\",\"token\":\"secret\"}},\"pages\":[{{\"id\":\"home\",\"title\":\"Home\",\"enabled\":true,\"widgets\":[{voice}]}}]}}");
        Assert.Equal(400, (await Client().ProcessVoiceAsync("phone", "home/voice", "hello", default)).Status);
    }

    [Fact]
    public async Task AcceptsAnHttpHomeAssistantAddress()
    {
        Configure(useHttp: true);
        _ha.Reply = "The kitchen light is on.";

        var result = await Client().ProcessVoiceAsync("phone", "home/voice", "Turn on the kitchen light", default);

        Assert.Equal(200, result.Status);
        Assert.Equal("The kitchen light is on.", result.Reply);
        Assert.Equal("Bearer " + _ha.Token, _ha.Authorization);
        using var body = JsonDocument.Parse(_ha.RequestBody);
        Assert.Equal("Turn on the kitchen light", body.RootElement.GetProperty("text").GetString());
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, 502)]
    [InlineData(HttpStatusCode.Forbidden, 502)]
    [InlineData(HttpStatusCode.InternalServerError, 502)]
    public async Task MapsHomeAssistantStatusWithoutLeakingItsBody(HttpStatusCode haStatus, int expected)
    {
        Configure();
        _ha.Status = haStatus;
        _ha.Reply = "PRIVATE RESPONSE THAT MUST NOT RETURN";

        var result = await Client().ProcessVoiceAsync("phone", "home/voice", "private-request", default);

        Assert.Equal(expected, result.Status);
        Assert.Equal("upstream", result.ErrorCode);
        Assert.Equal("Home Assistant did not answer", result.Error);
        Assert.DoesNotContain("private", result.Error ?? "", StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PRIVATE", result.Error ?? "", StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("401", result.Error ?? "");
        Assert.DoesNotContain("403", result.Error ?? "");
        Assert.DoesNotContain("500", result.Error ?? "");
        Assert.Null(result.Reply);
    }

    [Fact]
    public async Task RejectsAResponseOverTheRawByteLimit()
    {
        Configure();
        _ha.RawResponse = new string('x', HomeAssistant.VoiceMaxResponseBytes + 1);
        var result = await Client().ProcessVoiceAsync("phone", "home/voice", "hello", default);
        Assert.Equal(502, result.Status);
        Assert.Equal("Home Assistant returned too much text", result.Error);
        Assert.Equal("responseTooLarge", result.ErrorCode);
        Assert.Null(result.Reply);
    }

    [Fact]
    public async Task ReplyUsesItsOwnFourThousandCharacterLimit()
    {
        Configure();
        _ha.Reply = new string('r', HomeAssistant.VoiceMaxReplyChars + 500);
        var result = await Client().ProcessVoiceAsync("phone", "home/voice", "hello", default);
        Assert.Equal(200, result.Status);
        Assert.Equal(HomeAssistant.VoiceMaxReplyChars, result.Reply?.Length);
    }

    [Fact]
    public async Task RejectsMalformedOrMissingSpokenReply()
    {
        Configure();
        _ha.RawResponse = "{not-json";
        Assert.Equal(502, (await Client().ProcessVoiceAsync("phone", "home/voice", "hello", default)).Status);

        _ha.RawResponse = "{\"response\":{\"speech\":{}}}";
        Assert.Equal(502, (await Client().ProcessVoiceAsync("phone", "home/voice", "hello", default)).Status);
    }

    [Fact]
    public async Task SpokenTextAndResponseDoNotReachTheAgentLog()
    {
        Configure();
        var log = new ListLogger<HomeAssistant>();
        _ha.Reply = "private spoken answer";

        await Client(log).ProcessVoiceAsync("phone", "home/voice", "private-spoken-request", default);

        var lines = string.Join("\n", log.Lines);
        Assert.DoesNotContain("private-spoken-request", lines, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("private spoken answer", lines, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(_ha.Token, lines, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AspNetRequestPipelineDoesNotLogExactSpokenRequestText()
    {
        const string spoken = "private-spoken-request";
        var provider = new CapturingLogProvider();
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Information);
        builder.Logging.AddProvider(provider);
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
        await using var app = builder.Build();
        app.MapPost("/api/conversation/process", (HttpRequest req) => Results.Ok(new { ok = true }));
        await app.StartAsync();
        try
        {
            using var client = new HttpClient();
            using var response = await client.PostAsJsonAsync(
                $"http://127.0.0.1:{port}/api/conversation/process?widget=home%2Fvoice",
                new { text = spoken });
            Assert.True(response.IsSuccessStatusCode);
        }
        finally
        {
            await app.StopAsync();
        }

        var lines = string.Join("\n", provider.Lines);
        Assert.DoesNotContain(spoken, lines, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ConversationRouteIsPairedPhoneOnlyInLanAllowList()
    {
        var lan = new LanConfig { Enabled = true, Token = "phone-key", WebhookToken = "hook-key" };
        Assert.True(Lan.AllowedOverLan("/api/conversation/process"));
        Assert.Equal(Lan.LanAccess.Phone, Lan.AuthorizeRequest(lan, "POST", "/api/conversation/process", "", "Bearer phone-key", null));
        Assert.True(UsbLink.Allowed("POST", "/api/conversation/process"));
        Assert.Equal(Lan.LanAccess.Denied, Lan.AuthorizeRequest(lan, "POST", "/api/conversation/process", "", null, null));
        Assert.Equal(Lan.LanAccess.Denied, Lan.AuthorizeRequest(lan, "POST", "/api/conversation/process", "", "Bearer hook-key", null));
        Assert.Equal(Lan.LanAccess.Denied, Lan.AuthorizeRequest(lan, "POST", "/api/conversation/process", "https://evil.example", "Bearer phone-key", null));
        Assert.False(Lan.AllowedOverLan("/api/conversation/process/test"));
        Assert.False(Lan.AllowedOverLan("/api/ha/test"));
        Assert.Equal(Lan.LanAccess.Denied, Lan.AuthorizeRequest(lan, "POST", "/api/ha/test", "", "Bearer phone-key", null));

        lan.Enabled = false;
        Assert.Equal(Lan.LanAccess.Denied, Lan.AuthorizeRequest(lan, "POST", "/api/conversation/process", "", "Bearer phone-key", null));
    }

    [Fact]
    public async Task AStalledHomeAssistantAnswerReturnsAFixedTimeoutWithoutSecrets()
    {
        Configure();
        _ha.HoldResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            var ha = Client();
            ha.VoiceTimeout = TimeSpan.FromMilliseconds(50);
            var result = await ha.ProcessVoiceAsync("phone", "home/voice", "stalled-request", default)
                .WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(504, result.Status);
            Assert.Equal("Home Assistant did not answer", result.Error);
            Assert.Equal("timeout", result.ErrorCode);
            Assert.DoesNotContain(_ha.Url, result.Error ?? "");
            Assert.DoesNotContain(_ha.Token, result.Error ?? "");
            Assert.DoesNotContain("PRIVATE", result.Error ?? "");
            Assert.Null(result.Reply);
        }
        finally
        {
            _ha.HoldResponse?.TrySetResult();
        }
    }

    [Fact]
    public async Task ACallerCancellationIsPropagatedInsteadOfMappedAsAHomeAssistantTimeout()
    {
        Configure();
        _ha.HoldResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using var caller = new CancellationTokenSource();

        try
        {
            var task = Client().ProcessVoiceAsync("phone", "home/voice", "cancelled-request", caller.Token);
            caller.CancelAfter(TimeSpan.FromMilliseconds(50));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                task.WaitAsync(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            _ha.HoldResponse?.TrySetResult();
        }
    }

    [Fact]
    public async Task AResponseArrivingBeforeTheVoiceDeadlineStillSucceeds()
    {
        Configure();
        _ha.Reply = "The kitchen light is on.";
        var ha = Client();
        ha.VoiceTimeout = TimeSpan.FromSeconds(10);
        var send = ha.SendAsync;
        ha.SendAsync = async (request, completion, ct) =>
        {
            await Task.Delay(50, ct);
            return await send(request, completion, ct);
        };

        var result = await ha.ProcessVoiceAsync("phone", "home/voice", "Turn on the kitchen light", default)
            .WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(200, result.Status);
        Assert.Null(result.Error);
        Assert.Equal("The kitchen light is on.", result.Reply);
    }

    [Fact]
    public async Task ChangingHomeAssistantServerAndTokenDoesNotReuseTheOldConnection()
    {
        Configure(server: _ha);
        _ha.Reply = "answer from server A";
        var first = await Client().ProcessVoiceAsync("phone", "home/voice", "request for server A", default);
        Assert.Equal(200, first.Status);
        Assert.Equal("Bearer " + _ha.Token, _ha.Authorization);

        Configure(server: _haB);
        _haB.Reply = "answer from server B";
        var second = await Client().ProcessVoiceAsync("phone", "home/voice", "request for server B", default);

        Assert.Equal(200, second.Status);
        Assert.Equal("answer from server B", second.Reply);
        Assert.Equal("Bearer " + _haB.Token, _haB.Authorization);
        Assert.Equal(new Uri(_ha.Url).Host, _ha.RequestHost);
        Assert.Equal(new Uri(_ha.Url).Port, _ha.RequestPort);
        Assert.Equal(new Uri(_haB.Url).Host, _haB.RequestHost);
        Assert.Equal(new Uri(_haB.Url).Port, _haB.RequestPort);
        Assert.DoesNotContain(_haB.Token, _ha.Authorization, StringComparison.Ordinal);
        using var oldBody = JsonDocument.Parse(_ha.RequestBody);
        using var newBody = JsonDocument.Parse(_haB.RequestBody);
        Assert.Equal("request for server A", oldBody.RootElement.GetProperty("text").GetString());
        Assert.Equal("request for server B", newBody.RootElement.GetProperty("text").GetString());
    }

    private sealed class CapturingLogProvider : ILoggerProvider
    {
        private readonly List<string> _lines = [];
        public IReadOnlyList<string> Lines { get { lock (_lines) return _lines.ToList(); } }
        public ILogger CreateLogger(string categoryName) => new CapturingLogger(_lines);
        public void Dispose() { }

        private sealed class CapturingLogger(List<string> lines) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                lock (lines) lines.Add(formatter(state, exception));
            }
        }
    }

    public void Dispose()
    {
        _ha.HoldResponse?.TrySetResult();
        _haB.HoldResponse?.TrySetResult();
        _ha.Dispose();
        _haB.Dispose();
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private sealed class FakeHomeAssistant : IDisposable
    {
        private readonly HttpListener _server = TestPorts.Listen();
        private readonly Task _loop;
        private readonly List<string> _requests = [];

        public string Token { get; }
        public string Url => _server.Prefixes.Single().TrimEnd('/');
        public string Reply { get; set; } = "Done.";
        public string? RawResponse { get; set; }
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public TaskCompletionSource? HoldResponse { get; set; }
        public string Authorization { get; set; } = "";
        public string Path { get; set; } = "";
        public string RequestHost { get; set; } = "";
        public int RequestPort { get; set; }
        public string RequestBody { get; set; } = "";
        public string[] Requests { get { lock (_requests) return _requests.ToArray(); } }

        public FakeHomeAssistant(string token)
        {
            Token = token;
            _loop = Task.Run(Serve);
        }

        private async Task Serve()
        {
            while (_server.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await _server.GetContextAsync(); }
                catch { return; }
                _ = Task.Run(() => Answer(ctx));
            }
        }

        private async Task Answer(HttpListenerContext ctx)
        {
            try
            {
                Authorization = ctx.Request.Headers["Authorization"] ?? "";
                Path = ctx.Request.Url!.AbsolutePath;
                using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                RequestBody = await reader.ReadToEndAsync();
                lock (_requests) _requests.Add(Path);

                if (HoldResponse is { } hold) await hold.Task.WaitAsync(TimeSpan.FromSeconds(12));

                string body;
                if (Authorization != "Bearer " + Token)
                {
                    ctx.Response.StatusCode = 401;
                    body = "{\"error\":\"unauthorized\"}";
                }
                else if (Status != HttpStatusCode.OK)
                {
                    ctx.Response.StatusCode = (int)Status;
                    body = "{\"error\":\"private Home Assistant body\"}";
                }
                else
                {
                    body = RawResponse ?? JsonSerializer.Serialize(new
                    {
                        response = new
                        {
                            speech = new
                            {
                                plain = new { speech = Reply }
                            }
                        }
                    });
                }

                var bytes = Encoding.UTF8.GetBytes(body);
                ctx.Response.ContentType = "application/json";
                ctx.Response.StatusCode = ctx.Response.StatusCode == 0 ? 200 : ctx.Response.StatusCode;
                await ctx.Response.OutputStream.WriteAsync(bytes);
                ctx.Response.Close();
            }
            catch (HttpListenerException) { }
            catch (ObjectDisposedException) { }
        }

        public void Dispose()
        {
            _server.Close();
            try { _loop.Wait(TimeSpan.FromSeconds(5)); } catch (AggregateException) { }
        }
    }
}
