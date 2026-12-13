using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhoneBox.Agent;

// Plugins, stage 1 (#40): a folder with plugin.json, HTML, CSS, JavaScript, an icon and translations that adds widgets to
// the catalog. Declarative only: a plugin runs nothing on this computer and makes no network request of its own. The
// design is docs/PLUGINS-DESIGN.md (#1651). This file reads and checks the manifest; nothing in it touches the disk.

/// <summary>Why a plugin was refused: a stable code the settings page translates, and an optional detail (a field or a
/// file name inside the plugin, never a path on this computer).</summary>
public sealed record PluginProblem(string Code, string? Detail = null)
{
    public override string ToString() => Detail is null ? Code : $"{Code} ({Detail})";
}

public sealed class PluginException(PluginProblem problem) : Exception(problem.ToString())
{
    public PluginProblem Problem { get; } = problem;
    public PluginException(string code, string? detail = null) : this(new PluginProblem(code, detail)) { }
}

/// <summary>The names, limits and vocabularies of the plugin API, version 1.</summary>
public static partial class PluginIds
{
    public const int Api = 1;
    public const string TypePrefix = "plugin:";

    /// <summary>The live-state fields a plugin may list in <c>reads.state</c>. <c>media</c> is personal data (D1).</summary>
    public static readonly IReadOnlyList<string> StateFields = ["pc", "audio", "ping", "media"];
    public static readonly IReadOnlySet<string> PersonalStateFields = new HashSet<string> { "media" };

    /// <summary>PhoneBox's 25 languages (the panel's i18n.js); a plugin's locale files use these codes.</summary>
    public static readonly IReadOnlyList<string> Languages =
    [
        "en", "tr", "de", "fr", "es", "it", "pt", "pt-BR", "ro", "nl", "pl", "ru", "el", "vi", "zh", "ja", "ko", "id", "th",
        "uk", "hi", "cs", "ar", "fa", "zh-Hant",
    ];

