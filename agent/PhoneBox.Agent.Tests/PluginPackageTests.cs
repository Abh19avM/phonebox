using System.Text;
using System.Text.Json;
using PhoneBox.Agent;
using Xunit;
using static PluginTestKit;

public class PluginPackageTests
{
    private static string LoadRefused(SortedDictionary<string, byte[]> files) =>
        Assert.Throws<PluginException>(() => PluginPackage.Load(files)).Problem.Code;

    private static string ZipRefused(byte[] zip) =>
        Assert.Throws<PluginException>(() => PluginPackage.FromZip(zip)).Problem.Code;

    [Fact]
    public void LoadsAValidPluginAndInlinesItsFiles()
    {
        var p = PluginPackage.Load(Files());
        var doc = p.Documents["outdoor"];
        Assert.StartsWith("<style>", doc);
        Assert.Contains("body { color: #fff; }", doc);
        Assert.Contains("<script>\nphonebox.on(", doc);
        Assert.Contains("src=\"data:image/svg+xml;base64,", doc);
        Assert.DoesNotContain("pbasset:", doc);
        Assert.Equal(64, p.Hash.Length);
        Assert.Equal(p.Hash[..16], p.Rev);
        Assert.Equal("Hava istasyonu", p.Strings["tr"]["name"]);
    }

    [Fact]
    public void ReadsAZipWithOneTopFolder()
    {
        var files = PluginPackage.FromZip(Zip(Files(), "weather-station/"));
        Assert.Contains("plugin.json", files.Keys);
        Assert.Equal(PluginPackage.Hash(Files()), PluginPackage.Hash(files));
    }

    [Theory]
    [InlineData("../plugin.json")] [InlineData("a/../../x.js")] [InlineData("/etc/x.js")] [InlineData("a\\b.js")]
    [InlineData("C:x.js")] [InlineData("a//b.js")] [InlineData("./a.js")] [InlineData("a\u0001.js")]
    public void RefusesZipEntriesThatLeaveThePlugin(string name)
    {
        var entries = Files().Select(f => (f.Key, f.Value)).Append((name, Bytes("x"))).ToList();
        Assert.Equal("package.badName", ZipRefused(Zip(entries)));
    }

    [Theory]
    [InlineData("../x.js")] [InlineData("./x.js")] [InlineData("a./x.js")]
    public void NeverStripsATopFolderThatIsNotAName(string name)
    {
        // a single entry would otherwise lose its "../" as the common top folder
        Assert.Equal("package.badName", ZipRefused(Zip([(name, Bytes("x"))])));
        Assert.Equal("package.badName", Assert.Throws<PluginException>(() =>
            PluginPackage.FromUploads([(name, new MemoryStream(Bytes("x")))])).Problem.Code);
    }

    [Fact]
    public void RefusesSymlinkEntries()
    {
        var zip = Zip([("plugin.json", Bytes("{}")), ("link.js", Bytes("/etc/passwd"))],
            e => { if (e.FullName == "link.js") e.ExternalAttributes = unchecked((int)(0xA1FFu << 16)); });
        Assert.Equal("package.link", ZipRefused(zip));
    }

    [Fact]
    public void CountsTheUncompressedTotalAcrossEntries()
    {
        // each entry is under the per-file cap, together they pass the 2 MB total: caught while reading, not by a sum of
        // declared sizes
        var big = new byte[500 * 1024];
        var entries = Enumerable.Range(0, 5).Select(i => ($"part{i}.js", big)).ToList();
        Assert.Equal("package.tooLarge", ZipRefused(Zip(entries)));
    }

    [Fact]
    public void RefusesAFileOverThePerFileCap() =>
        Assert.Equal("package.fileTooLarge", ZipRefused(Zip([("big.js", new byte[PluginPackage.MaxFileBytes + 1])])));

    [Fact]
    public void RefusesTwoFiveMegabyteEntries() =>
        Assert.Equal("package.fileTooLarge", ZipRefused(Zip([("a.js", new byte[5 * 1024 * 1024]), ("b.js", new byte[5 * 1024 * 1024])])));

    [Fact]
    public void RefusesAZipOverTheUploadCap() =>
        Assert.Equal("package.zipTooLarge", ZipRefused(new byte[PluginPackage.MaxZipBytes + 1]));

    [Fact]
    public void RefusesSomethingThatIsNotAZip() => Assert.Equal("package.badZip", ZipRefused(Bytes("not a zip at all")));

