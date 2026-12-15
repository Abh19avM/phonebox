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
    public async Task EveryChangeAnswersWithTheSettingsVersionBeforeAndAfter()
    {
        // the settings page keeps the version it loaded and sends it with Save: a change that moves it on without saying
        // so would make the next Save look like a conflict
        await using var s = new Server();
        await s.Start();
        s.Env.Installed(store: s.Store);
        var sha = s.Store.Entries[0].Plugin!.Hash;
        var (_, list) = await Send(s.Client, HttpMethod.Get, s.Url("/api/plugins"));
        var loaded = list.GetProperty("version").GetString()!;
        Assert.Equal(s.Env.Config.VersionText, loaded);

        var (status, on) = await Send(s.Client, HttpMethod.Post, s.Url($"/api/plugins/weather-station/enable?sha256={sha}"));
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(loaded, on.GetProperty("before").GetString());
        Assert.NotEqual(loaded, on.GetProperty("version").GetString());
        Assert.Equal(s.Env.Config.VersionText, on.GetProperty("version").GetString());

        var (_, off) = await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/weather-station/disable"));
        Assert.Equal(on.GetProperty("version").GetString(), off.GetProperty("before").GetString());
        Assert.Equal(s.Env.Config.VersionText, off.GetProperty("version").GetString());

        // a change that is refused writes nothing and says no version
        var (refused, error) = await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/weather-station/enable?sha256=wrong"));
        Assert.Equal(HttpStatusCode.BadRequest, refused);
        Assert.False(error.TryGetProperty("version", out _));
        Assert.Equal(off.GetProperty("version").GetString(), s.Env.Config.VersionText);

        // files edited by hand: the rescan switches the plugin off, which is a write, and says so
        var (_, enabled) = await Send(s.Client, HttpMethod.Post, s.Url($"/api/plugins/weather-station/enable?sha256={sha}"));
        File.AppendAllText(Path.Combine(s.Env.PluginsDir, "weather-station", "outdoor.js"), "\n// edited");
        var (_, rescan) = await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/rescan"));
        Assert.Equal(enabled.GetProperty("version").GetString(), rescan.GetProperty("before").GetString());
        Assert.NotEqual(rescan.GetProperty("before").GetString(), rescan.GetProperty("version").GetString());
        Assert.Equal("changed", Assert.Single(rescan.GetProperty("plugins").EnumerateArray()).GetProperty("status").GetString());

        var (_, removed) = await Send(s.Client, HttpMethod.Delete, s.Url("/api/plugins/weather-station"));
        Assert.Equal(rescan.GetProperty("version").GetString(), removed.GetProperty("before").GetString());
        Assert.Equal(s.Env.Config.VersionText, removed.GetProperty("version").GetString());
    }

    [Fact]
    public async Task TheAnswersCarryEveryNameTheSettingsPageReads()
    {
        // Settings › Plugins reads these by name (settings.html); the fake agent in its UI test can't catch a renamed one
        await using var s = new Server();
        await s.Start();
        var (_, review) = await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/install"), ZipBody(Zip(Files(), "weather-station/")));
        var plugin = review.GetProperty("plugin");
        foreach (var name in new[] { "id", "name", "description", "version", "author", "license", "homepage", "sha256", "rev", "icon", "files", "bytes", "locales", "widgets" })
            Assert.True(plugin.TryGetProperty(name, out _), name);
        var reads = plugin.GetProperty("reads");
        Assert.Equal(["weather-station.*"], reads.GetProperty("push").EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.Equal(["pc"], reads.GetProperty("state").EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.Equal(JsonValueKind.Array, reads.GetProperty("personal").ValueKind);
        Assert.Equal("Outdoor", plugin.GetProperty("widgets")[0].GetProperty("name").GetString());
        Assert.Equal("Jane Example", plugin.GetProperty("author").GetString());
        Assert.True(plugin.GetProperty("bytes").GetInt64() > 0);
        var token = review.GetProperty("token").GetString()!;
        var sha = plugin.GetProperty("sha256").GetString()!;
        await Send(s.Client, HttpMethod.Post, s.Url($"/api/plugins/install/{token}?sha256={sha}"));

        // an update: what the review dialog compares
        var manifest = Manifest();
        manifest["version"] = "1.3.0";
        manifest["author"] = "Someone Else";
        manifest["reads"]!["state"] = new System.Text.Json.Nodes.JsonArray("pc", "media");
        var changed = Files(manifest);
        var (_, update) = await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/install"), ZipBody(Zip(changed, "weather-station/")));
        var u = update.GetProperty("update");
        Assert.Equal("1.2.0", u.GetProperty("installed").GetProperty("version").GetString());
        Assert.Equal("Jane Example", u.GetProperty("installed").GetProperty("author").GetString());
        Assert.True(u.GetProperty("authorChanged").GetBoolean());
        Assert.False(u.GetProperty("downgrade").GetBoolean());
        Assert.Equal(["media"], u.GetProperty("readsAdded").GetProperty("state").EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.Equal(JsonValueKind.Array, u.GetProperty("readsAdded").GetProperty("push").ValueKind);
        foreach (var name in new[] { "filesAdded", "filesChanged", "filesRemoved" }) Assert.True(u.TryGetProperty(name, out _), name);
        Assert.Equal(["media"], update.GetProperty("plugin").GetProperty("reads").GetProperty("personal").EnumerateArray().Select(x => x.GetString()).ToArray());

        // the list: a status, the approval and the problem of an entry that cannot be used
        Directory.CreateDirectory(Path.Combine(s.Env.PluginsDir, "broken-one"));
        File.WriteAllText(Path.Combine(s.Env.PluginsDir, "broken-one", "plugin.json"), "{ nope");
        var (_, list) = await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/rescan"));
        var items = list.GetProperty("plugins").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetString()!);
        Assert.Equal("off", items["weather-station"].GetProperty("status").GetString());
        var approved = items["weather-station"].GetProperty("approved");
        Assert.Equal(sha, approved.GetProperty("sha256").GetString());
        Assert.Equal(["pc"], approved.GetProperty("reads").GetProperty("state").EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.Equal(JsonValueKind.Array, approved.GetProperty("reads").GetProperty("push").ValueKind);
        Assert.Equal("invalid", items["broken-one"].GetProperty("status").GetString());
        Assert.Equal("json.invalid", items["broken-one"].GetProperty("problem").GetProperty("code").GetString());
        Assert.Equal(PluginPackage.MaxZipBytes, list.GetProperty("limits").GetProperty("maxZipBytes").GetInt32());
    }

    [Fact]
    public void TheVersionPairIsTakenUnderTheSettingsLockSoACompetingSaveIsNotPartOfIt()
    {
        using var env = new Env();
        var store = env.Installed();
        var sha = store.Entries[0].Plugin!.Hash;
        var settings = """{"night":{"enabled":false}}""";

        // alone: the pair is exactly what the plugin change did, and the second read of the version is not used
        string before, after;
        using (var scope = env.Config.TrackPluginVersions())
        {
            before = env.Config.VersionText;
            store.SetEnabled("weather-station", true, sha);
            var pair = scope.Versions!.Value;
            Assert.Equal(before, pair.Before);
            Assert.Equal(env.Config.VersionText, pair.After);
            after = pair.After;
        }
        Assert.NotEqual(before, after);

        // a Settings save right after the change moves the version on, and the pair still ends at the plugin change
        using (var scope = env.Config.TrackPluginVersions())
        {
            store.SetEnabled("weather-station", false, null);
            var pair = scope.Versions!.Value;
            Assert.Equal(after, pair.Before);
            Assert.Null(env.Config.Save(settings, null));
            Assert.NotEqual(env.Config.VersionText, pair.After);
            Assert.Equal(after, pair.Before);
        }

        // a change that writes nothing still records where it started and ended, the same version
        using (var scope = env.Config.TrackPluginVersions())
        {
            store.SetEnabled("weather-station", false, null);
            var pair = scope.Versions!.Value;
            Assert.Equal(pair.Before, pair.After);
            Assert.Equal(env.Config.VersionText, pair.After);
        }

        // a save between two updates of one plugin change (an install writes the approval, then rescans) breaks the pair
        using (var scope = env.Config.TrackPluginVersions())
        {
            Assert.Null(env.Config.UpdatePlugins(a => { a["weather-station"].Enabled = true; return a; }));
            env.Config.Save(settings.Replace("false", "true"), null);
            Assert.Null(env.Config.UpdatePlugins(_ => null));
            Assert.Null(scope.Versions);
        }

        // outside a scope nothing is recorded or required
        Assert.Null(env.Config.UpdatePlugins(_ => null));
    }

    [Fact]
    public async Task ARescanThatCannotSaveItsSwitchOffSaysSoAndStillAnswersTheList()
    {
        await using var s = new Server();
        await s.Start();
        s.Env.Installed(enable: true, store: s.Store);
        var (_, ok) = await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/rescan"));
        Assert.False(ok.GetProperty("saveFailed").GetBoolean());
        Assert.Equal(ok.GetProperty("before").GetString(), ok.GetProperty("version").GetString()); // nothing changed

        // the plugin's files change, and the settings file is one the agent cannot read now: the switch-off is not saved
        File.AppendAllText(Path.Combine(s.Env.PluginsDir, "weather-station", "outdoor.js"), "\n// edited");
        File.WriteAllText(s.Env.ConfigPath, "{ not json");
        File.SetLastWriteTimeUtc(s.Env.ConfigPath, DateTime.UtcNow.AddMinutes(5));
        var (status, body) = await Send(s.Client, HttpMethod.Post, s.Url("/api/plugins/rescan"));
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(body.GetProperty("saveFailed").GetBoolean());
        Assert.Equal("changed", Assert.Single(body.GetProperty("plugins").EnumerateArray()).GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("before").ValueKind); // no version to take: nothing was saved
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
    public async Task EveryManagementRouteIs404OnAnotherPort(string method, string path)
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

    [Fact]
    public async Task TheBundleRouteAlsoAnswersOnThePhonesPorts()
    {
        // the gate (Lan.AllowedOverLan, the key) decides who may ask; the route itself serves any port, with the same bare 404
        await using var s = new Server();
        await s.Start();
        s.Env.Installed(enable: true, store: s.Store);
        s.Env.SetPages("""[{"id":"p","title":"P","widgets":[{"id":"w","type":"plugin:weather-station:outdoor","x":0,"y":0,"w":3,"h":2}]}]""");
        var rev = s.Store.Entries[0].Plugin!.Rev;
        using var ok = await s.Client.GetAsync(s.Url($"/api/plugin?id=weather-station&v={rev}", other: true));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        using var missing = await s.Client.GetAsync(s.Url("/api/plugin?id=weather-station&v=0000000000000000", other: true));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}
