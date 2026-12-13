using System.Text;
using System.Text.Json.Nodes;
using PhoneBox.Agent;
using Xunit;
using static PluginTestKit;

public class PluginManifestTests
{
    private static string Refused(JsonObject m) => Assert.Throws<PluginException>(() => PluginManifestParser.Parse(Bytes(m.ToJsonString()))).Problem.Code;
    private static string Refused(string json) => Assert.Throws<PluginException>(() => PluginManifestParser.Parse(Bytes(json))).Problem.Code;
    private static JsonObject Widget(JsonObject m) => m["widgets"]![0]!.AsObject();
    private static JsonArray Options(JsonObject m) => Widget(m)["options"]!.AsArray();

    [Fact]
    public void ReadsAValidManifest()
    {
        var m = PluginManifestParser.Parse(Bytes(Manifest().ToJsonString()));
        Assert.Equal("weather-station", m.Id);
        Assert.Equal(["weather-station.*"], m.ReadsPush);
        Assert.Equal(["pc"], m.ReadsState);
        Assert.Equal(5, m.Widgets[0].Options.Count);
    }

    [Theory]
    [InlineData("permissions")] [InlineData("exec")] [InlineData("http")] [InlineData("network")]
    [InlineData("scripts")] [InlineData("sources")] [InlineData("backend")] [InlineData("bridge")]
    public void RefusesLaterStageFieldsByName(string field)
    {
        var m = Manifest();
        m[field] = new JsonArray("x");
        var ex = Assert.Throws<PluginException>(() => PluginManifestParser.Parse(Bytes(m.ToJsonString())));
        Assert.Equal("manifest.laterStage", ex.Problem.Code);
        Assert.Equal(field, ex.Problem.Detail);
    }

    [Fact]
    public void RefusesLaterStageFieldsInReadsAndWidgets()
    {
        var m = Manifest();
        m["reads"]!["http"] = new JsonArray("example.com");
        Assert.Equal("manifest.laterStage", Refused(m));
        m = Manifest();
        Widget(m)["exec"] = "cmd";
        Assert.Equal("manifest.laterStage", Refused(m));
    }

    [Fact]
    public void RefusesUnknownFieldsAtEveryLevel()
    {
        var m = Manifest(); m["colour"] = "red";
        Assert.Equal("manifest.unknownField", Refused(m));
        m = Manifest(); Widget(m)["extra"] = 1;
        Assert.Equal("manifest.unknownField", Refused(m));
        m = Manifest(); Options(m)[0]!["placeholder"] = "x";
        Assert.Equal("manifest.unknownField", Refused(m));
        m = Manifest(); Options(m)[0]!["phoneWritable"] = true; // deferred to a later stage (D3)
        Assert.Equal("manifest.unknownField", Refused(m));
        m = Manifest(); Options(m)[0]!["min"] = 1; // min belongs to number options only
        Assert.Equal("manifest.unknownField", Refused(m));
    }

    [Theory]
    [InlineData("2", "manifest.apiTooNew")]
    [InlineData("0", "manifest.badField")]
    [InlineData("\"1\"", "manifest.badField")]
    [InlineData("1.5", "manifest.badField")]
    public void ChecksTheApiVersion(string api, string code)
    {
        var m = Manifest();
        m["api"] = JsonNode.Parse(api);
        Assert.Equal(code, Refused(m));
    }

    [Fact]
    public void RequiresTheApiVersion()
    {
        var m = Manifest();
        m.Remove("api");
        Assert.Equal("manifest.badField", Refused(m));
    }

    [Theory]
    [InlineData("A-b")] [InlineData("x")] [InlineData("-ab")] [InlineData("con")] [InlineData("nul")] [InlineData("com1")]
    [InlineData("lpt9")] [InlineData("ab_c")] [InlineData("ab.c")] [InlineData("abcdefghijabcdefghijabcdefghijabcdefghijx")]
    public void RefusesBadIds(string id)
    {
        Assert.False(PluginIds.ValidId(id));
        var m = Manifest(); m["id"] = id;
        Assert.Equal("manifest.badField", Refused(m));
    }

