using System.Globalization;
using System.Text;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// The usage of the Kiro plan, as the Kiro IDE itself last read it. While it runs, the IDE asks its service for the
/// account's usage limits (GetUsageLimits) about once an hour and writes the answer to its own client log,
/// <c>&lt;Kiro logs&gt;/&lt;session&gt;/window*/exthost/kiro.kiroAgent/q-client.log</c>. PhoneBox only reads that line: nothing is
/// requested from the network, and no sign-in or token of Kiro is opened. The reading is as fresh as the IDE's last
/// check (at most an hour while it runs).
/// </summary>
internal static class KiroQuota
{
    internal const string Command = "\"commandName\":\"GetUsageLimitsCommand\"";
    /// <summary>How much of the end of each client log is read: the IDE logs every call, and the usage call is hourly.</summary>
    internal const int TailBytes = 2 * 1024 * 1024;
    /// <summary>How many of the newest log sessions (one per IDE start) are looked at.</summary>
    internal const int MaxLogSessions = 4;

    /// <summary>One reading: the credits window, the line under it, the plan and when the IDE got it.</summary>
    internal readonly record struct Reading(IReadOnlyList<QuotaLimit> Limits, string? Extra, string? Plan, long FetchedAt);

    /// <summary>Where the Kiro IDE keeps its logs on this system (the VS Code layout under its own name).</summary>
    internal static string DefaultLogsRoot => LogsRoot(
        OperatingSystem.IsWindows(), OperatingSystem.IsMacOS(),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

    internal static string LogsRoot(bool windows, bool macos, string home, string? xdgConfigHome, string windowsAppData)
    {
        var appData = windows ? windowsAppData
            : macos ? Path.Combine(home, "Library", "Application Support")
            : string.IsNullOrWhiteSpace(xdgConfigHome) ? Path.Combine(home, ".config") : xdgConfigHome;
        return Path.Combine(appData, "Kiro", "logs");
    }

    /// <summary>
    /// The newest usage answer in the client logs of the last few IDE starts: the JSON of the log line and the time it
    /// was written. Null when there is none (the IDE has not run here, or not yet asked).
    /// </summary>
    internal static (string Json, long At)? FindLatest(string logsRoot)
    {
        if (!Directory.Exists(logsRoot)) return null;
        string[] sessions;
        try { sessions = Directory.GetDirectories(logsRoot); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }

        (string Json, long At)? best = null;
        // the folders are named after the start time (20261215T170359), so the name orders them
        foreach (var session in sessions.OrderByDescending(Path.GetFileName, StringComparer.Ordinal).Take(MaxLogSessions))
        {
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(session, "q-client.log", SearchOption.AllDirectories).ToList(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
            foreach (var file in files)
            {
                if (LastLine(file) is not { } line) continue;
                if (best is null || line.At > best.Value.At) best = line;
            }
            if (best is not null) break; // the newest start that has a reading is the one to show
        }
        return best;
    }

    /// <summary>
    /// The last complete usage answer in one client log. The IDE may still be writing the newest line, so a line whose
    /// JSON does not parse is skipped and the previous complete one is used.
    /// </summary>
    internal static (string Json, long At)? LastLine(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var start = Math.Max(0, fs.Length - TailBytes);
            fs.Seek(start, SeekOrigin.Begin);
            var buf = new byte[fs.Length - start];
            var read = 0;
            while (read < buf.Length) { var n = fs.Read(buf, read, buf.Length - read); if (n <= 0) break; read += n; }
            var lines = Encoding.UTF8.GetString(buf, 0, read).Split('\n');
            for (var i = lines.Length - 1; i >= 0; i--)
            {
                var line = lines[i];
                if (!line.Contains(Command, StringComparison.Ordinal) || !line.Contains("\"output\":", StringComparison.Ordinal)) continue;
                var brace = line.IndexOf('{');
                if (brace < 0) continue;
                var json = line[brace..].TrimEnd('\r');
                if (!IsCompleteJson(json)) continue;
                var at = LineTime(line[..brace]) ?? new DateTimeOffset(File.GetLastWriteTimeUtc(path)).ToUnixTimeMilliseconds();
                return (json, at);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return null;
    }

    /// <summary>Whether the text is one whole JSON object (a line cut while the IDE writes it is not).</summary>
    private static bool IsCompleteJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException) { return false; }
    }

    /// <summary>The time at the start of a log line ("2026-12-15 18:04:41.848 [info] "), in this computer's zone.</summary>
    internal static long? LineTime(string prefix)
    {
        var text = prefix.Trim();
        var cut = text.IndexOf(" [", StringComparison.Ordinal);
        if (cut > 0) text = text[..cut];
        return DateTime.TryParseExact(text, ["yyyy-MM-dd HH:mm:ss.fff", "yyyy-MM-dd HH:mm:ss"], CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeLocal, out var t) ? new DateTimeOffset(t).ToUnixTimeMilliseconds() : null;
    }

    /// <summary>
    /// The usage answer: <c>output.usageBreakdownList</c> holds one entry per resource (credits), with the usage, the
    /// limit and the reset date; <c>output.subscriptionInfo.subscriptionTitle</c> names the plan. The share used is
    /// usage / limit; without a limit there is no percentage, and that is "no data", not zero.
    /// </summary>
    internal static Reading? Parse(string lineJson, long at)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(lineJson); }
        catch (JsonException) { return null; }
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Object)
                return null;

            var limits = new List<QuotaLimit>();
            string? extra = null;
            if (output.TryGetProperty("usageBreakdownList", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in list.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.Object) continue;
                    var used = Num(entry, "currentUsageWithPrecision") ?? Num(entry, "currentUsage");
                    var cap = Num(entry, "usageLimitWithPrecision") ?? Num(entry, "usageLimit");
                    if (used is not { } u || cap is not { } c || c <= 0) continue;
                    var pct = Math.Clamp(u / c * 100, 0, 100);
                    var reset = Time(Str(entry, "nextDateReset") ?? Str(output, "nextDateReset"));
                    var label = Str(entry, "displayNamePlural") is { Length: > 0 } plural ? plural : "Credits";
                    limits.Add(new QuotaLimit(label, Math.Round(pct, 1), reset, null,
                        pct >= 95 ? "critical" : pct >= 80 ? "warning" : "normal"));
                    // the first entry (credits) gives the line under the card
                    if (extra is null)
                    {
                        extra = Format(u) + " / " + Format(c) + " " + label.ToLowerInvariant();
                        var overages = Num(entry, "currentOveragesWithPrecision") ?? Num(entry, "currentOverages");
                        if (overages is > 0) extra += " · +" + Format(overages.Value) + " overage";
                    }
                }
            }
            var plan = output.TryGetProperty("subscriptionInfo", out var sub) && sub.ValueKind == JsonValueKind.Object
                ? Str(sub, "subscriptionTitle") : null;
            if (limits.Count == 0 && plan is null) return null;
            return new Reading(limits, extra, string.IsNullOrWhiteSpace(plan) ? null : plan.Trim(), at);
        }
    }

    private static string Format(double n) => n.ToString(n >= 100 ? "0" : "0.##", CultureInfo.InvariantCulture);

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static double? Num(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
            && v.TryGetDouble(out var d) && double.IsFinite(d) ? d : null;

    private static long? Time(string? iso) =>
        !string.IsNullOrWhiteSpace(iso) && DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d)
            ? d.ToUnixTimeMilliseconds() : null;
}
