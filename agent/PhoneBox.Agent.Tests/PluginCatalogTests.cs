using System.Text.Json;
using PhoneBox.Agent;
using Xunit;
using static PluginTestKit;

/// <summary>What the settings page's widget catalog offers from plugins (#40): only those that are switched on.</summary>
public class PluginCatalogTests
{
    private static JsonElement Catalog(PluginStore store, ConfigStore config) =>
        JsonDocument.Parse(PluginCatalog.Json(store, config.Get())).RootElement.Clone();

    private static IEnumerable<JsonElement> PluginWidgets(JsonElement catalog) =>
        catalog.GetProperty("widgets").EnumerateArray().Where(w => w.GetProperty("type").GetString()!.StartsWith("plugin:"));

    [Fact]
    public void AnEnabledPluginsWidgetsAreOfferedUnderPluginsWithTheirOptions()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        var catalog = Catalog(store, env.Config);
        var widget = Assert.Single(PluginWidgets(catalog));
        Assert.Equal("plugin:weather-station:outdoor", widget.GetProperty("type").GetString());
        Assert.Equal("Plugins", widget.GetProperty("category").GetString());
        Assert.Equal("Outdoor", widget.GetProperty("name").GetString());
        Assert.Equal("Outdoor reading.", widget.GetProperty("desc").GetString());
        Assert.Equal(3, widget.GetProperty("w").GetInt32());
        Assert.Equal(2, widget.GetProperty("minW").GetInt32());
        Assert.Equal("Weather station", widget.GetProperty("plugin").GetProperty("name").GetString());
        Assert.Equal("weather-station", widget.GetProperty("plugin").GetProperty("id").GetString());
        // the same option schema as widgets.json, so the settings page's option editor draws it
        var options = widget.GetProperty("options").EnumerateArray().ToList();
        Assert.Equal(["station", "units", "showWind", "gust", "accent"], options.Select(o => o.GetProperty("key").GetString()).ToArray());
        Assert.Equal("metric", options[1].GetProperty("default").GetString());
        Assert.Equal("showWind", options[3].GetProperty("showWhen").GetProperty("key").GetString());
        // the files of the plugin are never part of it, and the built-in widgets are still all there
        Assert.DoesNotContain("outdoor.html", PluginCatalog.Json(store, env.Config.Get()));
        Assert.True(catalog.GetProperty("widgets").GetArrayLength() > 100);
        Assert.Equal(12, catalog.GetProperty("cols").GetInt32());
        Assert.True(catalog.GetProperty("templates").GetArrayLength() > 0);
    }

    [Fact]
    public void ThePluginMarkIsAnEmojiAndNeverTheirIcon()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        Assert.Equal(PluginCatalog.Icon, Assert.Single(PluginWidgets(Catalog(store, env.Config))).GetProperty("icon").GetString());
    }

    [Fact]
    public void APluginThatIsOffNotApprovedChangedOrRemovedOffersNothing()
    {
        using var env = new Env();
        var store = env.Installed();
        Assert.Empty(PluginWidgets(Catalog(store, env.Config))); // installed switched off

        var hash = store.Entries[0].Plugin!.Hash;
        store.SetEnabled("weather-station", true, hash);
        Assert.Single(PluginWidgets(Catalog(store, env.Config)));

        // edited by hand: the rescan switches it off as changed
        File.AppendAllText(Path.Combine(env.PluginsDir, "weather-station", "outdoor.js"), "\n// edited");
        store.Rescan();
        Assert.Empty(PluginWidgets(Catalog(store, env.Config)));

        // a folder copied in by hand is not approved yet
        var other = Manifest("hand-made");
        WriteFolder(Path.Combine(env.PluginsDir, "hand-made"), Files(other));
        store.Rescan();
        Assert.Equal(PluginStatus.NotApproved, store.StatusOf(store.Entries.Single(e => e.Id == "hand-made"), env.Config.Get().Plugins));
        Assert.Empty(PluginWidgets(Catalog(store, env.Config)));

        store.Remove("weather-station");
        Assert.Empty(PluginWidgets(Catalog(store, env.Config)));
    }

    [Fact]
    public void ARemovedPluginsWidgetStaysInTheLayout()
    {
        using var env = new Env();
        var store = env.Installed(enable: true);
        env.SetPages("""[{"id":"p","title":"P","widgets":[{"id":"w","type":"plugin:weather-station:outdoor","x":0,"y":0,"w":3,"h":2}]}]""");
        store.Remove("weather-station");
        Assert.Empty(PluginWidgets(Catalog(store, env.Config)));
        Assert.Equal("plugin:weather-station:outdoor", env.Config.Get().Pages[0].Widgets![0].Type);
    }
    [Fact]
    public void TheCatalogNamingPluginsStaysOnTheComputer()
    {
        // it now names enabled plugins, their widgets and options: not for the phone, a paired browser or the USB link
        Assert.False(Lan.AllowedOverLan("/api/catalog"));
        Assert.False(BrowserPanel.AllowedForBrowser("/api/catalog"));
        Assert.False(UsbLink.Allowed("GET", "/api/catalog"));
        Assert.False(Lan.AllowedOverLan("/api/plugins"));
        Assert.False(Lan.AllowedOverLan("/api/plugin"));
    }
}
