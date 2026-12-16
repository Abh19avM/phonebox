using System.Text;
using System.Text.Json;
using PhoneBox.Agent;
using Xunit;

/// <summary>
/// One WorkBuddy task's own usage, read read-only from that task's transcript. Every test works
/// on a temporary home so the real ~/.workbuddy is never touched. The transcript carries prompt
/// and tool text; the tests assert none of it reaches the summary the phone sees.
/// </summary>
public sealed class WorkBuddyTaskUsageTests : IDisposable
{
    private readonly string _home = Directory.CreateTempSubdirectory("phonebox-wb-taskusage-").FullName;
    private readonly Func<string> _clock;
    private readonly long _cap;
    private const string Today = "2026-12-14";

    public WorkBuddyTaskUsageTests()
    {
        _clock = WorkBuddyTaskUsage.Day;
        _cap = WorkBuddyTaskUsage.MaxFileBytes;
        WorkBuddyTaskUsage.Day = () => Today;
        WorkBuddyTaskUsage.Forget();
    }

    public void Dispose()
    {
        WorkBuddyTaskUsage.Day = _clock;
        WorkBuddyTaskUsage.MaxFileBytes = _cap;
        WorkBuddyTaskUsage.Forget();
        try { Directory.Delete(_home, recursive: true); } catch { }
    }

    /// <summary>Write a transcript under .workbuddy/projects/some-folder/&lt;sid&gt;.jsonl, the
    /// shape WorkBuddy writes: one JSON object per line, assistant turns with rawUsage and a model.</summary>
    private string Write(string sid, params string[] lines)
    {
        var dir = Directory.CreateDirectory(Path.Combine(_home, ".workbuddy", "projects", "a-project")).FullName;
        var path = Path.Combine(dir, sid + ".jsonl");
        File.WriteAllLines(path, lines, Encoding.UTF8);
        return path;
    }

    private static long Ms(string day) =>
        DateTimeOffset.Parse(day + "T12:00:00").ToUnixTimeMilliseconds();

    private static string Turn(string model, long tokens, double credit, string day, string secret = "") =>
        JsonSerializer.Serialize(new
        {
            type = "message", role = "assistant", timestamp = Ms(day),
            providerData = new { model, rawUsage = new { total_tokens = tokens, credit } },
        })
        // WorkBuddy's transcript is JSONL: the secret turn must begin on its own line. Running
        // the two objects together makes the line invalid JSON, so neither is parsed and the old
        // test passed for the wrong reason — no billing turn, hence no secret in the payload.
        + (secret.Length > 0
            ? "\n" + JsonSerializer.Serialize(new { type = "message", role = "user", content = new[] { new { type = "text", text = secret } } })
            : "");

    private WorkBuddyTaskUsageResult Read(string sid, bool enabled = true) =>
        WorkBuddyTaskUsage.Read(sid, enabled, _home, Today);

    [Fact]
    public void GroupsATaskByModelAndByPeriod()
    {
        const string sid = "11111111-1111-4111-8111-111111111111";
        Write(sid,
            Turn("glm-5.3-flash", 1000, 1.5, "2026-12-14"),
            Turn("glm-5.3-flash", 2000, 2.0, "2026-12-03"), // this month, not today
            Turn("deepseek-v4", 400, 0.25, "2026-11-20"),   // all time, not this month
            Turn("glm-5.3-flash", 100, 0.1, "2026-10-01")); // all time, older

        var r = Read(sid);
        Assert.True(r.Enabled); Assert.True(r.Available); Assert.True(r.Found);
        var u = r.Usage!;
        Assert.Equal(1000, u.Today.Tokens);
        Assert.Equal(1.5, u.Today.Credit, 6);
        Assert.Equal(3000, u.Month.Tokens);   // 1000 today + 2000 earlier this month
        Assert.Equal(3500, u.AllTime.Tokens); // all four turns
        Assert.Equal(4, u.AllTime.Calls);
        Assert.Equal(2, u.Models.Count);
        Assert.Equal("glm-5.3-flash", u.Models[0].Name);
        Assert.Equal(3100, u.Models[0].Tokens);
    }

    [Fact]
    public void ATurnWithoutRawUsageIsSkipped()
    {
        const string sid = "22222222-2222-4222-8222-222222222222";
        Write(sid,
            """{"type":"message","role":"assistant","providerData":{"model":"glm"}}""", // no rawUsage
            """{"type":"message","role":"user","content":[{"type":"text","text":"hello"}]}""",
            Turn("glm", 50, 0.1, "2026-12-14"));

        var u = Read(sid).Usage!;
        Assert.Equal(1, u.AllTime.Calls);
        Assert.Equal(50, u.AllTime.Tokens);
    }

