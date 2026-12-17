using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>
/// The browser panel (#41) behind the agent's real request gate, on real sockets: the panel's files, the pairing claim and
/// the cookie session on the Wi-Fi port, and every way a request is refused. The phone's and the webhook's keys work as
/// before. Ports are free loopback ports picked for the test.
/// </summary>
public sealed class BrowserPanelTests : IAsyncLifetime
{
    private const string WifiKey = "wifi-key-0123456789abcdef0123456789abcdef";
    private const string WebhookKey = "hook-key-0123456789abcdef0123456789abcdef";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "pb-browser-panel-" + Guid.NewGuid());
    private readonly string _config;
    private readonly ConfigStore _store;
    private readonly BrowserSessions _sessions;
    private readonly PairingCodes _codes = PairingCodes.ForBrowsers();
    private int _stamp;
    private WebApplication? _app;
    private X509Certificate2? _cert;
    private HttpClient? _http;
    private RequestGate? _gate;
    private int _local, _usbPort, _wifi;
    private static readonly HashSet<string> Hosts = new(StringComparer.OrdinalIgnoreCase) { "127.0.0.1", "pc.tailnet.ts.net" };

    public BrowserPanelTests()
    {
        Directory.CreateDirectory(_root);
        _config = Path.Combine(_root, "config.json");
        _store = new ConfigStore(_config);
        _sessions = new BrowserSessions(Path.Combine(_root, "browsers.json"));
        WriteConfig(wifiOn: true, panelOn: true);
    }

    private void WriteConfig(bool wifiOn, bool panelOn)
    {
        static string Bool(bool b) => b ? "true" : "false";
        File.WriteAllText(_config, "{\"lan\":{\"enabled\":" + Bool(wifiOn) + ",\"browserPanel\":" + Bool(panelOn) + ",\"token\":\"" + WifiKey
            + "\",\"webhookToken\":\"" + WebhookKey + "\"}}");
        File.SetLastWriteTimeUtc(_config, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(++_stamp));
    }

    public async Task InitializeAsync()
    {
        _cert = Lan.Certificate(_root);
        for (var attempt = 0; ; attempt++)
        {
            (_local, _usbPort, _wifi) = (UsbLink.FreeLoopbackPort(), UsbLink.FreeLoopbackPort(), UsbLink.FreeLoopbackPort());
            if (_local == _usbPort || _local == _wifi || _usbPort == _wifi) continue;
            try { _app = await StartAsync(); break; }
            catch (IOException) when (attempt < 5) { }
        }
        var thumbprint = _cert.Thumbprint;
        _http = new HttpClient(new SocketsHttpHandler
        {
            UseProxy = false,
            UseCookies = false, // each test sends the cookie it means to
            AllowAutoRedirect = false,
            SslOptions = { RemoteCertificateValidationCallback = (_, cert, _, _) => cert is not null && cert.GetCertHashString() == thumbprint },
        }) { Timeout = TimeSpan.FromSeconds(20) };
    }

    private async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrelHttpsConfiguration();
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.Listen(IPAddress.Loopback, _local);
            k.Listen(IPAddress.Loopback, _usbPort, l => l.UseHttps(_cert!));
            k.Listen(IPAddress.Loopback, _wifi, l => l.UseHttps(_cert!));
        });
        builder.Services.AddSingleton(_store);
        var app = builder.Build();
        var usb = new UsbLink(_usbPort, "pin");
        _gate = new RequestGate(_local, [$"http://127.0.0.1:{_local}"], usb, _wifi, _store, _ => false, NullLogger.Instance,
            _sessions, () => Hosts);
        app.UseRouting();
        app.Use(_gate.InvokeAsync);
        app.MapGet("/panel/{*file}", () => Results.Text("panel"));
        app.MapPost("/panel/{*file}", () => Results.Text("panel"));
        app.MapGet("/api/state", () => Results.Text("state"));
        app.MapGet(BrowserPanel.SessionPath, () => Results.Json(new { ok = true }));
        app.MapGet("/api/push", () => Results.Text("values"));
        app.MapGet("/api/push/{key}", () => Results.Text("value"));
        app.MapPost("/api/push/{key}", () => Results.Text("pushed"));
        app.MapDelete("/api/push/{key}", () => Results.Text("deleted"));
        app.MapDelete("/api/push", () => Results.Text("cleared"));
        app.MapGet("/api/console", () => Results.Text("console"));
        app.MapPost("/api/clipboard/clear", () => Results.Text("cleared"));
        app.MapPost("/api/pair/claim", () => Results.Text("phone key"));
        app.MapPost(BrowserPanel.ClaimPath, (HttpRequest req, HttpResponse res, ConfigStore cfg) =>
            BrowserPanel.ClaimAsync(req, res, cfg, _codes, _sessions, _wifi, NullLogger.Instance));
        await app.StartAsync();
        return app;
    }

    public async Task DisposeAsync()
    {
        _http?.Dispose();
        if (_app is not null) { await _app.StopAsync(); await _app.DisposeAsync(); }
        _cert?.Dispose();
        try { Directory.Delete(_root, true); } catch (IOException) { }
    }

    private string Wifi(string path) => $"https://127.0.0.1:{_wifi}{path}";

    /// <summary>A request as the panel's page sends it: same-origin fetch metadata, the cookie when given.</summary>
    private HttpRequestMessage Panel(HttpMethod method, string path, string? cookie, string? origin = "", string? site = "same-origin",
        string? host = null, string? body = null, string? bearer = null)
    {
        var m = new HttpRequestMessage(method, Wifi(path));
        m.Headers.Host = host ?? $"127.0.0.1:{_wifi}";
        if (origin == "") origin = method == HttpMethod.Get ? null : $"https://{m.Headers.Host}";
        if (origin is not null) m.Headers.TryAddWithoutValidation("Origin", origin);
        if (site is not null) m.Headers.TryAddWithoutValidation("Sec-Fetch-Site", site);
        if (cookie is not null) m.Headers.TryAddWithoutValidation("Cookie", $"{BrowserPanel.CookieName}={cookie}");
        if (bearer is not null) m.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        if (body is not null) m.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return m;
    }

    private async Task<HttpStatusCode> Status(HttpRequestMessage m)
    {
        using (m)
        using (var res = await _http!.SendAsync(m))
            return res.StatusCode;
    }

    private string Paired() => _sessions.Add("Test", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()).Key;

    private string Code() => _codes.Start(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()).Code;

    // ---- the switch ----

    [Fact]
    public async Task WhileTheSwitchIsOffEverythingOfTheBrowserPanelIsNotFound()
    {
        var key = Paired();
        var code = Code();
        WriteConfig(wifiOn: true, panelOn: false);
        Assert.Equal(HttpStatusCode.NotFound, await Status(Panel(HttpMethod.Get, "/panel/", null, site: "none")));
        Assert.Equal(HttpStatusCode.NotFound, await Status(Panel(HttpMethod.Get, "/panel/main.js", null)));
        Assert.Equal(HttpStatusCode.NotFound, await Status(Panel(HttpMethod.Get, "/api/state", key)));
        Assert.Equal(HttpStatusCode.NotFound, await Status(Panel(HttpMethod.Get, BrowserPanel.SessionPath, key)));
        Assert.Equal(HttpStatusCode.NotFound, await Status(Panel(HttpMethod.Post, BrowserPanel.ClaimPath, null, body: "{\"code\":\"" + code + "\"}")));
        // the code was not used up by a claim the switch refused
        Assert.True(_codes.Claim(code, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
    }

    [Fact]
    public async Task WithWifiOffTheBrowserPanelIsNotFound()
    {
        var key = Paired();
        WriteConfig(wifiOn: false, panelOn: true);
        Assert.Equal(HttpStatusCode.NotFound, await Status(Panel(HttpMethod.Get, "/panel/", null)));
        Assert.Equal(HttpStatusCode.NotFound, await Status(Panel(HttpMethod.Get, "/api/state", key)));
    }

    // ---- the panel's files ----

    [Fact]
    public async Task ThePanelsFilesNeedNoSessionButCannotBeFramed()
    {
        using var m = Panel(HttpMethod.Get, "/panel/index.html", null, site: "none");
        using var res = await _http!.SendAsync(m);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("frame-ancestors 'none'", res.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("no-store", res.Headers.CacheControl?.ToString());
        Assert.Equal(HttpStatusCode.MethodNotAllowed, await Status(Panel(HttpMethod.Post, "/panel/index.html", null)));
    }

    [Theory]
    [InlineData("evil.example")]
    [InlineData("192.168.1.66")]   // not one of this computer's addresses
    [InlineData("pc.tailnet.ts.net.evil.example")]
    public async Task AForeignHostIsRefusedDnsRebinding(string host)
    {
        var key = Paired();
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Get, "/api/state", key, host: $"{host}:{_wifi}")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Post, "/api/state", key, host: $"{host}:{_wifi}")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Get, "/panel/", null, host: $"{host}:{_wifi}")));
    }

    [Fact]
    public async Task TheTailscaleNameIsAcceptedThroughTailscaleServe()
    {
        // tailscale serve keeps the browser's Host (the tailnet name, port 443: no port in Host or Origin)
        var key = Paired();
        Assert.Equal(HttpStatusCode.OK, await Status(Panel(HttpMethod.Get, "/api/state", key, host: "pc.tailnet.ts.net")));
        Assert.Equal(HttpStatusCode.OK, await Status(Panel(HttpMethod.Get, "/api/state", key, host: "pc.tailnet.ts.net",
            origin: "https://pc.tailnet.ts.net")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Get, "/api/state", key, host: "pc.tailnet.ts.net",
            origin: $"https://pc.tailnet.ts.net:{_wifi}")));
    }

    // ---- pairing ----

    [Fact]
    public async Task AGoodCodeSetsASecureCookieOnceAndTheCookieOpensThePanel()
    {
        var code = Code();
        using var m = Panel(HttpMethod.Post, BrowserPanel.ClaimPath, null, body: "{\"code\":\"" + code.ToLowerInvariant()[..4] + "-" + code[4..] + "\",\"name\":\"Kitchen iPad\"}");
        using var res = await _http!.SendAsync(m);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var setCookie = res.Headers.GetValues("Set-Cookie").Single();
        Assert.StartsWith(BrowserPanel.CookieName + "=", setCookie);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", setCookie, StringComparison.OrdinalIgnoreCase);
        var key = setCookie[(BrowserPanel.CookieName.Length + 1)..setCookie.IndexOf(';')];
        Assert.NotEqual(WifiKey, key);
        Assert.NotEqual(WebhookKey, key);
        Assert.Equal(HttpStatusCode.OK, await Status(Panel(HttpMethod.Get, "/api/state", key)));
        Assert.Equal(HttpStatusCode.OK, await Status(Panel(HttpMethod.Get, BrowserPanel.SessionPath, key)));
        // the file keeps the key's hash, never the key
        var file = File.ReadAllText(Path.Combine(_root, "browsers.json"));
        Assert.DoesNotContain(key, file);
        Assert.Contains(BrowserSessions.Hash(key), file);
        Assert.Contains("Kitchen iPad", file);
        // a code works once
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Post, BrowserPanel.ClaimPath, null, body: "{\"code\":\"" + code + "\"}")));
    }

    [Theory]
    [InlineData("https://evil.example", "cross-site")]
    [InlineData("null", "cross-site")]
    [InlineData("null", null)]
    [InlineData("https://evil.example", null)]
    public async Task AClaimFromAnotherOriginIsRefusedAndKeepsTheCode(string origin, string? site)
    {
        var code = Code();
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Post, BrowserPanel.ClaimPath, null, origin: origin, site: site,
            body: "{\"code\":\"" + code + "\"}")));
        Assert.Equal(0, _sessions.Count);
        Assert.Equal(HttpStatusCode.OK, await Status(Panel(HttpMethod.Post, BrowserPanel.ClaimPath, null, body: "{\"code\":\"" + code + "\"}")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"code\":\"\"}")]
    [InlineData("{\"code\":\"WRONGCODE\"}")]
    [InlineData("{\"code\":12}")]
    public async Task ABadClaimIsAPlainRefusal(string body)
    {
        Code();
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Post, BrowserPanel.ClaimPath, null, body: body)));
        Assert.Equal(0, _sessions.Count);
    }

    [Fact]
    public async Task TheClaimIsNotOpenOverTheLocalPortOrWithGet()
    {
        var code = Code();
        using (var local = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{_local}{BrowserPanel.ClaimPath}")
        { Content = new StringContent("{\"code\":\"" + code + "\"}", Encoding.UTF8, "application/json") })
            Assert.Equal(HttpStatusCode.NotFound, await Status(local));
        Assert.Equal(HttpStatusCode.MethodNotAllowed, await Status(Panel(HttpMethod.Get, BrowserPanel.ClaimPath, null)));
        Assert.True(_codes.Claim(code, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
    }

    [Fact]
    public async Task ABrowserCodeDoesNotOpenThePhonesClaim()
    {
        // the phone's claim path needs no key either, but it is not the browser's: a cookie-less, keyless request from a
        // page is refused (Origin), and the browser's codes live in a store of their own
        var code = Code();
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Post, "/api/pair/claim", null, body: "{\"code\":\"" + code + "\"}")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Post, "/api/pair/claim", Paired(), body: "{\"code\":\"" + code + "\"}")));
    }

    // ---- the session ----

    [Fact]
    public async Task WithoutAValidCookieTheSessionCheckSays401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(Panel(HttpMethod.Get, BrowserPanel.SessionPath, null)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(Panel(HttpMethod.Get, BrowserPanel.SessionPath, "not-a-key")));
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(Panel(HttpMethod.Get, "/api/state", "not-a-key")));
        // without any cookie the phone's rules apply: no key, no access
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Get, "/api/state", null)));
    }

    [Fact]
    public async Task ThePhonesAndTheWebhooksKeysAreNotBrowserKeys()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(Panel(HttpMethod.Get, "/api/state", WifiKey)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(Panel(HttpMethod.Get, "/api/state", WebhookKey)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(Panel(HttpMethod.Get, "/api/state", BrowserSessions.Hash(Paired()))));
    }

    [Fact]
    public async Task ARevokedBrowserIsRefusedAtOnce()
    {
        var key = Paired();
        Assert.Equal(HttpStatusCode.OK, await Status(Panel(HttpMethod.Get, "/api/state", key)));
        var id = _sessions.Find(key, 0)!;
        var request = new BrowserPanel.Request("GET", "/api/stream", "127.0.0.1", $"127.0.0.1:{_wifi}", "", "same-origin", key, false);
        Assert.True(_gate!.BrowserAllowed(_wifi, true, request));
        Assert.True(_sessions.Revoke(id));
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(Panel(HttpMethod.Get, "/api/state", key)));
        // an open live stream asks again every second and ends
        Assert.False(_gate.BrowserAllowed(_wifi, true, request));
    }

    [Fact]
    public void TurningThePanelOffEndsOpenStreams()
    {
        var key = Paired();
        var request = new BrowserPanel.Request("GET", "/api/stream", "127.0.0.1", $"127.0.0.1:{_wifi}", "", "same-origin", key, false);
        Assert.True(_gate!.BrowserAllowed(_wifi, true, request));
        Assert.False(_gate.BrowserAllowed(_local, false, request));
        WriteConfig(wifiOn: true, panelOn: false);
        Assert.False(_gate.BrowserAllowed(_wifi, true, request));
    }

    [Theory]
    [InlineData("https://evil.example", "cross-site")]
    [InlineData("null", "cross-site")]          // a sandboxed frame (Custom HTML widget)
    [InlineData("null", null)]
    [InlineData("https://evil.example", null)]  // an old browser without fetch metadata, from another site
    [InlineData("http://127.0.0.1:{port}", "same-site")]  // the scheme differs
    [InlineData("https://127.0.0.1:1", "same-site")]      // another port of the same host: same site, other origin
    [InlineData("", "same-site")]
    [InlineData("", "cross-site")]
    [InlineData("", "none")]                    // a typed or bookmarked API address
    public async Task ARequestFromAnywhereButThePanelsOwnOriginIsRefused(string origin, string? site)
    {
        var key = Paired();
        origin = origin.Replace("{port}", _wifi.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Post, "/api/push/x", key, origin: origin == "" ? null : origin, site: site)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Get, "/api/state", key, origin: origin == "" ? null : origin, site: site)));
    }

    [Fact]
    public async Task ABrowserWithoutFetchMetadataIsJudgedByItsOrigin()
    {
        // Safari before 16.4 sends Origin on a POST but no Sec-Fetch-Site; an image or the live stream sends neither
        var key = Paired();
        Assert.Equal(HttpStatusCode.OK, await Status(Panel(HttpMethod.Get, "/api/state", key, origin: $"https://127.0.0.1:{_wifi}", site: null)));
        Assert.Equal(HttpStatusCode.OK, await Status(Panel(HttpMethod.Get, "/api/state", key, origin: null, site: null)));
    }

    [Fact]
    public async Task AWriteWithoutOriginIsRefused()
    {
        // every browser that runs the panel sends Origin on a fetch POST; without fetch metadata a write from another
        // port of the same host would otherwise pass on the cookie alone
        var key = Paired();
        var code = Code();
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Post, "/api/push/x", key, origin: null, site: null)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Post, BrowserPanel.ClaimPath, null, origin: null, site: null,
            body: "{\"code\":\"" + code + "\"}")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Post, BrowserPanel.ClaimPath, null, origin: null, site: "same-origin",
            body: "{\"code\":\"" + code + "\"}")));
        Assert.Equal(1, _sessions.Count); // only the one paired above
        Assert.Equal(HttpStatusCode.OK, await Status(Panel(HttpMethod.Post, BrowserPanel.ClaimPath, null, site: null, body: "{\"code\":\"" + code + "\"}")));
    }

    [Theory]
    [InlineData("/api/console")]
    [InlineData("/api/clipboard/clear")]
    [InlineData("/api/push/x")]
    [InlineData("/api/pair/claim")]
    public async Task ThePathsABrowserMustNotReachAreRefused(string path)
    {
        var key = Paired();
        var method = path == "/api/console" ? HttpMethod.Get : HttpMethod.Post;
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(method, path, key, body: method == HttpMethod.Post ? "{}" : null)));
    }

    // A Push value or Custom HTML widget in a browser panel reads the pushed values like the phone does; pushing and
    // deleting them stays the webhook's (and the phone's)
    [Fact]
    public async Task ABrowserReadsThePushedValuesButCannotWriteThem()
    {
        var key = Paired();
        Assert.Equal(HttpStatusCode.OK, await Status(Panel(HttpMethod.Get, "/api/push", key)));
        Assert.Equal(HttpStatusCode.OK, await Status(Panel(HttpMethod.Get, "/api/push/x", key)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Post, "/api/push/x", key, body: "{}")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Delete, "/api/push/x", key)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(Panel(HttpMethod.Delete, "/api/push", key)));
        // without a session, no read either
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(Panel(HttpMethod.Get, "/api/push", "not-a-key")));
    }

    [Theory]
    [InlineData("GET", "/api/push", true)]
    [InlineData("HEAD", "/api/push/key", true)]
    [InlineData("GET", "/api/push/key", true)]
    [InlineData("GET", "/api/push/a/b", false)]
    [InlineData("GET", "/api/pushx", false)]
    [InlineData("POST", "/api/push/key", false)]
    [InlineData("PUT", "/api/push/key", false)]
    [InlineData("DELETE", "/api/push/key", false)]
    [InlineData("DELETE", "/api/push", false)]
    [InlineData("GET", "/api/notify", false)]
    public void OnlyReadingThePushedValuesIsOpenToABrowser(string method, string path, bool open) =>
        Assert.Equal(open, BrowserPanel.AllowedForBrowser(new PathString(path), method));

    // ---- the phone and the webhooks, unchanged ----

    [Fact]
    public async Task ThePhoneAndTheWebhookKeepTheirAccess()
    {
        using (var phone = new HttpRequestMessage(HttpMethod.Get, Wifi("/api/state")))
        {
            phone.Headers.Authorization = new AuthenticationHeaderValue("Bearer", WifiKey);
            phone.Headers.Add("X-PhoneBox-Device", "phone1");
            Assert.Equal(HttpStatusCode.OK, await Status(phone));
        }
        // a phone request carrying a browser cookie too is still judged as the phone's
        using (var both = Panel(HttpMethod.Get, "/api/state", Paired(), bearer: WifiKey))
        {
            both.Headers.Add("X-PhoneBox-Device", "phone1");
            Assert.Equal(HttpStatusCode.OK, await Status(both));
        }
        using (var hook = new HttpRequestMessage(HttpMethod.Post, Wifi("/api/push/x?token=" + WebhookKey)))
            Assert.Equal(HttpStatusCode.OK, await Status(hook));
        // the phone's key from a web page is still refused
        using (var page = Panel(HttpMethod.Get, "/api/state", null, origin: "https://evil.example", bearer: WifiKey))
        {
            page.Headers.Add("X-PhoneBox-Device", "phone1");
            Assert.Equal(HttpStatusCode.Forbidden, await Status(page));
        }
        // and the webhook key opens no panel path
        using (var hookState = new HttpRequestMessage(HttpMethod.Get, Wifi("/api/state")))
        {
            hookState.Headers.Authorization = new AuthenticationHeaderValue("Bearer", WebhookKey);
            Assert.Equal(HttpStatusCode.Forbidden, await Status(hookState));
        }
    }

    [Fact]
    public async Task TheBrowserPanelIsNotServedOverUsb()
    {
        using var usb = new HttpRequestMessage(HttpMethod.Get, $"https://127.0.0.1:{_usbPort}/panel/");
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(usb));
    }
}

