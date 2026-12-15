using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace PhoneBox.Agent;

/// <summary>
/// A plugin's files, read once into memory with every cap applied while reading (never from a declared size), and the
/// checks that need them: names, the content-type allow-list, the manifest's file references, the locale files, and the
/// lint of the HTML, CSS and JavaScript the bundle inlines. The hash is taken over exactly these bytes.
/// </summary>
public static partial class PluginPackage
{
    public const int MaxFiles = 100;
    public const int MaxFileBytes = 512 * 1024;
    public const int MaxTotalBytes = 2 * 1024 * 1024;
    public const int MaxIconBytes = 64 * 1024;
    public const int MaxLocaleBytes = 16 * 1024;
    public const int MaxDepth = 4;
    /// <summary>A .zip as uploaded (compressed) and the entries in it, directories included.</summary>
    public const int MaxZipBytes = 4 * 1024 * 1024;
    public const int MaxZipEntries = 200;

    /// <summary>Files sent to the phone inside the bundle (as text or as a data: URI) or read by the agent.</summary>
    private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".json"] = "application/json", [".html"] = "text/html", [".css"] = "text/css", [".js"] = "text/javascript",
        [".png"] = "image/png", [".webp"] = "image/webp", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg",
        [".svg"] = "image/svg+xml", [".woff2"] = "font/woff2",
        // kept in the folder, never sent
        [".md"] = "", [".txt"] = "",
    };
    private static readonly HashSet<string> BareNames = new(StringComparer.OrdinalIgnoreCase) { "LICENSE", "COPYING", "NOTICE", "README" };
    private static readonly HashSet<string> ImageTypes = new(StringComparer.OrdinalIgnoreCase) { ".png", ".webp", ".jpg", ".jpeg", ".svg" };

    /// <summary>True for a relative path a plugin may hold: ASCII letters, digits, '.', '_' and '-' in up to
    /// <see cref="MaxDepth"/> '/'-separated parts, none of them empty, '.', '..', hidden, ending in a dot, or a name
    /// Windows reserves; and an allowed extension.</summary>
    public static bool ValidPath(string path)
    {
        if (path.Length is 0 or > 200) return false;
        var parts = path.Split('/');
        if (parts.Length > MaxDepth) return false;
        foreach (var part in parts)
        {
            if (!SegmentRegex().IsMatch(part) || part.EndsWith('.')) return false;
            var stem = part.Split('.')[0];
            if (PluginIds.IsReservedName(stem)) return false;
        }
        var name = parts[^1];
        var ext = Path.GetExtension(name);
        return ext.Length == 0 ? BareNames.Contains(name) : Types.ContainsKey(ext);
    }

    /// <summary>A folder name inside a plugin: the parts of <see cref="ValidPath"/>, with no extension rule.</summary>
    public static bool ValidFolderPath(string path)
    {
        if (path.Length is 0 or > 200) return false;
        var parts = path.Split('/');
        return parts.Length <= MaxDepth && parts.All(part => SegmentRegex().IsMatch(part) && !part.EndsWith('.')
            && !PluginIds.IsReservedName(part.Split('.')[0]));
    }

    /// <summary>The media type a file is inlined with, or null for one that is never sent.</summary>
    public static string? MediaType(string path) =>
        Types.TryGetValue(Path.GetExtension(path), out var t) && t.Length > 0 ? t : null;

    /// <summary>Collects files with the caps. Throws <see cref="PluginException"/> on the first problem.</summary>
    private sealed class Collector
    {
        public readonly SortedDictionary<string, byte[]> Files = new(StringComparer.Ordinal);
        private readonly HashSet<string> _folded = new(StringComparer.OrdinalIgnoreCase);
        // one spelling per folder: "Img/a.png" and "img/b.png" would land in one folder on a case-insensitive disk,
        // and the files written would no longer hash to what was reviewed
        private readonly Dictionary<string, string> _folders = new(StringComparer.OrdinalIgnoreCase);
        private long _total;

        public void Add(string path, Stream content)
        {
            if (!ValidPath(path)) throw new PluginException("package.badName", PluginManifestParser.Clip(path));
            if (!_folded.Add(path)) throw new PluginException("package.duplicateName", path);
            for (var slash = path.IndexOf('/'); slash > 0; slash = path.IndexOf('/', slash + 1))
            {
                var folder = path[..slash];
                if (_folders.TryGetValue(folder, out var spelled) && spelled != folder) throw new PluginException("package.duplicateName", folder);
                if (_folded.Contains(folder)) throw new PluginException("package.duplicateName", folder);
                _folders[folder] = folder;
            }
            if (_folders.ContainsKey(path)) throw new PluginException("package.duplicateName", path);
            if (Files.Count >= MaxFiles) throw new PluginException("package.tooManyFiles");
            using var buffer = new MemoryStream();
            var chunk = new byte[16 * 1024];
            int n;
            while ((n = content.Read(chunk, 0, chunk.Length)) > 0)
            {
                if (buffer.Length + n > MaxFileBytes) throw new PluginException("package.fileTooLarge", path);
                _total += n;
                if (_total > MaxTotalBytes) throw new PluginException("package.tooLarge");
                buffer.Write(chunk, 0, n);
            }
            Files[path] = buffer.ToArray();
        }
    }

    /// <summary>Reads a .zip held in memory (the caller has capped it at <see cref="MaxZipBytes"/>). Nothing is extracted to
    /// disk here; symlink entries, absolute names, backslashes, drive letters and '..' are refused.</summary>
    public static SortedDictionary<string, byte[]> FromZip(byte[] zip)
    {
        if (zip.Length > MaxZipBytes) throw new PluginException("package.zipTooLarge");
        ZipArchive archive;
        try { archive = new ZipArchive(new MemoryStream(zip, writable: false), ZipArchiveMode.Read); }
        catch (InvalidDataException) { throw new PluginException("package.badZip"); }
        using (archive)
        {
            if (archive.Entries.Count > MaxZipEntries) throw new PluginException("package.tooManyFiles");
            var collector = new Collector();
            var named = new List<(string Name, ZipArchiveEntry Entry)>();
            foreach (var entry in archive.Entries)
            {
                var name = entry.FullName;
                if (name.Length == 0 || name.Length > 260 || name.Contains('\\') || name.Contains(':') || name.StartsWith('/')
                    || name.Any(char.IsControl))
                    throw new PluginException("package.badName", PluginManifestParser.Clip(name));
                // the Unix mode in the high 16 bits of the external attributes: a symbolic link is 0xA000
                var mode = (entry.ExternalAttributes >> 16) & 0xF000;
                if (mode == 0xA000) throw new PluginException("package.link", PluginManifestParser.Clip(name));
                if (name.EndsWith('/'))
                {
                    // a folder entry: nothing is extracted from it, but its name is held to the same rules
                    if (!ValidFolderPath(name.TrimEnd('/'))) throw new PluginException("package.badName", PluginManifestParser.Clip(name));
                    continue;
                }
                named.Add((name, entry));
            }
            var prefix = CommonTopFolder(named.Select(x => x.Name));
            foreach (var (name, entry) in named)
            {
                using var stream = OpenEntry(entry);
                collector.Add(name[prefix.Length..], stream);
            }
            return collector.Files;
        }
    }

    private static Stream OpenEntry(ZipArchiveEntry entry)
    {
        try { return entry.Open(); }
        catch (InvalidDataException) { throw new PluginException("package.badZip"); }
    }

    /// <summary>Files uploaded from a folder (the browser's relative paths, which start with the folder's own name).</summary>
    public static SortedDictionary<string, byte[]> FromUploads(IReadOnlyList<(string Name, Stream Content)> files)
    {
        if (files.Count > MaxZipEntries) throw new PluginException("package.tooManyFiles");
        foreach (var (name, _) in files)
            if (name.Length == 0 || name.Length > 260 || name.Contains('\\') || name.Contains(':') || name.StartsWith('/') || name.Any(char.IsControl))
                throw new PluginException("package.badName", PluginManifestParser.Clip(name));
        var prefix = CommonTopFolder(files.Select(f => f.Name));
        var collector = new Collector();
        foreach (var (name, content) in files) collector.Add(name[prefix.Length..], content);
        return collector.Files;
    }

    /// <summary>Reads an installed plugin's folder. Links (symlinks, junctions) are never followed: one anywhere in the
    /// folder refuses the plugin. A file's size is checked before it is read.</summary>
    public static SortedDictionary<string, byte[]> FromDirectory(string dir)
    {
        var root = new DirectoryInfo(dir);
        if (IsLink(root)) throw new PluginException("package.link", root.Name);
        var collector = new Collector();
        Walk(root, "", 1, collector);
        return collector.Files;
    }

    private static void Walk(DirectoryInfo dir, string prefix, int depth, Collector collector)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = false, AttributesToSkip = 0, IgnoreInaccessible = false };
        foreach (var item in dir.EnumerateFileSystemInfos("*", options).OrderBy(i => i.Name, StringComparer.Ordinal))
        {
            var rel = prefix + item.Name;
            if (IsLink(item)) throw new PluginException("package.link", PluginManifestParser.Clip(rel));
            if (item is DirectoryInfo sub)
            {
                if (depth >= MaxDepth) throw new PluginException("package.badName", PluginManifestParser.Clip(rel));
                Walk(sub, rel + "/", depth + 1, collector);
                continue;
            }
            var file = (FileInfo)item;
            if (!ValidPath(rel)) throw new PluginException("package.badName", PluginManifestParser.Clip(rel));
            if (file.Length > MaxFileBytes) throw new PluginException("package.fileTooLarge", rel);
            using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read);
            collector.Add(rel, stream);
        }
    }

    internal static bool IsLink(FileSystemInfo info) =>
        info.LinkTarget is not null || (info.Exists && info.Attributes.HasFlag(FileAttributes.ReparsePoint));

    /// <summary>One top folder shared by every name, when there is no plugin.json at the root: "my-plugin/".</summary>
    private static string CommonTopFolder(IEnumerable<string> names)
    {
        var list = names.ToList();
        if (list.Count == 0 || list.Contains("plugin.json")) return "";
        var slash = list[0].IndexOf('/');
        if (slash <= 0) return "";
        var top = list[0][..(slash + 1)];
        // only a real folder name: "../" or "./" is never stripped, so such a name is refused as it is
        var folder = top[..^1];
        if (!SegmentRegex().IsMatch(folder) || folder.EndsWith('.')) return "";
        return list.All(n => n.StartsWith(top, StringComparison.Ordinal) && n.Length > top.Length) ? top : "";
    }

    /// <summary>SHA-256 over the sorted list of (relative path, SHA-256 of the bytes): what the user approves.</summary>
    public static string Hash(IReadOnlyDictionary<string, byte[]> files)
    {
        var sb = new StringBuilder();
        foreach (var (path, bytes) in files.OrderBy(f => f.Key, StringComparer.Ordinal))
            sb.Append(path).Append('\n').Append(Convert.ToHexStringLower(SHA256.HashData(bytes))).Append('\n');
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    /// <summary>Parses the manifest, checks every reference against the files, reads the locale files and builds each
    /// widget's document, so a plugin that loads is one whose bundle can be served.</summary>
    public static LoadedPlugin Load(SortedDictionary<string, byte[]> files)
    {
        if (!files.TryGetValue("plugin.json", out var manifestBytes)) throw new PluginException("package.noManifest");
        var m = PluginManifestParser.Parse(manifestBytes);
        if (m.License == "SEE LICENSE" && !files.Keys.Any(k => !k.Contains('/') && Path.GetFileNameWithoutExtension(k).Equals("LICENSE", StringComparison.OrdinalIgnoreCase)))
            throw new PluginException("package.missingFile", "LICENSE");

        Require(files, m.Icon, ImageTypes, "icon");
        if (files[m.Icon].Length > MaxIconBytes) throw new PluginException("package.iconTooLarge");

        // locales/<code>.json for exactly the codes listed
        var strings = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        foreach (var code in m.Locales)
        {
            var path = "locales/" + code + ".json";
            if (!files.TryGetValue(path, out var bytes)) throw new PluginException("package.missingFile", path);
            strings[code] = ReadLocale(bytes, path);
        }
        if (files.Keys.FirstOrDefault(k => k.StartsWith("locales/", StringComparison.OrdinalIgnoreCase)
                && !m.Locales.Any(code => k == "locales/" + code + ".json")) is { } stray)
            throw new PluginException("package.unlistedLocale", stray);

        var docs = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var w in m.Widgets)
        {
            Require(files, w.Html, [".html"], "widgets." + w.Id + ".html");
            foreach (var css in w.Css) Require(files, css, [".css"], "widgets." + w.Id + ".css");
            foreach (var js in w.Js) Require(files, js, [".js"], "widgets." + w.Id + ".js");
            docs[w.Id] = PluginBundle.BuildDocument(files, w);
        }
        var hash = Hash(files);
        var loaded = new LoadedPlugin(m, hash, files, docs, strings);
        PluginBundle.CheckSize(loaded);
        return loaded;
    }

    private static void Require(IReadOnlyDictionary<string, byte[]> files, string path, IEnumerable<string> extensions, string field)
    {
        if (!ValidPath(path) || !extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            throw new PluginException("manifest.badFile", field);
        if (!files.ContainsKey(path)) throw new PluginException("package.missingFile", path);
    }

    private static IReadOnlyDictionary<string, string> ReadLocale(byte[] bytes, string path)
    {
        using var doc = PluginManifestParser.ParseStrict(bytes, MaxLocaleBytes, path);
        if (doc.RootElement.ValueKind != JsonValueKind.Object) throw new PluginException("locale.notObject", path);
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var p in doc.RootElement.EnumerateObject())
        {
            if (!LocaleKeyRegex().IsMatch(p.Name)) throw new PluginException("locale.badKey", path + ": " + PluginManifestParser.Clip(p.Name));
            if (p.Value.ValueKind != JsonValueKind.String || p.Value.GetString()!.Length > 2000)
                throw new PluginException("locale.badValue", path + ": " + p.Name);
            result[p.Name] = p.Value.GetString()!;
        }
        return result;
    }

    [GeneratedRegex(@"^[A-Za-z0-9_][A-Za-z0-9_.\-]{0,63}\z")] private static partial Regex SegmentRegex();
    [GeneratedRegex(@"^[A-Za-z0-9_][A-Za-z0-9_.\-]{0,127}\z")] private static partial Regex LocaleKeyRegex();
}