    [Fact]
    public void TornLinesAndBadJsonDoNotBreakTheRead()
    {
        const string sid = "33333333-3333-4333-8333-333333333333";
        Write(sid,
            "{this is not json",
            "[]",
            Turn("glm", 10, 0.1, "2026-12-14"),
            "{another torn line");

        var u = Read(sid).Usage!;
        Assert.Equal(10, u.Today.Tokens);
        Assert.Equal(1, u.Models.Count);
    }

    [Fact]
    public void NoTranscriptAnswersFoundFalse()
    {
        var r = Read("44444444-4444-4444-8444-444444444444");
        Assert.True(r.Enabled);
        Assert.True(r.Available);
        Assert.False(r.Found);
        Assert.Null(r.Usage);
    }

    [Fact]
    public void AMissIsRememberedBrieflyAndThenForgotten()
    {
        // A miss walks the whole projects tree under the lock. The history list asks
        // for ids that have no transcript at all; the negative cache keeps that walk
        // from repeating on every request. The clock is a field, so the test can
        // advance it instead of waiting out the TTL.
        var clock = WorkBuddyTaskUsage.NowMs;
        var ttl = WorkBuddyTaskUsage.MissTtlMs;
        try
        {
            var now = 0L;
            WorkBuddyTaskUsage.NowMs = () => now;
            WorkBuddyTaskUsage.MissTtlMs = 60_000;
            const string sid = "4a444444-4444-4444-8444-444444444444";

            // The tree exists so the walk really runs: without it the enumerators
            // below would never be invoked and the cache assertions would pass
            // for the wrong reason.
            Directory.CreateDirectory(Path.Combine(_home, ".workbuddy", "projects"));

            // first miss: one walk, then remembered
            var fileWalkCount = 0;
            var dirWalkCount = 0;
            WorkBuddyTaskUsage.EnumerateFilesInDir = dir => {
                fileWalkCount++;
                return Directory.EnumerateFiles(dir, "*.jsonl", SearchOption.TopDirectoryOnly);
            };
            WorkBuddyTaskUsage.EnumerateSubDirs = dir => {
                dirWalkCount++;
                return Directory.EnumerateDirectories(dir)
                    .Where(sub => (new DirectoryInfo(sub).Attributes & FileAttributes.ReparsePoint) == 0);
            };
            Assert.False(Read(sid).Found);
            var firstFileWalks = fileWalkCount;
            var firstDirWalks = dirWalkCount;
            Assert.True(firstFileWalks + firstDirWalks > 0); // the walk really ran

            // a second request inside the TTL is answered from the memory, not a walk
            Assert.False(Read(sid).Found);
            Assert.Equal(firstFileWalks, fileWalkCount); // the negative cache answered, no walk
            Assert.Equal(firstDirWalks, dirWalkCount);

            // the transcript is created while the miss is still cached: the miss must
            // keep hiding it until the TTL expires, not because of a reset
            Write(sid, Turn("glm", 10, 0.1, Today));

            // immediately before the TTL the cached miss still wins
            now = 59_999;
            Assert.False(Read(sid).Found);
            Assert.Equal(firstFileWalks, fileWalkCount);
            Assert.Equal(firstDirWalks, dirWalkCount);

            // after the TTL the memory is dropped: the tree is walked again, and the
            // transcript created above is found
            now = 60_001;
            var r = Read(sid);
            Assert.True(r.Found);
            Assert.Equal(10, r.Usage!.AllTime.Tokens);
            Assert.True(fileWalkCount > firstFileWalks || dirWalkCount > firstDirWalks); // walked again after expiry
        }
        finally
        {
            WorkBuddyTaskUsage.NowMs = clock;
            WorkBuddyTaskUsage.MissTtlMs = ttl;
            ResetEnumerators();
        }
    }

    private static void ResetEnumerators()
    {
        WorkBuddyTaskUsage.EnumerateFilesInDir =
            dir => Directory.EnumerateFiles(dir, "*.jsonl", SearchOption.TopDirectoryOnly);
        WorkBuddyTaskUsage.EnumerateSubDirs = dir => Directory.EnumerateDirectories(dir)
            .Where(sub => (new DirectoryInfo(sub).Attributes & FileAttributes.ReparsePoint) == 0);
    }

