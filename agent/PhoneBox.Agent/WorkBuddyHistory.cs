using Microsoft.Data.Sqlite;

namespace PhoneBox.Agent;

/// <summary>One row of a WorkBuddy chat's recent history, for the phone's fold-out section beside the live
/// sessions. Only the fields that answer "did something fail while I was away" leave here: an id shaped
/// like a live session's, a server-normalized status, the last-activity time and the title switch's word.
/// No cwd, no workspace path, no prompt text, no updatedAt — the field that would let a later sort silently
/// order by a bookkeeping timestamp instead of when the chat last did anything.</summary>
/// <param name="Id">"workbuddy:" + the session id, the same shape a live row carries so the phone can dedupe.</param>
/// <param name="Status">One of completed | failed | stopped | unfinished | unknown. Never "busy": the live
/// transition code keys on that word and a history row must not trip it.</param>
/// <param name="Since">last_activity_at as server epoch ms, the clock the phone draws relative time against.</param>
/// <param name="Title">The chat's title, or null when titles are not shared (or the snapshot has none).</param>
public readonly record struct WorkBuddyHistoryRow(string Id, string Status, long Since, string? Title);

/// <summary>The result of a history read. A reader never throws at the phone: a missing store, an old
/// schema or a bad parameter all come back as a shape, and the endpoint turns BadParameter into HTTP 400.</summary>
public sealed record WorkBuddyHistoryResult(
    bool Enabled,
    bool Available,
    long Now,
    int Total,
    IReadOnlyList<WorkBuddyHistoryRow> Items,
    string? Next,
    bool BadParameter)
{
    internal static WorkBuddyHistoryResult Disabled(long now) => new(false, false, now, 0, [], null, false);
    internal static WorkBuddyHistoryResult Unavailable(long now) => new(true, false, now, 0, [], null, false);
    internal static WorkBuddyHistoryResult Invalid(long now) => new(true, false, now, 0, [], null, true);
}

/// <summary>
/// Recent WorkBuddy sessions, read read-only from ~/.workbuddy/workbuddy.db for the phone's history
/// fold-out. The window is always on last_activity_at, never updated_at (which is sync bookkeeping and
/// would pull in week-old chats). Statuses are lower-cased and folded to five outbound values with an
/// unknown fallback, so a new WorkBuddy status cannot leak a raw word to the phone or masquerade as busy.
/// Every page is the same fixed size — there is no caller-supplied limit that could turn this into a dump.
/// </summary>
public static class WorkBuddyHistory
{
    /// <summary>Page size is a constant, never a query parameter: a ?limit= would make this a dump endpoint.</summary>
    internal const int PageSize = 20;

    private const int CacheSeconds = 45;
    // the windows are fixed; anything else is a parameter error, not a silent fallback to the default
    private static readonly Dictionary<string, long> Windows = new(StringComparer.Ordinal)
    {
        ["d1"] = 24L * 3600 * 1000,
        ["d7"] = 7L * 24 * 3600 * 1000,
        ["d30"] = 30L * 24 * 3600 * 1000,
        // "all" is handled as no lower bound, not a very large one: a fixed large window would still
        // drop a chat whose clock is set far in the past, which "all" promises not to do.
        ["all"] = -1,
    };

    private static readonly object Gate = new();
    // one cached page per (home, window, beforeMs, beforeId, stamp, titles). Keyed by the store stamp so a
    // WorkBuddy write invalidates it, and bounded so a phone paging through months cannot grow it forever.
    private const int MaxCached = 64;
    private static readonly Dictionary<string, (string Stamp, DateTime Fetched, WorkBuddyHistoryResult Value)> Cache = new(StringComparer.Ordinal);
    // Bumped by Forget() under Gate. A read captures it before querying and only publishes its page if it is
    // still current, so a settings change during the query cannot be resurrected by a late cache write.
    private static long CacheGeneration;

    // Injectable so tests can pin "now" without depending on the machine's clock.
    internal static Func<long> Now { get; set; } = () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    // Test-only hooks. Production leaves them null. OnGenerationCaptured fires after a read has captured the
    // generation and before it queries, letting a test simulate a settings flip (Forget) mid-flight without
    // depending on sleeps or real concurrency.
    internal static Action? OnGenerationCaptured { get; set; }
    internal static int CacheCount { get { lock (Gate) return Cache.Count; } }
    internal static long Generation { get { lock (Gate) return CacheGeneration; } }

