using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace PhoneBox.Agent;

public sealed partial class SessionMonitor
{
    private const int KiroMaxSessions = 30;
    private const int KiroMaxTitle = 120;
    /// <summary>How often the session folders and the leases are walked again: the pass runs every 2 seconds, and a
    /// new session or lease only has to show up within a few seconds.</summary>
    private const int KiroDiscoveryIntervalMs = 10_000;
    /// <summary>How much of the end of messages.jsonl is read for the live state: tool results can be large, and the
    /// last turn markers, approvals and counters are always near the end.</summary>
    internal const int KiroTailBytes = 512 * 1024;
    /// <summary>A line longer than this is a tool result or a prompt: it is never parsed, only its type is looked at.</summary>
    private const int KiroMaxParsedLine = 64 * 1024;
    private static readonly TimeSpan KiroWindow = TimeSpan.FromHours(3);
    /// <summary>A turn that wrote nothing for this long is not shown as working: Kiro was closed in the middle of it.</summary>
    private static readonly TimeSpan KiroStaleTurn = TimeSpan.FromMinutes(20);

    // per Kiro home: when it is walked again, the session folders found and the leases (session id -> pid)
    private readonly ConcurrentDictionary<string, (long Next, (string Id, string Dir)[] Sessions, IReadOnlyDictionary<string, int> Leases)> _kiroDiscovery = new(StringComparer.OrdinalIgnoreCase);
    // per session folder: what its files say, reused while neither file changes
    private readonly ConcurrentDictionary<string, (string Stamp, bool Titles, KiroParsed Parsed)> _kiroParsed = new(StringComparer.OrdinalIgnoreCase);
    // session id -> session folder of the rows last read, for the conversation
    private volatile IReadOnlyDictionary<string, string> _kiroDirs = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>What the files of a session say about it.</summary>
    internal sealed record KiroParsed(string SessionId, string? Title, string? Model, string Workspace, long Created,
        long LastEvent, bool? TurnMarker, long? TurnStartedAt, bool Waiting, string? LastTool, double? Credits,
        double? ContextPercent, string? Outcome, long LastWrite = 0)
    {
        /// <summary>How long after the last write a log without turn markers still counts as a working turn.</summary>
        internal const long UnmarkedTurnMs = 120_000;

        /// <summary>
        /// Whether a turn is open at <paramref name="now"/>. The turn markers decide when the end of the log has one;
        /// without one, a turn is open while the log is still being written to. That fallback depends on the clock, so
        /// it is worked out on every poll and never kept with the cached parse.
        /// </summary>
        internal bool TurnOpenAt(long now) => TurnMarker ?? (LastWrite > 0 && now - LastWrite < UnmarkedTurnMs);
    }

    /// <summary>The Kiro home: KIRO_HOME when it is set, else ~/.kiro (the IDE and the CLI share it).</summary>
    internal static string KiroHome()
    {
        var env = Environment.GetEnvironmentVariable("KIRO_HOME")?.Trim();
        return string.IsNullOrWhiteSpace(env) ? Path.Combine(Home, ".kiro") : env;
    }