    [Fact]
    public void RefusesTooManyEntries() =>
        Assert.Equal("package.tooManyFiles", ZipRefused(Zip(Enumerable.Range(0, PluginPackage.MaxZipEntries + 1).Select(i => ($"f{i}.js", Bytes("x"))))));

    [Fact]
    public void RefusesMoreThanTheFileLimit() =>
        Assert.Equal("package.tooManyFiles", ZipRefused(Zip(Enumerable.Range(0, PluginPackage.MaxFiles + 1).Select(i => ($"f{i}.js", Bytes("x"))))));

    [Theory]
    [InlineData("con.js")] [InlineData("NUL")] [InlineData("lpt1.css")] [InlineData("a./b.js")] [InlineData(".hidden.js")]
    [InlineData("run.exe")] [InlineData("lib.dll")] [InlineData("x.sh")] [InlineData("x.ps1")] [InlineData("page.htm")]
    [InlineData("LICENSE.exe")] [InlineData("a b.js")] [InlineData("ü.js")] [InlineData("a/b/c/d/e.js")]
    public void RefusesNamesAndTypesThatAreNotAllowed(string name)
    {
        Assert.False(PluginPackage.ValidPath(name));
        Assert.Equal("package.badName", ZipRefused(Zip([("plugin.json", Bytes("{}")), (name, Bytes("x"))])));
    }

    [Fact]
    public void RefusesNamesThatDifferOnlyInCase() =>
        Assert.Equal("package.duplicateName", ZipRefused(Zip([("a.js", Bytes("x")), ("A.js", Bytes("y"))])));

    [Fact]
    public void ReadsAFolderUploadWithRelativePaths()
    {
        var uploads = Files().Select(f => ("weather-station/" + f.Key, (Stream)new MemoryStream(f.Value))).ToList();
        Assert.Equal(PluginPackage.Hash(Files()), PluginPackage.Hash(PluginPackage.FromUploads(uploads)));
    }

    [Theory]
    [InlineData("\\\\server\\share\\plugin.json")] [InlineData("C:\\Users\\x\\plugin.json")] [InlineData("ws/../plugin.json")]
    public void RefusesFolderUploadsWithPaths(string name) =>
        Assert.Equal("package.badName", Assert.Throws<PluginException>(() =>
            PluginPackage.FromUploads([(name, new MemoryStream(Bytes("{}")))])).Problem.Code);

    [Fact]
    public void NeedsAManifest() => Assert.Equal("package.noManifest", LoadRefused(Files(edit: f => f.Remove("plugin.json"))));

    [Theory]
    [InlineData("outdoor.html")] [InlineData("common.css")] [InlineData("outdoor.js")] [InlineData("icon.png")] [InlineData("locales/tr.json")]
    public void NeedsEveryReferencedFile(string file) =>
        Assert.Equal("package.missingFile", LoadRefused(Files(edit: f => f.Remove(file))));

    [Fact]
    public void SeeLicenseNeedsALicenseFile()
    {
        var m = Manifest(); m["license"] = "SEE LICENSE";
        Assert.Equal("package.missingFile", LoadRefused(Files(m, f => f.Remove("LICENSE"))));
    }

    [Fact]
    public void ChecksTheIcon()
    {
        Assert.Equal("package.iconTooLarge", LoadRefused(Files(edit: f => f["icon.png"] = new byte[PluginPackage.MaxIconBytes + 1])));
        var m = Manifest(); m["icon"] = "outdoor.js";
        Assert.Equal("manifest.badFile", LoadRefused(Files(m)));
    }

    [Fact]
    public void ReferencesMustHaveTheRightType()
    {
        var m = Manifest(); m["widgets"]![0]!["html"] = "outdoor.js";
        Assert.Equal("manifest.badFile", LoadRefused(Files(m)));
        m = Manifest(); m["widgets"]![0]!["js"] = new System.Text.Json.Nodes.JsonArray("../outside.js");
        Assert.Equal("manifest.badFile", LoadRefused(Files(m)));
    }