    [Theory]
    [InlineData("name", "")] [InlineData("name", "   ")] [InlineData("description", null)] [InlineData("author", null)]
    [InlineData("version", "1.2")] [InlineData("version", "01.2.3")] [InlineData("version", "v1.2.3")]
    [InlineData("license", "MIT; rm -rf")] [InlineData("homepage", "http://example.com")] [InlineData("homepage", "javascript:alert(1)")]
    [InlineData("minPhoneBox", "latest")] [InlineData("icon", null)]
    public void ChecksTopLevelStrings(string field, string? value)
    {
        var m = Manifest();
        if (value is null) m.Remove(field); else m[field] = value;
        Assert.StartsWith("manifest.", Refused(m));
    }

    [Fact]
    public void RefusesOverlongAndControlCharacterStrings()
    {
        var m = Manifest(); m["name"] = new string('a', 41);
        Assert.Equal("manifest.badField", Refused(m));
        m = Manifest(); m["author"] = "Jane\u0007";
        Assert.Equal("manifest.badField", Refused(m));
    }

    [Fact]
    public void RefusesDuplicateProperties() =>
        Assert.Equal("json.duplicateField", Refused(Manifest().ToJsonString().Replace("\"api\": 1", "\"api\": 1, \"api\": 1").Replace("\"api\":1", "\"api\":1,\"api\":1")));

    [Fact]
    public void RefusesCommentsAndTrailingCommas()
    {
        Assert.Equal("json.invalid", Refused("{ // hi\n \"api\": 1 }"));
        Assert.Equal("json.invalid", Refused("{ \"api\": 1, }"));
    }

    [Fact]
    public void RefusesInvalidUtf8() =>
        Assert.Equal("json.notUtf8", Assert.Throws<PluginException>(() => PluginManifestParser.Parse([(byte)'{', 0xC3, 0x28, (byte)'}'])).Problem.Code);

    [Fact]
    public void RefusesAManifestOverTheSizeCap()
    {
        var m = Manifest();
        m["description"] = new string('a', 200);
        var json = m.ToJsonString();
        var padded = json[..^1] + new string(' ', PluginManifestParser.MaxBytes) + "}";
        Assert.Equal("json.tooLarge", Refused(padded));
    }

    [Fact]
    public void RefusesDeepJson() =>
        Assert.Equal("json.invalid", Refused(new string('[', 40) + new string(']', 40)));

    [Fact]
    public void RefusesANonObjectRoot() => Assert.Equal("manifest.notObject", Refused("[]"));

    [Theory]
    [InlineData("secret")] [InlineData("password")] [InlineData("shortcut")] [InlineData("shortcuts")] [InlineData("control-target")]
    [InlineData("device-list")] [InlineData("camera")] [InlineData("ha-items")] [InlineData("ha-dashboard")] [InlineData("steam-games")]
    [InlineData("plex-playlists")] [InlineData("pages")] [InlineData("stack-widgets")] [InlineData("")]
    public void RefusesOptionTypesPluginsCannotUse(string type)
    {
        var m = Manifest();
        Options(m)[0]!["type"] = type;
        Assert.Equal("manifest.optionType", Refused(m));
    }

    [Theory]
    [InlineData(1, "\"other\"")]           // select: not one of the choices
    [InlineData(3, "1000")]                // number: above max
    [InlineData(3, "\"10\"")]              // number: a string
    [InlineData(2, "\"true\"")]            // bool: a string
    [InlineData(4, "\"teal\"")]            // color: not #rgb / #rrggbb
    [InlineData(4, "\"#12345\"")]
    public void RefusesDefaultsThatDoNotFitTheirOption(int index, string value)
    {
        var m = Manifest();
        Options(m)[index]!["default"] = JsonNode.Parse(value);
        Assert.Equal("manifest.badDefault", Refused(m));
    }

    [Fact]
    public void RefusesMultiDefaultsWithDuplicatesOrUnknownValues()
    {
        var m = Manifest();
        Options(m).Add(JsonNode.Parse("""{ "key": "m", "label": "M", "type": "multi", "default": ["a", "a"], "choices": [["a", "A"], ["b", "B"]] }"""));
        Assert.Equal("manifest.badDefault", Refused(m));
        m = Manifest();
        Options(m).Add(JsonNode.Parse("""{ "key": "m", "label": "M", "type": "multi", "default": ["c"], "choices": [["a", "A"]] }"""));
        Assert.Equal("manifest.badDefault", Refused(m));
    }