    /// <summary>
    /// Recent Kiro sessions, from <paramref name="kiroHome"/> (or <see cref="KiroHome"/>). Every session has a folder
    /// <c>sessions/&lt;workspace hash&gt;/sess_&lt;id&gt;</c> with its own record (session.json: the title, the model,
    /// the workspace and the times) and its log (messages.jsonl). A running Kiro holds a lease on each session it has
    /// open (<c>session-leases/sess_&lt;id&gt;.lease</c>, with the process id). Only the record and the end of the log
    /// are read: the turn markers, the pending approvals, the last tool's name and the credit and context counters.
    /// No prompt, reply or tool argument goes on the row.
    /// </summary>
    /// <param name="titles">Whether the title Kiro wrote may be shown.</param>
    /// <param name="isAlive">Whether a process still runs; tests give their own.</param>
    internal IEnumerable<AgentSession> ReadKiro(string? kiroHome = null, bool titles = false, Func<int, bool>? isAlive = null)
    {
        // With titles not shared, no title is kept in memory either.
        if (!titles)
            foreach (var (dir, entry) in _kiroParsed)
                if (entry.Parsed.Title is not null) _kiroParsed.TryRemove(dir, out _);

        var home = kiroHome ?? KiroHome();
        var root = Path.Combine(home, "sessions");
        if (!Directory.Exists(root)) { _kiroDirs = new Dictionary<string, string>(StringComparer.Ordinal); return []; }

        var alive = isAlive ?? Alive;
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var (sessions, leases) = KiroDiscover(home, root, now);

        var rows = new List<(AgentSession Row, string Dir)>();
        foreach (var (id, dir) in sessions)
        {
            try
            {
                var leased = leases.TryGetValue(id, out var pid) && alive(pid);
                if (KiroSession(id, dir, titles, now, leased ? pid : null) is { } row) rows.Add((row, dir));
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                log.LogDebug("kiro sessions: {Msg}", ex.Message);
            }
        }

        var shown = rows
            // the ones a running Kiro holds first, then the most recent
            .OrderByDescending(r => r.Row.Pid is not null).ThenByDescending(r => r.Row.Since)
            .Take(KiroMaxSessions).ToList();
        _kiroDirs = shown.ToDictionary(r => r.Row.Id["kiro:".Length..], r => r.Dir, StringComparer.Ordinal);
        return shown.Select(r => r.Row).ToList();
    }

    /// <summary>The folder of a Kiro session the monitor shows now, or null: an id cannot point at some other folder.</summary>
    internal string? KiroSessionDir(string sessionId) => _kiroDirs.GetValueOrDefault(sessionId);

