using System.Globalization;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// The OpenCode Go plan usage, from <c>GET https://opencode.ai/inference/go/v1/usage</c> with the API key of the plan.
/// The reply holds one entry per window: <c>rolling</c> (the last five hours), <c>weekly</c> and <c>monthly</c>, each
/// with the share already used (<c>percent</c>), the state of the window (<c>status</c>) and when it starts over
/// (<c>resetsAt</c>, an ISO 8601 time).
/// The key is an OpenCode Go API key, read from the settings or from OPENCODE_GO_API_KEY; it is only read here.
/// </summary>
internal static class OpenCodeQuota
{
    internal const string UsageUrl = "https://opencode.ai/inference/go/v1/usage";
    internal const string KeyVariable = "OPENCODE_GO_API_KEY";

    /// <summary>The windows in the reply: the name of the window and the label on the card.</summary>
    internal static readonly (string Name, string Label, long WindowSec)[] Windows =
    [
        ("rolling", "5-hour", 5 * 3600),
        ("weekly", "Weekly", 7 * 86400),
        ("monthly", "Monthly", 30 * 86400),
    ];

    /// <summary>One reading: the windows and the plan's level.</summary>
    internal readonly record struct Reading(IReadOnlyList<QuotaLimit> Limits, string? Plan, string? Extra);

    /// <summary>The key saved in Settings wins; without one, <paramref name="environment"/> (OPENCODE_GO_API_KEY) is read.</summary>
    internal static string? PickKey(string? saved, Func<string?> environment) =>
        string.IsNullOrWhiteSpace(saved) ? environment() : saved.Trim();

    /// <summary>
    /// The agent's own environment first. On Windows the user's and then the machine's saved variables too, so a key set
    /// with <c>setx</c> is used without restarting the agent.
    /// </summary>
    internal static string? ReadKey()
    {
        var key = Environment.GetEnvironmentVariable(KeyVariable);
        if (string.IsNullOrWhiteSpace(key) && OperatingSystem.IsWindows())
            key = Environment.GetEnvironmentVariable(KeyVariable, EnvironmentVariableTarget.User)
                ?? Environment.GetEnvironmentVariable(KeyVariable, EnvironmentVariableTarget.Machine);
        return string.IsNullOrWhiteSpace(key) ? null : key.Trim();
    }

    /// <summary>
    /// The windows in the reply. A window without a percentage is left out: that is "no data", not zero.
    /// </summary>
    internal static Reading? Parse(string json)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException) { return null; }
        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
            var usage = Prop(doc.RootElement, "usage");
            if (usage is not { ValueKind: JsonValueKind.Object } u) return null;

            var found = new List<QuotaLimit>();
            foreach (var (name, label, windowSec) in Windows)
            {
                var window = Prop(u, name);
                if (window is not { ValueKind: JsonValueKind.Object } w) continue;
                var pct = Num(w, "percent");
                if (pct is not { } p) continue;
                var used = Math.Clamp(p, 0, 100);
                var resets = Str(w, "resetsAt");
                found.Add(new QuotaLimit(label, used, Resets(resets), windowSec,
                    used >= 95 ? "critical" : used >= 80 ? "warning" : "normal"));
            }
            if (found.Count == 0) return null;
            return new Reading(found, null, null);
        }
    }

    /// <summary>The time a window starts over, in milliseconds since the epoch (null when there is none).</summary>
    private static long? Resets(string? iso) =>
        iso is not null && DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind | DateTimeStyles.AssumeUniversal, out var when_) ? when_.ToUnixTimeMilliseconds() : null;

    private static JsonElement? Prop(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) ? v : null;

    private static double? Num(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
            && v.TryGetDouble(out var d) ? d : null;

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() : null;
}
