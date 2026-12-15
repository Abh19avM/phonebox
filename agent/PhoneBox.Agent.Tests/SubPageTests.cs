using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

/// <summary>Sub pages: pages that only open from a key (the app's key shows the app's controls).</summary>
public sealed class SubPageTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonebox-sub-page-").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private AgentConfig Load(string json)
    {
        var path = Path.Combine(_dir, $"config-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, json);
        return new ConfigStore(path).Get();
    }

    private static JsonElement Public(AgentConfig c, string? device = null) =>
        JsonDocument.Parse(JsonSerializer.Serialize(c.ToPublic(device), ConfigStore.WriteOpts)).RootElement;

    private static string? KeyPage(AgentConfig c, string? device = null) =>
        Public(c, device).GetProperty("shortcuts")[0].TryGetProperty("subPage", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private const string Pages = """
        "pages":[{"id":"home","title":"Home","widgets":[]},{"id":"work","title":"Work","widgets":[]},
                 {"id":"chat","title":"Chat controls","subPage":true,"widgets":[]}]
        """;

    [Fact]
    public void AKeyKeepsItsSubPageAndGivesUpItsLongPress()
    {
        var c = Load("{" + Pages + """
            ,"shortcuts":[{"id":"chat","label":"Chat","cmd":"chat.exe","longPress":"lock","subPage":" chat ","subPageHold":true},
                          {"id":"lock","label":"Lock","cmd":"builtin:lock","longPress":"chat"}]}
            """);
        var key = c.Shortcuts[0];
        Assert.Equal("chat", key.SubPage);
        Assert.True(key.SubPageHold);
        Assert.Null(key.LongPress);
        Assert.Equal("chat", c.Shortcuts[1].LongPress); // a key without a sub page keeps its long press
        Assert.Equal("chat", KeyPage(c));
    }

    [Fact]
    public void AKeyWhosePageIsGoneOrHiddenIsAnOrdinaryKey()
    {
        var gone = Load("{" + Pages + ""","shortcuts":[{"id":"a","label":"A","cmd":"a.exe","subPage":"nope","subPageHold":true}]}""");
        Assert.Null(gone.Shortcuts[0].SubPage);
        Assert.False(gone.Shortcuts[0].SubPageHold);

        var hidden = Load("""
            {"pages":[{"id":"home","title":"Home","widgets":[]},{"id":"chat","title":"Chat","subPage":true,"enabled":false,"widgets":[]}],
             "shortcuts":[{"id":"a","label":"A","cmd":"a.exe","subPage":"chat"}]}
            """);
        Assert.Equal("chat", hidden.Shortcuts[0].SubPage); // kept, so showing the page again brings it back
        Assert.Null(KeyPage(hidden));
    }

    [Fact]
    public void OneShownPageStaysAnOrdinaryPage()
    {
        var c = Load("""
            {"pages":[{"id":"off","title":"Off","enabled":false,"widgets":[]},{"id":"a","title":"A","subPage":true,"widgets":[]},
                      {"id":"b","title":"B","subPage":true,"widgets":[]}]}
            """);
        Assert.Null(c.Pages[1].SubPage);
        Assert.True(c.Pages[2].SubPage);
    }

    [Fact]
    public void APhoneWithItsOwnPagesStillGetsTheSubPages()
    {
        var c = Load("{" + Pages + """
            ,"shortcuts":[{"id":"a","label":"A","cmd":"a.exe","subPage":"chat"}],
             "phones":[{"id":"desk","pages":["work"],"homePage":"chat"},{"id":"only-sub","pages":["chat"]}]}
            """);
        Assert.Equal(["work", "chat"], c.PagesFor("desk").Select(p => p.Id));
        Assert.Equal("chat", KeyPage(c, "desk"));
        Assert.Null(c.HomePageFor("desk")); // a sub page is never the home page
        Assert.Equal(3, c.PagesFor("only-sub").Count());
    }

    [Fact]
    public void APhoneWhoseOnlyOrdinaryPageIsHiddenGetsAllPages()
    {
        var c = Load("""
            {"pages":[{"id":"home","title":"Home","widgets":[]},{"id":"off","title":"Off","enabled":false,"widgets":[]},
                      {"id":"chat","title":"Chat","subPage":true,"widgets":[]}],
             "phones":[{"id":"desk","pages":["off"]}]}
            """);
        Assert.Equal(["home", "off", "chat"], c.PagesFor("desk").Select(p => p.Id));
    }

    [Fact]
    public void AnOnOffKeyWithoutACommandSwitchesBackOff()
    {
        var cfg = new AgentConfig { Shortcuts = [new Shortcut { Id = $"toggle-{Guid.NewGuid():N}", Label = "Chat", SubPage = "chat", Toggle = true, OffArgs = "off" }] };
        for (var tap = 1; tap <= 3; tap++) Assert.Null(Shortcuts.Run(cfg, cfg.Shortcuts[0].Id, NullLogger.Instance));
    }

    [Fact]
    public void AKeyWithoutACommandOnlyOpensItsPage()
    {
        var folder = new Shortcut { Id = "folder", Label = "Folder", SubPage = "chat" };
        Assert.Null(Shortcuts.Run(new AgentConfig { Shortcuts = [folder] }, "folder", NullLogger.Instance));
    }

    [Theory]
    [InlineData("\"\"", "chat", true)]
    [InlineData("null", "chat", true)]
    [InlineData("\"\"", "gone", false)] // no page either: the key would do nothing
    public void OnlyAKeyWithAPageIsSavedWithoutACommand(string cmd, string page, bool saved)
    {
        var store = new ConfigStore(Path.Combine(_dir, "save.json"));
        var error = store.Save("{" + Pages + $$""","shortcuts":[{"id":"a","label":"A","cmd":{{cmd}},"subPage":"{{page}}"}]}""");
        Assert.Equal(saved, error is null);
        if (saved) Assert.Equal("chat", KeyPage(store.Get()));
    }
}
