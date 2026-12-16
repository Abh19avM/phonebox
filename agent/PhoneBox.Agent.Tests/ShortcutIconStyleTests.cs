using PhoneBox.Agent;
using Xunit;

/// <summary>A shortcut's icon style is "tile" or nothing; anything else in config.json falls back to the plain icon.</summary>
public sealed class ShortcutIconStyleTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonebox-icon-style-").FullName;
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private Shortcut Load(string? json)
    {
        var path = Path.Combine(_dir, "config.json");
        var field = json is null ? "" : $", \"iconStyle\": {json}";
        File.WriteAllText(path, $$"""{ "shortcuts": [ { "id": "k", "label": "K", "cmd": "builtin:lock"{{field}} } ] }""");
        return Assert.Single(new ConfigStore(path).Get().Shortcuts);
    }

    [Theory]
    [InlineData("\"tile\"")]
    [InlineData("\" Tile \"")] // trimmed and case-insensitive
    public void TheTileStyleIsKept(string json) => Assert.Equal("tile", Load(json).IconStyle);

    [Theory]
    [InlineData(null)]
    [InlineData("\"\"")]
    [InlineData("\"fancy\"")]
    [InlineData("42")]
    [InlineData("{ \"x\": 1 }")]
    public void NoStyleOrAnUnknownOneMeansPlain(string? json) => Assert.Null(Load(json).IconStyle);
}