/// <summary>The browser panel's parts without sockets: the allow-list, the codes, the stored sessions and host names.</summary>
public sealed class BrowserPanelUnitTests
{
    [Theory]
    [InlineData("/api/console")]
    [InlineData("/api/console/abc/input")]
    [InlineData("/api/app/apk")]
    [InlineData("/api/pair/claim")]
    [InlineData("/api/wake/macs")]
    [InlineData("/api/bridge/clipboard")]
    [InlineData("/api/bridge/stream")]
    [InlineData("/api/bridge/notification")]
    [InlineData("/api/trackpad")]
    [InlineData("/api/clipboard")]
    [InlineData("/api/clipboard/clear")]
    [InlineData("/api/dictate")]
    [InlineData("/api/conversation/process")]
    [InlineData("/api/controls/listen")]
    [InlineData("/api/phone/battery")]
    [InlineData("/api/push")]
    [InlineData("/api/push/key")]
    [InlineData("/api/notify")]
    [InlineData("/api/goto")]
    [InlineData("/api/refresh")]
    [InlineData("/api/settings")]
    [InlineData("/api/browsers")]
    [InlineData("/api/browsers/start")]
    [InlineData("/api/pair/browser")]     // the claim is let through by the gate itself, not by the list
    [InlineData("/api/restart")]
    public void ABrowserCannotReach(string path) => Assert.False(BrowserPanel.AllowedForBrowser(new PathString(path)));