    /// <summary>Read one page. <paramref name="enabled"/> is the workbuddy.sessions switch: while it is off
    /// the store is not even opened, which is the "off means forgotten" privacy promise.</summary>
    /// <param name="window">d1 | d7 | d30 | all (default d30 at the endpoint).</param>
    /// <param name="beforeMs"/><param name="beforeId">Keyset cursor; both or neither.</param>
    /// <param name="titles">Whether WorkBuddy's own chat titles may be shown (shareSessionTitles switch).</param>
    /// <param name="nowMs">The server clock for the window cutoff and the response's "now".</param>
    /// <param name="capturedGeneration">A generation captured by the caller before reading the Sessions
    /// setting, so a concurrent Forget() between the setting read and this method invalidates the cache.
    /// When null the generation is captured here instead (the test helper path).</param>
    public static WorkBuddyHistoryResult Read(
        string? window, long? beforeMs, string? beforeId,
        bool enabled, bool titles, string? homeDir = null, long? nowMs = null,
        long? capturedGeneration = null)
    {
        var now = nowMs ?? Now();

        // Capture the generation before the enabled check. When the caller has already read the Sessions
        // setting and passed it as `enabled`, a concurrent Forget() between the setting read and this
        // method would bump CacheGeneration; capturing now (or using the caller's capturedGeneration)
        // means the publish step detects the mismatch and does not backfill a stale cache entry.
        long generation;
        lock (Gate) { generation = capturedGeneration ?? CacheGeneration; }

        if (!enabled)
        {
            // "off means forgotten": a page cached while the switch was on must not survive the flip.
            Forget();
            return WorkBuddyHistoryResult.Disabled(now);
        }
        if (!TryWindow(window, out var span)) return WorkBuddyHistoryResult.Invalid(now);
        if ((beforeMs.HasValue) != (!string.IsNullOrEmpty(beforeId)))
            return WorkBuddyHistoryResult.Invalid(now);
        // a cursor id becomes a bound parameter, never SQL text, but it still has to be a name WorkBuddy
        // could have minted: refusing an unusable id keeps this endpoint from naming another session.
        if (beforeId is { } bid && !WorkBuddyIds.Usable(bid)) return WorkBuddyHistoryResult.Invalid(now);

        var stamp = WorkBuddyDb.Stamp(homeDir);
        var key = (homeDir ?? "") + "|" + window + "|" + beforeMs + "|" + beforeId + "|" + titles;
        lock (Gate)
        {
            if (Cache.TryGetValue(key, out var hit)
                && hit.Stamp == stamp
                && (DateTime.UtcNow - hit.Fetched).TotalSeconds < CacheSeconds)
                return hit.Value;
        }
        OnGenerationCaptured?.Invoke();

        WorkBuddyHistoryResult result;
        using var con = WorkBuddyDb.Open(homeDir, 5, out var why);
        if (con is null)
        {
            result = WorkBuddyHistoryResult.Unavailable(now);
        }
        else
        {
            result = Query(con, window!, span, beforeMs, beforeId, titles, now);
        }

        // Only successful reads are cached. Caching Unavailable would pin a transient lock or a busy
        // WorkBuddy write for the full TTL; a failed read must be retried on the next request.
        // The enabled guard stops a read that was in flight when the switch flipped off from backfilling;
        // the generation check also drops it when Forget() ran any time between capture and publish.
        // Note: query_only=1 prevents writes to the database itself, but SQLite may still maintain WAL
        // sidecar files (workbuddy.db-wal / -shm) when another process has an open WAL transaction.
        if (enabled && result.Available)
        {
            lock (Gate)
            {
                if (generation != CacheGeneration) return result;
                if (Cache.Count >= MaxCached) Cache.Clear();
                Cache[key] = (stamp, DateTime.UtcNow, result);
            }
        }
        return result;
    }

    private static bool TryWindow(string? window, out long span)
    {
        if (window is null) { span = Windows["d30"]; return true; }
        return Windows.TryGetValue(window, out span);
    }

