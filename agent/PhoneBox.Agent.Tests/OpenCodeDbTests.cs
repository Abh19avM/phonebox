using Microsoft.Data.Sqlite;
using PhoneBox.Agent;
using Xunit;

/// <summary>
/// OpenCode sessions read from its own database (OpenCode run in a terminal, no background service): a fixture
/// opencode.db with the session and message tables is read, and the mapping to the widget's sessions (busy / idle,
/// outcome, tokens, model, titles only when shared, sub-sessions and archived ones left out) is checked.
/// </summary>
public sealed class OpenCodeDbTests : IDisposable
{
    private readonly long _now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    private readonly string _dir = Directory.CreateTempSubdirectory("pb-opencode-db-").FullName;
    private string DbPath => Path.Combine(_dir, "opencode.db");

    public OpenCodeDbTests()
    {
        OpenCodeDb.ClearCache();
        using var db = Writable();
        db.Exec("""
            CREATE TABLE session (id text PRIMARY KEY, project_id text NOT NULL, parent_id text, directory text NOT NULL,
              title text NOT NULL, model text, tokens_input integer DEFAULT 0, tokens_output integer DEFAULT 0,
              tokens_reasoning integer DEFAULT 0, tokens_cache_read integer DEFAULT 0, tokens_cache_write integer DEFAULT 0,
              time_created integer NOT NULL, time_updated integer NOT NULL, time_compacting integer, time_archived integer)
            """);
        db.Exec("""
            CREATE TABLE message (id text PRIMARY KEY, session_id text NOT NULL, time_created integer NOT NULL,
              time_updated integer NOT NULL, data text NOT NULL)
            """);
        db.Exec("""
            CREATE TABLE part (id text PRIMARY KEY, message_id text NOT NULL, session_id text NOT NULL,
              time_created integer NOT NULL, time_updated integer NOT NULL, data text NOT NULL)
            """);
        db.Exec("CREATE TABLE account (id text PRIMARY KEY, access_token text NOT NULL)");
    }