    [Theory]
    [InlineData("/api/state")]
    [InlineData("/api/stream")]
    [InlineData("/api/config")]
    [InlineData("/api/run/abc")]
    [InlineData("/api/media/play")]
    [InlineData("/api/volume")]
    [InlineData("/api/approvals/abc")]
    [InlineData("/api/quotas")]
    [InlineData("/api/art")]
    [InlineData("/api/controls/state")]
    [InlineData("/api/controls/command/volume")]
    [InlineData("/api/browser/session")]
    public void ThePanelsButtonsStillWork(string path) => Assert.True(BrowserPanel.AllowedForBrowser(new PathString(path)));

    [Fact]
    public void EveryBrowserPathIsAPhonePathOrTheSessionCheck()
    {
        foreach (var path in new[] { "/api/state", "/api/run/x", "/api/approvals", "/api/widget/a/b" })
            Assert.True(Lan.AllowedOverLan(new PathString(path)));
    }

    [Fact]
    public void BrowserCodesAreShortTypableAndSeparateFromThePhones()
    {
        var browser = PairingCodes.ForBrowsers();
        var phone = new PairingCodes();
        var (code, _, _) = browser.Start(1000);
        Assert.Matches("^[A-HJKMNP-Z2-9]{8}$", code);
        Assert.Equal("ABCD-EFGH", BrowserPanel.DisplayCode("ABCDEFGH"));
        Assert.Equal("ABCDEFGH", BrowserPanel.NormalizeCode(" abcd-efgh "));
        phone.Start(1000);
        Assert.False(phone.Claim(code, 1001));      // a browser code never claims the phone's key
        Assert.True(browser.Claim(code, 1001));
        Assert.False(browser.Claim(code, 1002));    // once
        Assert.True(phone.Start(1000).Code.Length > 8);
    }