    // Windows refuses these as file or folder names whatever the extension
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "con", "prn", "aux", "nul", "com0", "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
        "lpt0", "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9",
    };

    public static bool IsReservedName(string stem) => Reserved.Contains(stem);

    /// <summary>A plugin id, which is also its folder name.</summary>
    public static bool ValidId(string? id) => id is not null && PluginIdRegex().IsMatch(id) && !Reserved.Contains(id);

    public static bool ValidWidgetId(string? id) => id is not null && WidgetIdRegex().IsMatch(id) && !Reserved.Contains(id);

    /// <summary>A pushed-value key a plugin may read: an exact key, or a prefix of at least 3 characters ending in *.</summary>
    public static bool ValidPushPattern(string? p)
    {
        if (p is null || p.Length is 0 or > 65) return false;
        if (p.EndsWith('*')) return p.Length >= 4 && PushKeyRegex().IsMatch(p[..^1]) && p[..^1].Length <= 63;
        return PushKeyRegex().IsMatch(p) && p.Length <= 64;
    }

    /// <summary>True when <paramref name="key"/> matches one of the patterns.</summary>
    public static bool PushKeyMatches(IEnumerable<string> patterns, string key) => patterns.Any(p =>
        p.EndsWith('*') ? key.StartsWith(p[..^1], StringComparison.Ordinal) : key == p);

    /// <summary>The widget type of a plugin widget: <c>plugin:&lt;plugin id&gt;:&lt;widget id&gt;</c>.</summary>
    public static string WidgetType(string pluginId, string widgetId) => TypePrefix + pluginId + ":" + widgetId;

    /// <summary>True for a well-formed plugin widget type, whether or not that plugin is installed: a layout keeps such a
    /// widget when its plugin is off or removed, and the panel shows a placeholder.</summary>
    public static bool IsWidgetType(string? type) => TryParseWidgetType(type, out _, out _);

    public static bool TryParseWidgetType(string? type, out string pluginId, out string widgetId)
    {
        pluginId = widgetId = "";
        if (type is null || !type.StartsWith(TypePrefix, StringComparison.Ordinal)) return false;
        var rest = type[TypePrefix.Length..];
        var colon = rest.IndexOf(':');
        if (colon < 0) return false;
        var p = rest[..colon];
        var w = rest[(colon + 1)..];
        if (!ValidId(p) || !ValidWidgetId(w)) return false;
        pluginId = p;
        widgetId = w;
        return true;
    }

    public static bool ValidSemVer(string? v) => v is not null && v.Length <= 64 && SemVerRegex().IsMatch(v);

    /// <summary>Compares two versions by MAJOR.MINOR.PATCH; a pre-release sorts before its release.</summary>
    public static int CompareSemVer(string a, string b)
    {
        static (int[] Core, string? Pre) Split(string v)
        {
            var dash = v.IndexOf('-');
            var core = (dash < 0 ? v : v[..dash]).Split('.').Select(s => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0).ToArray();
            return (core, dash < 0 ? null : v[(dash + 1)..]);
        }
        var (ca, pa) = Split(a);
        var (cb, pb) = Split(b);
        for (var i = 0; i < 3; i++)
        {
            var x = i < ca.Length ? ca[i] : 0;
            var y = i < cb.Length ? cb[i] : 0;
            if (x != y) return x.CompareTo(y);
        }
        if (pa is null) return pb is null ? 0 : 1;
        if (pb is null) return -1;
        // SemVer precedence: dot-separated identifiers, numbers numerically and below text, a shorter list first
        var xa = pa.Split('.');
        var xb = pb.Split('.');
        for (var i = 0; i < Math.Min(xa.Length, xb.Length); i++)
        {
            var na = xa[i].Length > 0 && xa[i].All(char.IsAsciiDigit);
            var nb = xb[i].Length > 0 && xb[i].All(char.IsAsciiDigit);
            int c;
            if (na && nb)
            {
                var ta = xa[i].TrimStart('0');
                var tb = xb[i].TrimStart('0');
                c = ta.Length != tb.Length ? ta.Length.CompareTo(tb.Length) : string.CompareOrdinal(ta, tb);
            }
            else c = na ? -1 : nb ? 1 : string.CompareOrdinal(xa[i], xb[i]);
            if (c != 0) return c;
        }
        return xa.Length.CompareTo(xb.Length);
    }

    [GeneratedRegex(@"^[a-z0-9][a-z0-9-]{1,39}\z")] private static partial Regex PluginIdRegex();
    [GeneratedRegex(@"^[a-z0-9][a-z0-9-]{0,23}\z")] private static partial Regex WidgetIdRegex();
    [GeneratedRegex(@"^[A-Za-z0-9_.\-]{1,64}\z")] private static partial Regex PushKeyRegex();
    [GeneratedRegex(@"^(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})(-[0-9A-Za-z.-]{1,32})?\z")] private static partial Regex SemVerRegex();
}

public sealed record PluginOption(string Key, string Type, JsonElement Raw);

public sealed record PluginWidget(string Id, string Name, string Desc, string Html, IReadOnlyList<string> Css,
    IReadOnlyList<string> Js, int W, int H, int MinW, int MinH, IReadOnlyList<PluginOption> Options);

public sealed record PluginManifest(int Api, string Id, string Name, string Description, string Version, string Author,
    string License, string? Homepage, string? MinPhoneBox, string Icon, IReadOnlyList<string> ReadsPush,
    IReadOnlyList<string> ReadsState, IReadOnlyList<string> Locales, IReadOnlyList<PluginWidget> Widgets);

/// <summary>Reads plugin.json strictly: an unknown field is an error, not something ignored, so a manifest written for a
/// later stage never loads here with part of its intent dropped.</summary>
public static partial class PluginManifestParser
{
    public const int MaxBytes = 32 * 1024;
    public const int MaxDepth = 16;
    public const int MaxWidgets = 8;
    public const int MaxOptions = 32;
    public const int MaxPushPatterns = 32;
    public const int MaxFilesPerList = 16;

    /// <summary>Fields of later stages (#974 and beyond): refused with "needs a later PhoneBox", not as unknown.</summary>
    public static readonly IReadOnlySet<string> LaterStageFields = new HashSet<string>
        { "permissions", "exec", "http", "network", "scripts", "sources", "backend", "bridge" };

    private static readonly HashSet<string> TopFields =
        ["api", "id", "name", "description", "version", "author", "license", "homepage", "minPhoneBox", "icon", "reads", "locales", "widgets"];
    private static readonly HashSet<string> WidgetFields = ["id", "name", "desc", "html", "css", "js", "w", "h", "minW", "minH", "options"];
    private static readonly HashSet<string> OptionBase = ["key", "label", "type", "default", "section", "showWhen", "labelWhen"];

