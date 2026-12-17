using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using PhoneBox.Agent;
using Xunit;

public class PlaceEditTests
{
    // clock: min 2 x 1; checklist and stocks: min 2 x 2; note: min 2 x 1
    private const string Layout = """
        {"display":{"phoneCardEdit":true},"pages":[{"id":"p","title":"P","widgets":[
          {"id":"a","type":"checklist","x":0,"y":0,"w":4,"h":3,"options":{"items":["Milk"]}},
          {"id":"b","type":"clock","x":4,"y":0,"w":4,"h":2},
          {"id":"hidden","type":"note","x":8,"y":0,"w":4,"h":2,"landscapeHidden":true},
          {"id":"free","type":"note","x":8,"y":4,"w":2,"h":2}]},
          {"id":"q","title":"Q","widgets":[{"id":"o","type":"clock","x":0,"y":0,"w":6,"h":4}]}]}
        """;

    private static (ConfigStore Store, string Path) Make(string json = Layout)
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"phonebox-place-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        return (new ConfigStore(path), path);
    }

    private static void Cleanup(string path)
    {
        File.Delete(path);
        File.Delete(path + ".bak");
    }

    private static WidgetConfig Widget(ConfigStore cfg, string page, string id) => cfg.Get().Pages!.First(p => p.Id == page).Widgets!.First(w => w.Id == id);

    private static (int, int, int, int) Place(ConfigStore cfg, string page, string id)
    {
        var w = Widget(cfg, page, id);
        return (w.X, w.Y, w.W, w.H);
    }

    private static PlaceEdit.Result Apply(ConfigStore cfg, string widget, int x, int y, int w, int h, long? version = null, string page = "p") =>
        PlaceEdit.Apply(cfg, page, widget, x.ToString(CultureInfo.InvariantCulture), y.ToString(CultureInfo.InvariantCulture),
            w.ToString(CultureInfo.InvariantCulture), h.ToString(CultureInfo.InvariantCulture), version ?? cfg.Version, Live(cfg, widget, page));

    /// <summary>What a phone that has the current layout sends as the place it started from.</summary>
    private static PlaceEdit.Base? Live(ConfigStore cfg, string widget, string page = "p")
    {
        var w = cfg.Get().Pages!.FirstOrDefault(p => p.Id == page)?.Widgets?.FirstOrDefault(c => c.Id == widget);
        return w is null ? new(0, 0, 1, 1) : new(w.X, w.Y, w.W, w.H);
    }

    [Fact]
    public void TheSwitchIsOffByDefault() => Assert.False(new DisplayConfig().PhoneCardEdit);

    [Fact]
    public void ResizesOneWidgetAndNothingElse()
    {
        var (cfg, path) = Make();
        try
        {
            var before = cfg.Version;
            var r = Apply(cfg, "a", 0, 0, 3, 5);
            Assert.Equal(200, r.Status);
            Assert.Equal((0, 0, 3, 5), Place(cfg, "p", "a"));
            Assert.Equal(3, r.Place!.W);
            Assert.True(cfg.Version > before);
            Assert.Equal(cfg.Version.ToString(CultureInfo.InvariantCulture), r.Version);
            // the other widgets, the other page and the widget's options are as they were
            Assert.Equal((4, 0, 4, 2), Place(cfg, "p", "b"));
            Assert.Equal((8, 4, 2, 2), Place(cfg, "p", "free"));
            Assert.Equal((0, 0, 6, 4), Place(cfg, "q", "o"));
            Assert.Equal("Milk", Widget(cfg, "p", "a").Options!["items"][0].GetString());

            Assert.Equal(200, Apply(cfg, "free", 8, 4, 3, 2).Status);
            Assert.Equal((8, 4, 3, 2), Place(cfg, "p", "free"));
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void RefusesWhileTheSwitchIsOff()
    {
        var (cfg, path) = Make(Layout.Replace("\"phoneCardEdit\":true", "\"phoneCardEdit\":false"));
        try
        {
            var r = Apply(cfg, "a", 0, 0, 3, 3);
            Assert.Equal(403, r.Status);
            Assert.Equal((0, 0, 4, 3), Place(cfg, "p", "a"));
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void RefusesWithoutTheSwitchInTheSavedSettings()
    {
        var (cfg, path) = Make(Layout.Replace("\"display\":{\"phoneCardEdit\":true},", ""));
        try { Assert.Equal(403, Apply(cfg, "a", 0, 0, 3, 3).Status); }
        finally { Cleanup(path); }
    }

    [Theory]
    [InlineData(0, 0, 1, 3)]   // narrower than the checklist's minimum of 2
    [InlineData(0, 0, 4, 1)]   // shorter than its minimum of 2
    [InlineData(0, 0, 13, 3)]  // wider than the grid
    [InlineData(0, 0, 4, 19)]  // taller than the most rows a page has
    [InlineData(0, 0, 4, 7)]   // taller than the phone's 6 rows
    [InlineData(0, 0, 0, 0)]
    public void RefusesAPlaceOffTheGridOrBelowTheMinimum(int x, int y, int w, int h)
    {
        var (cfg, path) = Make();
        try
        {
            var r = Apply(cfg, "a", x, y, w, h);
            Assert.Equal(400, r.Status);
            Assert.Equal((0, 0, 4, 3), Place(cfg, "p", "a"));
        }
        finally { Cleanup(path); }
    }

    [Theory]
    [InlineData(5, 2)]   // reaches column 13
    [InlineData(2, 3)]   // reaches row 7, below the phone's 6 rows
    [InlineData(2, 8)]   // far into rows only a tablet has
    public void RefusesAGrowthPastTheEdges(int w, int h)
    {
        var (cfg, path) = Make();
        try
        {
            Assert.Equal(400, Apply(cfg, "free", 8, 4, w, h).Status);
            Assert.Equal((8, 4, 2, 2), Place(cfg, "p", "free"));
        }
        finally { Cleanup(path); }
    }

    // Resize only: x and y are the card's own, so a request that would move it is refused and nothing is written.
    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    [InlineData(5, 3)]
    public void RefusesAMove(int x, int y)
    {
        var (cfg, path) = Make();
        try
        {
            var before = cfg.Version;
            var r = Apply(cfg, "a", x, y, 4, 3); // the same size, another corner
            Assert.Equal(400, r.Status);
            Assert.Equal(400, Apply(cfg, "a", x, y, 3, 3).Status); // a move with a resize
            Assert.Equal((0, 0, 4, 3), Place(cfg, "p", "a"));
            Assert.Equal(before, cfg.Version);
        }
        finally { Cleanup(path); }
    }

    // a plugin widget has no built-in size: the endpoint hands over the plugin-aware lookup, as the settings page uses its manifest
    [Fact]
    public void APluginWidgetKeepsItsManifestMinimum()
    {
        var (cfg, path) = Make("""
            {"display":{"phoneCardEdit":true},"pages":[{"id":"p","title":"P","widgets":[
              {"id":"tile","type":"plugin:acme:tile","x":0,"y":0,"w":4,"h":3}]}]}
            """);
        try
        {
            (int, int) Min(AgentConfig _, string type) => type == "plugin:acme:tile" ? (3, 2) : Catalog.MinSize(type);
            PlaceEdit.Result Go(int w, int h) => PlaceEdit.Apply(cfg, "p", "tile", "0", "0", w.ToString(), h.ToString(), cfg.Version, Live(cfg, "tile"), Min);
            Assert.Equal(400, Go(2, 3).Status);
            Assert.Equal(400, Go(4, 1).Status);
            Assert.Equal(200, Go(3, 2).Status);
            Assert.Equal((0, 0, 3, 2), Place(cfg, "p", "tile"));
            // without the lookup the built-in rule applies, which knows no plugin type
            Assert.Equal(200, PlaceEdit.Apply(cfg, "p", "tile", "0", "0", "1", "1", cfg.Version, Live(cfg, "tile")).Status);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void TabletRowsRaiseTheRowLimit()
    {
        var (cfg, path) = Make(Layout.Replace("\"phoneCardEdit\":true", "\"phoneCardEdit\":true,\"tabletRows\":true"));
        try
        {
            Assert.Equal(200, Apply(cfg, "free", 8, 4, 2, 14).Status); // rows 4 to 17
            Assert.Equal(400, Apply(cfg, "free", 8, 4, 2, 15).Status); // one past the 18
            Assert.Equal((8, 4, 2, 14), Place(cfg, "p", "free"));
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void AllowsAMinimumSizedWidget()
    {
        var (cfg, path) = Make();
        try
        {
            Assert.Equal(200, Apply(cfg, "a", 0, 0, 2, 2).Status);
            Assert.Equal(200, Apply(cfg, "b", 4, 0, 2, 1).Status); // the clock's minimum is 2 x 1
        }
        finally { Cleanup(path); }
    }

    [Theory]
    [InlineData("-1", "0", "3", "3")]
    [InlineData("0", "+1", "3", "3")]
    [InlineData("x", "0", "3", "3")]
    [InlineData("0", "0", "3.5", "3")]
    [InlineData("0", "0", "", "3")]
    [InlineData(null, "0", "3", "3")]
    [InlineData("0", "0", "99999999999999999999", "3")]
    public void RefusesNumbersThatAreNotWhole(string? x, string y, string w, string h)
    {
        var (cfg, path) = Make();
        try
        {
            var r = PlaceEdit.Apply(cfg, "p", "a", x, y, w, h, cfg.Version, Live(cfg, "a"));
            Assert.Equal(400, r.Status);
            Assert.Equal((0, 0, 4, 3), Place(cfg, "p", "a"));
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void RefusesAPlaceOnAnotherWidget()
    {
        var (cfg, path) = Make();
        try
        {
            var r = Apply(cfg, "a", 0, 0, 5, 3); // reaches column 4, where the clock starts
            Assert.Equal(400, r.Status);
            Assert.Contains("overlaps", r.Error);
            Assert.Equal((0, 0, 4, 3), Place(cfg, "p", "a"));
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void TouchingEdgesAreNotAnOverlap()
    {
        var (cfg, path) = Make();
        try { Assert.Equal(200, Apply(cfg, "a", 0, 0, 4, 6).Status); }
        finally { Cleanup(path); }
    }

    [Fact]
    public void AWidgetLeftOffLandscapeDoesNotBlockAPlace()
    {
        var (cfg, path) = Make();
        try { Assert.Equal(200, Apply(cfg, "b", 4, 0, 8, 2).Status); } // over the hidden note at 8,0 4 x 2
        finally { Cleanup(path); }
    }

    [Fact]
    public void RefusesToPlaceAWidgetLeftOffLandscape()
    {
        var (cfg, path) = Make();
        try { Assert.Equal(400, Apply(cfg, "hidden", 8, 0, 2, 2).Status); }
        finally { Cleanup(path); }
    }

    [Fact]
    public void UnknownPageOrWidgetIsNotFound()
    {
        var (cfg, path) = Make();
        try
        {
            Assert.Equal(404, Apply(cfg, "nope", 0, 0, 3, 3).Status);
            Assert.Equal(404, Apply(cfg, "o", 0, 0, 3, 3).Status);                 // a widget of the other page
            Assert.Equal(404, Apply(cfg, "a", 0, 0, 3, 3, page: "missing").Status);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void ARequestWithoutAVersionIsRefused()
    {
        var (cfg, path) = Make();
        try { Assert.Equal(400, PlaceEdit.Apply(cfg, "p", "a", "0", "0", "3", "3", null, Live(cfg, "a")).Status); }
        finally { Cleanup(path); }
    }

    [Fact]
    public void AnOlderVersionIsAConflictAndWritesNothing()
    {
        var (cfg, path) = Make();
        try
        {
            var seen = cfg.Version;
            Assert.Equal(200, Apply(cfg, "free", 8, 4, 3, 2).Status); // another phone's edit moves the version on
            var r = Apply(cfg, "a", 0, 0, 3, 3, seen);
            Assert.Equal(409, r.Status);
            Assert.Equal((0, 0, 4, 3), Place(cfg, "p", "a"));
        }
        finally { Cleanup(path); }
    }

    // The version is only the panel's last applied number: a Note retry can advance it without the layout. The place the
    // drag started from is what proves the phone saw the card as it is.
    [Fact]
    public void AStaleLayoutIsAConflictEvenWithTheCurrentVersion()
    {
        var (cfg, path) = Make();
        try
        {
            var stale = Live(cfg, "a"); // the phone drew the card 4 x 3
            Assert.Equal(200, Apply(cfg, "a", 0, 0, 3, 3).Status); // another editor resized it
            var before = cfg.Version;
            // the phone's version is current, its drawing is not: same corner, a size that still fits
            var r = PlaceEdit.Apply(cfg, "p", "a", "0", "0", "4", "5", cfg.Version, stale);
            Assert.Equal(409, r.Status);
            Assert.Equal((0, 0, 3, 3), Place(cfg, "p", "a"));
            Assert.Equal(before, cfg.Version);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void ARequestWithoutTheStartingPlaceIsRefused()
    {
        var (cfg, path) = Make();
        try
        {
            Assert.Equal(400, PlaceEdit.Apply(cfg, "p", "a", "0", "0", "3", "3", cfg.Version, null).Status);
            Assert.Null(PlaceEdit.ParseBase("0", "0", "4", null));
            Assert.Null(PlaceEdit.ParseBase("0", "-1", "4", "3"));
            Assert.Equal(new PlaceEdit.Base(0, 0, 4, 3), PlaceEdit.ParseBase("0", "0", "4", "3"));
            Assert.Equal((0, 0, 4, 3), Place(cfg, "p", "a"));
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void AnUnchangedPlaceWritesNothing()
    {
        var (cfg, path) = Make();
        try
        {
            var before = cfg.Version;
            Assert.Equal(200, Apply(cfg, "a", 0, 0, 4, 3).Status);
            Assert.Equal(before, cfg.Version);
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void TheUprightPlaceAndOptionsAreKept()
    {
        var (cfg, path) = Make("""
            {"display":{"phoneCardEdit":true},"pages":[{"id":"p","title":"P","upright":true,"widgets":[
              {"id":"a","type":"clock","x":0,"y":0,"w":4,"h":3,"upright":{"x":0,"y":0,"w":6,"h":2},"options":{"date":false}},
              {"id":"b","type":"clock","x":6,"y":0,"w":4,"h":3,"upright":{"x":0,"y":2,"w":6,"h":2}}]}]}
            """);
        try
        {
            Assert.Equal(200, Apply(cfg, "a", 0, 0, 4, 2).Status);
            var w = Widget(cfg, "p", "a");
            Assert.Equal((0, 0, 6, 2), (w.Upright!.X, w.Upright.Y, w.Upright.W, w.Upright.H));
            Assert.False(w.Options!["date"].GetBoolean());
        }
        finally { Cleanup(path); }
    }

    // The saved settings pass through the same normalization as the settings page's save, so a place this accepts
    // is one that normalization leaves as it is.
    [Fact]
    public void AnAcceptedPlaceSurvivesNormalizationAndAReload()
    {
        var (cfg, path) = Make();
        try
        {
            Assert.Equal(200, Apply(cfg, "a", 0, 0, 3, 5).Status);
            var again = new ConfigStore(path);
            Assert.Equal((0, 0, 3, 5), Place(again, "p", "a"));
        }
        finally { Cleanup(path); }
    }

    // Moving a card changes the saved config, so the route is for a paired phone only: over Wi-Fi it needs the phone's
    // key like everything else under /api/widget, and the webhook key, another origin or no key is refused.
    [Fact]
    public void OverWifiOnlyThePairedKeyReachesIt()
    {
        PathString path = "/api/widget/p/a/place";
        Assert.True(Lan.AllowedOverLan(path));
        var lan = new LanConfig { Enabled = true, Port = 8766, Token = "phone-key", WebhookToken = "hook-key" };
        Assert.Equal(Lan.LanAccess.Phone, Lan.AuthorizeRequest(lan, "POST", path, "", "Bearer phone-key", null));
        Assert.Equal(Lan.LanAccess.Denied, Lan.AuthorizeRequest(lan, "POST", path, "", null, null));
        Assert.Equal(Lan.LanAccess.Denied, Lan.AuthorizeRequest(lan, "POST", path, "", "Bearer wrong-key", null));
        Assert.Equal(Lan.LanAccess.Denied, Lan.AuthorizeRequest(lan, "POST", path, "", "Bearer hook-key", null));
        Assert.Equal(Lan.LanAccess.Denied, Lan.AuthorizeRequest(lan, "POST", path, "", "Bearer hook-key", "hook-key"));
        Assert.Equal(Lan.LanAccess.Denied, Lan.AuthorizeRequest(lan, "POST", path, "https://evil.example", "Bearer phone-key", null));
        Assert.Equal(Lan.LanAccess.Denied, Lan.AuthorizeRequest(new LanConfig { Enabled = false, Token = "phone-key" }, "POST", path, "", "Bearer phone-key", null));
        // over USB the phone's tunnel serves the same list, behind its own key (UsbLink.Authorize); Settings stays local
        Assert.True(UsbLink.Allowed("POST", path));
    }

    [Theory]
    [InlineData("/api/widget/p/a/place")]
    [InlineData("/api/widget/page-2/clock-3/PLACE")]
    [InlineData("/api/widget/p/a/place/")]
    [InlineData("/api/widget/p/a/place//")]
    public void ABrowserPanelNeverGetsIt(string path) => Assert.False(BrowserPanel.AllowedForBrowser(new PathString(path)));

    [Theory]
    [InlineData("/api/widget/p/a/note")]
    [InlineData("/api/widget/p/a/checklist")]
    public void TheOtherWidgetWritesStayOnTheBrowsersList(string path) => Assert.True(BrowserPanel.AllowedForBrowser(new PathString(path)));

    [Fact]
    public void OverlapsHelperCountsSharedCellsOnly()
    {
        Assert.True(PlaceEdit.Overlaps(0, 0, 2, 2, 1, 1, 2, 2));
        Assert.False(PlaceEdit.Overlaps(0, 0, 2, 2, 2, 0, 2, 2));
        Assert.False(PlaceEdit.Overlaps(0, 0, 2, 2, 0, 2, 2, 2));
    }
}