/// <summary>A plugin that passed every check: its manifest, hash, files and built widget documents.</summary>
public sealed record LoadedPlugin(PluginManifest Manifest, string Hash, IReadOnlyDictionary<string, byte[]> Files,
    IReadOnlyDictionary<string, string> Documents, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Strings)
{
    /// <summary>The revision the phone asks with: the first 16 hex digits of the hash.</summary>
    public string Rev => Hash[..16];
}

/// <summary>Builds what the phone gets for one plugin: one JSON object with each widget's document (its CSS and JS inlined,
/// pbasset: references turned into data: URIs from the in-memory files) and the strings.</summary>
public static partial class PluginBundle
{
    public const int MaxDocumentBytes = 512 * 1024;
    public const int MaxBundleBytes = 1024 * 1024;

    // Markup that would load or post something, or change where the frame's links go. The CSP and the wrapper frame are
    // the real controls (docs/PLUGINS-DESIGN.md); this only refuses the obvious cases at install.
    private static readonly string[] Refused = ["<base", "<meta http-equiv", "<link", "<iframe", "<object", "<embed", "<form", "@import"];

    /// <summary>The bytes a document may still take: checked before each piece is added, so an asset referenced many
    /// times is refused before its data: URIs are built.</summary>
    private sealed class Budget(string widget)
    {
        private long _left = MaxDocumentBytes;
        public void Take(long bytes)
        {
            _left -= bytes;
            if (_left < 0) throw new PluginException("bundle.documentTooLarge", widget);
        }
        public void Take(string text) => Take(Encoding.UTF8.GetByteCount(text));
    }