    [Fact]
    public void RequiresADefault()
    {
        var m = Manifest();
        Options(m)[0]!.AsObject().Remove("default");
        Assert.Equal("manifest.badOption", Refused(m));
    }

    [Fact]
    public void RefusesBadChoices()
    {
        var m = Manifest(); Options(m)[1]!["choices"] = JsonNode.Parse("""[["metric", "A"], ["metric", "B"]]""");
        Assert.Equal("manifest.badOption", Refused(m));
        m = Manifest(); Options(m)[1]!["choices"] = JsonNode.Parse("[]");
        Assert.Equal("manifest.badOption", Refused(m));
        m = Manifest(); Options(m)[1]!["choices"] = JsonNode.Parse("""[["metric"]]""");
        Assert.Equal("manifest.badOption", Refused(m));
    }

    [Fact]
    public void ShowWhenMustNameAnotherOptionOfTheWidget()
    {
        var m = Manifest(); Options(m)[3]!["showWhen"] = JsonNode.Parse("""{ "key": "nothere", "is": true }""");
        Assert.Equal("manifest.badOption", Refused(m));
        m = Manifest(); Options(m)[3]!["showWhen"] = JsonNode.Parse("""{ "key": "gust", "is": true }""");
        Assert.Equal("manifest.badOption", Refused(m));
        m = Manifest(); Options(m)[3]!["showWhen"] = JsonNode.Parse("""{ "key": "showWind", "when": true }""");
        Assert.Equal("manifest.unknownField", Refused(m));
    }

    [Fact]
    public void RefusesDuplicateOptionKeysAndBadKeys()
    {
        var m = Manifest(); Options(m)[1]!["key"] = "station";
        Assert.Equal("manifest.duplicateOption", Refused(m));
        m = Manifest(); Options(m)[1]!["key"] = "1bad";
        Assert.Equal("manifest.badOption", Refused(m));
    }

    [Theory]
    [InlineData("""{ "state": ["host"] }""", "manifest.badStateField")]
    [InlineData("""{ "state": ["events"] }""", "manifest.badStateField")]
    [InlineData("""{ "state": ["weather"] }""", "manifest.badStateField")]
    [InlineData("""{ "push": ["ab*"] }""", "manifest.badPushKey")]
    [InlineData("""{ "push": ["a/b"] }""", "manifest.badPushKey")]
    [InlineData("""{ "push": ["*"] }""", "manifest.badPushKey")]
    [InlineData("""{ "push": ["x", "x"] }""", "manifest.badField")]
    [InlineData("""{ "quotas": [] }""", "manifest.unknownField")]
    [InlineData("""[]""", "manifest.badField")]
    public void ChecksTheReads(string reads, string code)
    {
        var m = Manifest();
        m["reads"] = JsonNode.Parse(reads);
        Assert.Equal(code, Refused(m));
    }

    [Fact]
    public void MediaIsADeclaredPersonalField()
    {
        var m = Manifest();
        m["reads"]!["state"] = new JsonArray("pc", "media");
        Assert.Equal(["pc", "media"], PluginManifestParser.Parse(Bytes(m.ToJsonString())).ReadsState);
        Assert.Contains("media", PluginIds.PersonalStateFields);
    }

    [Fact]
    public void RefusesTooManyPushPatterns()
    {
        var m = Manifest();
        m["reads"]!["push"] = new JsonArray(Enumerable.Range(0, 33).Select(i => (JsonNode)("key" + i)).ToArray());
        Assert.Equal("manifest.badField", Refused(m));
    }

    [Fact]
    public void ChecksTheLocales()
    {
        var m = Manifest(); m["locales"] = new JsonArray("en", "xx");
        Assert.Equal("manifest.badLocale", Refused(m));
        m = Manifest(); m["locales"] = new JsonArray("tr");
        Assert.Equal("manifest.englishMissing", Refused(m));
        Assert.Equal(25, PluginIds.Languages.Count);
    }

