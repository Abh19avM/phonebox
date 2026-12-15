using System.Text.Json;
using System.Text.Json.Nodes;
using PhoneBox.Agent;
using Xunit;
using static PluginTestKit;

/// <summary>
/// What the phone is told about plugins and what it can fetch (#40, stage 3): only a plugin that is on, whose files still
/// match what the user approved and that a widget on an enabled page uses; its reads are the approved ones; nothing from
/// the settings side (name, author, description, hash) goes along.
/// </summary>
public class PluginDeliveryTests
{
    private const string Page = """[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"plugin:weather-station:outdoor","x":0,"y":0,"w":3,"h":2}]}]""";

    private static JsonElement Bundle(PluginStore store, Env env, string? lang = "en")
    {
        var bytes = store.Bundle("weather-station", store.Entries[0].Plugin!.Rev, lang, env.Config.Get());
        Assert.NotNull(bytes);
        return JsonDocument.Parse(bytes).RootElement.Clone();
    }

    private static string[] Strings(JsonElement e) => e.EnumerateArray().Select(x => x.GetString()!).ToArray();

    // ------------------------------------------------------------------ the announcement in /api/config

    [Fact]
    public void AnEnabledPluginThatAPageUsesIsAnnouncedWithItsWidgets()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        env.SetPages(Page);
        var a = Assert.Single(store.Announce(env.Config.Get(), null));
        Assert.Equal("weather-station", a.Id);
        Assert.Equal(store.Entries[0].Plugin!.Rev, a.Rev);
        Assert.Equal(1, a.Api);
        Assert.Equal(["outdoor"], a.Widgets);
    }

    [Fact]
    public void NothingIsAnnouncedForAPluginThatIsOffChangedNotApprovedUnusedOrOnAPageThatIsOff()
    {
        using var env = new Env();
        var store = env.Installed();
        env.SetPages(Page);
        Assert.Empty(store.Announce(env.Config.Get(), null)); // installed switched off

        var hash = store.Entries[0].Plugin!.Hash;
        store.SetEnabled("weather-station", true, hash);
        Assert.Single(store.Announce(env.Config.Get(), null));

        // used only on a page that is switched off (another page stays on)
        env.SetPages(Page.Replace("\"enabled\":true", "\"enabled\":false")[..^1]
            + """,{"id":"q","title":"Q","enabled":true,"widgets":[{"id":"c","type":"clock","x":0,"y":0,"w":3,"h":2}]}]""");
        Assert.Empty(store.Announce(env.Config.Get(), null));
        // not used at all, and used by a widget id the plugin does not have
        env.SetPages("""[{"id":"p","title":"P","widgets":[{"id":"c","type":"clock","x":0,"y":0,"w":3,"h":2}]}]""");
        Assert.Empty(store.Announce(env.Config.Get(), null));
        env.SetPages(Page.Replace(":outdoor", ":indoor"));
        Assert.Empty(store.Announce(env.Config.Get(), null));

        // switched on and used, then edited on disk: the rescan switches it off as changed, so nothing is announced
        env.SetPages(Page);
        Assert.Single(store.Announce(env.Config.Get(), null));
        File.AppendAllText(Path.Combine(env.PluginsDir, "weather-station", "outdoor.js"), "\n//x");
        store.Rescan();
        Assert.Empty(store.Announce(env.Config.Get(), null));

        // a folder copied in by hand is not approved
        using var env2 = new Env();
        var store2 = env2.Store();
        WriteFolder(Path.Combine(env2.PluginsDir, "weather-station"), Files());
        store2.Rescan();
        env2.SetPages(Page);
        Assert.Empty(store2.Announce(env2.Config.Get(), null));
    }

    [Fact]
    public void ACardInASmartStackCountsOnlyWhileTheCardIsOn()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        string Stack(bool cardOn) => """[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"s","type":"stack","x":0,"y":0,"w":4,"h":3,"options":{"widgets":[{"id":"c","type":"plugin:weather-station:outdoor","enabled":CARD}]}}]}]""".Replace("CARD", cardOn ? "true" : "false");
        env.SetPages(Stack(true));
        Assert.Equal(["outdoor"], Assert.Single(store.Announce(env.Config.Get(), null)).Widgets);
        env.SetPages(Stack(false));
        Assert.Empty(store.Announce(env.Config.Get(), null));
    }

    [Fact]
    public void APhoneThatShowsOtherPagesIsNotToldAboutThePlugin()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        // one phone shows only the page without the plugin's widget
        env.SetPages("""[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"plugin:weather-station:outdoor","x":0,"y":0,"w":3,"h":2}]},{"id":"q","title":"Q","enabled":true,"widgets":[{"id":"c","type":"clock","x":0,"y":0,"w":3,"h":2}]}]""");
        var config = env.Config.Get();
        config.Phones = [new PhoneConfig { Id = "phone-a", Pages = ["q"] }, new PhoneConfig { Id = "phone-b", Pages = ["p"] }];
        Assert.Empty(store.Announce(config, "phone-a"));
        Assert.Single(store.Announce(config, "phone-b"));
        Assert.Single(store.Announce(config, "unknown-phone"));
    }

    [Fact]
    public void ThePhoneThatDoesNotShowThePluginsPageCannotFetchItsBundleEither()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        env.SetPages("""[{"id":"p","title":"P","enabled":true,"widgets":[{"id":"w","type":"plugin:weather-station:outdoor","x":0,"y":0,"w":3,"h":2}]},{"id":"q","title":"Q","enabled":true,"widgets":[{"id":"c","type":"clock","x":0,"y":0,"w":3,"h":2}]}]""");
        var config = env.Config.Get();
        config.Phones = [new PhoneConfig { Id = "phone-a", Pages = ["q"] }, new PhoneConfig { Id = "phone-b", Pages = ["p"] }];
        var rev = store.Entries[0].Plugin!.Rev;
        Assert.Null(store.Bundle("weather-station", rev, "en", config, "phone-a"));
        Assert.NotNull(store.Bundle("weather-station", rev, "en", config, "phone-b"));
        Assert.NotNull(store.Bundle("weather-station", rev, "en", config)); // the settings page's own preview names no phone: all pages
    }

    [Fact]
    public void TheBundleHoldsNoIconAndTheTableOfBuiltBundlesIsBounded()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        env.SetPages(Page);
        Assert.False(Bundle(store, env).TryGetProperty("icon", out _));
        // many languages ask: the table starts over instead of growing without a limit, and every ask is still answered
        var rev = store.Entries[0].Plugin!.Rev;
        foreach (var lang in PluginIds.Languages.Concat(PluginIds.Languages)) Assert.NotNull(store.Bundle("weather-station", rev, lang, env.Config.Get()));
    }

    [Fact]
    public void ThePublicConfigNamesTheApiVersionsAndOnlyTheAnnouncedFields()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        env.SetPages(Page);
        var json = JsonSerializer.Serialize(env.Config.Get().ToPublic(plugins: store.Announce(env.Config.Get(), null)), ConfigStore.WriteOpts);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal([1], doc.RootElement.GetProperty("pluginApi").EnumerateArray().Select(x => x.GetInt32()).ToArray());
        foreach (var secret in new[] { "Jane Example", "Weather station", "sha256", "plugins/", "example.com", "weather-station.*" })
            Assert.DoesNotContain(secret, json.Replace("\"plugin:weather-station:outdoor\"", ""));
        // an agent with no plugins says so with an empty list
        using var empty = JsonDocument.Parse(JsonSerializer.Serialize(env.Config.Get().ToPublic(), ConfigStore.WriteOpts));
        Assert.Empty(empty.RootElement.GetProperty("plugins").EnumerateArray());
    }

    // ------------------------------------------------------------------ what the bundle holds

    [Fact]
    public void TheBundleCarriesTheApprovedReadsAndNothingThePluginDidNotDeclare()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        env.SetPages(Page);
        var reads = Bundle(store, env).GetProperty("reads");
        Assert.Equal(["weather-station.*"], Strings(reads.GetProperty("push")));
        Assert.Equal(["pc"], Strings(reads.GetProperty("state")));
        // the same as the approval: the files are what its hash covers
        var approved = env.Config.Get().Plugins["weather-station"].Reads;
        Assert.Equal(approved.Push, Strings(reads.GetProperty("push")));
        Assert.Equal(approved.State, Strings(reads.GetProperty("state")));
    }

    [Fact]
    public void APluginThatDeclaresNoReadsGetsNone()
    {
        using var env = new Env();
        var m = Manifest();
        m["reads"] = new JsonObject { ["push"] = new JsonArray(), ["state"] = new JsonArray() };
        var store = env.Installed(Files(m), enable: true);
        env.SetPages(Page);
        var reads = Bundle(store, env).GetProperty("reads");
        Assert.Empty(reads.GetProperty("push").EnumerateArray());
        Assert.Empty(reads.GetProperty("state").EnumerateArray());
    }

    [Fact]
    public void APersonalFieldIsDeliveredOnlyWhenTheManifestDeclaredIt()
    {
        using var env = new Env();
        var store = env.Installed(enable: true); // declares pc only
        env.SetPages(Page);
        Assert.DoesNotContain("media", Strings(Bundle(store, env).GetProperty("reads").GetProperty("state")));
    }

    [Fact]
    public void AnUpdateThatAddsAReadDeliversNothingUntilItIsApprovedAgain()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        env.SetPages(Page);
        Assert.Single(store.Announce(env.Config.Get(), null));

        var m = Manifest();
        m["version"] = "1.3.0";
        m["reads"]!["state"] = new JsonArray("pc", "media");
        var review = store.Stage(Files(m));
        store.ConfirmInstall(review.Token, review.Plugin.Hash);
        // the new files are on disk and approved only as "installed, off": no announcement, and the old revision is gone
        Assert.Empty(store.Announce(env.Config.Get(), null));
        Assert.Null(store.Bundle("weather-station", review.Plugin.Rev, "en", env.Config.Get()));

        store.SetEnabled("weather-station", true, review.Plugin.Hash);
        Assert.Equal(["pc", "media"], Strings(Bundle(store, env).GetProperty("reads").GetProperty("state")));
        Assert.Equal(["pc", "media"], env.Config.Get().Plugins["weather-station"].Reads.State);
    }

    [Fact]
    public void TheBundleHoldsOnlyTheFrameUiStringsNotTheNamesForSettings()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        env.SetPages(Page);
        var strings = Bundle(store, env, "tr").GetProperty("strings");
        Assert.Equal("Rüzgar", strings.GetProperty("tr").GetProperty("ui.wind").GetString());
        Assert.Equal("Wind", strings.GetProperty("en").GetProperty("ui.wind").GetString());
        var all = strings.GetRawText();
        Assert.DoesNotContain("Hava istasyonu", all); // locale "name" is for Settings
        Assert.DoesNotContain("\"name\"", all);
        var text = System.Text.Encoding.UTF8.GetString(store.Bundle("weather-station", store.Entries[0].Plugin!.Rev, "tr", env.Config.Get())!);
        Assert.DoesNotContain("Jane Example", text);
        Assert.DoesNotContain("example.com", text);
        Assert.DoesNotContain(store.Entries[0].Plugin!.Hash, text); // the revision is a prefix of it; the hash itself stays here
    }

    [Theory]
    [InlineData("pt-BR", new[] { "en", "pt", "pt-BR" })]
    [InlineData("pt", new[] { "en", "pt" })]
    [InlineData("de", new[] { "en" })]
    [InlineData("tr", new[] { "en", "tr" })]
    [InlineData(null, new[] { "en" })]
    public void StringsFollowTheLookupChainExactBaseEnglish(string? lang, string[] expected)
    {
        using var env = new Env();
        var m = Manifest();
        m["locales"] = new JsonArray("en", "pt", "pt-BR", "tr");
        var store = env.Installed(Files(m, f =>
        {
            f["locales/pt.json"] = Bytes("""{"ui.wind":"Vento"}""");
            f["locales/pt-BR.json"] = Bytes("""{"ui.wind":"Vento (BR)"}""");
        }), enable: true);
        env.SetPages(Page);
        Assert.Equal(expected, Bundle(store, env, lang).GetProperty("strings").EnumerateObject().Select(x => x.Name).ToArray());
    }

    [Fact]
    public void TheBundleIsBuiltOncePerChainWhateverLanguagesAsk()
    {
        using var env = new Env();
        var store = env.Installed(enable: true); // ships en and tr only
        env.SetPages(Page);
        var rev = store.Entries[0].Plugin!.Rev;
        var de = store.Bundle("weather-station", rev, "de", env.Config.Get());
        var fr = store.Bundle("weather-station", rev, "fr", env.Config.Get());
        Assert.Same(de, fr);
        Assert.NotSame(de, store.Bundle("weather-station", rev, "tr", env.Config.Get()));
    }

    [Fact]
    public void TheBundleGivesThePanelEachOptionsTypeAndDefaultToCheckSavedValuesAgainst()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        env.SetPages(Page);
        var options = Bundle(store, env).GetProperty("widgets").GetProperty("outdoor").GetProperty("options").EnumerateArray().ToList();
        Assert.Equal(["station", "units", "showWind", "gust", "accent"], options.Select(o => o.GetProperty("key").GetString()).ToArray());
        Assert.Equal("weather-station.garden", options[0].GetProperty("default").GetString());
        Assert.Equal(["metric", "imperial"], Strings(options[1].GetProperty("choices")));
        Assert.True(options[2].GetProperty("default").GetBoolean());
        Assert.Equal(100, options[3].GetProperty("max").GetInt32());
        // no label, section or condition text: those are for Settings
        Assert.DoesNotContain("Station key", options[0].GetRawText());
    }
}
