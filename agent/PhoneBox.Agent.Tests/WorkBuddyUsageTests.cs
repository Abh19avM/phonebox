using PhoneBox.Agent;
using Xunit;

/// <summary>
/// The model-name clip the task-usage read shares with the old whole-home card.
/// The whole-home reader itself is gone (the phone asks for one task's own usage
/// through /api/work/usage), so only the clip's behavior is pinned here.
/// </summary>
public sealed class WorkBuddyUsageTests
{
    /// <summary>A custom model's name is free text: one that reads as a local path keeps only its last
    /// segment, control characters are dropped, and "vendor/model" names stay whole.</summary>
    [Theory]
    [InlineData("glm-5.3-flash", "glm-5.3-flash")]
    [InlineData("anthropic/claude-sonnet-4.5", "anthropic/claude-sonnet-4.5")]
    [InlineData(@"C:\Users\yuanl\models\local-q4.gguf", "local-q4.gguf")]
    [InlineData("/home/yuanl/models/local.gguf", "local.gguf")]
    [InlineData("~/models/local.gguf", "local.gguf")]
    [InlineData("D:local", "local")]
    [InlineData("file:///home/yuanl/models/m.gguf", "m.gguf")]
    [InlineData("Users/yuanl/models/m.gguf", "m.gguf")]
    [InlineData("bad\u0007name\n", "badname")]
    public void AModelNameIsANameNotAPath(string raw, string shown) => Assert.Equal(shown, WorkBuddyUsage.Clip(raw));

    [Fact]
    public void ALongModelNameIsClippedWithoutSplittingACharacter()
    {
        Assert.Equal(new string('a', 40) + "…", WorkBuddyUsage.Clip(new string('a', 60)));
        // an emoji straddling the cut is dropped whole rather than halved
        var clipped = WorkBuddyUsage.Clip(new string('a', 39) + "\U0001F600" + "tail");
        Assert.Equal(new string('a', 39) + "…", clipped);
    }
}
