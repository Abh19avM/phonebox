using System.Globalization;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// What one WorkBuddy task cost, for the phone's task-details panel. Unlike the whole-home
/// aggregates in <see cref="WorkBuddyUsage"/>, this reads the task's own transcript — the
/// <c>.jsonl</c> file whose name is the session id — and groups its assistant turns by the
/// model that answered them and by the day they happened. That is the only place the machine
/// records which model a task used: the home-wide <c>byTask</c> aggregate carries totals but
/// no model, and <c>byModel</c> carries models but no task, so neither can answer "what did
/// this task use".
///
/// Only three numbers leave a turn: its total tokens, its credit and its model name. No prompt,
/// no reply, no tool output, no project path — the transcript's text is never copied into the
/// payload. Model names pass through the same path-stripping clip the other usage card uses,
/// so a custom model id cannot smuggle a home folder onto the phone.
/// </summary>
public static class WorkBuddyTaskUsage
{
    private static readonly object Gate = new();

    // The clock behind "today", a field so tests can pin it: a fixture with a hard-coded day
    // would drift one midnight after it was written.
    internal static Func<string> Day { get; set; } = LocalDay;
    internal static string LocalDay() => DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // The projects tree holds one .jsonl per session. A long-running task's transcript is
    // regularly tens of megabytes (a 5e8-token task was 38 MB) — that is normal, not corrupt,
    // and is exactly the task whose usage a person most wants to see. Reading is streamed line
    // by line so memory stays flat regardless of size; the cap is only a guard against a file
    // so large it would stall the API, set generously above any real transcript. A field so
    // tests can pin a small value and exercise the guard without writing a 256 MB fixture.
    internal static long MaxFileBytes { get; set; } = 256 * 1024 * 1024;

    // Only a few model lines fit the panel; the rest are folded into the period totals.
    internal const int MaxModels = 6;

    // Filename -> path index. Built once, and rebuilt only when a lookup misses — a new task
    // creates a new file, and a miss is the signal that the tree moved since the last build.
    private static readonly Dictionary<string, string> Index = new(StringComparer.Ordinal);

    // A miss rebuilds the whole index under the lock, and the history list asks for ids
    // that have no transcript at all (a live chat without a file yet, say) — without a
    // memory, every such request walks the projects tree again for nothing. A negative
    // answer is held briefly: short enough that a transcript created a moment later is
    // found without a long wait, long enough that a burst of misses costs one walk.
    private static readonly Dictionary<string, long> Misses = new(StringComparer.Ordinal);
    internal static long MissTtlMs { get; set; } = 60_000;

    // The clock behind the negative cache, a field so tests can advance it.
    internal static Func<long> NowMs { get; set; } = static () => Environment.TickCount64;

    private readonly record struct Cached(string Stamp, WorkBuddyTaskUsageResult Value);
    private static readonly Dictionary<string, Cached> Cache = new(StringComparer.Ordinal);
    private const int MaxCached = 32;

