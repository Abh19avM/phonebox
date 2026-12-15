using PhoneBox.Agent;
using Xunit;

/// <summary>
/// The Windows CPU temperature loop's choice between LibreHardwareMonitor and MSI Afterburner, and its waits.
/// </summary>
public sealed class CpuSensorScheduleTests
{
    private static readonly DateTime Start = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>A schedule whose LibreHardwareMonitor just went down at <see cref="Start"/>.</summary>
    private static CpuSensorSchedule Down()
    {
        var schedule = new CpuSensorSchedule();
        for (var i = 1; i < SystemMonitor.LhmKeepFailures; i++) Assert.False(schedule.LhmFailed(Start));
        Assert.True(schedule.LhmFailed(Start));
        return schedule;
    }

    [Fact]
    public void LibreHardwareMonitorUpIsAskedEveryTwoSecondsAndAfterburnerIsNotRead()
    {
        var schedule = new CpuSensorSchedule();
        Assert.True(schedule.AskLhm(Start));
        schedule.LhmAnswered();
        Assert.False(schedule.LhmDown);
        Assert.True(schedule.AskLhm(Start));
        Assert.Equal(CpuSensorSchedule.Fast, schedule.Delay(Start, afterburnerRead: false));
    }

    [Fact]
    public void ASlowAnswerNowAndThenKeepsLibreHardwareMonitor()
    {
        var schedule = new CpuSensorSchedule();
        Assert.False(schedule.LhmFailed(Start));
        Assert.False(schedule.LhmDown);
        Assert.Equal(CpuSensorSchedule.Fast, schedule.Delay(Start, afterburnerRead: false));
        schedule.LhmAnswered();
        // the count starts over after an answer
        for (var i = 1; i < SystemMonitor.LhmKeepFailures; i++) Assert.False(schedule.LhmFailed(Start));
        Assert.False(schedule.LhmDown);
    }

    [Fact]
    public void LibreHardwareMonitorDownGivesAnAfterburnerReadEveryTwoSeconds()
    {
        var schedule = Down();
        Assert.True(schedule.LhmDown);
        Assert.Equal(CpuSensorSchedule.Fast, schedule.Delay(Start, afterburnerRead: true));
        Assert.False(schedule.AskLhm(Start + TimeSpan.FromSeconds(2)));
        Assert.False(schedule.AskLhm(Start + TimeSpan.FromSeconds(29)));
    }

    [Fact]
    public void WithoutAfterburnerEitherTheLoopWaitsThirtySeconds()
    {
        var schedule = Down();
        Assert.Equal(CpuSensorSchedule.Slow, schedule.Delay(Start, afterburnerRead: false));
        Assert.True(schedule.AskLhm(Start + CpuSensorSchedule.Slow));
    }

    [Fact]
    public void AfterburnerStoppingDoesNotPutOffTheNextLibreHardwareMonitorTry()
    {
        var schedule = Down();
        // Afterburner had readings until 28 s, then none: the wait ends at the 30 s try, not 30 s later
        Assert.Equal(TimeSpan.FromSeconds(2), schedule.Delay(Start + TimeSpan.FromSeconds(28), afterburnerRead: false));
        Assert.Equal(TimeSpan.Zero, schedule.Delay(Start + TimeSpan.FromSeconds(31), afterburnerRead: false));
        Assert.True(schedule.AskLhm(Start + CpuSensorSchedule.Slow));
        // that try fails too: Afterburner without readings is asked again with it, 30 s later
        Assert.False(schedule.LhmFailed(Start + CpuSensorSchedule.Slow));
        Assert.Equal(CpuSensorSchedule.Slow, schedule.Delay(Start + CpuSensorSchedule.Slow, afterburnerRead: false));
    }

    [Fact]
    public void LibreHardwareMonitorIsRetriedEveryThirtySecondsWithoutClearingAgain()
    {
        var schedule = Down();
        var retry = Start + CpuSensorSchedule.Slow;
        Assert.True(schedule.AskLhm(retry));
        Assert.False(schedule.LhmFailed(retry)); // still down: Afterburner's readings stay
        Assert.True(schedule.LhmDown);
        Assert.False(schedule.AskLhm(retry + TimeSpan.FromSeconds(2)));
        Assert.True(schedule.AskLhm(retry + CpuSensorSchedule.Slow));
    }

    [Fact]
    public void LibreHardwareMonitorBackTakesOver()
    {
        var schedule = Down();
        schedule.LhmAnswered();
        Assert.False(schedule.LhmDown);
        Assert.True(schedule.AskLhm(Start + TimeSpan.FromSeconds(1)));
        Assert.Equal(CpuSensorSchedule.Fast, schedule.Delay(Start, afterburnerRead: false));
        // and goes down again only after as many failures as the first time
        for (var i = 1; i < SystemMonitor.LhmKeepFailures; i++) Assert.False(schedule.LhmFailed(Start));
        Assert.True(schedule.LhmFailed(Start));
    }

    [Fact]
    public void APortChangeStartsOver()
    {
        var schedule = Down();
        schedule = default; // what the loop does when the LibreHardwareMonitor port changes
        Assert.False(schedule.LhmDown);
        Assert.True(schedule.AskLhm(Start + TimeSpan.FromSeconds(1)));
    }
}
