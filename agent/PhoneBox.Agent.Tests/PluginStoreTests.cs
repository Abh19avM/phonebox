using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using PhoneBox.Agent;
using Xunit;
using static PluginTestKit;

public class PluginStoreTests
{
    private const string Used = """[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"plugin:weather-station:outdoor","x":0,"y":0,"w":3,"h":2}]}]""";

    private static string Refused(Action a) => Assert.Throws<PluginException>(a).Problem.Code;

    [Fact]
    public void InstallsSwitchedOffAndRecordsTheReviewedHash()
    {
        using var env = new Env();
        var store = env.Store();
        var review = store.Stage(Files());
        Assert.Empty(store.Entries); // nothing on disk until confirmed
        store.ConfirmInstall(review.Token, review.Plugin.Hash);
        var entry = Assert.Single(store.Entries);
        var approval = env.Config.Get().Plugins["weather-station"];
        Assert.False(approval.Enabled);
        Assert.Equal(review.Plugin.Hash, approval.Sha256);
        Assert.Equal(["weather-station.*"], approval.Reads.Push);
        Assert.Equal(PluginStatus.Off, store.StatusOf(entry, env.Config.Get().Plugins));
        Assert.True(File.Exists(Path.Combine(env.PluginsDir, "weather-station", "plugin.json")));
        Assert.False(Directory.Exists(Path.Combine(env.PluginsDir, "weather-station.previous")));
    }

    [Fact]
    public void ConfirmNeedsTheHashTheReviewShowedAndAValidToken()
    {
        using var env = new Env();
        var store = env.Store();
        var review = store.Stage(Files());
        Assert.Equal("install.hashMismatch", Refused(() => store.ConfirmInstall(review.Token, new string('0', 64))));
        Assert.Equal("install.hashMismatch", Refused(() => store.ConfirmInstall(review.Token, null)));
        Assert.Equal("install.expired", Refused(() => store.ConfirmInstall("nope", review.Plugin.Hash)));
        env.Time.Now += PluginStore.StagedFor + TimeSpan.FromSeconds(1);
        Assert.Equal("install.expired", Refused(() => store.ConfirmInstall(review.Token, review.Plugin.Hash)));
        Assert.Empty(store.Entries);
    }

    [Fact]
    public void EnablingNeedsTheHashTheUserSaw()
    {
        using var env = new Env();
        var store = env.Installed();
        var hash = store.Entries[0].Plugin!.Hash;
        Assert.Equal("install.hashMismatch", Refused(() => store.SetEnabled("weather-station", true, null)));
        store.SetEnabled("weather-station", true, hash);
        Assert.True(env.Config.Get().Plugins["weather-station"].Enabled);
        store.SetEnabled("weather-station", false, null);
        Assert.False(env.Config.Get().Plugins["weather-station"].Enabled);
    }

    [Fact]
    public void AFolderCopiedByHandMustBeApprovedFirst()
    {
        using var env = new Env();
        WriteFolder(Path.Combine(env.PluginsDir, "weather-station"), Files());
        var store = env.Store();
        var entry = Assert.Single(store.Entries);
        Assert.Equal(PluginStatus.NotApproved, store.StatusOf(entry, env.Config.Get().Plugins));
        Assert.Equal("plugin.notApproved", Refused(() => store.SetEnabled("weather-station", true, entry.Plugin!.Hash)));
        Assert.Equal("install.hashMismatch", Refused(() => store.Approve("weather-station", "x")));
        store.Approve("weather-station", entry.Plugin!.Hash);
        store.SetEnabled("weather-station", true, entry.Plugin.Hash);
        Assert.Equal(PluginStatus.On, store.StatusOf(store.Entries[0], env.Config.Get().Plugins));
    }

