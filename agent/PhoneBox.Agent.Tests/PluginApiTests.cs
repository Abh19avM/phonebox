using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PhoneBox.Agent;
using Xunit;
using static PluginTestKit;

/// <summary>The plugin routes through real HTTP on loopback: the mapping, the binding, the uploads and the port filter.</summary>
public class PluginApiTests
{
    private sealed class Server : IAsyncDisposable
    {
        public Env Env { get; } = new();
        public WebApplication App { get; }
        public int Local { get; } = MqttTestBroker.FreePort();
        public int Other { get; } = MqttTestBroker.FreePort();
        public HttpClient Client { get; } = new();

        public Server()
        {
            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls($"http://127.0.0.1:{Local}", $"http://127.0.0.1:{Other}");
            builder.Services.AddSingleton(Env.Config);
            builder.Services.AddSingleton(Env.Store());
            App = builder.Build();
            PluginApi.Map(App, Local);
        }

        public Task Start() => App.StartAsync();
        public string Url(string path, bool other = false) => $"http://127.0.0.1:{(other ? Other : Local)}{path}";
        public PluginStore Store => App.Services.GetRequiredService<PluginStore>();

        public async ValueTask DisposeAsync()
        {
            await App.StopAsync();
            await App.DisposeAsync();
            Client.Dispose();
            Env.Dispose();
        }
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> Send(HttpClient client, HttpMethod method, string url, HttpContent? content = null)
    {
        using var req = new HttpRequestMessage(method, url) { Content = content };
        using var res = await client.SendAsync(req);
        var text = await res.Content.ReadAsStringAsync();
        return (res.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone());
    }

    private static ByteArrayContent ZipBody(byte[] zip, string type = "application/zip")
    {
        var c = new ByteArrayContent(zip);
        c.Headers.ContentType = new MediaTypeHeaderValue(type);
        return c;
    }

    [Fact]
    public async Task AZipGoesThroughReviewConfirmEnableAndRemove()
    {
        await using var s = new Server();
        await s.Start();
        var (status, review) = await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/install"), ZipBody(Zip(Files(), "weather-station/")));
        Assert.Equal(HttpStatusCode.OK, status);
        var token = review.GetProperty("token").GetString()!;
        var sha = review.GetProperty("plugin").GetProperty("sha256").GetString()!;
        Assert.Equal(JsonValueKind.Null, review.GetProperty("update").ValueKind);
        Assert.Equal(["weather-station.*"], review.GetProperty("plugin").GetProperty("reads").GetProperty("push").EnumerateArray().Select(x => x.GetString()).ToArray());

        Assert.Equal(HttpStatusCode.BadRequest, (await Send(s.Client, HttpMethod.Post, s.Url($"/api/plugins/install/{token}?sha256=bad"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Send(s.Client, HttpMethod.Post, s.Url($"/api/plugins/install/{token}?sha256={sha}"))).Status);

        var (_, list) = await Send(s.Client, HttpMethod.Get, s.Url("/api/plugins"));
        var item = Assert.Single(list.GetProperty("plugins").EnumerateArray());
        Assert.Equal("off", item.GetProperty("status").GetString());
        Assert.DoesNotContain(s.Env.Dir, list.GetRawText().Replace("\\\\", "\\")); // no local paths

        Assert.Equal(HttpStatusCode.BadRequest, (await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/weather-station/enable"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Send(s.Client, HttpMethod.Post, s.Url($"/api/plugins/weather-station/enable?sha256={sha}"))).Status);
        Assert.True(s.Env.Config.Get().Plugins["weather-station"].Enabled);
        Assert.Equal(HttpStatusCode.OK, (await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/weather-station/disable"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/rescan"))).Status);
        Assert.Equal(HttpStatusCode.OK, (await Send(s.Client, HttpMethod.Delete, s.Url("/api/plugins/weather-station"))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(s.Client, HttpMethod.Delete, s.Url("/api/plugins/weather-station"))).Status);
    }

    [Fact]
    public async Task AFolderUploadKeepsItsRelativePaths()
    {
        await using var s = new Server();
        await s.Start();
        using var form = new MultipartFormDataContent();
        foreach (var (name, bytes) in Files())
            form.Add(new ByteArrayContent(bytes), "files", "weather-station/" + name);
        var (status, review) = await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/install"), form);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(PluginPackage.Hash(Files()), review.GetProperty("plugin").GetProperty("sha256").GetString());
        Assert.Equal("Hava istasyonu", review.GetProperty("plugin").GetProperty("strings").GetProperty("tr").GetProperty("name").GetString());
        var token = review.GetProperty("token").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await Send(s.Client, HttpMethod.Delete, s.Url($"/api/plugins/install/{token}"))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(s.Client, HttpMethod.Delete, s.Url($"/api/plugins/install/{token}"))).Status);
    }