    public static string BuildDocument(IReadOnlyDictionary<string, byte[]> files, PluginWidget w)
    {
        var budget = new Budget(w.Id);
        var sb = new StringBuilder();
        if (w.Css.Count > 0)
        {
            budget.Take(20);
            sb.Append("<style>\n");
            foreach (var css in w.Css)
            {
                var text = Text(files, css);
                Lint(text, css);
                if (text.Contains("</style", StringComparison.OrdinalIgnoreCase)) throw new PluginException("lint.refused", css + ": </style");
                sb.Append(Assets(files, text, css, budget)).Append('\n');
            }
            sb.Append("</style>\n");
        }
        var html = Text(files, w.Html);
        Lint(html, w.Html);
        sb.Append(Assets(files, html, w.Html, budget)).Append('\n');
        foreach (var js in w.Js)
        {
            var text = Text(files, js);
            // an inlined script ends at the first </script, whatever the JavaScript meant by it
            if (text.Contains("</script", StringComparison.OrdinalIgnoreCase) || text.Contains("<!--", StringComparison.Ordinal))
                throw new PluginException("lint.refused", js + ": </script");
            budget.Take(20);
            sb.Append("<script>\n").Append(Assets(files, text, js, budget)).Append("\n</script>\n");
        }
        var doc = sb.ToString();
        if (Encoding.UTF8.GetByteCount(doc) > MaxDocumentBytes) throw new PluginException("bundle.documentTooLarge", w.Id);
        return doc;
    }