    private static WorkBuddyHistoryResult Query(
        SqliteConnection con, string window, long span, long? beforeMs, string? beforeId,
        bool titles, long now)
    {
        // A store without is_playground is a perfectly good store: this reader never filters on it.
        var schema = WorkBuddyDb.Probe(con, "sessions",
            "id", "status", "last_activity_at", "deleted_at");
        if (!schema.Usable) return WorkBuddyHistoryResult.Unavailable(now);

        // title is optional in the SELECT: an older store lacking it still answers, just without titles
        var hasTitle = WorkBuddyDb.Probe(con, "sessions", "title").Usable;

        var cutoff = span < 0 ? long.MinValue : now - span;
        var windowWhere = "COALESCE(deleted_at, 0) <= 0 AND last_activity_at >= $cutoff";
        var where = windowWhere;
        if (beforeMs.HasValue)
            where += " AND (last_activity_at < $beforeMs OR (last_activity_at = $beforeMs AND id < $beforeId))";

        // never name the title column unless both the store has it and the titles switch allows it: an off
        // switch must not read that column at all ("off means forgotten"), not merely drop it after reading.
        var sql = $"SELECT id, status, last_activity_at{((titles && hasTitle) ? ", title" : ", NULL AS title")} "
                + $"FROM sessions WHERE {where} "
                + "ORDER BY last_activity_at DESC, id DESC LIMIT $page";
        var rows = new List<WorkBuddyHistoryRow>();
        try
        {
            // Deferred, not IMMEDIATE: Open() sets query_only=1 and this handle must never write. A plain
            // BEGIN gives the page and the COUNT one snapshot without trying to take a write lock.
            using var tx = con.BeginTransaction(deferred: true);

            using (var cmd = con.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("$cutoff", cutoff);
                cmd.Parameters.AddWithValue("$page", PageSize + 1);
                if (beforeMs.HasValue)
                {
                    cmd.Parameters.AddWithValue("$beforeMs", beforeMs.Value);
                    cmd.Parameters.AddWithValue("$beforeId", beforeId!);
                }
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var id = reader.GetString(0);
                    var status = Fold(reader.IsDBNull(1) ? null : reader.GetString(1));
                    var since = reader.GetInt64(2);
                    string? title = null;
                    if (titles && hasTitle && !reader.IsDBNull(3)) title = Clip(reader.GetString(3));
                    rows.Add(new WorkBuddyHistoryRow("workbuddy:" + id, status, since, title));
                }
            } // reader is closed before the COUNT runs on the same connection

            // Total is the count of surviving rows in the whole window, not the page count and not the count
            // from the cursor. The phone keeps loaded ids and uses remain = max(0, total - loaded), so a "more"
            // button disappears on the last page even when pages overlap — a count from the cursor would make
            // "more" depend on how many rows this particular page returned.
            var total = Count(con, tx, windowWhere, cutoff);
            tx.Commit();

            // Read up to PageSize + 1 rows. If we got PageSize + 1, there is at least one more page:
            // emit a cursor from the PageSize-th row and drop the extra row from the result. A page
            // of exactly PageSize rows with nothing after it must return Next = null, so the phone
            // does not follow a cursor into an empty page.
            string? next = null;
            if (rows.Count > PageSize)
            {
                next = "m:" + rows[PageSize - 1].Since + ":" + rows[PageSize - 1].Id["workbuddy:".Length..];
                rows.RemoveAt(PageSize);
            }
            return new WorkBuddyHistoryResult(true, true, now, total, rows, next, false);
        }
        catch (SqliteException)
        {
            // Anything that fails — beginning the transaction, the page, the COUNT or the commit — must
            // degrade to Unavailable. Never hand the phone a success carrying a swallowed zero total.
            return WorkBuddyHistoryResult.Unavailable(now);
        }
    }

    private static int Count(SqliteConnection con, SqliteTransaction tx, string windowWhere, long cutoff)
    {
        using var cmd = con.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = $"SELECT COUNT(*) FROM sessions WHERE {windowWhere}";
        cmd.Parameters.AddWithValue("$cutoff", cutoff);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static string Clip(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return "";
        return title.Length > 80 ? title[..80] + "…" : title;
    }

    /// <summary>lower() first — 52 Completed and 7 Failed rows would otherwise be missed — then fold to the
    /// five outbound words with unknown as the fallback. "busy" is never emitted: the live notifyTransitions
    /// code keys on it and a history row must not trip a toast. active/working/pending mean "not recorded as
    /// ended", not "running now", so they land on unfinished.</summary>
    private static string Fold(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return "unknown";
        return raw.ToLowerInvariant() switch
        {
            "completed" => "completed",
            "error" or "failed" => "failed",
            "terminated" or "cancelled" or "canceled" => "stopped",
            "active" or "working" or "pending" or "in_progress" => "unfinished",
            "archived" => "unknown", // archived rows are still listed but carry no live state
            _ => "unknown",
        };
    }

    /// <summary>Drop cached results. Tests call this so a temporary store from one fixture cannot answer a
    /// later fixture with the same home path; production never needs it (the stamp already invalidates).</summary>
    internal static void Forget()
    {
        lock (Gate)
        {
            Cache.Clear();
            CacheGeneration++;
        }
    }
}