    [Fact]
    public void FilesChangedOnDiskSwitchThePluginOffAtTheNextScan()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        File.AppendAllText(Path.Combine(env.PluginsDir, "weather-station", "outdoor.js"), "\nfetch('https://x');");
        store.Rescan();
        var approvals = env.Config.Get().Plugins;
        Assert.False(approvals["weather-station"].Enabled);
        Assert.Equal(PluginStatus.Changed, store.StatusOf(store.Entries[0], approvals));
        Assert.Equal("plugin.changed", Refused(() => store.SetEnabled("weather-station", true, store.Entries[0].Plugin!.Hash)));
        // a fresh start sees the same
        Assert.Equal(PluginStatus.Changed, env.Store().StatusOf(env.Store().Entries[0], env.Config.Get().Plugins));
    }

    [Fact]
    public void AnEnabledEntryWithoutAHashComesUpOff()
    {
        using var env = new Env("""{"plugins":{"weather-station":{"enabled":true}}}""");
        WriteFolder(Path.Combine(env.PluginsDir, "weather-station"), Files());
        var store = env.Store();
        Assert.False(env.Config.Get().Plugins["weather-station"].Enabled);
        Assert.Equal(PluginStatus.NotApproved, store.StatusOf(store.Entries[0], env.Config.Get().Plugins));
    }

    [Theory]
    [InlineData("""{"plugins":5,"pages":[{"id":"kept","title":"Kept","widgets":[]}]}""")]
    [InlineData("""{"plugins":null,"pages":[{"id":"kept","title":"Kept","widgets":[]}]}""")]
    [InlineData("""{"plugins":{"a-b":null,"Bad Id":{"enabled":true},"c-d":5,"e-f":{"enabled":"yes","sha256":12,"reads":{"push":[1,"ok.key"],"state":["host","pc"]}}},"pages":[{"id":"kept","title":"Kept","widgets":[]}]}""")]
    public void DamagedApprovalsNeverStopTheSettingsFromLoading(string json)
    {
        using var env = new Env(json);
        var cfg = env.Config.Get();
        Assert.Equal("Kept", Assert.Single(cfg.Pages).Title);
        Assert.All(cfg.Plugins.Values, a => Assert.False(a.Enabled));
        Assert.DoesNotContain("a-b", cfg.Plugins.Keys);
        Assert.DoesNotContain("c-d", cfg.Plugins.Keys);
        if (cfg.Plugins.TryGetValue("e-f", out var ef))
        {
            Assert.Equal(["ok.key"], ef.Reads.Push);
            Assert.Equal(["pc"], ef.Reads.State);
        }
        env.Store(); // a store over it starts too
    }

    [Fact]
    public void ASettingsSaveCannotApproveOrEnableAPlugin()
    {
        using var env = new Env();
        var store = env.Installed();
        var hash = store.Entries[0].Plugin!.Hash;
        var body = JsonNode.Parse(JsonSerializer.Serialize(env.Config.Get(), ConfigStore.WriteOpts))!.AsObject();
        body["plugins"] = JsonNode.Parse($$$"""{"weather-station":{"enabled":true,"sha256":"{{{hash}}}"},"other-one":{"enabled":true,"sha256":"{{{hash}}}"}}""");
        Assert.Null(env.Config.Save(body.ToJsonString()));
        var approvals = env.Config.Get().Plugins;
        Assert.False(approvals["weather-station"].Enabled);
        Assert.DoesNotContain("other-one", approvals.Keys);
        // and a save without the section keeps them
        body.Remove("plugins");
        Assert.Null(env.Config.Save(body.ToJsonString()));
        Assert.Equal(hash, env.Config.Get().Plugins["weather-station"].Sha256);
    }

    [Fact]
    public void FolderNameMustMatchTheId()
    {
        using var env = new Env();
        WriteFolder(Path.Combine(env.PluginsDir, "other-name"), Files());
        WriteFolder(Path.Combine(env.PluginsDir, "Bad_Name"), Files());
        var store = env.Store();
        Assert.Equal("plugin.folderMismatch", store.Entries.Single(e => e.Folder == "other-name").Problem!.Code);
        Assert.Equal("plugin.badFolderName", store.Entries.Single(e => e.Folder == "Bad_Name").Problem!.Code);
        Assert.All(store.Entries, e => Assert.Equal(PluginStatus.Invalid, store.StatusOf(e, env.Config.Get().Plugins)));
    }

    [Fact]
    public void ABrokenFolderIsListedAndTheOthersStillLoad()
    {
        using var env = new Env();
        WriteFolder(Path.Combine(env.PluginsDir, "weather-station"), Files());
        WriteFolder(Path.Combine(env.PluginsDir, "broken-one"), Files(Manifest("broken-one"), f => f["plugin.json"] = Bytes("{ nope")));
        var store = env.Store();
        Assert.Equal("json.invalid", store.Entries.Single(e => e.Folder == "broken-one").Problem!.Code);
        Assert.Null(store.Entries.Single(e => e.Folder == "weather-station").Problem);
    }

    [Fact]
    public void APluginForANewerPhoneBoxIsRefused()
    {
        using var env = new Env();
        var m = Manifest(); m["minPhoneBox"] = "99.0.0";
        Assert.Equal("plugin.needsNewer", Refused(() => env.Store().Stage(Files(m))));
        WriteFolder(Path.Combine(env.PluginsDir, "weather-station"), Files(m));
        var store = env.Store();
        Assert.Equal("plugin.needsNewer", store.Entries[0].Problem!.Code);
        m["minPhoneBox"] = "0.11.1";
        Assert.NotNull(env.Store().Stage(Files(m)));
    }

    [Fact]
    public void AnUpdateShowsWhatChangedAndStaysOffUntilApproved()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        var m = Manifest(); m["version"] = "1.1.0"; m["author"] = "Someone Else"; m["reads"]!["state"] = new JsonArray("pc", "media");
        var review = store.Stage(Files(m, f => f["outdoor.js"] = Bytes("phonebox.on('state', () => 1);")));
        Assert.NotNull(review.Existing);
        Assert.Equal(2, review.FilesChanged); // plugin.json and outdoor.js
        Assert.Equal(0, review.FilesAdded);
        store.ConfirmInstall(review.Token, review.Plugin.Hash);
        var approval = env.Config.Get().Plugins["weather-station"];
        Assert.False(approval.Enabled);
        Assert.Equal("1.1.0", approval.Version);
        Assert.Equal(["pc", "media"], approval.Reads.State);
    }

    [Fact]
    public void RemoveDeletesTheFolderAndTheApproval()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        store.Remove("weather-station");
        Assert.False(Directory.Exists(Path.Combine(env.PluginsDir, "weather-station")));
        Assert.DoesNotContain("weather-station", env.Config.Get().Plugins.Keys);
        Assert.Empty(store.Entries);
        Assert.Equal("plugin.notFound", Refused(() => store.Remove("weather-station")));
    }

    [Theory]
    [InlineData("../x")] [InlineData("..")] [InlineData("con")] [InlineData("a/b")] [InlineData("")] [InlineData("C:\\x")]
    public void RoutesRefuseIdsThatAreNotIds(string id)
    {
        using var env = new Env();
        var store = env.Installed();
        Assert.Equal("plugin.notFound", Refused(() => store.Remove(id)));
        Assert.Equal("plugin.notFound", Refused(() => store.Approve(id, "x")));
        Assert.Equal("plugin.notFound", Refused(() => store.SetEnabled(id, true, "x")));
        Assert.Equal("plugin.notFound", Refused(() => store.SetEnabled(id, false, null)));
        Assert.True(Directory.Exists(Path.Combine(env.PluginsDir, "weather-station")));
    }

    [Fact]
    public void RemovingALinkedFolderLeavesItsTargetAlone()
    {
        using var env = new Env();
        var outside = Path.Combine(Path.GetTempPath(), "phonebox-target-" + Guid.NewGuid().ToString("N"));
        try
        {
            WriteFolder(outside, Files());
            Directory.CreateDirectory(env.PluginsDir);
            if (!MakeDirLink(Path.Combine(env.PluginsDir, "weather-station"), outside)) return;
            var store = env.Store();
            Assert.Equal("package.link", store.Entries[0].Problem!.Code); // never followed
            store.Remove("weather-station");
            Assert.True(File.Exists(Path.Combine(outside, "plugin.json")));
            Assert.False(Directory.Exists(Path.Combine(env.PluginsDir, "weather-station")));
        }
        finally { if (Directory.Exists(outside)) Directory.Delete(outside, true); }
    }

    [Fact]
    public void LeftoverStagingIsClearedAtStart()
    {
        using var env = new Env();
        var leftover = Path.Combine(env.PluginsDir, PluginStore.StagingFolder, "abc");
        WriteFolder(leftover, Files());
        var store = env.Store();
        Assert.False(Directory.Exists(leftover));
        Assert.Empty(store.Entries);
    }

    [Fact]
    public void StagedUploadsAreLimited()
    {
        using var env = new Env();
        var store = env.Store();
        var tokens = Enumerable.Range(0, PluginStore.MaxStaged + 2).Select(_ => store.Stage(Files()).Token).ToList();
        Assert.Null(store.Staged(tokens[0]));
        Assert.NotNull(store.Staged(tokens[^1]));
        Assert.True(store.Discard(tokens[^1]));
        Assert.Null(store.Staged(tokens[^1]));
    }

    [Fact]
    public void ALayoutKeepsAPluginWidgetWhosePluginIsGone()
    {
        using var env = new Env();
        env.SetPages("""[{"id":"p","title":"P","widgets":[{"id":"w","type":"plugin:weather-station:outdoor","x":0,"y":0,"w":3,"h":2},{"id":"bad","type":"plugin:Bad:x","x":3,"y":0,"w":3,"h":2}]}]""");
        var widgets = env.Config.Get().Pages[0].Widgets!;
        Assert.Equal(["plugin:weather-station:outdoor"], widgets.Select(w => w.Type).ToArray());
    }

    [Fact]
    public void AnInterruptedSwapIsPutBackAtStart()
    {
        using var env = new Env();
        env.Installed();
        var dir = Path.Combine(env.PluginsDir, "weather-station");
        Directory.Move(dir, dir + ".previous"); // stopped between the two moves
        var store = env.Store();
        Assert.True(Directory.Exists(dir));
        Assert.False(Directory.Exists(dir + ".previous"));
        Assert.Equal(PluginStatus.Off, store.StatusOf(store.Entries[0], env.Config.Get().Plugins));
        // a leftover next to a folder that is there is removed
        WriteFolder(dir + ".previous", Files());
        env.Store();
        Assert.False(Directory.Exists(dir + ".previous"));
    }

    [Fact]
    public void AFolderThatCannotBeReadNowIsNotSwitchedOffForGood()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        var file = Path.Combine(env.PluginsDir, "weather-station", "outdoor.js");
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            store.Rescan();
            if (store.Entries[0].Problem?.Code != "plugin.unreadable") return; // this system does not enforce the share mode
            Assert.True(env.Config.Get().Plugins["weather-station"].Enabled);
        }
        store.Rescan();
        Assert.Equal(PluginStatus.On, store.StatusOf(store.Entries[0], env.Config.Get().Plugins));
    }

    [Fact]
    public void APluginWidgetSavedWithoutAnIdGetsAUrlSafeOne()
    {
        using var env = new Env();
        env.SetPages("""[{"id":"p","title":"P","widgets":[{"type":"plugin:weather-station:outdoor","x":0,"y":0,"w":3,"h":2}]}]""");
        var id = env.Config.Get().Pages[0].Widgets![0].Id;
        Assert.Matches("^[a-z0-9-]+$", id);
    }

    [Fact]
    public void FilesMadeInvalidOnDiskSwitchThePluginOffToo()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        var file = Path.Combine(env.PluginsDir, "weather-station", "outdoor.js");
        var original = File.ReadAllBytes(file);
        File.WriteAllBytes(file, [0x61, 0xC3, 0x28]);
        store.Rescan();
        Assert.False(env.Config.Get().Plugins["weather-station"].Enabled);
        File.WriteAllBytes(file, original);
        store.Rescan();
        Assert.Equal(PluginStatus.Off, store.StatusOf(store.Entries[0], env.Config.Get().Plugins)); // not back on by itself
    }

    [Fact]
    public void SwitchingAPluginOffDoesNotRevalidateOtherSettings()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        // a hand edit the settings page would refuse: a shortcut with no command
        var node = JsonNode.Parse(File.ReadAllText(env.ConfigPath))!.AsObject();
        node["shortcuts"] = JsonNode.Parse("""[{"id":"s","label":"S","cmd":""}]""");
        File.WriteAllText(env.ConfigPath, node.ToJsonString());
        File.SetLastWriteTimeUtc(env.ConfigPath, DateTime.UtcNow.AddSeconds(5));
        store.SetEnabled("weather-station", false, null);
        Assert.False(env.Config.Get().Plugins["weather-station"].Enabled);
        Assert.Contains("\"label\": \"S\"", File.ReadAllText(env.ConfigPath));
    }

    [Fact]
    public void ANewerSettingsFileThatCannotBeReadIsNotOverwritten()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        env.Config.Get();
        File.WriteAllText(env.ConfigPath, "{ broken");
        File.SetLastWriteTimeUtc(env.ConfigPath, DateTime.UtcNow.AddSeconds(5));
        Assert.Equal("plugin.saveFailed", Refused(() => store.SetEnabled("weather-station", false, null)));
        Assert.Equal("{ broken", File.ReadAllText(env.ConfigPath));
    }

    [Fact]
    public void ConfirmChecksTheLimitAgain()
    {
        using var env = new Env();
        for (var i = 0; i < PluginStore.MaxPlugins - 1; i++)
        {
            var id = "plugin-" + i;
            WriteFolder(Path.Combine(env.PluginsDir, id), Files(Manifest(id)));
        }
        var store = env.Store();
        var a = store.Stage(Files(Manifest("extra-a")));
        var b = store.Stage(Files(Manifest("extra-b")));
        store.ConfirmInstall(a.Token, a.Plugin.Hash);
        Assert.Equal("plugin.tooMany", Refused(() => store.ConfirmInstall(b.Token, b.Plugin.Hash)));
        Assert.False(Directory.Exists(Path.Combine(env.PluginsDir, "extra-b")));
        // a replacement takes no new place
        var again = store.Stage(Files(Manifest("extra-a")));
        store.ConfirmInstall(again.Token, again.Plugin.Hash);
    }

    [Fact]
    public void ARetryNeverDeletesTheVersionLeftInPrevious()
    {
        using var env = new Env();
        var store = env.Installed();
        var target = Path.Combine(env.PluginsDir, "weather-station");
        Directory.Move(target, target + ".previous"); // an earlier attempt failed after its first move
        File.WriteAllText(target, "in the way");    // and something now sits where the plugin goes
        var m = Manifest(); m["version"] = "2.0.0";
        var review = store.Stage(Files(m));
        Assert.Equal("install.writeFailed", Refused(() => store.ConfirmInstall(review.Token, review.Plugin.Hash)));
        Assert.True(File.Exists(Path.Combine(target + ".previous", "plugin.json")));
        File.Delete(target);
        review = store.Stage(Files(m));
        store.ConfirmInstall(review.Token, review.Plugin.Hash); // puts it back, then replaces it
        Assert.False(Directory.Exists(target + ".previous"));
        Assert.Equal("2.0.0", store.Entries[0].Plugin!.Manifest.Version);
    }

    [Fact]
    public void RemovingAFolderNeverChangesAFileLinksTarget()
    {
        using var env = new Env();
        var outside = Path.Combine(Path.GetTempPath(), "phonebox-ro-" + Guid.NewGuid().ToString("N") + ".js");
        File.WriteAllText(outside, "x");
        File.SetAttributes(outside, FileAttributes.ReadOnly);
        try
        {
            var dir = Path.Combine(env.PluginsDir, "weather-station");
            WriteFolder(dir, Files());
            try { File.CreateSymbolicLink(Path.Combine(dir, "link.js"), outside); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; } // no file links here
            env.Store().Remove("weather-station");
            Assert.True(File.Exists(outside));
            Assert.True(File.GetAttributes(outside).HasFlag(FileAttributes.ReadOnly));
        }
        finally
        {
            File.SetAttributes(outside, FileAttributes.Normal);
            File.Delete(outside);
        }
    }

    // ------------------------------------------------------------------ the bundle route

    private static PluginStore Served(Env env)
    {
        var store = env.Installed(enable: true);
        env.SetPages(Used);
        return store;
    }

    [Fact]
    public void ServesTheBundleOfAnEnabledPluginThatAPageUses()
    {
        using var env = new Env();
        var store = Served(env);
        var rev = store.Entries[0].Plugin!.Rev;
        var bytes = store.Bundle("weather-station", rev, "tr", env.Config.Get());
        Assert.NotNull(bytes);
        using var doc = JsonDocument.Parse(bytes);
        Assert.Equal("weather-station", doc.RootElement.GetProperty("id").GetString());
        Assert.NotNull(store.Bundle("weather-station", rev, null, env.Config.Get()));
    }

    [Fact]
    public void ACardInASmartStackCountsAsUsed()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        env.SetPages("""[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"s","type":"stack","x":0,"y":0,"w":4,"h":3,"options":{"widgets":[{"id":"c","type":"plugin:weather-station:outdoor"}]}}]}]""");
        Assert.NotNull(store.Bundle("weather-station", store.Entries[0].Plugin!.Rev, "en", env.Config.Get()));
    }

    public static TheoryData<string> Refusals => new()
    {
        "id=weather-station&v={rev}&lang=xx",          // a language PhoneBox does not have
        "id=weather-station&v=0123456789abcdef",       // another revision
        "id=weather-station&v={REV}",                  // upper case
        "id=weather-station",                          // no revision
        "v={rev}",                                     // no id
        "id=../weather-station&v={rev}",               // not an id
        "id=con&v={rev}",
        "id=unknown-one&v={rev}",                      // not installed
        "id=weather-station&id=weather-station&v={rev}", // repeated
        "",
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task EveryRefusalIsTheSameBare404(string query)
    {
        using var env = new Env();
        var store = Served(env);
        var rev = store.Entries[0].Plugin!.Rev;
        var (status, headers, body) = await Get(store, env.Config, query.Replace("{rev}", rev).Replace("{REV}", rev.ToUpperInvariant()));
        AssertBare404(status, headers, body);
    }

    [Fact]
    public async Task OffChangedAndUnusedPluginsGetTheSame404()
    {
        using var env = new Env();
        var store = Served(env);
        var rev = store.Entries[0].Plugin!.Rev;
        var ok = await Get(store, env.Config, $"id=weather-station&v={rev}");
        Assert.Equal(200, ok.Status);
        Assert.Equal("private, max-age=31536000, immutable", ok.Headers["Cache-Control"]);
        Assert.Equal("nosniff", ok.Headers["X-Content-Type-Options"]);

        // used only on a page that is switched off
        // (the last enabled page cannot be switched off, so another page stays on)
        env.SetPages(Used.Replace("\"enabled\":true", "\"enabled\":false")[..^1]
            + """,{"id":"q","title":"Q","enabled":true,"widgets":[{"id":"c","type":"clock","x":0,"y":0,"w":3,"h":2}]}]""");
        var r = await Get(store, env.Config, $"id=weather-station&v={rev}");
        AssertBare404(r.Status, r.Headers, r.Body);
        // not used at all
        env.SetPages("""[{"id":"p","title":"P","widgets":[{"id":"c","type":"clock","x":0,"y":0,"w":3,"h":2}]}]""");
        r = await Get(store, env.Config, $"id=weather-station&v={rev}");
        AssertBare404(r.Status, r.Headers, r.Body);
        // used, but a widget id the plugin does not have
        env.SetPages(Used.Replace(":outdoor", ":indoor"));
        r = await Get(store, env.Config, $"id=weather-station&v={rev}");
        AssertBare404(r.Status, r.Headers, r.Body);
        // used and switched off
        env.SetPages(Used);
        store.SetEnabled("weather-station", false, null);
        r = await Get(store, env.Config, $"id=weather-station&v={rev}");
        AssertBare404(r.Status, r.Headers, r.Body);
        // switched on, then changed on disk without a rescan: the approval no longer matches after one
        store.SetEnabled("weather-station", true, store.Entries[0].Plugin!.Hash);
        File.AppendAllText(Path.Combine(env.PluginsDir, "weather-station", "outdoor.js"), "\n//x");
        store.Rescan();
        r = await Get(store, env.Config, $"id=weather-station&v={rev}");
        AssertBare404(r.Status, r.Headers, r.Body);
    }

    private static void AssertBare404(int status, IHeaderDictionary headers, byte[] body)
    {
        Assert.Equal(404, status);
        Assert.Empty(body);
        Assert.Equal(["Cache-Control", "X-Content-Type-Options"], headers.Keys.Order().ToArray());
        Assert.Equal("no-store", headers["Cache-Control"]);
        Assert.Equal("nosniff", headers["X-Content-Type-Options"]);
    }

    private static async Task<(int Status, IHeaderDictionary Headers, byte[] Body)> Get(PluginStore store, ConfigStore config, string query)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "GET";
        ctx.Request.Path = "/api/plugin";
        ctx.Request.QueryString = new QueryString(query.Length == 0 ? "" : "?" + query);
        var body = new MemoryStream();
        ctx.Response.Body = body;
        await PluginApi.WriteBundle(ctx, store, config);
        var headers = new HeaderDictionary(ctx.Response.Headers.Where(h => h.Key is not ("Content-Type" or "Content-Length"))
            .ToDictionary(h => h.Key, h => h.Value));
        return (ctx.Response.StatusCode, headers, body.ToArray());
    }

    // ------------------------------------------------------------------ reachability

    [Theory]
    [InlineData("/api/plugins")] [InlineData("/api/plugins/install")] [InlineData("/api/plugins/weather-station/enable")]
    [InlineData("/api/plugins/rescan")] [InlineData("/api/plugins/")] [InlineData("/api/plugin/")] [InlineData("/api/plugin/weather-station")]
    [InlineData("/api/plugin2")] [InlineData("/api/Plugins")]
    public void NoPluginManagementRouteIsReachableFromThePhoneOrTheNetwork(string path)
    {
        Assert.False(Lan.AllowedOverLan(path));
        Assert.False(Lan.IsWebhook(path));
        Assert.False(UsbLink.Allowed("GET", path));
        Assert.False(UsbLink.Allowed("POST", path));
    }

    [Fact]
    public void OnlyTheBundleRouteIsOnThePhonesList()
    {
        // GET /api/plugin is the one plugin route the phone's ports serve (an exact path); the USB link and a paired browser
        // use the same list. Everything that installs, approves or switches a plugin stays local.
        Assert.True(Lan.AllowedOverLan("/api/plugin"));
        Assert.True(UsbLink.Allowed("GET", "/api/plugin"));
        Assert.True(BrowserPanel.AllowedForBrowser("/api/plugin"));
        Assert.False(Lan.IsWebhook("/api/plugin"));
        Assert.False(Lan.AllowedOverLan("/api/plugins"));
        Assert.False(Lan.AllowedOverLan("/api/plugins/install"));
        Assert.False(BrowserPanel.AllowedForBrowser("/api/plugins"));
    }

    [Fact]
    public void TheApprovalsNeverReachThePhone()
    {
        using var env = new Env();
        var store = Served(env);
        // what the phone is told is the id, the revision, the API and the widgets in use: no hash, name, author, path or read list
        var json = JsonSerializer.Serialize(env.Config.Get().ToPublic(plugins: store.Announce(env.Config.Get(), null)), ConfigStore.WriteOpts);
        Assert.DoesNotContain("sha256", json);
        Assert.DoesNotContain("Jane Example", json);
        Assert.DoesNotContain("Weather station", json);
        Assert.DoesNotContain("weather-station.*", json);
        Assert.DoesNotContain("\"reads\"", json);
        Assert.DoesNotContain("\"enabled\":true,\"version\"", json);
        using var doc = JsonDocument.Parse(json);
        var plugin = Assert.Single(doc.RootElement.GetProperty("plugins").EnumerateArray());
        Assert.Equal(["api", "id", "rev", "widgets"], plugin.EnumerateObject().Select(p => p.Name).Order().ToArray());
    }
}
