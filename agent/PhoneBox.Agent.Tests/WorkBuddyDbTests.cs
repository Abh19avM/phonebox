using Microsoft.Data.Sqlite;
using PhoneBox.Agent;
using Xunit;

/// <summary>
/// The read-only base every WorkBuddy work endpoint stands on. Each test works in its own temporary
/// home, so the real ~/.workbuddy is never opened. What is asserted is the degradation contract: a
/// store that is missing, older, or locked must answer "unavailable" and never throw a path or a
/// SQLite message at the phone.
/// </summary>
public sealed class WorkBuddyDbTests : IDisposable
{
    private readonly string _home = Path.Combine(Path.GetTempPath(), "pb-wbdb-" + Guid.NewGuid());

    public void Dispose()
    {
        try { Directory.Delete(_home, true); } catch (IOException) { }
    }

    private string DbDir => Path.Combine(_home, ".workbuddy");
    private string DbPath => Path.Combine(DbDir, "workbuddy.db");

    private string CreateStore(params (string Name, string Cols)[] tables)
    {
        Directory.CreateDirectory(DbDir);
        using var con = new SqliteConnection("Data Source=" + DbPath);
        con.Open();
        foreach (var (name, cols) in tables)
        {
            using var cmd = con.CreateCommand();
            cmd.CommandText = $"CREATE TABLE {name} ({cols});";
            cmd.ExecuteNonQuery();
        }
        return DbPath;
    }

    [Fact]
    public void MissingFileReportsUnavailableAndNeverOpens()
    {
        Assert.Null(WorkBuddyDb.Path(_home) is { } p && File.Exists(p) ? "exists" : null);
        using var missing = WorkBuddyDb.Open(_home, 5, out var reason);
        Assert.Null(missing);
        Assert.Equal(WorkBuddyDb.Unavailable.Missing, reason);
    }

    [Fact]
    public void OpensReadOnlyWithQueryOnly()
    {
        CreateStore(("sessions", "id TEXT, status TEXT, last_activity_at INTEGER"));
        using var con = WorkBuddyDb.Open(_home, 5, out var reason);
        Assert.NotNull(con);
        Assert.Equal(WorkBuddyDb.Unavailable.None, reason);
        using var cmd = con!.CreateCommand();
        cmd.CommandText = "PRAGMA query_only;";
        Assert.Equal(1L, Convert.ToInt64(cmd.ExecuteScalar()));
        // a write on a query_only connection must be refused, which is the whole point of the handle
        using var write = con.CreateCommand();
        write.CommandText = "CREATE TABLE should_not_exist (x TEXT);";
        Assert.Throws<SqliteException>(() => write.ExecuteNonQuery());
    }

    [Fact]
    public void ProbePassesWhenEveryColumnExists()
    {
        CreateStore(("sessions", "id TEXT, status TEXT, last_activity_at INTEGER, deleted_at INTEGER"));
        using var con = WorkBuddyDb.Open(_home, 5, out _);
        var schema = WorkBuddyDb.Probe(con!, "sessions", "id", "status", "last_activity_at", "deleted_at");
        Assert.True(schema.Usable);
        Assert.Equal(WorkBuddyDb.Unavailable.None, schema.Reason);
    }

    [Fact]
    public void ProbeFailsWhenTableIsAbsent()
    {
        CreateStore(("something_else", "id TEXT"));
        using var con = WorkBuddyDb.Open(_home, 5, out _);
        var schema = WorkBuddyDb.Probe(con!, "sessions", "id");
        Assert.False(schema.Usable);
        Assert.Equal(WorkBuddyDb.Unavailable.NoSuchTable, schema.Reason);
    }

    [Fact]
    public void ProbeFailsWhenColumnIsMissingOnOlderWorkBuddy()
    {
        // an older store has the table but not last_activity_at — the probe must say so before SQL is built
        CreateStore(("sessions", "id TEXT, status TEXT, updated_at INTEGER"));
        using var col = WorkBuddyDb.Open(_home, 5, out _);
        var schema = WorkBuddyDb.Probe(col!, "sessions", "id", "last_activity_at");
        Assert.False(schema.Usable);
        Assert.Equal(WorkBuddyDb.Unavailable.NoSuchColumn, schema.Reason);
    }