    [Fact]
    public void ChecksTheLocaleFiles()
    {
        Assert.Equal("package.unlistedLocale", LoadRefused(Files(edit: f => f["locales/de.json"] = Bytes("{}"))));
        Assert.Equal("locale.badValue", LoadRefused(Files(edit: f => f["locales/tr.json"] = Bytes("""{"name": 5}"""))));
        Assert.Equal("locale.notObject", LoadRefused(Files(edit: f => f["locales/tr.json"] = Bytes("[]"))));
        Assert.Equal("locale.badKey", LoadRefused(Files(edit: f => f["locales/tr.json"] = Bytes("""{"a b": "x"}"""))));
        Assert.Equal("json.tooLarge", LoadRefused(Files(edit: f => f["locales/tr.json"] = Bytes("{\"a\":\"" + new string('x', PluginPackage.MaxLocaleBytes) + "\"}"))));
    }

    [Theory]
    [InlineData("outdoor.html", "<link rel=dns-prefetch href=//x.example>")]
    [InlineData("outdoor.html", "<META HTTP-EQUIV=\"refresh\" content=\"0;url=https://x\">")]
    [InlineData("outdoor.html", "<base href=\"https://x/\">")]
    [InlineData("outdoor.html", "<iframe src=\"https://x\"></iframe>")]
    [InlineData("outdoor.html", "<form action=\"https://x\"></form>")]
    [InlineData("outdoor.html", "<object data=x></object>")]
    [InlineData("outdoor.html", "<embed src=x>")]
    [InlineData("common.css", "@import url(https://x/a.css);")]
    [InlineData("common.css", "</style><script>alert(1)</script>")]
    [InlineData("outdoor.js", "var s = '</script><img src=x>';")]
    [InlineData("outdoor.js", "var s = '<!--';")]
    public void LintRefusesMarkupThatLoadsOrEscapes(string file, string content) =>
        Assert.Equal("lint.refused", LoadRefused(Files(edit: f => f[file] = Bytes(content))));

    [Fact]
    public void AssetsMustBeImagesOrFontsInThePlugin()
    {
        Assert.Equal("bundle.missingAsset", LoadRefused(Files(edit: f => f["outdoor.html"] = Bytes("<img src=\"pbasset:img/none.svg\">"))));
        Assert.Equal("bundle.missingAsset", LoadRefused(Files(edit: f => f["outdoor.html"] = Bytes("<img src=\"pbasset:outdoor.js\">"))));
    }

    [Fact]
    public void RefusesAWidgetDocumentOverItsCap()
    {
        var html = Bytes("<p>" + new string('a', 300 * 1024) + "</p>");
        var css = Bytes("p{}" + new string(' ', 300 * 1024));
        Assert.Equal("bundle.documentTooLarge", LoadRefused(Files(edit: f => { f["outdoor.html"] = html; f["common.css"] = css; })));
    }

    [Fact]
    public void RefusesTextThatIsNotUtf8() =>
        Assert.Equal("json.notUtf8", LoadRefused(Files(edit: f => f["outdoor.js"] = [0x61, 0xC3, 0x28])));

    [Fact]
    public void TheHashCoversEveryFileAndNothingElse()
    {
        var a = PluginPackage.Hash(Files());
        // the same files enumerated in the opposite order
        var reversed = new SortedDictionary<string, byte[]>(Comparer<string>.Create((x, y) => string.CompareOrdinal(y, x)));
        foreach (var (k, v) in Files()) reversed[k] = v;
        Assert.NotEqual(Files().Keys.First(), reversed.Keys.First());
        Assert.Equal(a, PluginPackage.Hash(reversed));
        Assert.NotEqual(a, PluginPackage.Hash(Files(edit: f => f["outdoor.js"] = Bytes("phonebox.on('push', () => 2);"))));
        Assert.NotEqual(a, PluginPackage.Hash(Files(edit: f => f["README.md"] = Bytes("hello"))));
        Assert.NotEqual(a, PluginPackage.Hash(Files(edit: f => { f["outdoor2.js"] = f["outdoor.js"]; f.Remove("outdoor.js"); })));
    }

    [Fact]
    public void TheBundleCarriesEnglishAndTheAskedLanguageOnly()
    {
        var p = PluginPackage.Load(Files());
        using var tr = JsonDocument.Parse(PluginBundle.Build(p, "tr"));
        var strings = tr.RootElement.GetProperty("strings");
        Assert.Equal(["en", "tr"], strings.EnumerateObject().Select(x => x.Name).ToArray());
        using var de = JsonDocument.Parse(PluginBundle.Build(p, "de"));
        Assert.Equal(["en"], de.RootElement.GetProperty("strings").EnumerateObject().Select(x => x.Name).ToArray());
        Assert.False(tr.RootElement.TryGetProperty("icon", out _)); // the panel never draws it: Settings gets the icon with the summary
        Assert.Equal(p.Rev, tr.RootElement.GetProperty("rev").GetString());
        Assert.True(tr.RootElement.GetProperty("widgets").GetProperty("outdoor").TryGetProperty("doc", out _));
    }