    /// <summary>
    /// The session folders and the leases, found again at most every <see cref="KiroDiscoveryIntervalMs"/>. A folder is
    /// kept when a lease names it or when one of its files was written within <see cref="KiroWindow"/>.
    /// </summary>
    private ((string Id, string Dir)[] Sessions, IReadOnlyDictionary<string, int> Leases) KiroDiscover(string home, string root, long now)
    {
        if (_kiroDiscovery.TryGetValue(home, out var cached) && Environment.TickCount64 < cached.Next) return (cached.Sessions, cached.Leases);

        var leases = KiroLeases(Path.Combine(home, "session-leases"));
        var cutoff = DateTimeOffset.FromUnixTimeMilliseconds(now - (long)KiroWindow.TotalMilliseconds).UtcDateTime;
        var found = new List<(string Id, string Dir)>();
        foreach (var workspace in SafeDirs(root))
            foreach (var dir in SafeDirs(workspace))
            {
                var id = Path.GetFileName(dir);
                if (!id.StartsWith("sess_", StringComparison.Ordinal)) continue;
                var record = Path.Combine(dir, "session.json");
                try
                {
                    if (!File.Exists(record)) continue;
                    var messages = Path.Combine(dir, "messages.jsonl");
                    var written = File.GetLastWriteTimeUtc(record);
                    if (File.Exists(messages) && File.GetLastWriteTimeUtc(messages) > written) written = File.GetLastWriteTimeUtc(messages);
                    if (written <= cutoff && !leases.ContainsKey(id)) continue;
                    found.Add((id, dir));
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

        var sessions = found.ToArray();
        var active = new HashSet<string>(sessions.Select(s => s.Dir), StringComparer.OrdinalIgnoreCase);
        foreach (var gone in _kiroParsed.Keys.Where(k => !active.Contains(k)).ToList()) _kiroParsed.TryRemove(gone, out _);
        _kiroDiscovery[home] = (Environment.TickCount64 + KiroDiscoveryIntervalMs, sessions, leases);
        return (sessions, leases);
    }

    private static IEnumerable<string> SafeDirs(string root)
    {
        string[] dirs;
        try { dirs = Directory.GetDirectories(root); }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
        return dirs;
    }

    /// <summary>The leases: session id -> the process that holds it. A lease file only says who holds a session; its
    /// token is never kept.</summary>
    internal static IReadOnlyDictionary<string, int> KiroLeases(string dir)
    {
        var leases = new Dictionary<string, int>(StringComparer.Ordinal);
        string[] files;
        try { files = Directory.Exists(dir) ? Directory.GetFiles(dir, "sess_*.lease") : []; }
        catch (IOException) { return leases; }
        catch (UnauthorizedAccessException) { return leases; }
        foreach (var file in files)
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("pid", out var p)
                    && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var pid) && pid > 0)
                    leases[Path.GetFileNameWithoutExtension(file)] = pid;
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        }
        return leases;
    }

    /// <summary>Forget every Kiro session that was read, when the Kiro switch is turned off.</summary>
    internal void ClearKiroCache()
    {
        _kiroParsed.Clear();
        _kiroDiscovery.Clear();
        _kiroDirs = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    private AgentSession? KiroSession(string id, string dir, bool titles, long now, int? pid)
    {
        if (KiroParse(dir, titles) is not { } p) return null;
        var sessionId = string.IsNullOrWhiteSpace(p.SessionId) ? id : p.SessionId;
        var running = pid is not null;
        var fresh = now - p.LastEvent < (long)KiroStaleTurn.TotalMilliseconds;
        // Only a session a running Kiro holds can be working or waiting: the log keeps an open turn after Kiro is closed.
        var status = !running ? "idle" : p.Waiting ? "waiting" : p.TurnOpenAt(now) && fresh ? "busy" : "idle";
        var name = KiroName(p.Workspace, sessionId);
        return new AgentSession(
            Id: "kiro:" + sessionId,
            Tool: "kiro",
            Name: p.Title ?? name,
            Project: KiroFolder(p.Workspace) ?? name,
            Status: status,
            WaitingFor: status == "waiting" ? "approval" : null,
            Since: p.LastEvent,
            StartedAt: p.Created,
            Pid: pid,
            Model: p.Model,
            TurnStartedAt: status == "busy" ? p.TurnStartedAt : null,
            Outcome: status == "idle" ? p.Outcome : null,
            LastTool: p.LastTool,
            Title: p.Title,
            UntitledName: name,
            Credits: p.Credits,
            ContextPercent: p.ContextPercent);
    }

    /// <summary>The files of a session, read again only when one of them changed.</summary>
    private KiroParsed? KiroParse(string dir, bool titles)
    {
        var record = new FileInfo(Path.Combine(dir, "session.json"));
        var messages = new FileInfo(Path.Combine(dir, "messages.jsonl"));
        string stamp;
        try
        {
            if (!record.Exists) return null;
            stamp = record.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture) + ":" + record.Length.ToString(CultureInfo.InvariantCulture)
                + "|" + (messages.Exists ? messages.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture) + ":" + messages.Length.ToString(CultureInfo.InvariantCulture) : "-");
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }

        if (_kiroParsed.TryGetValue(dir, out var cached) && cached.Stamp == stamp && cached.Titles == titles) return cached.Parsed;

        KiroParsed? parsed;
        try
        {
            string json;
            using (var fs = new FileStream(record.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(fs, Encoding.UTF8)) json = reader.ReadToEnd();
            var tail = messages.Exists ? KiroTail(messages.FullName) : [];
            var lastWrite = new DateTimeOffset(messages.Exists && messages.LastWriteTimeUtc > record.LastWriteTimeUtc ? messages.LastWriteTimeUtc : record.LastWriteTimeUtc).ToUnixTimeMilliseconds();
            parsed = ParseKiro(json, tail, titles, lastWrite);
        }
        catch (JsonException) { return null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }

        if (parsed is not null) _kiroParsed[dir] = (stamp, titles, parsed);
        return parsed;
    }

    /// <summary>The lines at the end of messages.jsonl (a seek cuts the first one, so it is dropped).</summary>
    internal static IEnumerable<string> KiroTail(string path, int bytes = KiroTailBytes)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var start = Math.Max(0, fs.Length - bytes);
        fs.Seek(start, SeekOrigin.Begin);
        var buf = new byte[fs.Length - start];
        var read = 0;
        while (read < buf.Length) { var n = fs.Read(buf, read, buf.Length - read); if (n <= 0) break; read += n; }
        return Encoding.UTF8.GetString(buf, 0, read).Split('\n').Skip(start > 0 ? 1 : 0).ToList();
    }

    /// <summary>
    /// The record and the end of the log, as one session. The record gives the id, the title, the model, the
    /// workspace and the creation time; the log gives the live state, read in order: a <c>turn_start</c> opens a turn
    /// and a <c>turn_end</c> closes it, a <c>pending_interaction</c> waits for an approval until its
    /// <c>interaction_resolved</c>, the last <c>tool_call</c> names the tool, and <c>session_metadata</c> carries the
    /// credits used (creditSplit) and how full the context is (contextUsage).
    /// </summary>
    internal static KiroParsed? ParseKiro(string recordJson, IEnumerable<string> tail, bool titles, long lastWrite)
    {
        using var doc = JsonDocument.Parse(recordJson);
        var rec = doc.RootElement;
        if (rec.ValueKind != JsonValueKind.Object || KiroStr(rec, "id") is not { Length: > 0 } id) return null;

        var workspace = rec.TryGetProperty("workspacePaths", out var ws) && ws.ValueKind == JsonValueKind.Array
            ? ws.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).FirstOrDefault() ?? ""
            : "";
        var created = KiroTime(KiroStr(rec, "createdAt")) ?? 0;
        var modified = KiroTime(KiroStr(rec, "lastModifiedAt")) ?? created;
        var title = titles ? KiroTitle(KiroStr(rec, "title")) : null;

        bool? open = null;
        long? turnStarted = null;
        var pending = new HashSet<string>(StringComparer.Ordinal);
        string? lastTool = null;
        double? credits = null;
        double? context = null;
        string? outcome = null;
        string? model = null;
        long lastEvent = Math.Max(modified, 0);

        foreach (var line in tail)
        {
            if (line.Length < 20) continue;
            var type = KiroLineType(line);
            if (type is null) continue;
            if (KiroLineTime(line) is { } at && at > lastEvent) lastEvent = at;
            switch (type)
            {
                case "turn_start":
                    open = true;
                    turnStarted = KiroLineTime(line);
                    pending.Clear();
                    outcome = null;
                    break;
                case "turn_end":
                    open = false;
                    pending.Clear();
                    break;
                case "tool_call":
                    if (KiroField(line, "toolName") is { Length: > 0 } tool) lastTool = tool;
                    break;
                case "pending_interaction":
                    if (KiroField(line, "toolCallId") is { Length: > 0 } wait) pending.Add(wait);
                    break;
                case "interaction_resolved":
                    if (KiroField(line, "toolCallId") is { Length: > 0 } done) pending.Remove(done);
                    break;
                case "usage_summary" when line.Length <= KiroMaxParsedLine:
                    if (KiroField(line, "status") is { } status) outcome = status == "success" ? "completed" : status is "cancelled" or "aborted" ? "aborted" : "failed";
                    break;
                case "session_metadata" when line.Length <= KiroMaxParsedLine:
                    KiroMetadata(line, ref credits, ref context);
                    break;
                case "assistant":
                    // the model that answered, when Kiro names one (auto picks it on the server)
                    if (KiroField(line, "reasoningModelId") is { Length: > 0 } m) model = m;
                    break;
            }
        }

        // with no turn marker at the end of the log, KiroParsed.TurnOpenAt falls back on the last write, on every poll
        return new KiroParsed(id, title, KiroModel(KiroStr(rec, "modelId"), model), workspace,
            created, lastEvent, open, turnStarted, pending.Count > 0, lastTool, credits, context, outcome, lastWrite);
    }

    /// <summary>session_metadata: creditSplit (main + delegated + auxiliary credits) and contextUsage (a percentage).</summary>
    private static void KiroMetadata(string line, ref double? credits, ref double? context)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            if (!doc.RootElement.TryGetProperty("payload", out var payload) || payload.ValueKind != JsonValueKind.Object) return;
            var key = KiroStr(payload, "key");
            if (!payload.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.Object) return;
            if (key == "creditSplit")
            {
                double sum = 0;
                var any = false;
                foreach (var part in new[] { "main", "delegated", "auxiliary" })
                    if (value.TryGetProperty(part, out var n) && n.ValueKind == JsonValueKind.Number && n.TryGetDouble(out var d) && double.IsFinite(d) && d >= 0)
                    { sum += d; any = true; }
                if (any) credits = Math.Round(sum, 2);
            }
            else if (key == "contextUsage" && value.TryGetProperty("usagePercentage", out var pct)
                && pct.ValueKind == JsonValueKind.Number && pct.TryGetDouble(out var p) && double.IsFinite(p))
                context = Math.Round(Math.Clamp(p, 0, 100), 1);
        }
        catch (JsonException) { }
    }

    /// <summary>The model to show: the one the session picked, and for "auto" the model that answered when Kiro names
    /// one that is not "auto" too.</summary>
    private static string? KiroModel(string? picked, string? answered)
    {
        static string Clean(string m) => m.StartsWith("qdev::", StringComparison.Ordinal) ? m["qdev::".Length..] : m;
        var a = answered is { Length: > 0 } ? Clean(answered) : null;
        if (picked is not { Length: > 0 } p) return a is null or "auto" ? null : a;
        if (p.Equals("auto", StringComparison.OrdinalIgnoreCase)) return a is { } x && !x.Equals("auto", StringComparison.OrdinalIgnoreCase) ? "Auto (" + x + ")" : "Auto";
        return Clean(p);
    }

    /// <summary>The payload type of a log line, read from its start without parsing the line (a tool result can be megabytes).</summary>
    internal static string? KiroLineType(string line)
    {
        const string marker = "\"payload\":{\"type\":\"";
        var at = line.IndexOf(marker, 0, Math.Min(line.Length, 600), StringComparison.Ordinal);
        if (at < 0) return null;
        var start = at + marker.Length;
        var end = line.IndexOf('"', start);
        return end > start && end - start < 64 ? line[start..end] : null;
    }

    /// <summary>The line's own timestamp (it comes before the payload).</summary>
    private static long? KiroLineTime(string line)
    {
        const string marker = "\"timestamp\":\"";
        var at = line.IndexOf(marker, 0, Math.Min(line.Length, 300), StringComparison.Ordinal);
        if (at < 0) return null;
        var start = at + marker.Length;
        var end = line.IndexOf('"', start);
        return end > start && end - start < 40 ? KiroTime(line[start..end]) : null;
    }

    /// <summary>A short string field of a line, read without parsing it: only for ids, names and statuses, which are
    /// written before any long argument or content.</summary>
    private static string? KiroField(string line, string name)
    {
        var marker = "\"" + name + "\":\"";
        var at = line.IndexOf(marker, StringComparison.Ordinal);
        if (at < 0) return null;
        var start = at + marker.Length;
        var end = line.IndexOf('"', start);
        return end > start && end - start <= 200 ? line[start..end] : null;
    }

    /// <summary>The row's name without a shared title: the workspace folder and a short session id.</summary>
    private static string KiroName(string workspace, string id)
    {
        var folder = KiroFolder(workspace) is { } f ? f + "-" : "";
        var tail = id.Replace("-", "", StringComparison.Ordinal);
        return folder + (tail.Length > 6 ? tail[^6..] : tail);
    }

    private static string? KiroFolder(string workspace) => KiroLeaf(workspace);

    /// <summary>The last part of a path written with \ or / (Kiro writes Windows paths, and the agent may run elsewhere).</summary>
    internal static string? KiroLeaf(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var p = path.Trim().TrimEnd('\\', '/');
        var leaf = p[(p.LastIndexOfAny(['\\', '/']) + 1)..];
        return leaf.Length > 0 ? leaf : null;
    }

    /// <summary>The title Kiro wrote, unless it is the placeholder of a session that has no title yet.</summary>
    private static string? KiroTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return null;
        var t = title.Trim();
        if (t.Equals("New Session", StringComparison.OrdinalIgnoreCase)) return null;
        return t.Length > KiroMaxTitle ? t[..KiroMaxTitle].TrimEnd() + "\u2026" : t;
    }

    private static string? KiroStr(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static long? KiroTime(string? iso) =>
        !string.IsNullOrWhiteSpace(iso) && DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d)
            ? d.ToUnixTimeMilliseconds() : null;
}