    /// <summary>Read one task's usage. <paramref name="enabled"/> is the workbuddy.sessions
    /// switch: while it is off the projects tree is not even touched — the "off means forgotten"
    /// privacy promise shared with the history and usage endpoints.</summary>
    public static WorkBuddyTaskUsageResult Read(string? sessionId, bool enabled, string? homeDir = null, string? day = null)
    {
        var today = day ?? Day();
        if (!enabled) return WorkBuddyTaskUsageResult.Disabled;
        // A session id is used as a file name below; refusing anything that could name a
        // different folder keeps this endpoint from reading a chat the caller did not ask for.
        if (!WorkBuddyIds.Usable(sessionId)) return WorkBuddyTaskUsageResult.NotFound;

        var home = homeDir ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (home.Length == 0) return WorkBuddyTaskUsageResult.Unavailable;

        var path = Find(home, sessionId!);
        if (path is null) return WorkBuddyTaskUsageResult.NotFound;

        FileInfo info;
        try
        {
            info = new FileInfo(path);
            if (!info.Exists) { ForgetPath(home, sessionId!, path); return WorkBuddyTaskUsageResult.NotFound; }
            if (info.Length > MaxFileBytes) return WorkBuddyTaskUsageResult.Unavailable;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return WorkBuddyTaskUsageResult.Unavailable;
        }

        var stamp = info.LastWriteTimeUtc.Ticks + "." + info.Length + "." + today;
        var key = home + "|" + sessionId + "|" + today;
        lock (Gate)
        {
            if (Cache.TryGetValue(key, out var hit) && hit.Stamp == stamp) return hit.Value;
        }

        WorkBuddyTaskUsageResult result;
        try
        {
            result = Parse(path, today);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return WorkBuddyTaskUsageResult.Unavailable;
        }

        lock (Gate)
        {
            // Only remember a read that settled: a transcript rewritten mid-read must be read
            // again next time, not cached under the stamp of the bytes before the write.
            var now = new FileInfo(path);
            if (now.Exists && now.LastWriteTimeUtc.Ticks == info.LastWriteTimeUtc.Ticks && now.Length == info.Length)
            {
                if (Cache.Count >= MaxCached) Cache.Clear();
                Cache[key] = new Cached(stamp, result);
            }
        }
        return result;
    }

    // Test-only seams for the directory walk below: making a folder genuinely unreadable on Windows
    // is unreliable (ACLs are often ignored when the process runs elevated), so a test injects an
    // enumerator that throws for one folder. Production uses the real Directory calls.
    internal static Func<string, IEnumerable<string>> EnumerateFilesInDir { get; set; } =
        dir => Directory.EnumerateFiles(dir, "*.jsonl", SearchOption.TopDirectoryOnly);
    internal static Func<string, IEnumerable<string>> EnumerateSubDirs { get; set; } =
        dir => Directory.EnumerateDirectories(dir)
            .Where(sub => (new DirectoryInfo(sub).Attributes & FileAttributes.ReparsePoint) == 0); // skip directory links that could cycle (#1696)

    /// <summary>The transcript of one session, or null when the projects tree holds no such file.
    /// The index is keyed by home so a test's temporary tree cannot answer a lookup for the real one.</summary>
    private static string? Find(string home, string sessionId)
    {
        var root = Path.Combine(home, ".workbuddy", "projects");
        var key = home + "|" + sessionId;
        // The miss, Clear, rebuild and final lookup are one critical section: no other reader
        // (nor Forget/ForgetPath) may observe an index that was emptied but not yet refilled.
        // Enumerating the tree inside the lock costs a little concurrency on a miss, but a miss
        // is rare and a torn index would answer a lookup with the wrong file — or none at all.
        lock (Gate)
        {
            if (Misses.TryGetValue(key, out var missAt)
                && NowMs() - missAt < MissTtlMs) return null; // recently walked, nothing there
            if (Index.TryGetValue(key, out var hit) && File.Exists(hit)) return hit;
            // no entry, or a stale one: rebuild the whole index once and try again
            Index.Clear();
            if (Directory.Exists(root)) IndexTranscripts(root, home);
            // A folder that could not be listed costs only its own transcripts: files from every
            // readable folder were kept, so one unreadable folder cannot hide another's chat.
            if (Index.TryGetValue(key, out var found)) { Misses.Remove(key); return found; }
            if (Misses.Count >= MaxCached) Misses.Clear();
            Misses[key] = NowMs(); // the walk found nothing; remember it for a while
            return null;
        }
    }