    private static string Text(IReadOnlyDictionary<string, byte[]> files, string path)
    {
        try { return new UTF8Encoding(false, true).GetString(files[path]).TrimStart('﻿'); }
        catch (DecoderFallbackException) { throw new PluginException("json.notUtf8", path); }
    }

    private static void Lint(string text, string path)
    {
        foreach (var r in Refused)
            if (text.Contains(r, StringComparison.OrdinalIgnoreCase)) throw new PluginException("lint.refused", path + ": " + r);
    }

    private static string Assets(IReadOnlyDictionary<string, byte[]> files, string text, string from, Budget budget)
    {
        budget.Take(text + "\n");
        return AssetRegex().Replace(text, m =>
        {
            var path = m.Groups[1].Value;
            var type = PluginPackage.MediaType(path);
            if (!files.TryGetValue(path, out var bytes) || type is null || !(type.StartsWith("image/", StringComparison.Ordinal) || type == "font/woff2"))
                throw new PluginException("bundle.missingAsset", from + ": " + PluginManifestParser.Clip(path));
            budget.Take("data:".Length + type.Length + ";base64,".Length + 4L * ((bytes.Length + 2) / 3) - m.Length);
            return "data:" + type + ";base64," + Convert.ToBase64String(bytes);
        });
    }