    [Fact]
    public async Task InstallRefusals()
    {
        await using var s = new Server();
        await s.Start();
        async Task Expect(HttpContent? content, HttpStatusCode status, params string[] codes)
        {
            var (got, body) = await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/install"), content);
            Assert.Equal(status, got);
            Assert.Contains(body.GetProperty("error").GetString(), codes);
            Assert.DoesNotContain(s.Env.Dir, body.GetRawText().Replace("\\\\", "\\"));
        }
        await Expect(new StringContent("hello"), HttpStatusCode.UnsupportedMediaType, "package.badUpload");
        await Expect(ZipBody(new byte[PluginPackage.MaxZipBytes + 1]), HttpStatusCode.RequestEntityTooLarge, "package.zipTooLarge");
        await Expect(ZipBody(Bytes("not a zip")), HttpStatusCode.BadRequest, "package.badZip");
        await Expect(ZipBody(Zip([("../x.js", Bytes("x"))]), "application/octet-stream"), HttpStatusCode.BadRequest, "package.badName");
        var m = Manifest(); m["exec"] = "calc.exe";
        await Expect(ZipBody(Zip(Files(m))), HttpStatusCode.BadRequest, "manifest.laterStage");
        await Expect(new MultipartFormDataContent { { new StringContent("x"), "note" } }, HttpStatusCode.BadRequest, "package.empty");
        using var unc = new MultipartFormDataContent { { new ByteArrayContent(Bytes("{}")), "files", "\\\\host\\share\\plugin.json" } };
        // the multipart parser may unescape the backslashes away; either way no path on this computer is ever opened
        await Expect(unc, HttpStatusCode.BadRequest, "package.badName", "package.noManifest");
        Assert.Empty(s.Store.Entries);
    }

    [Fact]
    public async Task OtherRouteRefusals()
    {
        await using var s = new Server();
        await s.Start();
        Assert.Equal("install.expired", (await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/install/abc?sha256=x"))).Body.GetProperty("error").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/con/enable?sha256=x"))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/nothing-here/approve?sha256=x"))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(s.Client, HttpMethod.Delete, s.Url("/api/plugins/..%2Fx"))).Status);
    }

    [Theory]
    [InlineData("GET", "/api/plugins")] [InlineData("POST", "/api/plugins/install")] [InlineData("POST", "/api/plugins/rescan")]
    [InlineData("POST", "/api/plugins/weather-station/enable")] [InlineData("DELETE", "/api/plugins/weather-station")]
    [InlineData("GET", "/api/plugin?id=weather-station&v=0123456789abcdef")]
    public async Task EveryRouteIs404OnAnotherPort(string method, string path)
    {
        await using var s = new Server();
        await s.Start();
        s.Env.Installed(store: s.Store);
        var (status, _) = await Send(s.Client, new HttpMethod(method), s.Url(path, other: true), method == "POST" ? ZipBody(Zip(Files())) : null);
        Assert.Equal(HttpStatusCode.NotFound, status);
        Assert.Single(s.Store.Entries); // nothing was removed or installed
    }

    [Fact]
    public async Task TheBundleRouteServesAnEnabledPluginOnTheLocalPort()
    {
        await using var s = new Server();
        await s.Start();
        s.Env.Installed(enable: true, store: s.Store);
        s.Env.SetPages("""[{"id":"p","title":"P","widgets":[{"id":"w","type":"plugin:weather-station:outdoor","x":0,"y":0,"w":3,"h":2}]}]""");
        var rev = s.Store.Entries[0].Plugin!.Rev;
        using var ok = await s.Client.GetAsync(s.Url($"/api/plugin?id=weather-station&v={rev}&lang=tr"));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("application/json", ok.Content.Headers.ContentType!.MediaType);
        using var missing = await s.Client.GetAsync(s.Url("/api/plugin?id=weather-station&v=0000000000000000"));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Empty(await missing.Content.ReadAsByteArrayAsync());
    }
}