    [Fact]
    public void ABrowserCodeExpiresAfterFiveMinutes()
    {
        var codes = PairingCodes.ForBrowsers();
        var (code, expiresAt, _) = codes.Start(0);
        Assert.Equal(PairingCodes.LifetimeMs, expiresAt);
        Assert.False(codes.Claim(code, expiresAt + 1));
        Assert.False(codes.Claim(code, 1)); // and an expired code is gone
    }

    [Fact]
    public void TenWrongCodesDropTheCode()
    {
        var codes = PairingCodes.ForBrowsers();
        var (code, _, _) = codes.Start(0);
        for (var i = 0; i < PairingCodes.MaxFailures; i++) Assert.False(codes.Claim("WRONG" + i, 1));
        Assert.False(codes.Claim(code, 2));
    }

    [Fact]
    public void SessionsKeepHashesSurviveARestartAndCanBeRevoked()
    {
        var dir = Path.Combine(Path.GetTempPath(), "pb-browser-sessions-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        try
        {
            var file = Path.Combine(dir, "browsers.json");
            var sessions = new BrowserSessions(file);
            var (id, key) = sessions.Add("  Tablet\u0007 ", 5);
            Assert.Equal(id, sessions.Find(key, 6));
            Assert.Null(sessions.Find(key + "x", 6));
            Assert.Null(sessions.Find("", 6));
            Assert.DoesNotContain(key, File.ReadAllText(file));
            var again = new BrowserSessions(file);
            Assert.Equal(id, again.Find(key, 7));
            Assert.Contains("Tablet", System.Text.Json.JsonSerializer.Serialize(again.List()));
            Assert.True(again.Revoke(id));
            Assert.Null(again.Find(key, 8));
            Assert.Null(new BrowserSessions(file).Find(key, 9));
            Assert.False(again.Revoke(id));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void TheOldestOfTooManyBrowsersMakesRoom()
    {
        var sessions = new BrowserSessions();
        var first = sessions.Add("first", 1).Key;
        for (var i = 0; i < BrowserSessions.MaxBrowsers; i++) sessions.Add("b" + i, 10 + i);
        Assert.Equal(BrowserSessions.MaxBrowsers, sessions.Count);
        Assert.Null(sessions.Find(first, 100));
    }

    [Fact]
    public void BrowserHostNamesAreCleaned()
    {
        Assert.Equal(new List<string> { "pc.tailnet.ts.net", "100.64.0.1", "desk" },
            BrowserPanel.NormalizeHosts(["PC.Tailnet.ts.net.", "100.64.0.1", "https://x.example/", "x.example:443", "desk", "desk", "-bad.example", "a..b", "", null!]));
        Assert.Equal(BrowserPanel.MaxHosts, BrowserPanel.NormalizeHosts(Enumerable.Range(0, 10).Select(i => "h" + i)).Count);
    }

    [Fact]
    public void TheOwnHostsAreTheAddressesTheNamesAndLoopback()
    {
        var hosts = BrowserPanel.OwnHosts(new LanConfig { BrowserHosts = ["pc.tailnet.ts.net"] }, ["192.168.1.5"]);
        Assert.Contains("192.168.1.5", hosts);
        Assert.Contains("PC.TAILNET.TS.NET", hosts);
        Assert.Contains("127.0.0.1", hosts);
        Assert.Contains(Environment.MachineName, hosts);
        Assert.DoesNotContain("evil.example", hosts);
    }

    [Fact]
    public void TheAddressesToOpenUseThePortExceptThroughTailscaleServe() =>
        Assert.Equal(new List<string> { "https://pc.tailnet.ts.net/panel/", "https://192.168.1.5:8766/panel/" },
            BrowserPanel.Urls(["pc.tailnet.ts.net", "192.168.1.5"], 8766));

    [Fact]
    public void TheBrowserListIsNotInThePhonesConfigView()
    {
        var cfg = new AgentConfig();
        cfg.Lan.BrowserPanel = true;
        cfg.Lan.BrowserHosts = ["pc.tailnet.ts.net"];
        var json = System.Text.Json.JsonSerializer.Serialize(cfg.ToPublic());
        Assert.DoesNotContain("tailnet", json);
        Assert.DoesNotContain("browserPanel", json, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("www/manifest.webmanifest")]
    [InlineData("www/icon-180.png")]
    [InlineData("www/icon-192.png")]
    [InlineData("www/icon-512.png")]
    [InlineData("www/browser.js")]
    [InlineData("www/locale-zz-browser-panel.js")]
    public void TheBrowserPanelsFilesAreEmbedded(string resource)
    {
        using var s = AppPaths.Resource(resource);
        Assert.NotNull(s);
        Assert.True(s!.ReadByte() >= 0);
    }

    [Fact]
    public void ThePanelServesItsManifestAndIcons()
    {
        Assert.Equal("application/manifest+json", PanelFiles.ContentType("manifest.webmanifest"));
        Assert.Equal("image/png", PanelFiles.ContentType("icon-512.png"));
    }
}
