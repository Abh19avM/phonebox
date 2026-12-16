using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhoneBox.Agent;

/// <summary>
/// Reads the end of a Kiro chat from its log, ~/.kiro/sessions/&lt;workspace hash&gt;/sess_&lt;id&gt;/messages.jsonl, for the
/// session details on the phone: the last messages and the last tool calls. Read-only, local, and only used when the
/// user has switched on Settings › Kiro › "Show the conversation on the phone". The same shape as Claude Code's
/// (<see cref="ConversationView"/>), so the phone shows both alike.
/// </summary>
public static partial class KiroTranscript
{
    internal const int TailBytes = 4 * 1024 * 1024;
    internal const int MaxLineChars = 2 * 1024 * 1024;
    internal const int MaxMessages = 30;
    internal const int MaxSteps = 12;
    internal const int MaxTextChars = 4000;

    private sealed record CacheEntry(long Length, DateTime Written, ConversationView View, DateTime Used);
    private static readonly ConcurrentDictionary<string, CacheEntry> Cache = new(StringComparer.OrdinalIgnoreCase);
    internal const int MaxCachedFiles = 8;
    internal const int CacheIdleSeconds = 60;
    internal static bool IsCached(string path) => Cache.ContainsKey(path);

    /// <summary>Drops cached chat text that can no longer be asked for (the session is gone, the setting is off, or
    /// nobody asked for a minute). SessionMonitor calls this on every pass.</summary>
    public static void Trim(IEnumerable<string> shownSessionIds, bool enabled, DateTime? now = null)
    {
        if (Cache.IsEmpty) return;
        var ids = enabled ? shownSessionIds.ToHashSet(StringComparer.Ordinal) : [];
        var t = now ?? DateTime.UtcNow;
        foreach (var (key, entry) in Cache)
        {
            // the folder of messages.jsonl is named after the session
            var id = Path.GetFileName(Path.GetDirectoryName(key) ?? "");
            if (!ids.Contains(id) || (t - entry.Used).TotalSeconds > CacheIdleSeconds) Cache.TryRemove(key, out _);
        }
    }

    [GeneratedRegex("^sess_[A-Za-z0-9-]{8,64}$")]
    private static partial Regex SessionIdPattern();
    [GeneratedRegex("<(EnvironmentContext|HOOK_INSTRUCTION|session_context|system-reminder)>.*?</\\1>", RegexOptions.Singleline)]
    private static partial Regex InjectedBlock();
    [GeneratedRegex("## Included Rules.*</user-rule>\\s*", RegexOptions.Singleline)]
    private static partial Regex IncludedRules();

    /// <summary>
    /// The answer to the phone's request for one session. With the setting off it carries no text at all; otherwise only
    /// a Kiro session the monitor shows is read, from the folder the monitor found it in, so an id cannot be used to
    /// open some other file.
    /// </summary>
    public static object ForPhone(bool enabled, IReadOnlyList<AgentSession> shown, string id, Func<string, string?> folderOf)
    {
        Trim(shown.Where(s => s.Tool == "kiro").Select(s => s.Id["kiro:".Length..]), enabled);
        if (!enabled) return new { enabled = false };
        var live = shown.FirstOrDefault(s => s.Id == id && s.Tool == "kiro");
        var sessionId = live is null ? null : id["kiro:".Length..];
        var dir = sessionId is not null && SessionIdPattern().IsMatch(sessionId) ? folderOf(sessionId) : null;
        var view = dir is null ? Empty : Read(Path.Combine(dir, "messages.jsonl"));
        return new { enabled = true, messages = view.Messages, steps = view.Steps };
    }