    [Fact]
    public void SwitchOffNeverOpensTheTree()
    {
        const string sid = "55555555-5555-4555-8555-555555555555";
        Write(sid, Turn("glm", 10, 0.1, "2026-12-14"));

        var r = Read(sid, enabled: false);
        Assert.False(r.Enabled);
        Assert.False(r.Available);
        Assert.False(r.Found);
        Assert.Null(r.Usage);
    }

    [Fact]
    public void BadSessionIdIsNotFound()
    {
        Assert.False(Read("../escape").Found);
        Assert.False(Read("folder\\chat").Found);
        Assert.False(Read("").Found);
        Assert.False(Read(null!).Found);
    }

    [Fact]
    public void PromptTextAndPathsNeverReachThePayload()
    {
        const string sid = "66666666-6666-4666-8666-666666666666";
        Write(sid, Turn("glm", 10, 0.1, "2026-12-14", secret: "C:\\Users\\yuanl\\secret-project token=abc123"));

        var result = Read(sid);
        // Prove the billable line really was parsed first: "no secret in the payload" means
        // nothing unless the turn carrying the usage made it into the summary.
        Assert.Equal(10, result.Usage!.AllTime.Tokens);
        var json = JsonSerializer.Serialize(result);
        Assert.DoesNotContain("secret-project", json);
        Assert.DoesNotContain("yuanl", json);
        Assert.DoesNotContain("abc123", json);
    }

    [Fact]
    public void APathLikeModelNameIsClipped()
    {
        const string sid = "77777777-7777-4777-8777-777777777777";
        Write(sid, Turn(@"C:\Users\me\custom-model", 10, 0.1, "2026-12-14"));

        var u = Read(sid).Usage!;
        Assert.Single(u.Models);
        Assert.Equal("custom-model", u.Models[0].Name);
    }

    [Fact]
    public void OnlyTheBusiestModelsReachThePanel()
    {
        const string sid = "88888888-8888-4888-8888-888888888888";
        var lines = Enumerable.Range(0, 9)
            .Select(i => Turn("model" + i, 100 - i, 0.1, "2026-12-14")).ToArray();
        Write(sid, lines);

        var u = Read(sid).Usage!;
        Assert.Equal(WorkBuddyTaskUsage.MaxModels, u.Models.Count);
        Assert.Equal("model0", u.Models[0].Name);
        // even the models left off the list still count toward the period totals
        Assert.Equal(9, u.AllTime.Calls);
    }

    [Fact]
    public void AStubTurnWithOnlyCreditStillCounts()
    {
        const string sid = "99999999-9999-4999-8999-999999999999";
        Write(sid, Turn("glm", 0, 0.75, "2026-12-14"));

        var u = Read(sid).Usage!;
        Assert.Equal(1, u.Today.Calls);
        Assert.Equal(0.75, u.Today.Credit, 6);
    }

    [Fact]
    public void ARealisticTensOfMegabytesTranscriptIsStillRead()
    {
        // A long task's transcript is regularly tens of MB — normal, and the very task whose
        // usage a person wants. With the production cap it must be read, not called unavailable.
        const string sid = "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa";
        // ~20 MB of billable lines, well past the old 16 MB cap, without a fixed giant fixture:
        // write many small turns straight to the stream.
        var dir = Directory.CreateDirectory(Path.Combine(_home, ".workbuddy", "projects", "big")).FullName;
        var path = Path.Combine(dir, sid + ".jsonl");
        var line = Turn("glm", 1, 0.01, "2026-12-14") + "\n";
        var turns = (int)(20L * 1024 * 1024 / Encoding.UTF8.GetByteCount(line));
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var w = new StreamWriter(fs, Encoding.UTF8))
            for (var i = 0; i < turns; i++) w.Write(line);