    /// <summary>The option types a plugin may use (self-contained ones; nothing bound to agent data, no secrets).</summary>
    public static readonly IReadOnlySet<string> OptionTypes = new HashSet<string>
        { "text", "textarea", "number", "bool", "select", "multi", "color", "lines" };

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Decodes strict UTF-8 (a leading BOM is allowed) and parses JSON with no comments, no trailing commas, a
    /// depth limit and no duplicate property names.</summary>
    public static JsonDocument ParseStrict(byte[] bytes, int maxBytes, string what)
    {
        if (bytes.Length > maxBytes) throw new PluginException("json.tooLarge", what);
        string text;
        try { text = StrictUtf8.GetString(bytes); }
        catch (DecoderFallbackException) { throw new PluginException("json.notUtf8", what); }
        if (text.Length > 0 && text[0] == '﻿') text = text[1..];
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(text, new JsonDocumentOptions
            {
                MaxDepth = MaxDepth, CommentHandling = JsonCommentHandling.Disallow, AllowTrailingCommas = false,
            });
        }
        catch (JsonException) { throw new PluginException("json.invalid", what); }
        try { RefuseDuplicates(doc.RootElement, what); }
        catch (InvalidOperationException)
        {
            // a name or string with an escaped lone surrogate ("\uD800") parses but cannot be decoded
            doc.Dispose();
            throw new PluginException("json.invalid", what);
        }
        catch { doc.Dispose(); throw; }
        return doc;
    }

    private static void RefuseDuplicates(JsonElement e, string what)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in e.EnumerateObject())
            {
                if (!seen.Add(p.Name)) throw new PluginException("json.duplicateField", what + ": " + Clip(p.Name));
                RefuseDuplicates(p.Value, what);
            }
        }
        else if (e.ValueKind == JsonValueKind.Array)
            foreach (var x in e.EnumerateArray()) RefuseDuplicates(x, what);
        else if (e.ValueKind == JsonValueKind.String)
            _ = e.GetString(); // decodes it now, so a bad escape is refused here rather than later
    }

    /// <summary>Parses and checks plugin.json. File references are checked against the package by <see cref="PluginPackage"/>.</summary>
    public static PluginManifest Parse(byte[] bytes)
    {
        using var doc = ParseStrict(bytes, MaxBytes, "plugin.json");
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new PluginException("manifest.notObject");
        foreach (var p in root.EnumerateObject())
        {
            if (LaterStageFields.Contains(p.Name)) throw new PluginException("manifest.laterStage", p.Name);
            if (!TopFields.Contains(p.Name)) throw new PluginException("manifest.unknownField", Clip(p.Name));
        }

        if (!root.TryGetProperty("api", out var apiEl) || apiEl.ValueKind != JsonValueKind.Number || !apiEl.TryGetInt32(out var api) || api < 1)
            throw new PluginException("manifest.badField", "api");
        if (api > PluginIds.Api) throw new PluginException("manifest.apiTooNew", api.ToString(CultureInfo.InvariantCulture));

        var id = Str(root, "id", 40, required: true)!;
        if (!PluginIds.ValidId(id)) throw new PluginException("manifest.badField", "id");
        var name = Str(root, "name", 40, required: true)!;
        var description = Str(root, "description", 200, required: true)!;
        var version = Str(root, "version", 64, required: true)!;
        if (!PluginIds.ValidSemVer(version)) throw new PluginException("manifest.badField", "version");
        var author = Str(root, "author", 80, required: true)!;
        var license = Str(root, "license", 64, required: true)!;
        if (!LicenseRegex().IsMatch(license)) throw new PluginException("manifest.badField", "license");
        var homepage = Str(root, "homepage", 200, required: false);
        if (homepage is not null && !HomepageRegex().IsMatch(homepage)) throw new PluginException("manifest.badField", "homepage");
        var minPhoneBox = Str(root, "minPhoneBox", 64, required: false);
        if (minPhoneBox is not null && !PluginIds.ValidSemVer(minPhoneBox)) throw new PluginException("manifest.badField", "minPhoneBox");
        var icon = Str(root, "icon", 200, required: true)!;

        var push = new List<string>();
        var state = new List<string>();
        if (root.TryGetProperty("reads", out var reads))
        {
            if (reads.ValueKind != JsonValueKind.Object) throw new PluginException("manifest.badField", "reads");
            foreach (var p in reads.EnumerateObject())
                if (p.Name is not ("push" or "state"))
                {
                    if (LaterStageFields.Contains(p.Name)) throw new PluginException("manifest.laterStage", "reads." + p.Name);
                    throw new PluginException("manifest.unknownField", "reads." + Clip(p.Name));
                }
            push = StrList(reads, "push", "reads.push", MaxPushPatterns, 65);
            if (push.FirstOrDefault(p => !PluginIds.ValidPushPattern(p)) is { } badPush) throw new PluginException("manifest.badPushKey", Clip(badPush));
            state = StrList(reads, "state", "reads.state", PluginIds.StateFields.Count, 16);
            if (state.FirstOrDefault(s => !PluginIds.StateFields.Contains(s)) is { } badState) throw new PluginException("manifest.badStateField", Clip(badState));
        }

        var locales = StrList(root, "locales", "locales", PluginIds.Languages.Count, 16);
        if (locales.FirstOrDefault(l => !PluginIds.Languages.Contains(l)) is { } badLocale) throw new PluginException("manifest.badLocale", Clip(badLocale));
        if (locales.Count > 0 && !locales.Contains("en")) throw new PluginException("manifest.englishMissing");

        if (!root.TryGetProperty("widgets", out var widgetsEl) || widgetsEl.ValueKind != JsonValueKind.Array)
            throw new PluginException("manifest.badField", "widgets");
        var count = widgetsEl.GetArrayLength();
        if (count is < 1 or > MaxWidgets) throw new PluginException("manifest.widgetCount", count.ToString(CultureInfo.InvariantCulture));
        var widgets = new List<PluginWidget>();
        foreach (var w in widgetsEl.EnumerateArray())
        {
            var widget = ParseWidget(w);
            if (widgets.Any(x => x.Id == widget.Id)) throw new PluginException("manifest.duplicateWidget", widget.Id);
            widgets.Add(widget);
        }
        return new PluginManifest(api, id, name, description, version, author, license, homepage, minPhoneBox, icon,
            push, state, locales, widgets);
    }

    private static PluginWidget ParseWidget(JsonElement w)
    {
        if (w.ValueKind != JsonValueKind.Object) throw new PluginException("manifest.badField", "widgets");
        var id = w.TryGetProperty("id", out var idEl) && idEl.ValueKind == JsonValueKind.String ? idEl.GetString() : null;
        if (!PluginIds.ValidWidgetId(id)) throw new PluginException("manifest.badField", "widgets.id");
        var at = "widgets." + id;
        foreach (var p in w.EnumerateObject())
        {
            if (LaterStageFields.Contains(p.Name)) throw new PluginException("manifest.laterStage", at + "." + p.Name);
            if (!WidgetFields.Contains(p.Name)) throw new PluginException("manifest.unknownField", at + "." + Clip(p.Name));
        }
        var name = Str(w, "name", 40, required: true, at)!;
        var desc = Str(w, "desc", 200, required: true, at)!;
        var html = Str(w, "html", 200, required: true, at)!;
        var css = StrList(w, "css", at + ".css", MaxFilesPerList, 200);
        var js = StrList(w, "js", at + ".js", MaxFilesPerList, 200);
        var width = Int(w, "w", at, 1, Catalog.Cols);
        var height = Int(w, "h", at, 1, Catalog.MaxRows);
        var minW = Int(w, "minW", at, 1, width);
        var minH = Int(w, "minH", at, 1, height);
        var options = new List<PluginOption>();
        if (w.TryGetProperty("options", out var opts))
        {
            if (opts.ValueKind != JsonValueKind.Array) throw new PluginException("manifest.badField", at + ".options");
            if (opts.GetArrayLength() > MaxOptions) throw new PluginException("manifest.optionCount", at);
            foreach (var o in opts.EnumerateArray())
            {
                var option = ParseOption(o, at);
                if (options.Any(x => x.Key == option.Key)) throw new PluginException("manifest.duplicateOption", at + "." + option.Key);
                options.Add(option);
            }
            // showWhen / labelWhen must name another option of the same widget
            foreach (var option in options)
                foreach (var cond in new[] { "showWhen", "labelWhen" })
                    if (option.Raw.TryGetProperty(cond, out var c))
                    {
                        var key = c.GetProperty("key").GetString();
                        if (key == option.Key || options.All(x => x.Key != key))
                            throw new PluginException("manifest.badOption", at + "." + option.Key + "." + cond);
                    }
        }
        return new PluginWidget(id!, name, desc, html, css, js, width, height, minW, minH, options);
    }

    private static PluginOption ParseOption(JsonElement o, string at)
    {
        if (o.ValueKind != JsonValueKind.Object) throw new PluginException("manifest.badOption", at);
        var key = o.TryGetProperty("key", out var k) && k.ValueKind == JsonValueKind.String ? k.GetString() : null;
        if (key is null || !OptionKeyRegex().IsMatch(key)) throw new PluginException("manifest.badOption", at + ".key");
        var where = at + "." + key;
        var type = o.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString()! : "";
        if (!OptionTypes.Contains(type)) throw new PluginException("manifest.optionType", where + ": " + Clip(type));
        var allowed = new HashSet<string>(OptionBase);
        if (type == "number") allowed.UnionWith(["min", "max", "step"]);
        if (type is "select" or "multi") allowed.Add("choices");
        foreach (var p in o.EnumerateObject())
            if (!allowed.Contains(p.Name)) throw new PluginException("manifest.unknownField", where + "." + Clip(p.Name));
        Str(o, "label", 120, required: true, where);
        Str(o, "section", 60, required: false, where);

        HashSet<string>? choices = null;
        if (type is "select" or "multi")
        {
            if (!o.TryGetProperty("choices", out var ch) || ch.ValueKind != JsonValueKind.Array || ch.GetArrayLength() is < 1 or > 64)
                throw new PluginException("manifest.badOption", where + ".choices");
            choices = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pair in ch.EnumerateArray())
            {
                if (pair.ValueKind != JsonValueKind.Array || pair.GetArrayLength() != 2
                    || pair[0].ValueKind != JsonValueKind.String || pair[1].ValueKind != JsonValueKind.String
                    || pair[0].GetString()!.Length is 0 or > 64 || pair[1].GetString()!.Length is 0 or > 80
                    || !choices.Add(pair[0].GetString()!))
                    throw new PluginException("manifest.badOption", where + ".choices");
            }
        }
        double? min = null, max = null;
        if (type == "number")
        {
            min = Num(o, "min", where);
            max = Num(o, "max", where);
            if (min is { } lo && max is { } hi && lo > hi) throw new PluginException("manifest.badOption", where + ".min");
            if (o.TryGetProperty("step", out var step)
                && !(step.ValueKind == JsonValueKind.String && step.GetString() == "any")
                && !(step.ValueKind == JsonValueKind.Number && step.GetDouble() > 0 && double.IsFinite(step.GetDouble())))
                throw new PluginException("manifest.badOption", where + ".step");
        }
        if (!o.TryGetProperty("default", out var def)) throw new PluginException("manifest.badOption", where + ".default");
        if (!DefaultFits(type, def, choices, min, max)) throw new PluginException("manifest.badDefault", where);

        foreach (var cond in new[] { "showWhen", "labelWhen" })
        {
            if (!o.TryGetProperty(cond, out var c)) continue;
            if (c.ValueKind != JsonValueKind.Object || !c.TryGetProperty("key", out var ck) || ck.ValueKind != JsonValueKind.String)
                throw new PluginException("manifest.badOption", where + "." + cond);
            var condFields = cond == "showWhen" ? new HashSet<string> { "key", "is", "not", "includesAny" } : ["key", "is", "label"];
            foreach (var p in c.EnumerateObject())
            {
                if (!condFields.Contains(p.Name)) throw new PluginException("manifest.unknownField", where + "." + cond + "." + Clip(p.Name));
                if (p.Value.ValueKind is JsonValueKind.Object) throw new PluginException("manifest.badOption", where + "." + cond);
                if (p.Value.ValueKind == JsonValueKind.String && p.Value.GetString()!.Length > 120)
                    throw new PluginException("manifest.badOption", where + "." + cond);
                if (p.Value.ValueKind == JsonValueKind.Array && (p.Value.GetArrayLength() > 64
                    || p.Value.EnumerateArray().Any(x => x.ValueKind is JsonValueKind.Object or JsonValueKind.Array)))
                    throw new PluginException("manifest.badOption", where + "." + cond);
            }
            if (cond == "labelWhen" && !(c.TryGetProperty("label", out var lbl) && lbl.ValueKind == JsonValueKind.String))
                throw new PluginException("manifest.badOption", where + ".labelWhen");
        }
        return new PluginOption(key, type, o.Clone());
    }

    private static bool DefaultFits(string type, JsonElement d, HashSet<string>? choices, double? min, double? max) => type switch
    {
        "text" => d.ValueKind == JsonValueKind.String && d.GetString()!.Length <= 1000,
        "textarea" => d.ValueKind == JsonValueKind.String && d.GetString()!.Length <= 16000,
        "bool" => d.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "number" => d.ValueKind == JsonValueKind.Number && double.IsFinite(d.GetDouble())
            && (min is null || d.GetDouble() >= min) && (max is null || d.GetDouble() <= max),
        "select" => d.ValueKind == JsonValueKind.String && choices!.Contains(d.GetString()!),
        "multi" => d.ValueKind == JsonValueKind.Array && d.EnumerateArray().All(x => x.ValueKind == JsonValueKind.String && choices!.Contains(x.GetString()!))
            && d.EnumerateArray().Select(x => x.GetString()).Distinct().Count() == d.GetArrayLength(),
        "color" => d.ValueKind == JsonValueKind.String && ColorRegex().IsMatch(d.GetString()!),
        "lines" => (d.ValueKind == JsonValueKind.String && d.GetString()!.Length <= 16000)
            || (d.ValueKind == JsonValueKind.Array && d.GetArrayLength() <= 100
                && d.EnumerateArray().All(x => x.ValueKind == JsonValueKind.String && x.GetString()!.Length <= 200)),
        _ => false,
    };

    private static string? Str(JsonElement e, string name, int max, bool required, string? at = null)
    {
        var where = at is null ? name : at + "." + name;
        if (!e.TryGetProperty(name, out var v))
        {
            if (required) throw new PluginException("manifest.missingField", where);
            return null;
        }
        if (v.ValueKind != JsonValueKind.String) throw new PluginException("manifest.badField", where);
        var s = v.GetString()!;
        if (s.Trim().Length == 0 || s.Length > max || s.Any(char.IsControl)) throw new PluginException("manifest.badField", where);
        return s;
    }

    private static List<string> StrList(JsonElement e, string name, string where, int maxCount, int maxLength)
    {
        if (!e.TryGetProperty(name, out var v)) return [];
        if (v.ValueKind != JsonValueKind.Array || v.GetArrayLength() > maxCount) throw new PluginException("manifest.badField", where);
        var list = new List<string>();
        foreach (var x in v.EnumerateArray())
        {
            if (x.ValueKind != JsonValueKind.String) throw new PluginException("manifest.badField", where);
            var s = x.GetString()!;
            if (s.Length is 0 || s.Length > maxLength || list.Contains(s)) throw new PluginException("manifest.badField", where);
            list.Add(s);
        }
        return list;
    }

    private static int Int(JsonElement e, string name, string at, int min, int max)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var n) || n < min || n > max)
            throw new PluginException("manifest.badField", at + "." + name);
        return n;
    }

    private static double? Num(JsonElement e, string name, string at)
    {
        if (!e.TryGetProperty(name, out var v)) return null;
        if (v.ValueKind != JsonValueKind.Number || !double.IsFinite(v.GetDouble())) throw new PluginException("manifest.badOption", at + "." + name);
        return v.GetDouble();
    }

    /// <summary>A name from the plugin, shortened for a message.</summary>
    internal static string Clip(string s)
    {
        var clean = new string(s.Where(c => !char.IsControl(c)).Take(64).ToArray());
        return clean.Length == 0 ? "?" : clean;
    }

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_]{0,31}\z")] private static partial Regex OptionKeyRegex();
    [GeneratedRegex(@"^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})\z")] private static partial Regex ColorRegex();
    [GeneratedRegex(@"^(?:SEE LICENSE|[A-Za-z0-9.+\-]+(?: (?:AND|OR|WITH) [A-Za-z0-9.+\-]+)*)\z")] private static partial Regex LicenseRegex();
    [GeneratedRegex(@"^https://[A-Za-z0-9.\-]+(?::[0-9]{1,5})?(?:/[^\s<>""']*)?\z")] private static partial Regex HomepageRegex();
}