    public static ConversationView Read(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return Empty;
            if (Cache.TryGetValue(path, out var hit) && hit.Length == info.Length && hit.Written == info.LastWriteTimeUtc)
            {
                Cache[path] = hit with { Used = DateTime.UtcNow };
                return hit.View;
            }
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var length = fs.Length;
            var start = Math.Max(0, length - TailBytes);
            fs.Seek(start, SeekOrigin.Begin);
            var buf = new byte[length - start];
            var read = 0;
            while (read < buf.Length) { var n = fs.Read(buf, read, buf.Length - read); if (n <= 0) break; read += n; }
            var view = Parse(Encoding.UTF8.GetString(buf, 0, read).Split('\n').Skip(start > 0 ? 1 : 0));
            Cache[path] = new CacheEntry(length, info.LastWriteTimeUtc, view, DateTime.UtcNow);
            foreach (var other in Cache.Keys.Where(k => k != path).Take(Math.Max(0, Cache.Count - MaxCachedFiles))) Cache.TryRemove(other, out _);
            return view;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Empty; }
    }

    private static ConversationView Empty => new([], []);

    /// <summary>
    /// The messages and steps of the log lines: <c>user</c> lines are the prompts, <c>assistant</c> lines with
    /// <c>operationType</c> "Say" are the replies (the "Reasoning" ones are Kiro's notes while it works and are left
    /// out), and a <c>tool_call</c> is a step until the <c>tool_result</c> of the same call arrives.
    /// </summary>
    internal static ConversationView Parse(IEnumerable<string> lines)
    {
        var messages = new List<ConversationMessage>();
        var steps = new List<(string Id, string Tool, string? Detail, long At)>();
        var pending = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            if (line.Length < 20) continue;
            var type = SessionMonitor.KiroLineType(line);
            if (type is not ("user" or "assistant" or "tool_call" or "tool_result" or "turn_end")) continue;
            // these two are handled before the size check: a tool result can be megabytes, and skipping it would
            // leave its step shown as running
            if (type == "tool_result")
            {
                // only the id is needed: no parse
                if (Field(line, "toolCallId") is { } done) pending.Remove(done);
                continue;
            }
            if (type == "turn_end") { pending.Clear(); continue; }
            if (line.Length > MaxLineChars) continue;
            try
            {
                using var doc = JsonDocument.Parse(line);
                var rec = doc.RootElement;
                if (!rec.TryGetProperty("payload", out var p) || p.ValueKind != JsonValueKind.Object) continue;
                var at = Millis(Str(rec, "timestamp"));
                switch (type)
                {
                    case "user":
                        AddUser(Str(p, "content"), p, at);
                        break;
                    case "assistant" when Str(p, "operationType") == "Say":
                        AddAssistant(Str(p, "content"), at);
                        break;
                    case "tool_call" when Str(p, "toolName") is { Length: > 0 } tool:
                        var callId = Str(p, "toolCallId") ?? Guid.NewGuid().ToString("N");
                        steps.Add((callId, Str(p, "title") is { Length: > 0 and <= 60 } title ? title : tool,
                            Detail(tool, p.TryGetProperty("args", out var args) ? args : default), at));
                        pending.Add(callId);
                        break;
                }
            }
            catch (JsonException) { /* a line still being written */ }
        }
        return new ConversationView(
            messages.Skip(Math.Max(0, messages.Count - MaxMessages)).ToList(),
            steps.Skip(Math.Max(0, steps.Count - MaxSteps)).Select(s => new ConversationStep(s.Tool, s.Detail, s.At, pending.Contains(s.Id))).ToList());

        void AddUser(string? text, JsonElement payload, long at)
        {
            text = Clean(text);
            var images = payload.TryGetProperty("images", out var img) && img.ValueKind == JsonValueKind.Array ? img.GetArrayLength() : 0;
            if (text is null && images == 0) return;
            messages.Add(new ConversationMessage("user", text ?? "[image]", at));
            pending.Clear(); // a new message means the turn before it is over
        }
        void AddAssistant(string? text, long at)
        {
            text = Clean(text);
            if (text is null) return;
            // a reply comes in several "Say" lines between tool calls: one message per stretch without a prompt
            if (messages.Count > 0 && messages[^1].Role == "assistant")
                messages[^1] = messages[^1] with { Text = Limit(messages[^1].Text + "\n\n" + text) };
            else messages.Add(new ConversationMessage("assistant", Limit(text), at));
        }
    }

    /// <summary>Drops what Kiro and its hooks add around a prompt (editor context, hook output, steering rules).</summary>
    internal static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = IncludedRules().Replace(text, "");
        text = InjectedBlock().Replace(text, "").Trim();
        return text.Length == 0 ? null : Limit(text);
    }

    private static string Limit(string text) => text.Length > MaxTextChars ? text[..MaxTextChars] + "…" : text;

    /// <summary>Only what says what a step touched: a file name, the program a command starts with, a web host.</summary>
    internal static string? Detail(string tool, JsonElement args)
    {
        if (args.ValueKind != JsonValueKind.Object) return null;
        if (Str(args, "command") is { } command) return ClaudeTranscript.Program(command);
        if (Str(args, "url") is { } url) return Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : null;
        var file = Str(args, "path") ?? Str(args, "targetFile") ?? Str(args, "sourcePath") ?? Str(args, "file_path");
        return SessionMonitor.KiroLeaf(file);
    }

    private static string? Field(string line, string name)
    {
        var marker = "\"" + name + "\":\"";
        var at = line.IndexOf(marker, StringComparison.Ordinal);
        if (at < 0) return null;
        var start = at + marker.Length;
        var end = line.IndexOf('"', start);
        return end > start && end - start <= 200 ? line[start..end] : null;
    }

    private static long Millis(string? iso) =>
        DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t.ToUnixTimeMilliseconds() : 0;

    private static string? Str(JsonElement e, string p) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