        var result = Read(sid);
        Assert.True(result.Found);
        Assert.True(result.Available);
        Assert.Equal(turns, result.Usage!.AllTime.Calls);
    }

    [Fact]
    public void AFileBeyondTheCapIsUnavailable()
    {
        const string sid = "bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb";
        Write(sid, Turn("glm", 1, 0.01, "2026-12-14"));
        WorkBuddyTaskUsage.MaxFileBytes = 4; // pin the guard tiny; the fixture is larger

        var result = Read(sid);
        Assert.True(result.Enabled);
        Assert.False(result.Available);
        Assert.Null(result.Usage);
    }

    [Fact]
    public void AReplayedUsageLineIsCountedAgain()
    {
        // WorkBuddy can re-emit a turn. Parse deliberately treats every line as its own turn, so
        // a replayed line is added twice — no dedup by timestamp or content. This pins the
        // line-by-line accumulation; the task total is a different measure from the home-wide
        // card and is not expected to agree with it.
        const string sid = "cccccccc-cccc-4ccc-8ccc-cccccccccccc";
        var line = Turn("glm", 10, 0.1, "2026-12-14");
        Write(sid, line, line);

        var u = Read(sid).Usage!;
        Assert.Equal(2, u.AllTime.Calls);
        Assert.Equal(20, u.AllTime.Tokens);
        Assert.Equal(20, u.Today.Tokens);
    }

    [Fact]
    public void AnOverflowedModelCreditIsSentAsZero()
    {
        // Two billable turns of the same model can each carry a credit near double's
        // ceiling; their sum overflows to +Infinity, and a non-finite number would
        // make the endpoint's JSON invalid. The periods already send 0 for an
        // overflowed credit — a model line must do the same, without touching a
        // valid total. (The model name still reaches the list: it is only the credit
        // that has no finite value to send.)
        const string sid = "ffff0f0f-ffff-4fff-8fff-ffffffffffff";
        Write(sid,
            Turn("glm", 10, 1.5e308, "2026-12-14"),
            Turn("glm", 10, 1.5e308, "2026-12-14"));

        var u = Read(sid).Usage!;
        Assert.Equal(2, u.AllTime.Calls);
        var model = Assert.Single(u.Models);
        Assert.Equal("glm", model.Name);
        Assert.Equal(20, model.Tokens);
        Assert.Equal(0d, model.Credit);
        Assert.Equal(0d, u.AllTime.Credit); // the periods behave the same, as before
        // and the result still serializes: no Infinity anywhere in the JSON
        Assert.DoesNotContain("Infinity", JsonSerializer.Serialize(u));
    }

    [Fact]
    public void ASecondsTimestampIsScaledToMilliseconds()
    {
        // Nothing in a transcript record pins the timestamp's unit. A transcript that
        // writes Unix seconds would otherwise be read as 1970 milliseconds: every turn
        // falls out of today and this month, and the panel claims the task spent
        // nothing. The unit is decided by size, as SessionMonitor's TranscriptStampMs
        // does for the same field elsewhere.
        const string sid = "eeeeeeee-eeee-4eee-8eee-eeeeeeeeeeee";
        var seconds = Ms("2026-12-14") / 1000;
        Write(sid,
            JsonSerializer.Serialize(new
            {
                type = "message", role = "assistant", timestamp = seconds,
                providerData = new { model = "glm", rawUsage = new { total_tokens = 30, credit = 0.3 } },
            }));

        var u = Read(sid).Usage!;
        Assert.Equal(30, u.Today.Tokens);
        Assert.Equal(30, u.Month.Tokens);
        Assert.Equal(30, u.AllTime.Tokens);
        Assert.Equal(1, u.AllTime.Calls);
    }

    [Fact]
    public void AnUnreadableFolderDoesNotHideAnotherFoldersTranscript()
    {
        const string sid = "dddddddd-dddd-4ddd-8ddd-dddddddddddd";
        Write(sid, Turn("glm", 10, 0.1, Today)); // .../projects/a-project/<sid>.jsonl — the readable folder
        var blocked = Directory.CreateDirectory(
            Path.Combine(_home, ".workbuddy", "projects", "blocked")).FullName;

        var realFiles = WorkBuddyTaskUsage.EnumerateFilesInDir;
        var realSubs = WorkBuddyTaskUsage.EnumerateSubDirs;
        try
        {
            // Windows ACLs are unreliable in an elevated test process, so simulate the unreadable
            // folder with hooks: both listings of "blocked" throw, as a denied folder would.
            WorkBuddyTaskUsage.EnumerateFilesInDir = dir =>
                dir.Equals(blocked, StringComparison.OrdinalIgnoreCase)
                    ? throw new UnauthorizedAccessException("simulated")
                    : realFiles(dir);
            WorkBuddyTaskUsage.EnumerateSubDirs = dir =>
                dir.Equals(blocked, StringComparison.OrdinalIgnoreCase)
                    ? throw new IOException("simulated")
                    : realSubs(dir);

            WorkBuddyTaskUsage.Forget(); // rebuild the index under the injected hooks
            var r = Read(sid);

            Assert.True(r.Enabled);
            Assert.True(r.Available);
            Assert.True(r.Found); // the transcript in the readable folder is still found
            Assert.Equal(10, r.Usage!.AllTime.Tokens);
        }
        finally
        {
            WorkBuddyTaskUsage.EnumerateFilesInDir = realFiles;
            WorkBuddyTaskUsage.EnumerateSubDirs = realSubs;
        }
    }
}
