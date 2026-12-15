using Xunit;

namespace PhoneBox.Agent.Tests;

/// <summary>The volume cache behind /api/state (macOS / Linux AudioControl) with a fake reader.</summary>
public class AudioCacheTests
{
    [Fact]
    public void SnapshotReturnsAtOnceAndFillsInTheBackground()
    {
        using var gate = new ManualResetEventSlim(false);
        var audio = new AudioControl(() => { gate.Wait(TimeSpan.FromSeconds(10)); return new AudioSnapshot(42, false); });

        Assert.Null(audio.Snapshot()); // nothing read yet, and the call did not wait for the reader
        gate.Set();
        Assert.True(SpinWait.SpinUntil(() => !audio.Refreshing, TimeSpan.FromSeconds(10)));
        Assert.Equal(42, audio.Snapshot()?.Volume);
    }

    [Theory]
    [InlineData(true, true, 2)]   // macOS, read in-process: refreshed after 900 ms
    [InlineData(true, false, 1)]  // macOS, read by starting osascript: kept for 10 s, not re-read every second
    [InlineData(true, null, 1)]   // macOS, no reading at all (osascript said "missing value"): tried again after 10 s
    [InlineData(false, null, 2)]  // Linux, no sink for a moment: retried after 900 ms as before
    public void OnMacOnlyAControllableOutputIsReadEverySecond(bool mac, bool? canControl, int expectedReads)
    {
        var reads = 0;
        var audio = new AudioControl(() =>
        {
            Interlocked.Increment(ref reads);
            return canControl is { } can ? new AudioSnapshot(42, false, can) : null;
        }, slowReadsForUncontrollable: mac);

        audio.Snapshot();
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref reads) == 1 && !audio.Refreshing, TimeSpan.FromSeconds(10)));
        Thread.Sleep(1100); // past the 900 ms of a controllable output, well inside the 10 s of the other kind
        audio.Snapshot();
        Assert.True(SpinWait.SpinUntil(() => !audio.Refreshing, TimeSpan.FromSeconds(10)));

        Assert.Equal(expectedReads, Volatile.Read(ref reads));
    }

    [Theory]
    [InlineData(0, 10_000)]
    [InlineData(1, 10_000)]
    [InlineData(2, 20_000)]
    [InlineData(5, 160_000)]
    [InlineData(6, 300_000)]  // capped at 5 minutes
    [InlineData(1000, 300_000)]
    public void AnEmptyReadingWaitsTwiceAsLongEachTime(int failures, long expectedMs) =>
        Assert.Equal(expectedMs, AudioControl.FailedReadMaxAgeMs(failures));

    [Fact]
    public void ChoosingAnotherOutputReadsItAtOnce()
    {
        var reads = 0;
        uint output = 1;
        var audio = new AudioControl(() => { Interlocked.Increment(ref reads); return null; },
            slowReadsForUncontrollable: true, outputId: () => output);

        audio.Snapshot();
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref reads) == 1 && !audio.Refreshing, TimeSpan.FromSeconds(10)));
        audio.Snapshot(); // empty, so kept for 10 s: no second read
        Assert.True(SpinWait.SpinUntil(() => !audio.Refreshing, TimeSpan.FromSeconds(10)));
        Assert.Equal(1, Volatile.Read(ref reads));

        output = 2; // e.g. from the display's speakers to headphones
        audio.Snapshot();
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref reads) == 2 && !audio.Refreshing, TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void ChoosingAnotherOutputDoesNotWaitForAReadOfTheOldOne()
    {
        using var release = new ManualResetEventSlim(false);
        var reads = 0;
        uint output = 1;
        var audio = new AudioControl(() =>
        {
            if (Interlocked.Increment(ref reads) == 1) release.Wait(TimeSpan.FromSeconds(10)); // the old output's read is slow
            return null;
        }, slowReadsForUncontrollable: true, outputId: () => output);

        audio.Snapshot();
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref reads) == 1, TimeSpan.FromSeconds(10)));
        output = 2;
        audio.Snapshot(); // the new output is read now, while the old read is still blocked
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref reads) == 2, TimeSpan.FromSeconds(5)));

        release.Set();
        Assert.True(SpinWait.SpinUntil(() => !audio.Refreshing, TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void AnOlderBackgroundReadCannotReplaceANewerCurrentReading()
    {
        using var started = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        var calls = 0;
        var audio = new AudioControl(() =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                // the background read starts first and is slow: it saw the old volume
                started.Set();
                release.Wait(TimeSpan.FromSeconds(10));
                return new AudioSnapshot(20, false);
            }
            return new AudioSnapshot(60, false); // a control action reads later and sees the new volume
        });

        audio.Snapshot();
        Assert.True(started.Wait(TimeSpan.FromSeconds(10)));
        Assert.Equal(60, audio.Current()?.Volume);

        release.Set();
        Assert.True(SpinWait.SpinUntil(() => !audio.Refreshing, TimeSpan.FromSeconds(10)));
        Assert.Equal(60, audio.Snapshot()?.Volume);
        Assert.Equal(60, audio.Current()?.Volume); // still fresh, and still the newer reading
    }

    /// <summary>A fake <c>pactl subscribe</c>: the test sends its lines and ends it; the clock is the test's own.</summary>
    private sealed class FakeSubscribe : IDisposable
    {
        public long Now = 1_000_000;
        public int Starts, Reads;
        public bool Fails;
        public Action<string>? Line;
        public Action? Ended;
        public bool Disposed;
        public void Dispose() => Disposed = true;

        public AudioControl Audio(Func<int, AudioSnapshot?>? read = null) => new(
            () => { var n = Interlocked.Increment(ref Reads); return read is null ? new AudioSnapshot(42, false) : read(n); },
            listen: (line, ended) =>
            {
                Starts++;
                if (Fails) return null;
                Disposed = false; Line = line; Ended = ended;
                return this;
            },
            now: () => Now);
    }

    /// <summary>Asks as a panel's state frame does and waits for a read it started to land.</summary>
    private static void Frame(AudioControl audio)
    {
        audio.Snapshot();
        Assert.True(SpinWait.SpinUntil(() => !audio.Refreshing, TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void WhilePactlSubscribeRunsTheVolumeIsReadAgainOnlyWhenAnOutputChanges()
    {
        var pactl = new FakeSubscribe();
        using var audio = pactl.Audio();

        Frame(audio); // starts the watcher and reads once
        Assert.Equal(1, pactl.Starts);
        Assert.Equal(1, pactl.Reads);
        pactl.Now += 5_000; // well past the 900 ms that reads every second without it
        Frame(audio); // once, as pactl has had time to subscribe
        Frame(audio);
        Assert.Equal(2, pactl.Reads);
        pactl.Now += 5_000;
        Frame(audio);
        Assert.Equal(2, pactl.Reads);

        pactl.Line!("Event 'new' on client #13992"); // every wpctl or pactl started anywhere
        pactl.Line!("Event 'change' on sink-input #70");
        Frame(audio);
        Assert.Equal(2, pactl.Reads);

        pactl.Line!("Event 'change' on sink #52"); // the volume keys, another app
        Frame(audio);
        Assert.Equal(3, pactl.Reads);
        Frame(audio); // one change, one read
        Assert.Equal(3, pactl.Reads);

        pactl.Line!("Event 'change' on server #4294967295"); // another default output
        Frame(audio);
        Assert.Equal(4, pactl.Reads);

        pactl.Now += AudioControl.WatchedMaxAgeMs; // the safety re-read
        Frame(audio);
        Assert.Equal(5, pactl.Reads);
        Assert.Equal(1, pactl.Starts);
    }

    [Fact]
    public void AMuteIsFollowedByAReadEvenWhenItDropsTheReadOfAReportedChange()
    {
        var pactl = new FakeSubscribe();
        using var gate = new ManualResetEventSlim(false);
        Action<string>? line = null;
        int reads = 0, volume = 20;
        using var audio = new AudioControl(() =>
            {
                if (Interlocked.Increment(ref reads) == 2) gate.Wait(TimeSpan.FromSeconds(10));
                return new AudioSnapshot(Volatile.Read(ref volume), false);
            },
            toggleMute: () => true, listen: (l, _) => { line = l; return pactl; }, now: () => pactl.Now);

        Frame(audio);
        pactl.Now += 5_000;
        Volatile.Write(ref volume, 60); // the keyboard's volume keys
        line!("Event 'change' on sink #52");
        audio.Snapshot(); // starts the read of that change, which is still running when...
        Assert.True(audio.Refreshing);
        Assert.True(audio.ToggleMute()); // ...the phone mutes: its reading drops that read
        gate.Set();
        Assert.True(SpinWait.SpinUntil(() => !audio.Refreshing, TimeSpan.FromSeconds(10)));
        // the next frame reads the change again (counted from here: on macOS the toggle itself reads first)
        var before = Volatile.Read(ref reads);
        Frame(audio);
        Assert.Equal(before + 1, Volatile.Read(ref reads));
        Assert.Equal(60, audio.Snapshot()!.Volume);

        // with no read running too: one may have landed while the mute ran, and the mute's own reading would hide it
        Assert.True(audio.ToggleMute());
        before = Volatile.Read(ref reads);
        Frame(audio);
        Assert.Equal(before + 1, Volatile.Read(ref reads));
    }

    [Fact]
    public void UntilPactlSubscribeHasHadTimeToSubscribeTheVolumeIsStillReadEvery900MsAndOnceMoreThen()
    {
        var pactl = new FakeSubscribe();
        using var audio = pactl.Audio();

        Frame(audio); // starts the watcher and reads once
        pactl.Now += 900;
        Frame(audio); // a change before pactl subscribed would not be reported
        pactl.Now += 900;
        Frame(audio);
        Assert.Equal(3, pactl.Reads);
        pactl.Now += AudioControl.WatchSettleMs;
        Frame(audio); // once more: a change after the last of those, before pactl subscribed
        Assert.Equal(4, pactl.Reads);
        pactl.Now += 5_000;
        Frame(audio);
        Assert.Equal(4, pactl.Reads); // from then on only a reported change is read
    }

    [Fact]
    public void WhilePactlSubscribeRunsAFailedReadingIsStillRetriedAfter900Ms()
    {
        var pactl = new FakeSubscribe();
        using var audio = pactl.Audio(n => n == 1 ? null : new AudioSnapshot(42, false)); // wpctl timed out under load

        Frame(audio);
        pactl.Now += 1_000;
        Frame(audio);
        Assert.Equal(2, pactl.Reads);
        Assert.Equal(42, audio.Snapshot()?.Volume);
    }

    [Fact]
    public void WhenPactlSubscribeEndsOrCannotStartTheVolumeIsReadEvery900MsAndItIsTriedAgainLater()
    {
        var pactl = new FakeSubscribe();
        using var audio = pactl.Audio();
        Frame(audio);
        pactl.Ended!(); // the sound server restarted
        Assert.True(pactl.Disposed);
        Assert.False(audio.WatchRunning);

        pactl.Fails = true;
        pactl.Now += 1_000;
        Frame(audio);
        Assert.Equal(2, pactl.Reads); // read as before
        Assert.Equal(1, pactl.Starts); // not started again at every frame

        pactl.Now += AudioControl.WatchRetryMs;
        Frame(audio);
        Assert.Equal(2, pactl.Starts); // tried again, and could not start
        pactl.Now += 1_000;
        Frame(audio);
        Assert.Equal(2, pactl.Starts);
        Assert.Equal(4, pactl.Reads);

        pactl.Fails = false;
        pactl.Now += AudioControl.WatchRetryMs;
        Frame(audio);
        Assert.Equal(3, pactl.Starts);
        Assert.True(audio.WatchRunning);
    }

    [Fact]
    public void PactlSubscribeStopsOnceNoPanelAsksAndAfterDispose()
    {
        var pactl = new FakeSubscribe();
        var audio = pactl.Audio();
        Frame(audio);

        pactl.Now += AudioControl.WatchIdleMs - 1;
        audio.SweepWatch();
        Assert.True(audio.WatchRunning);
        pactl.Now += 1; // nobody asked for WatchIdleMs: the panel is gone
        audio.SweepWatch();
        Assert.False(audio.WatchRunning);
        Assert.True(pactl.Disposed);
        pactl.Ended!(); // the end of the watcher stopped here is stale
        Assert.Equal(1, pactl.Starts);

        Frame(audio); // a panel again
        Assert.Equal(2, pactl.Starts);
        audio.Dispose();
        Assert.True(pactl.Disposed);
        Frame(audio); // a panel still asking while the agent stops
        Assert.False(audio.WatchRunning);
        Assert.Equal(2, pactl.Starts);
    }

    [Theory]
    [InlineData("Event 'change' on sink #52", true)]
    [InlineData("Event 'new' on sink #13998", true)]
    [InlineData("Event 'remove' on sink #13998", true)]
    [InlineData("Event 'change' on server #4294967295", true)] // another default output
    [InlineData("Event 'new' on client #13992", false)]
    [InlineData("Event 'change' on sink-input #70", false)]
    [InlineData("Event 'new' on source #13998", false)]
    [InlineData("", false)]
    public void PactlSubscribeReportsOutputsAndTheServerButNotClientsOrStreams(string line, bool change) =>
        Assert.Equal(change, AudioControl.IsPactlChange(line));
}