    /// <summary>The icon as a data: URI.</summary>
    public static string IconUri(LoadedPlugin p) =>
        "data:" + PluginPackage.MediaType(p.Manifest.Icon) + ";base64," + Convert.ToBase64String(p.Files[p.Manifest.Icon]);

    /// <summary>The languages the bundle holds for <paramref name="lang"/>, in the lookup order of docs/PLUGINS-DESIGN.md
    /// section 8 as far as the plugin ships them: the exact code (<c>pt-BR</c>), its base (<c>pt</c>) and English. A
    /// language PhoneBox does not have, or one the plugin does not ship, falls back to English alone.</summary>
    public static IReadOnlyList<string> Chain(LoadedPlugin p, string? lang)
    {
        var chain = new List<string>(3);
        if (lang is not null && PluginIds.Languages.Contains(lang))
        {
            if (lang != "en" && p.Strings.ContainsKey(lang)) chain.Add(lang);
            var dash = lang.IndexOf('-');
            if (dash > 0 && lang[..dash] is var baseCode && baseCode != "en" && p.Strings.ContainsKey(baseCode)) chain.Add(baseCode);
        }
        if (p.Strings.ContainsKey("en")) chain.Add("en");
        return chain;
    }

    /// <summary>The key a built bundle is kept under: the same for every language that resolves to the same chain.</summary>
    public static string ChainKey(LoadedPlugin p, string? lang) => string.Join(',', Chain(p, lang));

    /// <summary>
    /// The bundle JSON for <paramref name="lang"/>. Only what the frame needs goes in it: the widgets' documents, the
    /// declared reads (the same as the user approved, since the files are what the approval's hash covers), each option's
    /// type and default so the panel can check the values saved for it, and the plugin's own <c>ui.*</c> strings.
    /// Its name, description and settings texts are for the settings page and never reach the phone.
    /// </summary>
    public static byte[] Build(LoadedPlugin p, string? lang)
    {
        var strings = new SortedDictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        foreach (var code in Chain(p, lang))
            strings[code] = p.Strings[code].Where(s => s.Key.StartsWith("ui.", StringComparison.Ordinal)).ToDictionary(s => s.Key, s => s.Value);
        var bundle = new
        {
            id = p.Manifest.Id,
            version = p.Manifest.Version,
            rev = p.Rev,
            api = p.Manifest.Api,
            reads = new { push = p.Manifest.ReadsPush, state = p.Manifest.ReadsState },
            widgets = p.Manifest.Widgets.ToDictionary(w => w.Id, w => new { doc = p.Documents[w.Id], options = w.Options.Select(OptionSchema) }),
            strings,
        };
        return JsonSerializer.SerializeToUtf8Bytes(bundle);
    }

    /// <summary>What the panel needs to check a saved option value: its key, type, default, range and allowed choices.</summary>
    private static JsonObject OptionSchema(PluginOption o)
    {
        var schema = new JsonObject { ["key"] = o.Key, ["type"] = o.Type, ["default"] = JsonNode.Parse(o.Raw.GetProperty("default").GetRawText()) };
        foreach (var name in (string[])["min", "max"])
            if (o.Raw.TryGetProperty(name, out var n) && n.ValueKind == JsonValueKind.Number) schema[name] = JsonNode.Parse(n.GetRawText());
        if (o.Raw.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array)
            schema["choices"] = new JsonArray(choices.EnumerateArray().Select(c => (JsonNode?)c[0].GetString()).ToArray());
        return schema;
    }

    /// <summary>Refuses a plugin whose bundle, in its largest language, would pass <see cref="MaxBundleBytes"/>.</summary>
    public static void CheckSize(LoadedPlugin p)
    {
        var langs = p.Strings.Keys.DefaultIfEmpty("en");
        if (langs.Max(l => Build(p, l).Length) > MaxBundleBytes) throw new PluginException("bundle.tooLarge");
    }

    [GeneratedRegex(@"pbasset:([A-Za-z0-9_][A-Za-z0-9_./\-]{0,199})")] private static partial Regex AssetRegex();
}