    /// <summary>Index the *.jsonl under one folder, then recurse into its children. Each folder is
    /// wrapped on its own so an IOException/UnauthorizedAccessException on one folder skips just that
    /// folder — the way SessionMonitor's DiscoverWorkBuddyTranscripts keeps other folders' chats —
    /// while everything already indexed stays. All writes are under Find's lock, never concurrent.</summary>
    private static void IndexTranscripts(string dir, string home)
    {
        try
        {
            foreach (var file in EnumerateFilesInDir(dir))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                Index[home + "|" + name] = file;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }

        try
        {
            foreach (var sub in EnumerateSubDirs(dir))
                IndexTranscripts(sub, home);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private static void ForgetPath(string home, string sessionId, string path)
    {
        lock (Gate)
        {
            if (Index.TryGetValue(home + "|" + sessionId, out var indexed) && indexed == path)
                Index.Remove(home + "|" + sessionId);
            Misses.Remove(home + "|" + sessionId); // a hit clears the walk's memory too
        }
    }

    /// <summary>Walk the transcript's lines. Each assistant turn can carry a rawUsage object —
    /// WorkBuddy writes the token counts there while the friendlier "usage" field is often null.
    /// A turn's timestamp places it in today / this month / all time; a line that is not JSON or
    /// carries no usage is skipped, the way a partly written transcript is skipped elsewhere.</summary>
    internal static WorkBuddyTaskUsageResult Parse(string path, string today)
    {
        var month = today.Length >= 7 ? today[..7] : today;
        var todayAcc = new Acc();
        var monthAcc = new Acc();
        var allAcc = new Acc();
        var byModel = new Dictionary<string, Acc>(StringComparer.Ordinal);

        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var reader = new StreamReader(fs))
        {
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                if (line.Length == 0) continue;
                JsonDocument doc;
                try { doc = JsonDocument.Parse(line); }
                catch (JsonException) { continue; } // a torn line is not a turn
                using (doc)
                {
                    var root = doc.RootElement;
                    if (root.ValueKind != JsonValueKind.Object) continue;
                    if (!root.TryGetProperty("providerData", out var pd) || pd.ValueKind != JsonValueKind.Object) continue;
                    if (!pd.TryGetProperty("rawUsage", out var raw) || raw.ValueKind != JsonValueKind.Object) continue;

                    var tokens = Count(raw, "total_tokens");
                    var credit = Number(raw, "credit");
                    var name = Str(pd, "model") ?? Str(pd, "requestModelName");
                    // A turn with no tokens and no credit teaches the panel nothing; a turn with
                    // tokens but no name still counts toward the periods, just not a model line.
                    if (tokens <= 0 && credit <= 0) continue;

                    allAcc.Add(tokens, credit);
                    var day = DayOf(root, today);
                    if (day == today) todayAcc.Add(tokens, credit);
                    if (day.StartsWith(month, StringComparison.Ordinal)) monthAcc.Add(tokens, credit);
                    if (name is { Length: > 0 })
                    {
                        // Group by the original name first, then clip for display below,
                        // so two different models whose paths clip to the same last segment
                        // are not merged into one line (#1696).
                        if (!byModel.TryGetValue(name, out var acc)) byModel[name] = acc = new Acc();
                        acc.Add(tokens, credit);
                    }
                }
            }
        }

        // A transcript with no billable turn is still a task we found — it answers with three
        // zero periods and no models, not "unavailable" (that word is for a file we could not read).
        var models = byModel.Select(kv => new WorkBuddyTaskUsageModel(WorkBuddyUsage.Clip(kv.Key), kv.Value.Calls, kv.Value.Tokens,
                double.IsFinite(kv.Value.Credit) ? kv.Value.Credit : 0d)) // like the periods: an overflowed sum is not a number to send
            .OrderByDescending(m => m.Tokens).Take(MaxModels).ToList();
        return new WorkBuddyTaskUsageResult(true, true, true,
            new WorkBuddyTaskUsageSummary(
                todayAcc.Period(), monthAcc.Period(), allAcc.Period(), models));
    }

