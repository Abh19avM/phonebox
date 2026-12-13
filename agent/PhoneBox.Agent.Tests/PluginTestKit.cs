using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>Builds plugin folders, zips and stores for the plugin tests.</summary>
internal static class PluginTestKit
{
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    public static JsonObject Manifest(string id = "weather-station") => JsonNode.Parse($$"""
        {
          "api": 1,
          "id": "{{id}}",
          "name": "Weather station",
          "description": "Readings from a home weather station.",
          "version": "1.2.0",
          "author": "Jane Example",
          "license": "MIT",
          "homepage": "https://example.com/ws",
          "icon": "icon.png",
          "reads": { "push": ["weather-station.*"], "state": ["pc"] },
          "locales": ["en", "tr"],
          "widgets": [{
            "id": "outdoor", "name": "Outdoor", "desc": "Outdoor reading.",
            "html": "outdoor.html", "css": ["common.css"], "js": ["outdoor.js"],
            "w": 3, "h": 2, "minW": 2, "minH": 1,
            "options": [
              { "key": "station", "label": "Station key", "type": "text", "default": "weather-station.garden" },
              { "key": "units", "label": "Units", "type": "select", "default": "metric", "choices": [["metric", "Metric"], ["imperial", "Imperial"]] },
              { "key": "showWind", "label": "Show wind", "type": "bool", "default": true },
              { "key": "gust", "label": "Gust limit", "type": "number", "default": 10, "min": 0, "max": 100, "step": 1, "showWhen": { "key": "showWind", "is": true } },
              { "key": "accent", "label": "Accent", "type": "color", "default": "#2dd4bf", "section": "Look" }
            ]
          }]
        }
        """)!.AsObject();

    public static SortedDictionary<string, byte[]> Files(JsonObject? manifest = null, Action<SortedDictionary<string, byte[]>>? edit = null)
    {
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["plugin.json"] = Encoding.UTF8.GetBytes((manifest ?? Manifest()).ToJsonString()),
            ["icon.png"] = Png,
            ["outdoor.html"] = Encoding.UTF8.GetBytes("<div id=\"t\">-</div><img src=\"pbasset:img/arrow.svg\">"),
            ["common.css"] = Encoding.UTF8.GetBytes("body { color: #fff; }"),
            ["outdoor.js"] = Encoding.UTF8.GetBytes("phonebox.on('push', (i) => { t.textContent = '1'; });"),
            ["img/arrow.svg"] = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"/>"),
            ["locales/en.json"] = Encoding.UTF8.GetBytes("""{"name":"Weather station","ui.wind":"Wind"}"""),
            ["locales/tr.json"] = Encoding.UTF8.GetBytes("""{"name":"Hava istasyonu","ui.wind":"Rüzgar"}"""),
            ["LICENSE"] = Encoding.UTF8.GetBytes("MIT"),
        };
        edit?.Invoke(files);
        return files;
    }

    public static byte[] Bytes(string s) => Encoding.UTF8.GetBytes(s);

    public static byte[] Zip(IEnumerable<(string Name, byte[] Bytes)> entries, Action<ZipArchiveEntry>? tweak = null)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, bytes) in entries)
            {
                var e = zip.CreateEntry(name, CompressionLevel.Fastest);
                tweak?.Invoke(e);
                using var s = e.Open();
                s.Write(bytes);
            }
        return ms.ToArray();
    }

    public static byte[] Zip(SortedDictionary<string, byte[]> files, string prefix = "") =>
        Zip(files.Select(f => (prefix + f.Key, f.Value)));

    public static void WriteFolder(string dir, SortedDictionary<string, byte[]> files)
    {
        foreach (var (rel, bytes) in files)
        {
            var path = Path.Combine(dir, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }
    }

    /// <summary>A temporary config dir with config.json and a store over it.</summary>
    public sealed class Env : IDisposable
    {
        public string Dir { get; } = Path.Combine(Path.GetTempPath(), "phonebox-plugins-" + Guid.NewGuid().ToString("N"));
        public string ConfigPath => Path.Combine(Dir, "config.json");
        public string PluginsDir => Path.Combine(Dir, "plugins");
        public ConfigStore Config { get; private set; } = null!;
        public ManualTime Time { get; } = new();

        public Env(string configJson = "{}")
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(ConfigPath, configJson);
            Config = new ConfigStore(ConfigPath);
        }

        public PluginStore Store(string agentVersion = "0.11.1") =>
            new(Dir, Config, NullLogger<PluginStore>.Instance, agentVersion, Time);

        /// <summary>Stages and confirms <paramref name="files"/>; returns the store.</summary>
        public PluginStore Installed(SortedDictionary<string, byte[]>? files = null, bool enable = false, PluginStore? store = null)
        {
            store ??= Store();
            var review = store.Stage(files ?? Files());
            store.ConfirmInstall(review.Token, review.Plugin.Hash);
            if (enable) store.SetEnabled(review.Plugin.Manifest.Id, true, review.Plugin.Hash);
            return store;
        }

        public void SetPages(string pagesJson)
        {
            var node = JsonNode.Parse(File.ReadAllText(ConfigPath))!.AsObject();
            node["pages"] = JsonNode.Parse(pagesJson);
            Assert.Null(Config.Save(node.ToJsonString()));
        }

        public void Dispose()
        {
            try { if (Directory.Exists(Dir)) PluginStore.DeleteTree(Dir); } catch (IOException) { }
        }
    }

    public sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Makes a directory link (a symlink, else a Windows junction); false where neither can be made.</summary>
    public static bool MakeDirLink(string link, string target)
    {
        try { Directory.CreateSymbolicLink(link, target); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        if (!OperatingSystem.IsWindows()) return false;
        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
        { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })!;
        p.WaitForExit();
        return Directory.Exists(link);
    }
}
