using System.Text.Json;
using PhoneBox.Agent;
using Xunit;

/// <summary>The Kiro conversation on the phone, from a session's messages.jsonl.</summary>
public sealed class KiroTranscriptTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pb-kirot-" + Guid.NewGuid(), "sess_53960cfb-5929-4048-956f-8b3204f08a30");
    private const string Id = "sess_53960cfb-5929-4048-956f-8b3204f08a30";

    public KiroTranscriptTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(Path.GetDirectoryName(_dir)!, true); } catch (IOException) { }
    }

    private static string Line(string ts, string payload) =>
        "{\"id\":\"" + Guid.NewGuid() + "\",\"timestamp\":\"" + ts + "\",\"payload\":" + payload + "}";

    private static readonly string[] Sample =
    [
        Line("2026-12-14T14:39:09.888Z", "{\"type\":\"agent_note\",\"content\":\"<session_context>internal</session_context>\"}"),
        Line("2026-12-14T14:39:09.880Z", "{\"type\":\"user\",\"content\":\"revisa el calendario\\n\\n<EnvironmentContext>open files</EnvironmentContext>\",\"documents\":[],\"images\":[]}"),
        Line("2026-12-14T14:39:09.968Z", "{\"type\":\"turn_start\",\"executionId\":\"e1\"}"),
        Line("2026-12-14T14:39:13.721Z", "{\"type\":\"assistant\",\"content\":\"I'm thinking about it\",\"operationType\":\"Reasoning\"}"),
        Line("2026-12-14T14:39:13.899Z", "{\"type\":\"tool_call\",\"toolCallId\":\"t1\",\"toolName\":\"read_file\",\"args\":{\"path\":\"c:\\\\Users\\\\me\\\\Code\\\\CalendarMonitor.cs\"},\"status\":\"pending\",\"title\":\"Read File\"}"),
        Line("2026-12-14T14:39:13.977Z", "{\"type\":\"tool_result\",\"toolCallId\":\"t1\",\"content\":\"file text\"}"),
        Line("2026-12-14T14:39:14.000Z", "{\"type\":\"tool_call\",\"toolCallId\":\"t2\",\"toolName\":\"execute_pwsh\",\"args\":{\"command\":\"git status --short secret-arg\"},\"status\":\"pending\",\"title\":\"Run\"}"),
        Line("2026-12-14T14:39:20.000Z", "{\"type\":\"assistant\",\"content\":\"He revisado el calendario.\",\"operationType\":\"Say\"}"),
        Line("2026-12-14T14:39:21.000Z", "{\"type\":\"assistant\",\"content\":\"Todo listo.\",\"operationType\":\"Say\"}"),
    ];

    private AgentSession Row() => new("kiro:" + Id, "kiro", "phonebox-f08a30", "phonebox", "busy", null, 0, 0);

    [Fact]
    public void PromptsAndRepliesAreShownWithoutInjectedContextOrReasoning()
    {
        var view = KiroTranscript.Parse(Sample);
        Assert.Equal(2, view.Messages.Count);
        Assert.Equal(("user", "revisa el calendario"), (view.Messages[0].Role, view.Messages[0].Text));
        Assert.Equal("assistant", view.Messages[1].Role);
        Assert.Equal("He revisado el calendario.\n\nTodo listo.", view.Messages[1].Text);
        Assert.DoesNotContain(view.Messages, m => m.Text.Contains("thinking") || m.Text.Contains("EnvironmentContext"));
    }

    [Fact]
    public void StepsNameOnlyTheFileOrTheProgramAndTrackWhatIsRunning()
    {
        var view = KiroTranscript.Parse(Sample);
        Assert.Equal(2, view.Steps.Count);
        Assert.Equal(("Read File", "CalendarMonitor.cs", false), (view.Steps[0].Tool, view.Steps[0].Detail, view.Steps[0].Running));
        Assert.Equal("git", view.Steps[1].Detail);
        Assert.True(view.Steps[1].Running); // no result yet
        Assert.DoesNotContain("secret-arg", JsonSerializer.Serialize(view));
    }

    [Fact]
    public void AResultLongerThanAParsedLineStillEndsItsStep()
    {
        // a tool result of several megabytes: its id is read without parsing it, so the step is not left running
        var huge = new string('x', KiroTranscript.MaxLineChars + 1024);
        var view = KiroTranscript.Parse(
        [
            Line("2026-12-14T14:39:13.899Z", "{\"type\":\"tool_call\",\"toolCallId\":\"t9\",\"toolName\":\"read_file\",\"args\":{\"path\":\"big.log\"},\"status\":\"pending\",\"title\":\"Read File\"}"),
            Line("2026-12-14T14:39:15.000Z", "{\"type\":\"tool_result\",\"toolCallId\":\"t9\",\"content\":\"" + huge + "\"}"),
        ]);
        var step = Assert.Single(view.Steps);
        Assert.False(step.Running);
    }

    [Fact]
    public void IncludedRulesAddedToAPromptAreDropped()
    {
        var text = "## Included Rules\n\n  [System-injected rules]\n<user-rule id=x>\n```\nrule\n```\n</user-rule>\n\ngenial, sigue";
        Assert.Equal("genial, sigue", KiroTranscript.Clean(text));
    }

    [Fact]
    public void WithTheSettingOffNoTextIsSent()
    {
        File.WriteAllLines(Path.Combine(_dir, "messages.jsonl"), Sample);
        var json = JsonSerializer.Serialize(KiroTranscript.ForPhone(false, [Row()], "kiro:" + Id, _ => _dir));
        Assert.Equal("{\"enabled\":false}", json);
    }

    [Fact]
    public void OnlyASessionTheMonitorShowsIsRead()
    {
        File.WriteAllLines(Path.Combine(_dir, "messages.jsonl"), Sample);
        var shown = JsonSerializer.Serialize(KiroTranscript.ForPhone(true, [Row()], "kiro:" + Id, _ => _dir));
        Assert.Contains("revisa el calendario", shown);

        var other = JsonSerializer.Serialize(KiroTranscript.ForPhone(true, [Row()], "kiro:sess_00000000-0000-0000-0000-000000000000", _ => _dir));
        Assert.DoesNotContain("revisa", other);
        // the folder comes from the monitor only: an id it does not know opens nothing
        var unknownFolder = JsonSerializer.Serialize(KiroTranscript.ForPhone(true, [Row()], "kiro:" + Id, _ => null));
        Assert.DoesNotContain("revisa", unknownFolder);
    }
}