    [Fact]
    public void ChecksTheWidgetCountAndIds()
    {
        var m = Manifest(); m["widgets"] = new JsonArray();
        Assert.Equal("manifest.widgetCount", Refused(m));
        m = Manifest();
        var widgets = m["widgets"]!.AsArray();
        for (var i = 0; i < 8; i++) { var w = Widget(Manifest()).DeepClone(); w["id"] = "w" + i; widgets.Add(w); }
        Assert.Equal("manifest.widgetCount", Refused(m));
        m = Manifest(); m["widgets"]!.AsArray().Add(Widget(Manifest()).DeepClone());
        Assert.Equal("manifest.duplicateWidget", Refused(m));
        m = Manifest(); Widget(m)["id"] = "Bad id";
        Assert.Equal("manifest.badField", Refused(m));
    }

    [Theory]
    [InlineData("w", 13)] [InlineData("h", 19)] [InlineData("w", 0)] [InlineData("minW", 4)] [InlineData("minH", 3)]
    public void ChecksTheWidgetSize(string field, int value)
    {
        var m = Manifest();
        Widget(m)[field] = value;
        Assert.Equal("manifest.badField", Refused(m));
    }

    [Fact]
    public void ParsesAndChecksWidgetTypes()
    {
        Assert.True(PluginIds.TryParseWidgetType("plugin:weather-station:outdoor", out var p, out var w));
        Assert.Equal(("weather-station", "outdoor"), (p, w));
        Assert.False(PluginIds.IsWidgetType("plugin:Weather:outdoor"));
        Assert.False(PluginIds.IsWidgetType("plugin:weather-station"));
        Assert.False(PluginIds.IsWidgetType("plugin:con:outdoor"));
        Assert.False(PluginIds.IsWidgetType("plugin:ab:c:d"));
        Assert.True(Catalog.IsWidget("plugin:weather-station:outdoor"));
        Assert.False(Catalog.IsWidget("plugin:../x:y"));
        Assert.True(Catalog.IsWidget("clock"));
    }

    [Fact]
    public void AnEmptyOrMissingReadsListGrantsNothing()
    {
        var m = Manifest(); m.Remove("reads");
        var parsed = PluginManifestParser.Parse(Bytes(m.ToJsonString()));
        Assert.Empty(parsed.ReadsState);
        Assert.Empty(parsed.ReadsPush);
        m = Manifest(); m["reads"] = new JsonObject { ["state"] = new JsonArray() };
        Assert.Empty(PluginManifestParser.Parse(Bytes(m.ToJsonString())).ReadsState);
    }

    [Theory]
    [InlineData("{\"api\": 1, \"\\uD800\": 1}")]
    [InlineData("{\"api\": 1, \"id\": \"\\uDC00ab\"}")]
    public void RefusesLoneSurrogateEscapes(string json) => Assert.Equal("json.invalid", Refused(json));

    [Fact]
    public void ComparesPrereleasesBySemVerPrecedence()
    {
        Assert.True(PluginIds.CompareSemVer("1.0.0-beta.2", "1.0.0-beta.10") < 0);
        Assert.True(PluginIds.CompareSemVer("1.0.0-alpha", "1.0.0-alpha.1") < 0);
        Assert.True(PluginIds.CompareSemVer("1.0.0-1", "1.0.0-alpha") < 0);
        Assert.True(PluginIds.CompareSemVer("1.0.0-beta.11", "1.0.0-rc.1") < 0);
        Assert.True(PluginIds.CompareSemVer("1.0.0-rc.1", "1.0.0") < 0);
        Assert.Equal(0, PluginIds.CompareSemVer("1.0.0-beta.2", "1.0.0-beta.2"));
    }

    [Fact]
    public void ComparesVersions()
    {
        Assert.True(PluginIds.CompareSemVer("0.12.0", "0.11.9") > 0);
        Assert.True(PluginIds.CompareSemVer("1.0.0-beta", "1.0.0") < 0);
        Assert.Equal(0, PluginIds.CompareSemVer("2.3.4", "2.3.4"));
        Assert.True(PluginIds.CompareSemVer("10.0.0", "9.9.9") > 0);
    }

    [Fact]
    public void AcceptsABomAndSpdxExpressions()
    {
        var m = Manifest(); m["license"] = "MIT OR Apache-2.0";
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes(m.ToJsonString())).ToArray();
        Assert.Equal("MIT OR Apache-2.0", PluginManifestParser.Parse(bytes).License);
    }
}