    /// <summary>The turn's own local date, or the pinned "today" when the timestamp is absent or
    /// absurd. A future clock is not today and must not inflate the day's figure.
    /// <para>The unit is decided by size, the way <see cref="SessionMonitor.TranscriptStampMs"/> does it:
    /// WorkBuddy writes timestamps in Unix milliseconds, but nothing in the record pins the unit, and a
    /// seconds-sized stamp read as milliseconds would file the turn in 1970 — every period but "all
    /// time" would then report it as nothing. The boundary 1e11 is 1973-03-03 read as milliseconds and
    /// 5138 read as seconds, so any real timestamp lands on the right side of it.</para></summary>
    private static string DayOf(JsonElement root, string today)
    {
        if (!root.TryGetProperty("timestamp", out var ts) || ts.ValueKind != JsonValueKind.Number
            || !ts.TryGetInt64(out var raw) || raw <= 0) return today;
        var ms = raw < 100_000_000_000L ? raw * 1000 : raw;
        try
        {
            var dt = DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime;
            return dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        catch (ArgumentOutOfRangeException) { return today; }
    }

    private sealed class Acc
    {
        public long Calls;
        public long Tokens;
        public double Credit;
        public void Add(long tokens, double credit)
        {
            Calls++;
            Tokens = Tokens > long.MaxValue - tokens ? long.MaxValue : Tokens + tokens;
            Credit += credit;
        }
        public WorkBuddyTaskUsagePeriod Period() =>
            new(Calls, Tokens, double.IsFinite(Credit) ? Credit : 0d);
    }

    private static long Count(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) && n >= 0 ? n : 0;

    private static double Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && double.IsFinite(d) && d >= 0 ? d : 0d;

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>Drop cached answers. Tests call this so one fixture's transcript cannot answer a
    /// later fixture that reuses the same temporary home.</summary>
    internal static void Forget()
    {
        lock (Gate) { Cache.Clear(); Index.Clear(); Misses.Clear(); }
    }
}

/// <summary>A task's usage as the endpoint answers it. Enabled false means the WorkBuddy sessions
/// switch is off; Found false means no transcript for that id; Available false means a file we
/// could not read. Only one of those three is ever false in a given answer.</summary>
/// <param name="Enabled">The workbuddy.sessions switch.</param>
/// <param name="Available">The transcript could be read.</param>
/// <param name="Found">A transcript exists for this session id.</param>
/// <param name="Usage">The aggregated numbers, or null when not found/available.</param>
public sealed record WorkBuddyTaskUsageResult(bool Enabled, bool Available, bool Found, WorkBuddyTaskUsageSummary? Usage)
{
    internal static readonly WorkBuddyTaskUsageResult Disabled = new(false, false, false, null);
    internal static readonly WorkBuddyTaskUsageResult Unavailable = new(true, false, false, null);
    internal static readonly WorkBuddyTaskUsageResult NotFound = new(true, true, false, null);
}

/// <param name="Today">This task's calls, tokens and credit today.</param>
/// <param name="Month">This task's calls, tokens and credit this month, today included.</param>
/// <param name="AllTime">This task's calls, tokens and credit over the whole transcript.</param>
/// <param name="Models">The models that answered this task, busiest by tokens first, capped.</param>
public sealed record WorkBuddyTaskUsageSummary(
    WorkBuddyTaskUsagePeriod Today,
    WorkBuddyTaskUsagePeriod Month,
    WorkBuddyTaskUsagePeriod AllTime,
    IReadOnlyList<WorkBuddyTaskUsageModel> Models);

/// <param name="Calls">Assistant turns in the period.</param>
/// <param name="Tokens">Total tokens of those turns, as WorkBuddy counted them.</param>
/// <param name="Credit">WorkBuddy's credit total for those turns.</param>
public sealed record WorkBuddyTaskUsagePeriod(long Calls, long Tokens, double Credit);

/// <param name="Name">The model's name after path-stripping, one line.</param>
/// <param name="Calls">Turns answered by this model in the task.</param>
/// <param name="Tokens">Total tokens answered by this model.</param>
/// <param name="Credit">WorkBuddy's credit total for this model in the task.</param>
public sealed record WorkBuddyTaskUsageModel(string Name, long Calls, long Tokens, double Credit);
