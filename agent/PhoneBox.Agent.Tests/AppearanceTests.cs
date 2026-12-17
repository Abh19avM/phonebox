using System.Text.Json;
using PhoneBox.Agent;
using Xunit;

public sealed class AppearanceTests
{
    private static void WithConfig(string json, Action<ConfigStore> check)
    {
        var path = Path.Combine(Path.GetTempPath(), "phonebox-appearance-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, json);
        try { check(new ConfigStore(path)); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ExistingLayoutsDoNotAcquireAppearanceOverrides() => WithConfig("{}", store =>
    {
        var config = store.Get();
        Assert.Null(config.Display.Appearance);
        Assert.All(config.Pages, p => { Assert.Null(p.Appearance); Assert.All(p.Widgets!, w => Assert.Null(w.Appearance)); });
    });

    [Fact]
    public void ImportedAppearanceValuesAreBoundedAndOnlyKnownStylesAreAccepted() => WithConfig("""
        {"display":{"appearance":{"style":"url(private)","font":"url(evil)","fontScale":999,"radius":999,"gap":-5,"padding":99,"pagePadding":99}},
         "pages":[{"id":"p","title":"P","appearance":{"style":"flat","font":"serif","fontScale":10,"border":false},"widgets":[
          {"type":"note","w":6,"h":6,"appearance":{"font":"mono","fontScale":135,"radius":-5,"gap":99,"pagePadding":99,"shadow":false}}]}]}
        """, store =>
    {
        var config = store.Get();
        var global = config.Display.Appearance!;
        Assert.Null(global.Style); Assert.Null(global.Font); Assert.Equal(200, global.FontScale);
        Assert.Equal(32, global.Radius); Assert.Equal(0, global.Gap);
        Assert.Equal(24, global.Padding); Assert.Equal(32, global.PagePadding);
        var page = config.Pages.Single(); Assert.Equal("flat", page.Appearance!.Style); Assert.Equal("serif", page.Appearance.Font); Assert.Equal(50, page.Appearance.FontScale); Assert.False(page.Appearance.Border);
        var widget = page.Widgets!.Single(); Assert.Equal("mono", widget.Appearance!.Font); Assert.Equal(135, widget.Appearance.FontScale); Assert.Equal(0, widget.Appearance.Radius);
        Assert.Null(widget.Appearance.Gap); Assert.Null(widget.Appearance.PagePadding); Assert.False(widget.Appearance.Shadow);
        var publicJson = JsonSerializer.SerializeToElement(config.ToPublic(), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal("flat", publicJson.GetProperty("pages")[0].GetProperty("appearance").GetProperty("style").GetString());
        Assert.Equal("mono", publicJson.GetProperty("pages")[0].GetProperty("widgets")[0].GetProperty("appearance").GetProperty("font").GetString());
        Assert.Equal(135, publicJson.GetProperty("pages")[0].GetProperty("widgets")[0].GetProperty("appearance").GetProperty("fontScale").GetInt32());
        Assert.Equal(0, publicJson.GetProperty("pages")[0].GetProperty("widgets")[0].GetProperty("appearance").GetProperty("radius").GetInt32());
    });

    [Fact]
    public void DuplicatedWidgetsHaveIndependentAppearance()
    {
        var original = new WidgetConfig { Type = "note", Appearance = new() { Style = "flat", Font = "mono", FontScale = 125, Radius = 24 } };
        var clone = original.Clone();
        clone.Appearance!.Radius = 0;
        clone.Appearance.Font = "serif";
        clone.Appearance.FontScale = 90;
        Assert.Equal(24, original.Appearance.Radius);
        Assert.Equal("mono", original.Appearance.Font);
        Assert.Equal(125, original.Appearance.FontScale);
    }

    [Fact]
    public void InvalidAppearanceTypesDoNotOverwriteSettings() => WithConfig("{}", store =>
    {
        Assert.StartsWith("Invalid JSON:", store.Save("""{"display":{"appearance":{"radius":"invalid"}}}"""));
        Assert.StartsWith("Invalid JSON:", store.Save("""{"display":{"appearance":{"fontScale":"huge"}}}"""));
        Assert.Equal("{}", File.ReadAllText(store.Path));
    });

    // A page may choose its own album art tint (#1802); the global level is display.artTint alone, and a widget has no
    // background of its own: both drop it.
    [Fact]
    public void ArtTintIsAPageOnlyAppearanceSetting() => WithConfig("""
        {"display":{"artTint":"vivid","appearance":{"artTint":"immersive"}},
         "pages":[{"id":"music","title":"Music","appearance":{"artTint":" Immersive "},"widgets":[
            {"type":"media","w":8,"h":6,"appearance":{"artTint":"vivid"}}]},
          {"id":"other","title":"Other","appearance":{"artTint":"bogus"},"widgets":[{"type":"clock","w":4,"h":2}]}]}
        """, store =>
    {
        var config = store.Get();
        Assert.Equal("vivid", config.Display.ArtTint);
        Assert.Null(config.Display.Appearance?.ArtTint);
        var music = config.Pages.Single(p => p.Id == "music");
        Assert.Equal("immersive", music.Appearance!.ArtTint);
        Assert.Null(music.Widgets!.Single().Appearance?.ArtTint);
        Assert.Null(config.Pages.Single(p => p.Id == "other").Appearance?.ArtTint);
        var publicJson = JsonSerializer.SerializeToElement(config.ToPublic(), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal("vivid", publicJson.GetProperty("display").GetProperty("artTint").GetString());
        Assert.Equal("immersive", publicJson.GetProperty("pages")[0].GetProperty("appearance").GetProperty("artTint").GetString());
    });
}
