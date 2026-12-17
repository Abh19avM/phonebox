using System.Globalization;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// Kimi for Coding usage, from <c>GET https://api.kimi.com/coding/v1/usages</c>, the documented host of the endpoint,
/// with the Kimi Code API key. The reply holds
/// the windows in <c>usages</c> (<c>limit_5h</c>, <c>limit_7d</c>, <c>limit_month_total</c>: <c>used_ratio</c> and
/// <c>reset_time</c>), or in <c>usage</c> / <c>limits</c> as counts; the plan name is <c>user.membership.level</c>.
/// The key is read from the settings or from KIMI_CODE_API_KEY; it is only read here.
/// </summary>
internal static class KimiQuota
{
    internal const string KeyVariable = "KIMI_CODE_API_KEY";

    internal const string UsageUrl = "https://api.kimi.com/coding/v1/usages";

    /// <summary>One reading: the windows and the plan's level.</summary>
    internal readonly record struct Reading(IReadOnlyList<QuotaLimit> Limits, string? Plan, string? Extra);

    /// <summary>The key saved in Settings wins; without one, <paramref name="environment"/> (KIMI_CODE_API_KEY) is read.</summary>
    internal static string? PickKey(string? saved, Func<string?> environment) =>
        string.IsNullOrWhiteSpace(saved) ? environment() : saved.Trim();

    /// <summary>The agent's own environment first, then on Windows the user's and the machine's saved variables.</summary>
    internal static string? ReadKey() => OperatingSystem.IsWindows()
        ? FirstNonBlank(
            Environment.GetEnvironmentVariable(KeyVariable),
            Environment.GetEnvironmentVariable(KeyVariable, EnvironmentVariableTarget.User),
            Environment.GetEnvironmentVariable(KeyVariable, EnvironmentVariableTarget.Machine))
        : FirstNonBlank(Environment.GetEnvironmentVariable(KeyVariable));

    /// <summary>The first value that is not blank, trimmed; blank values are skipped like an unset one.</summary>
    internal static string? FirstNonBlank(params string?[] values)
    {
        foreach (var value in values)
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        return null;
    }

    /// <summary>
    /// The windows in the reply: the pools first (ratios), then the count details of "limits" and "usage" when a pool
    /// is missing. A window without a number is left out: that is "no data", not zero.
    /// </summary>
    internal static Reading? Parse(string json)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException) { return null; }
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            var pools = Prop(root, "usages") is { ValueKind: JsonValueKind.Object } p ? p : (JsonElement?)null;
            var limits = Prop(root, "limits") is { ValueKind: JsonValueKind.Array } arr ? arr : (JsonElement?)null;
            var usage = Prop(root, "usage") is { ValueKind: JsonValueKind.Object } u ? u : (JsonElement?)null;

            var found = new List<QuotaLimit>();
            Add(found, Pool(pools, "limit_5h", "5-hour", 5 * 3600)
                ?? Detail(FirstLimitDetail(limits), "5-hour", 5 * 3600));
            Add(found, Pool(pools, "limit_7d", "Weekly", 7 * 86400)
                ?? Detail(usage, "Weekly", 7 * 86400));
            Add(found, Pool(pools, "limit_month_total", "Monthly", 30 * 86400));
            if (found.Count == 0) return null;
            return new Reading(found, PlanName(root), null);
        }
    }

    private static void Add(List<QuotaLimit> found, QuotaLimit? limit)
    {
        if (limit is not null) found.Add(limit);
    }

    private static QuotaLimit? Pool(JsonElement? pools, string name, string label, long windowSec)
    {
        if (pools is not { } all || Prop(all, name) is not { ValueKind: JsonValueKind.Object } pool) return null;
        if (Num(pool, "used_ratio") is not { } ratio || !double.IsFinite(ratio) || ratio < 0) return null;
        var used = Math.Clamp(ratio * 100, 0, 100);
        return new QuotaLimit(label, used, Resets(Str(pool, "reset_time")), windowSec,
            used >= 95 ? "critical" : used >= 80 ? "warning" : "normal");
    }

    private static JsonElement? FirstLimitDetail(JsonElement? limits)
    {
        if (limits is not { } all) return null;
        foreach (var item in all.EnumerateArray())
            if (item.ValueKind == JsonValueKind.Object && Prop(item, "detail") is { ValueKind: JsonValueKind.Object } detail)
                return detail;
        return null;
    }

    /// <summary>A count window: "used" of "limit", or "remaining" of "limit"; the ratio is the share used.</summary>
    private static QuotaLimit? Detail(JsonElement? detail, string label, long windowSec)
    {
        if (detail is not { ValueKind: JsonValueKind.Object } d) return null;
        if (Int(d, "limit") is not { } limit || limit <= 0) return null;
        int used;
        if (Int(d, "used") is { } u && u >= 0) used = u;
        else if (Int(d, "remaining") is { } r && r >= 0) used = limit - r;
        else return null;
        var pct = Math.Clamp(used * 100.0 / limit, 0, 100);
        return new QuotaLimit(label, pct, Resets(Str(d, "reset_time") ?? Str(d, "resetTime") ?? Str(d, "reset_at") ?? Str(d, "resetAt")), windowSec,
            pct >= 95 ? "critical" : pct >= 80 ? "warning" : "normal");
    }

    /// <summary>The plan name from the membership level; unknown levels are kept as they are.</summary>
    internal static string? PlanName(JsonElement root)
    {
        var level = Prop(Prop(Prop(root, "user"), "membership"), "level") is { ValueKind: JsonValueKind.String } l ? l.GetString()?.Trim() : null;
        if (string.IsNullOrEmpty(level) || level == "LEVEL_UNSPECIFIED") return null;
        var version = Str(root, "version");
        if (version is not null && version != "GOODS_VERSION_V1") return level;
        return level switch
        {
            "LEVEL_FREE" => "Adagio",
            "LEVEL_TRIAL" => "Andante",
            "LEVEL_BASIC" => "Moderato",
            "LEVEL_INTERMEDIATE" => "Allegretto",
            "LEVEL_ADVANCED" => "Allegro",
            _ => level,
        };
    }

    private static long? Resets(string? iso) =>
        iso is not null && DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind | DateTimeStyles.AssumeUniversal, out var when_) ? when_.ToUnixTimeMilliseconds() : null;

    private static JsonElement? Prop(JsonElement? e, string name) =>
        e is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(name, out var v) ? v : null;

    private static double? Num(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
            && v.TryGetDouble(out var d) && double.IsFinite(d) ? d : null;

    private static int? Int(JsonElement e, string name)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i)) return i;
        if (v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s)) return s;
        return null;
    }

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() : null;
}