    [Fact]
    public void ProbeReportsLockedWhenStoreIsExclusivelyLocked()
    {
        CreateStore(("sessions", "id TEXT, status TEXT"));
        // Open the reader before taking the lock: locking first would make Open() itself fail and the
        // test would pass for the wrong reason. timeout=1 keeps the busy wait short.
        using var con = WorkBuddyDb.Open(_home, 1, out var reason);
        Assert.NotNull(con);
        Assert.Equal(WorkBuddyDb.Unavailable.None, reason);

        // Default journal mode (DELETE) and an EXCLUSIVE transaction: the reader is refused with
        // SQLITE_BUSY, which TableExists used to swallow and misreport as NoSuchTable.
        using var locker = new SqliteConnection("Data Source=" + DbPath + ";Pooling=false");
        locker.Open();
        using (var begin = locker.CreateCommand())
        {
            begin.CommandText = "BEGIN EXCLUSIVE;";
            begin.ExecuteNonQuery();
        }
        try
        {
            var schema = WorkBuddyDb.Probe(con!, "sessions", "id");
            Assert.False(schema.Usable);
            Assert.Equal(WorkBuddyDb.Unavailable.Locked, schema.Reason);
        }
        finally
        {
            using var rollback = locker.CreateCommand();
            rollback.CommandText = "ROLLBACK;";
            rollback.ExecuteNonQuery();
        }
    }

    [Fact]
    public void StampTracksWriteTimeAndLengthAndSeparatesHomes()
    {
        CreateStore(("sessions", "id TEXT"));
        var first = WorkBuddyDb.Stamp(_home);
        Assert.Contains(".workbuddy", first);
        Assert.DoesNotContain("| -", first);

        // the store grew: the stamp must move so a cached reader re-queries
        using (var con = new SqliteConnection("Data Source=" + DbPath))
        {
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "INSERT INTO sessions(id) VALUES('a-longer-row');";
            cmd.ExecuteNonQuery();
        }
        Assert.NotEqual(first, WorkBuddyDb.Stamp(_home));

        // another home with no store cannot collide with this one's stamp
        var other = Path.Combine(Path.GetTempPath(), "pb-wbdb-other-" + Guid.NewGuid());
        try { Assert.Equal("-", WorkBuddyDb.Stamp(other)); }
        finally { try { Directory.Delete(other, true); } catch { } }
    }

    [Fact]
    public void StampMovesWhenWalFileChangesWithoutMainFile()
    {
        CreateStore(("sessions", "id TEXT"));
        var walPath = DbPath + "-wal";
        var beforeWal = WorkBuddyDb.Stamp(_home);

        // WAL mode puts committed writes in the -wal file while the main file's mtime/length barely moves.
        // A stamp that ignores the WAL would stay the same here and a cached reader would go stale.
        File.WriteAllText(walPath, new string('x', 4096));
        var withWal = WorkBuddyDb.Stamp(_home);
        Assert.NotEqual(beforeWal, withWal);

        // a growing WAL must also move the stamp (its own length changed)
        File.WriteAllText(walPath, new string('x', 8192));
        Assert.NotEqual(withWal, WorkBuddyDb.Stamp(_home));

        // a checkpoint that removes the WAL changes the stamp back to the "no wal" form
        File.Delete(walPath);
        Assert.NotEqual(withWal, WorkBuddyDb.Stamp(_home));
        Assert.Contains("wal:none", WorkBuddyDb.Stamp(_home));
    }

    [Fact]
    public void ANonDatabaseFileIsReportedCorruptNotThrown()
    {
        Directory.CreateDirectory(DbDir);
        File.WriteAllText(DbPath, "this is not a sqlite database at all");
        using var con = WorkBuddyDb.Open(_home, 5, out var reason);
        Assert.Null(con);
        Assert.Equal(WorkBuddyDb.Unavailable.Corrupt, reason);
    }
}