    [Fact]
    public void ReadsAFolderAndRefusesALinkInside()
    {
        var dir = Path.Combine(Path.GetTempPath(), "phonebox-pkg-" + Guid.NewGuid().ToString("N"));
        var outside = Path.Combine(Path.GetTempPath(), "phonebox-out-" + Guid.NewGuid().ToString("N"));
        try
        {
            WriteFolder(dir, Files());
            Assert.Equal(PluginPackage.Hash(Files()), PluginPackage.Hash(PluginPackage.FromDirectory(dir)));
            Directory.CreateDirectory(outside);
            File.WriteAllText(Path.Combine(outside, "secret.js"), "x");
            if (!MakeDirLink(Path.Combine(dir, "lib"), outside)) return; // no way to make a link here
            Assert.Equal("package.link", Assert.Throws<PluginException>(() => PluginPackage.FromDirectory(dir)).Problem.Code);
        }
        finally
        {
            if (Directory.Exists(dir)) PluginStore.DeleteTree(dir);
            if (Directory.Exists(outside)) Directory.Delete(outside, true);
        }
    }

    [Fact]
    public void ChecksAFileOnDiskBeforeReadingIt()
    {
        var dir = Path.Combine(Path.GetTempPath(), "phonebox-pkg-" + Guid.NewGuid().ToString("N"));
        try
        {
            WriteFolder(dir, Files());
            using (var f = File.Create(Path.Combine(dir, "huge.js"))) f.SetLength(PluginPackage.MaxFileBytes + 1);
            Assert.Equal("package.fileTooLarge", Assert.Throws<PluginException>(() => PluginPackage.FromDirectory(dir)).Problem.Code);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void LicenseAndReadmeAreKeptButNeverInlined()
    {
        var p = PluginPackage.Load(Files(edit: f => { f["README.md"] = Bytes("readme-marker-7f3"); f["LICENSE"] = Bytes("license-marker-9c1"); }));
        Assert.Contains("README.md", p.Files.Keys);
        Assert.Contains("LICENSE", p.Files.Keys);
        using var doc = JsonDocument.Parse(PluginBundle.Build(p, "en"));
        foreach (var w in doc.RootElement.GetProperty("widgets").EnumerateObject())
        {
            var html = w.Value.GetProperty("doc").GetString()!;
            Assert.DoesNotContain("readme-marker-7f3", html);
            Assert.DoesNotContain("license-marker-9c1", html);
        }
        Assert.DoesNotContain("marker", Encoding.UTF8.GetString(PluginBundle.Build(p, "en")));
    }

    [Fact]
    public void FoldersMustBeSpelledOneWay()
    {
        Assert.Equal("package.duplicateName", ZipRefused(Zip([("plugin.json", Bytes("{}")), ("Img/a.png", Bytes("x")), ("img/b.png", Bytes("y"))])));
        // a file and a folder of the same name
        Assert.Equal("package.duplicateName", ZipRefused(Zip([("plugin.json", Bytes("{}")), ("README", Bytes("x")), ("readme/a.md", Bytes("z"))])));
    }

    [Theory]
    [InlineData("docs/../")] [InlineData("../")] [InlineData("con/")] [InlineData("a./")]
    public void ZipFolderEntriesFollowTheNameRules(string folder) =>
        Assert.Equal("package.badName", ZipRefused(Zip([("plugin.json", Bytes("{}")), (folder, Array.Empty<byte>())])));

    [Fact]
    public void OnlyTheExactLocalePathsAreAllowed() =>
        Assert.Equal("package.unlistedLocale", LoadRefused(Files(edit: f => f["locales/sub/en.json"] = Bytes("{}"))));

    [Fact]
    public void AnAssetUsedManyTimesIsRefusedBeforeItIsExpanded()
    {
        var html = string.Join("", Enumerable.Repeat("<img src=\"pbasset:big.png\">", 2));
        Assert.Equal("bundle.documentTooLarge", LoadRefused(Files(edit: f => { f["big.png"] = new byte[256 * 1024]; f["outdoor.html"] = Bytes(html); })));
    }
}
