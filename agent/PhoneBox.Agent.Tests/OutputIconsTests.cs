using System.Text.Json;
using PhoneBox.Agent;
using Xunit;

public sealed class OutputIconsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "phonebox-outputs-" + Guid.NewGuid().ToString("N"));
    private readonly OutputIcons _icons;
    private static readonly byte[] Svg = "<svg xmlns='http://www.w3.org/2000/svg'></svg>"u8.ToArray();

    public OutputIconsTests() => _icons = new OutputIcons(_dir);

    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true); }

    [Fact]
    public async Task AppliesShortcutFileAndSizeChecks()
    {
        Assert.NotNull(_icons.Save("text/html", Svg, out _));
        Assert.NotNull(_icons.Save("image/png", Svg, out _));
        var bytes = await ShortcutIconUploads.ReadBounded(new MemoryStream(new byte[ShortcutIconUploads.MaxBytes + 1]));
        Assert.NotNull(_icons.Save("image/png", bytes, out _));
        Assert.False(Directory.Exists(_dir));
    }

    [Fact]
    public void WidgetSettingsRoundTripWithEndpointIdsAndWithoutFileData()
    {
        Assert.Null(_icons.Save("image/svg+xml", Svg, out var id));
        var path = Path.Combine(_dir, "config.json");
        var store = new ConfigStore(path);
        var widget = new WidgetConfig { Type = "audio-outputs", W = 4, H = 2 };
        var icons = new Dictionary<string, string> { ["{0.0.0.00000000}.{ABC}"] = id, ["headset"] = "🎧" };
        widget.Set("outputIcons", icons);
        var config = new AgentConfig { Pages = [new() { Widgets = [widget] }] };
        Assert.Null(store.Save(JsonSerializer.Serialize(config, ConfigStore.WriteOpts)));
        var saved = new ConfigStore(path).Get();
        var panel = JsonSerializer.SerializeToElement(saved.ToPublic(), ConfigStore.WriteOpts);
        var options = panel.GetProperty("pages")[0].GetProperty("widgets")[0].GetProperty("options");
        Assert.Equal(icons, options.GetProperty("outputIcons").Deserialize<Dictionary<string, string>>());
        Assert.False(options.TryGetProperty("devices", out _));
        Assert.Equal(Svg, _icons.Read(id, saved)?.Bytes);
    }

    [Fact]
    public void OnlySavedOutputPicturesAreServedAndDisabledStackCardsKeepTheirPictures()
    {
        Assert.Null(_icons.Save("image/svg+xml", Svg, out var id));
        Assert.Null(_icons.Save("image/svg+xml", Svg, out var same));
        Assert.Equal(id, same);
        var widget = new WidgetConfig { Type = "audio-outputs" };
        var config = new AgentConfig { Pages = [new() { Widgets = [widget] }] };
        Assert.Null(_icons.Read(id, config));

        var outputIcons = new { speakers = id, headphones = "🎧", invalid = new { }, path = "../secret" };
        widget.Set("outputIcons", outputIcons);
        Assert.Equal(Svg, _icons.Read(id, config)?.Bytes);
        Assert.Null(_icons.Read("../secret", config));

        widget.Type = "stack";
        widget.Set("widgets", new[] { new { type = "audio-outputs", enabled = false, options = new { outputIcons } } });
        _icons.Cleanup(config);
        Assert.Equal(Svg, _icons.Read(id, config)?.Bytes);

        widget.Type = "audio-inputs";
        _icons.Cleanup(config);
        Assert.Null(_icons.Read(id, config));
        Assert.Empty(Directory.GetFiles(_dir));
    }
}