    private SqliteConnection Writable()
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbPath, Pooling = false }.ToString());
        c.Open();
        return c;
    }

    public void Dispose()
    {
        OpenCodeDb.ClearCache();
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private void Session(string id, long updatedAgo, string dir = "C:/src/app", string? parent = null, bool archived = false,
        string title = "Fix the login form")
    {
        using var db = Writable();
        var parentSql = parent is null ? "NULL" : $"'{parent}'";
        var archivedSql = archived ? "?2" : "NULL";
        db.Exec($$"""
            INSERT INTO session VALUES ('{{id}}', 'p1', {{parentSql}}, '{{dir}}', '{{title}}',
              '{"id":"gpt-6","providerID":"openai"}', 100, 20, 5, 1000, 3, ?1, ?2, NULL, {{archivedSql}})
            """, _now - 3600_000, _now - updatedAgo);
    }

    private void Message(string session, string id, long createdAgo, string json)
    {
        using var db = Writable();
        db.Exec($"INSERT INTO message VALUES ('{id}', '{session}', ?1, ?1, '{json}')", _now - createdAgo);
    }

    private void Part(string session, string message, string id, long updatedAgo)
    {
        using var db = Writable();
        db.Exec($"INSERT INTO part VALUES ('{id}', '{message}', '{session}', ?1, ?1, '{{\"type\":\"tool\"}}')", _now - updatedAgo);
    }

    private AgentSession Only(bool titles = false) => Assert.Single(OpenCodeDb.Read(DbPath, titles: titles, nowMs: _now));

    [Fact]
    public void AnUnfinishedReplyIsBusy()
    {
        Session("ses_aaaaaa111111", 5_000);
        Message("ses_aaaaaa111111", "msg_1", 60_000, """{"role":"user","time":{"created":1}}""");
        Message("ses_aaaaaa111111", "msg_2", 5_000, """{"role":"assistant","time":{"created":1}}""");

        var s = Only();
        Assert.Equal("opencode:ses_aaaaaa111111", s.Id);
        Assert.Equal("opencode", s.Tool);
        Assert.Equal("busy", s.Status);
        Assert.Equal("app", s.Project);
        Assert.Equal("gpt-6", s.Model);
        Assert.Equal(100 + 20 + 1000 + 3, s.TotalTokens);
        Assert.Equal(5, s.ReasoningTokens);
        Assert.Null(s.Outcome);
    }

    [Fact]
    public void AStepThatStoppedForToolsIsStillBusy()
    {
        Session("ses_b", 5_000);
        Message("ses_b", "msg_1", 5_000, """{"role":"assistant","time":{"created":1,"completed":2},"finish":"tool-calls"}""");
        Assert.Equal("busy", Only().Status);
    }

    [Fact]
    public void AFinishedTurnIsIdleAndCompleted()
    {
        Session("ses_c", 5_000);
        Message("ses_c", "msg_1", 5_000, """{"role":"assistant","time":{"created":1,"completed":2},"finish":"stop"}""");
        var s = Only();
        Assert.Equal("idle", s.Status);
        Assert.Equal("completed", s.Outcome);
    }

    [Fact]
    public void AnAbortedOrFailedTurnIsIdleWithItsOutcome()
    {
        Session("ses_d", 5_000);
        Message("ses_d", "msg_1", 5_000, """{"role":"assistant","time":{"created":1},"error":{"name":"MessageAbortedError"}}""");
        Assert.Equal(("idle", "aborted"), (Only().Status, Only().Outcome));

        OpenCodeDb.ClearCache();
        Message("ses_d", "msg_2", 1_000, """{"role":"assistant","time":{"created":1},"error":{"name":"APIError"}}""");
        Assert.Equal(("idle", "failed"), (Only().Status, Only().Outcome));
    }

    [Fact]
    public void AnUnfinishedTurnWithNoWriteForLongIsNotBusy()
    {
        // OpenCode was killed mid-turn: the reply never completes, but nothing is working on it either
        Session("ses_e", 20 * 60_000);
        Message("ses_e", "msg_1", 20 * 60_000, """{"role":"assistant","time":{"created":1}}""");
        Assert.Equal("idle", Only().Status);
    }

    [Fact]
    public void ALongToolRunThatStillWritesItsPartIsBusy()
    {
        // a tool running for twenty minutes rewrites only its part; the session and message rows stay old
        Session("ses_f", 20 * 60_000);
        Message("ses_f", "msg_1", 20 * 60_000, """{"role":"assistant","time":{"created":1}}""");
        Part("ses_f", "msg_1", "prt_1", 30_000);
        Assert.Equal("busy", Only().Status);
    }

    [Fact]
    public void OnlyTheNewestMessageCounts()
    {
        Session("ses_g", 5_000);
        Message("ses_g", "msg_1", 60_000, """{"role":"assistant","time":{"created":1}}""");
        Message("ses_g", "msg_2", 5_000, """{"role":"assistant","time":{"created":1,"completed":2},"finish":"stop"}""");
        Assert.Equal(("idle", "completed"), (Only().Status, Only().Outcome));
    }

    [Fact]
    public void SubSessionsArchivedAndOldSessionsAreLeftOut()
    {
        Session("ses_top", 5_000);
        Session("ses_child", 5_000, parent: "ses_top");
        Session("ses_archived", 5_000, archived: true);
        Session("ses_old", 4 * 3600_000);
        Assert.Equal("opencode:ses_top", Only().Id);
    }

    [Fact]
    public void TheTitleIsReadOnlyWhileTitlesAreShared()
    {
        Session("ses_titled123", 5_000);
        var hidden = Only(titles: false);
        Assert.Null(hidden.Title);
        Assert.Equal("led123", hidden.Name);

        var shown = Only(titles: true);
        Assert.Equal("Fix the login form", shown.Title);
        Assert.Equal("Fix the login form", shown.Name);
    }

    [Fact]
    public void AMissingDatabaseReadsAsNothing() =>
        Assert.Empty(OpenCodeDb.Read(Path.Combine(_dir, "nope.db"), nowMs: _now));
}

internal static class SqliteFixtureExtensions
{
    /// <summary>Runs one statement; parameters bind as ?1, ?2, … in order.</summary>
    internal static void Exec(this SqliteConnection db, string sql, params long[] args)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        for (var i = 0; i < args.Length; i++) cmd.Parameters.AddWithValue("?" + (i + 1), args[i]);
        cmd.ExecuteNonQuery();
    }
}
