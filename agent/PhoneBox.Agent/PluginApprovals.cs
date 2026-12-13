using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace PhoneBox.Agent;

/// <summary>What the user approved for one plugin, kept in config.json under <c>plugins</c>: whether it is on, and the
/// hash, version and reads of the files they reviewed. Only <see cref="PluginStore"/> writes it (through
/// <see cref="ConfigStore.UpdatePlugins"/>); every other save keeps the stored value.</summary>
public sealed class PluginApproval
{
    public bool Enabled { get; set; }
    public string Version { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public PluginReads Reads { get; set; } = new();

    public PluginApproval Clone() => new()
    {
        Enabled = Enabled, Version = Version, Sha256 = Sha256,
        Reads = new PluginReads { Push = [.. Reads.Push], State = [.. Reads.State] },
    };
}

public sealed class PluginReads
{
    public List<string> Push { get; set; } = [];
    public List<string> State { get; set; } = [];
}

/// <summary>
/// Reads <c>plugins</c> leniently: an entry that is null, the wrong shape or under a bad id is dropped, and a value that is
/// not an object leaves no approvals, so a hand-edited or damaged section never stops the rest of config.json from
/// loading (a JsonException would lose every setting). A dropped entry only means that plugin must be approved again.
/// </summary>
public sealed partial class PluginApprovalsConverter : JsonConverter<Dictionary<string, PluginApproval>>
{
    // "plugins": null reaches Read too, and reads as no approvals
    public override bool HandleNull => true;

    public override Dictionary<string, PluginApproval> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var result = new Dictionary<string, PluginApproval>(StringComparer.Ordinal);
        if (doc.RootElement.ValueKind != JsonValueKind.Object) return result;
        foreach (var p in doc.RootElement.EnumerateObject())
        {
            if (!PluginIds.ValidId(p.Name) || p.Value.ValueKind != JsonValueKind.Object || result.ContainsKey(p.Name)) continue;
            var v = p.Value;
            var a = new PluginApproval
            {
                Enabled = Prop(v, "enabled") is { ValueKind: JsonValueKind.True },
                Version = Prop(v, "version") is { ValueKind: JsonValueKind.String } ver && PluginIds.ValidSemVer(ver.GetString()) ? ver.GetString()! : "",
                Sha256 = Prop(v, "sha256") is { ValueKind: JsonValueKind.String } sha && ShaRegex().IsMatch(sha.GetString()!) ? sha.GetString()! : "",
            };
            if (Prop(v, "reads") is { ValueKind: JsonValueKind.Object } reads)
            {
                a.Reads.Push = Strings(Prop(reads, "push")).Where(PluginIds.ValidPushPattern).Distinct().Take(PluginManifestParser.MaxPushPatterns).ToList();
                a.Reads.State = Strings(Prop(reads, "state")).Where(PluginIds.StateFields.Contains).Distinct().ToList();
            }
            // an entry that says it is on but names no reviewed files was never approved here
            if (a.Sha256.Length == 0) a.Enabled = false;
            result[p.Name] = a;
        }
        return result;
    }

    private static JsonElement? Prop(JsonElement e, string name)
    {
        foreach (var p in e.EnumerateObject())
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p.Value;
        return null;
    }

    private static IEnumerable<string> Strings(JsonElement? e) => e is { ValueKind: JsonValueKind.Array } a
        ? a.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!)
        : [];

    public override void Write(Utf8JsonWriter writer, Dictionary<string, PluginApproval> value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var (id, a) in value.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            writer.WritePropertyName(id);
            writer.WriteStartObject();
            writer.WriteBoolean("enabled", a.Enabled);
            writer.WriteString("version", a.Version);
            writer.WriteString("sha256", a.Sha256);
            writer.WritePropertyName("reads");
            writer.WriteStartObject();
            writer.WritePropertyName("push");
            writer.WriteStartArray();
            foreach (var s in a.Reads.Push) writer.WriteStringValue(s);
            writer.WriteEndArray();
            writer.WritePropertyName("state");
            writer.WriteStartArray();
            foreach (var s in a.Reads.State) writer.WriteStringValue(s);
            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
    }

    [GeneratedRegex(@"^[0-9a-f]{64}\z")] private static partial Regex ShaRegex();
}
