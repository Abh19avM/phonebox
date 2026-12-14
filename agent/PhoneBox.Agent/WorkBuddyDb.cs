using Microsoft.Data.Sqlite;

namespace PhoneBox.Agent;

/// <summary>
/// A read-only handle on WorkBuddy's own SQLite store (~/.workbuddy/workbuddy.db). WorkBuddy owns this
/// database: the handle here must never write, migrate or checkpoint it. Every reader for the phone's
/// work endpoints goes through <see cref="Open"/> and the <see cref="Schema"/> probe, so a store that is
/// missing, locked, or from an older WorkBuddy degrades to "no data" instead of a 500 on the phone.
/// </summary>
internal static class WorkBuddyDb
{
    /// <summary>Why a store could not be read. Distinct codes let a caller log without echoing a path or a
    /// database message to the phone: WorkBuddy is another process, and its trouble is not PhoneBox's.</summary>
    internal enum Unavailable
    {
        None = 0,
        Missing = 1,      // no file: WorkBuddy not installed yet, or no database written yet
        Locked = 2,       // SQLITE_BUSY (5)
        Corrupt = 3,      // SQLITE_CANTOPEN (14) / NOTADB (26) / ERROR (1) on open
        NoSuchTable = 4,  // schema probe: the table a reader needs is not there yet
        NoSuchColumn = 5, // schema probe: an older WorkBuddy lacks a column
        Other = -1,
    }

    /// <summary>What a probe found about the columns a reader needs. A missing table or column is a normal
    /// "WorkBuddy is older than this reader" answer, not an error: the endpoint reports available:false
    /// and the phone shows nothing rather than a stack trace.</summary>
    internal sealed record Schema(bool Usable, Unavailable Reason)
    {
        internal static readonly Schema Ok = new(true, Unavailable.None);
        internal static Schema Bad(Unavailable reason) => new(false, reason);
    }

    /// <summary>The absolute path of WorkBuddy's store for a home, or null when there is no home to look in.</summary>
    internal static string? Path(string? homeDir)
    {
        var home = homeDir ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return home.Length == 0 ? null : System.IO.Path.Combine(home, ".workbuddy", "workbuddy.db");
    }

    /// <summary>
    /// Open a read-only handle with query_only set, following the repository's Hermes pattern. The caller
    /// owns and disposes the connection. A missing or unopenable store answers null with the reason; the
    /// reason code is deliberately a small set so no exception text travels with it.
    /// </summary>
    internal static SqliteConnection? Open(string? homeDir, int timeoutSeconds, out Unavailable reason)
    {
        reason = Unavailable.None;
        var path = Path(homeDir);
        if (path is null || !File.Exists(path)) { reason = Unavailable.Missing; return null; }
        SqliteConnection? connection = null;
        try
        {
            connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Mode = SqliteOpenMode.ReadOnly,
                Cache = SqliteCacheMode.Private,
                Pooling = false,
                DefaultTimeout = timeoutSeconds,
            }.ToString());
            connection.Open();
            using var queryOnly = connection.CreateCommand();
            queryOnly.CommandText = "PRAGMA query_only = 1;";
            queryOnly.ExecuteNonQuery();
            // Open() is lazy: a file that is not a database still opens and even takes query_only, and only
            // the first real read throws. Touch sqlite_master here so a corrupt store is reported at the
            // gate with a small reason code, never as an exception from a reader later.
            using var check = connection.CreateCommand();
            check.CommandText = "SELECT 1 FROM sqlite_master LIMIT 1;";
            check.ExecuteScalar();
            return connection;
        }
        catch (SqliteException e)
        {
            connection?.Dispose();
            reason = e.SqliteErrorCode switch
            {
                5 or 6 => Unavailable.Locked,
                14 or 26 or 1 => Unavailable.Corrupt,
                _ => Unavailable.Other,
            };
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            connection?.Dispose();
            reason = Unavailable.Corrupt;
            return null;
        }
    }

    /// <summary>
    /// Confirm every column a reader is about to select actually exists, using pragma_table_info as the
    /// single source of truth (the schema drifts between WorkBuddy versions, and user_version is 0 here —
    /// the real migration version lives in a separate table). The probe runs before any SQL is built, so a
    /// missing column is logged as "older WorkBuddy" and never mistaken for an empty result set.
    /// </summary>
    internal static Schema Probe(SqliteConnection connection, string table, params string[] columns)
    {
        string[] found;
        try
        {
            if (!TableExists(connection, table)) return Schema.Bad(Unavailable.NoSuchTable);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT name FROM pragma_table_info($t)";
            cmd.Parameters.AddWithValue("$t", table);
            var names = new List<string>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) names.Add(reader.GetString(0));
            found = names.ToArray();
        }
        catch (SqliteException e)
        {
            return Schema.Bad(e.SqliteErrorCode is 5 or 6 ? Unavailable.Locked : Unavailable.Other);
        }
        var set = new HashSet<string>(found, StringComparer.OrdinalIgnoreCase);
        foreach (var col in columns)
            if (!set.Contains(col)) return Schema.Bad(Unavailable.NoSuchColumn);
        return Schema.Ok;
    }

    private static bool TableExists(SqliteConnection connection, string table)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type='table' AND name=$t LIMIT 1";
        cmd.Parameters.AddWithValue("$t", table);
        return cmd.ExecuteScalar() is not null;
    }

    /// <summary>
    /// A change stamp for the store: its write time in UTC ticks plus its length. A reader caches its result
    /// against this stamp and re-reads only when WorkBuddy actually writes. The path is part of the stamp so
    /// two homes with files of the same age and length cannot answer with each other's data (the same rule
    /// WorkBuddyNames and WorkBuddyTitles use for their own caches).
    ///
    /// WorkBuddy may run the store in WAL mode, where committed writes land in workbuddy.db-wal while the main
    /// file's mtime/length barely moves. The write-ahead log is therefore part of the stamp too: when it exists
    /// we fold its own ticks+length in, and a checkpoint that removes it also changes the stamp (wal present vs
    /// absent). Without this, a cached answer could stay stale for the whole time WorkBuddy keeps writing to
    /// the WAL.
    /// </summary>
    internal static string Stamp(string? homeDir)
    {
        var path = Path(homeDir);
        if (path is null) return "-";
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return "-";
            var stamp = path + "|" + info.LastWriteTimeUtc.Ticks + "|" + info.Length;
            var wal = new FileInfo(path + "-wal");
            stamp += wal.Exists
                ? "|wal:" + wal.LastWriteTimeUtc.Ticks + ":" + wal.Length
                : "|wal:none";
            return stamp;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "-"; }
    }
}
