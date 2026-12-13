using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>
/// Follow the computer lock, sleep and resume on Windows (#997): the decisions, with a fake event source and a fake
/// phone, and the phone side against a fake adb. No Windows session and no phone are involved.
/// </summary>
[Collection("adb session")] // the session-ending window (and WindowsSessionState) are static
public sealed class WindowsSessionTests : IDisposable
{
    public WindowsSessionTests() { AdbReverse.ResetSessionEnding(); WindowsSessionState.Active = null; }
    public void Dispose() { AdbReverse.ResetSessionEnding(); WindowsSessionState.Active = null; }

    private sealed class FakePhones : IChosenPhones
    {
        public List<string> Calls { get; } = [];
        /// <summary>The phones that are chosen and connected; a sleep or wake reaches only those.</summary>
        public string[] Chosen { get; set; } = ["P1"];
        public Func<IReadOnlyCollection<string>?, CancellationToken, Task>? OnSleep { get; set; }
        public bool FailWake { get; set; }
        /// <summary>A phone that is not here (still re-enumerating after a resume) stays pending.</summary>
        public HashSet<string> Absent { get; } = [];

        public async Task<string[]> SleepAsync(IReadOnlyCollection<string>? only, CancellationToken ct)
        {
            var targets = Chosen.Where(c => only is null || only.Contains(c)).ToArray();
            lock (Calls) Calls.Add("sleep:" + string.Join(",", targets));
            if (OnSleep is { } hook) await hook(only, ct);
            return targets;
        }

        public Task<string[]> WakeAsync(IReadOnlyCollection<string> serials, CancellationToken ct)
        {
            lock (Calls) Calls.Add("wake:" + string.Join(",", serials));
            if (FailWake) return Task.FromResult<string[]>([]);
            return Task.FromResult(serials.Where(s => !Absent.Contains(s)).ToArray());
        }
    }

    private sealed class Rig
    {
        public bool Enabled = true;
        public bool Ending;
        public FakePhones Phones = new();
        public WindowsSessionPolicy Policy;

        public Rig(TimeSpan? settle = null, TimeSpan? budget = null, TimeSpan[]? retries = null)
        {
            Policy = new WindowsSessionPolicy(() => Enabled, () => Ending, Phones, NullLogger.Instance)
            {
                ResumeSettle = settle ?? TimeSpan.Zero,
                SuspendBudget = budget ?? TimeSpan.FromSeconds(2),
                RetryDelays = retries ?? [],
            };
        }

        public Task Send(SessionSignal s) => Policy.HandleAsync(s);
    }

    // ---- the option

    [Fact]
    public void TheOptionIsOffByDefaultAndOnlyATrueTurnsItOn()
    {
        Assert.False(new AgentConfig().WindowsSession.Follow);
        Assert.False(Load("""{ "windowsSession": { "follow": "yes" } }""").Follow);
        Assert.False(Load("""{ "windowsSession": { "follow": 1 } }""").Follow);
        Assert.False(Load("""{ "windowsSession": null }""").Follow); // a hand-edited null reads as the default
        Assert.False(Load("{}").Follow);
        Assert.True(Load("""{ "windowsSession": { "follow": true } }""").Follow);
    }

    private static WindowsSessionConfig Load(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), "phonebox-winsession-cfg-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, json);
        try { return new ConfigStore(path).Get().WindowsSession; }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task WithTheOptionOffNothingHappensForAnySignal()
    {
        var rig = new Rig { Enabled = false };
        foreach (var s in new[] { SessionSignal.Lock, SessionSignal.Suspend, SessionSignal.Resume, SessionSignal.Unlock })
            await rig.Send(s);
        await rig.Policy.PhoneConnectedAsync("P1");
        Assert.Empty(rig.Phones.Calls);
        Assert.False(rig.Policy.HoldsPanelDark);
    }

    // ---- lock and unlock

    [Fact]
    public async Task LockSleepsTheChosenPhoneAndUnlockWakesIt()
    {
        var rig = new Rig();
        await rig.Send(SessionSignal.Lock);
        Assert.Equal(["sleep:P1"], rig.Phones.Calls);
        Assert.Equal(["P1"], rig.Policy.Slept);
        await rig.Send(SessionSignal.Unlock);
        Assert.Equal(["sleep:P1", "wake:P1"], rig.Phones.Calls);
        Assert.Empty(rig.Policy.Slept);
    }

    [Fact]
    public async Task WithNoChosenPhoneNothingIsSleptOrWoken()
    {
        var rig = new Rig();
        rig.Phones.Chosen = []; // no "Phone to use", or it is not connected over adb
        await rig.Send(SessionSignal.Lock);
        await rig.Send(SessionSignal.Unlock);
        Assert.Equal(["sleep:"], rig.Phones.Calls); // asked once, nothing reached, so nothing to wake
        Assert.Empty(rig.Policy.Slept);
    }

    [Fact]
    public async Task UnlockWakesOnlyAPhoneThisFollowerPutToSleep()
    {
        var rig = new Rig { Enabled = false };
        await rig.Send(SessionSignal.Lock);      // the option was off: the phone was not touched
        rig.Enabled = true;
        await rig.Send(SessionSignal.Unlock);    // switched on while locked: still nothing to wake
        Assert.Empty(rig.Phones.Calls);

        await rig.Send(SessionSignal.Lock);
        await rig.Send(SessionSignal.Unlock);
        await rig.Send(SessionSignal.Unlock);    // a second unlock has nothing left to wake
        Assert.Equal(["sleep:P1", "wake:P1"], rig.Phones.Calls);
    }

    [Fact]
    public async Task APhoneThatDidNotTakeTheWakeKeyIsTriedAgainAtTheNextSignal()
    {
        var rig = new Rig();
        await rig.Send(SessionSignal.Lock);
        rig.Phones.FailWake = true;
        await rig.Send(SessionSignal.Unlock);
        Assert.Equal(["P1"], rig.Policy.Slept);
        rig.Phones.FailWake = false;
        await rig.Send(SessionSignal.Resume);
        Assert.Empty(rig.Policy.Slept);
        Assert.Equal(["sleep:P1", "wake:P1", "wake:P1"], rig.Phones.Calls);
    }

    // ---- suspend and resume

    [Fact]
    public async Task SuspendSendsOneSleepKeyAndResumeWakesThePhoneAgain()
    {
        var rig = new Rig();
        await rig.Send(SessionSignal.Suspend);
        Assert.Equal(["sleep:P1"], rig.Phones.Calls);
        await rig.Send(SessionSignal.Resume);
        Assert.Equal(["sleep:P1", "wake:P1"], rig.Phones.Calls);
    }

    [Fact]
    public async Task ResumeWithoutASuspendOfOurOwnWakesNothing()
    {
        var rig = new Rig { Enabled = false };
        await rig.Send(SessionSignal.Suspend);   // option off: no key
        rig.Enabled = true;
        await rig.Send(SessionSignal.Resume);    // the phone was never put to sleep by us
        Assert.Empty(rig.Phones.Calls);
    }

    [Fact]
    public async Task ResumeWaitsForTheUnlockWhenTheSessionIsLocked()
    {
        var rig = new Rig();
        await rig.Send(SessionSignal.Lock);      // lock, then suspend: the usual order
        await rig.Send(SessionSignal.Suspend);
        await rig.Send(SessionSignal.Resume);    // Windows is back, the lock screen is up
        Assert.DoesNotContain("wake:P1", rig.Phones.Calls);
        await rig.Send(SessionSignal.Unlock);
        Assert.Equal("wake:P1", rig.Phones.Calls[^1]);
        Assert.Equal(1, rig.Phones.Calls.Count(c => c.StartsWith("wake")));
    }

    [Fact]
    public async Task ALockThatArrivesJustAfterTheResumeHoldsTheWakeBackUntilTheUnlock()
    {
        var rig = new Rig(settle: TimeSpan.FromMilliseconds(150));
        await rig.Send(SessionSignal.Suspend);
        var resume = rig.Send(SessionSignal.Resume);
        await rig.Send(SessionSignal.Lock);      // "require sign-in on wake": the lock follows the resume
        await resume;
        Assert.DoesNotContain("wake:P1", rig.Phones.Calls);
        await rig.Send(SessionSignal.Unlock);
        Assert.Contains("wake:P1", rig.Phones.Calls);
    }

    [Fact]
    public async Task ASleepKeyThatTakesTooLongBeforeTheSuspendIsCutOff()
    {
        var rig = new Rig(budget: TimeSpan.FromMilliseconds(100));
        var cancelled = false;
        rig.Phones.OnSleep = async (_, ct) =>
        {
            try { await Task.Delay(TimeSpan.FromSeconds(30), ct); }
            catch (OperationCanceledException) { cancelled = true; throw; }
        };
        await rig.Send(SessionSignal.Suspend).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(cancelled);
        Assert.Empty(rig.Policy.Slept); // the key did not land: nothing to wake later
    }

    [Fact]
    public async Task ASleepQueuedBehindASlowCallNeverRunsAfterTheUnlock()
    {
        var rig = new Rig();
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = true;
        rig.Phones.OnSleep = async (_, _) => { if (first) { first = false; await hold.Task; } };
        var suspend = rig.Send(SessionSignal.Suspend);   // its sleep key is slow
        await Task.Delay(50);
        var lockTask = rig.Send(SessionSignal.Lock);     // queued behind it
        var unlock = rig.Send(SessionSignal.Unlock);     // and the user is back already
        var resume = rig.Send(SessionSignal.Resume);
        hold.SetResult();
        await Task.WhenAll(suspend, lockTask, unlock, resume).WaitAsync(TimeSpan.FromSeconds(10));
        // exactly one sleep (the suspend's): the lock's sleep was dropped because the session was unlocked by then
        Assert.Single(rig.Phones.Calls, c => c.StartsWith("sleep"));
        Assert.Empty(rig.Policy.Slept);
    }

    // ---- a wake that does not land at once

    private static readonly TimeSpan[] Quick = [TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(20)];

    [Fact]
    public async Task APhoneStillComingBackAfterTheResumeIsWokenByTheRetriesWithoutAnotherSignal()
    {
        var rig = new Rig(retries: Quick);
        await rig.Send(SessionSignal.Suspend);
        rig.Phones.Absent.Add("P1");                  // the USB phone is re-enumerating when the computer resumes
        await rig.Send(SessionSignal.Resume);
        Assert.Equal(["P1"], rig.Policy.Slept);       // not dropped: it is still ours to wake
        rig.Phones.Absent.Clear();                    // and now it is back
        await WaitFor(() => rig.Policy.Slept.Length == 0);
        Assert.True(rig.Phones.Calls.Count(c => c.StartsWith("wake")) >= 2);
    }

    [Fact]
    public async Task AFailedWakeIsRetriedWithoutANewSignalAndTheRetriesStop()
    {
        var rig = new Rig(retries: Quick);
        await rig.Send(SessionSignal.Lock);
        rig.Phones.FailWake = true;
        await rig.Send(SessionSignal.Unlock);
        // the four retries are over (waited for, not timed: a slow runner needs longer than four 20 ms pauses)
        await WaitFor(() => { lock (rig.Phones.Calls) return rig.Phones.Calls.Count(c => c.StartsWith("wake")) >= 1 + Quick.Length; });
        var tries = rig.Phones.Calls.Count(c => c.StartsWith("wake"));
        Assert.Equal(1 + Quick.Length, tries);
        await Task.Delay(200);
        Assert.Equal(tries, rig.Phones.Calls.Count(c => c.StartsWith("wake"))); // it gives up; the next signal starts over
        Assert.Equal(["P1"], rig.Policy.Slept);
        rig.Phones.FailWake = false;
        await rig.Send(SessionSignal.Lock);
        await rig.Send(SessionSignal.Unlock);
        Assert.Empty(rig.Policy.Slept);
    }

    [Fact]
    public async Task TheRetriesStopWhenTheSessionLocksAgain()
    {
        var rig = new Rig(retries: [TimeSpan.FromMilliseconds(150), TimeSpan.FromMilliseconds(150)]);
        await rig.Send(SessionSignal.Lock);
        rig.Phones.FailWake = true;
        await rig.Send(SessionSignal.Unlock);
        await rig.Send(SessionSignal.Lock);           // the user walked away again
        await Task.Delay(500);
        Assert.Equal(1, rig.Phones.Calls.Count(c => c.StartsWith("wake")));
    }

    // ---- the session ends

    [Fact]
    public async Task NoPhoneCallIsMadeWhileTheSessionIsEnding()
    {
        var rig = new Rig();
        await rig.Send(SessionSignal.Lock);
        rig.Ending = true;                         // Windows starts ending the session (shutdown, restart, sign-out)
        // shutting down from a locked session: the panel is not told "unlocked", it must not retake its hold
        Assert.True(rig.Policy.HoldsPanelDark);
        await rig.Send(SessionSignal.Unlock);
        await rig.Send(SessionSignal.Suspend);
        await rig.Send(SessionSignal.Resume);
        await rig.Policy.PhoneConnectedAsync("P2");
        Assert.Equal(["sleep:P1"], rig.Phones.Calls);
    }

    [Fact]
    public async Task AdbIsNotStartedByTheRealAdapterWhileTheSessionEnds()
    {
        // the policy test above uses a fake phone; this one is the real guard in AdbReverse.RunAdb (#179)
        using var t = new Temp();
        var adb = t.Adb(devices: ["P1"], chosen: "P1");
        AdbReverse.MarkSessionEnding();
        await Assert.ThrowsAsync<OperationCanceledException>(() => adb.SleepChosenAsync(null, default));
        Assert.Empty(t.Calls());
    }

    // ---- connecting while locked, and the panel

    [Fact]
    public async Task APhoneThatConnectsWhileLockedIsSleptAndWokenAtUnlock()
    {
        var rig = new Rig();
        await rig.Policy.PhoneConnectedAsync("P1"); // not locked: nothing
        Assert.Empty(rig.Phones.Calls);
        await rig.Send(SessionSignal.Lock);
        rig.Phones.Calls.Clear();
        rig.Phones.Chosen = ["P1", "P2"];
        await rig.Policy.PhoneConnectedAsync("P2");
        Assert.Equal(["sleep:P2"], rig.Phones.Calls);
        await rig.Send(SessionSignal.Unlock);
        Assert.Contains("wake:P1,P2", rig.Phones.Calls);
    }

    [Fact]
    public async Task ALockedSessionMakesThePanelDropItsHoldOnlyWithTheOptionOn()
    {
        var rig = new Rig();
        using var follower = new WindowsSessionFollower(new FakeEvents(), rig.Policy);
        Assert.False(WindowsSessionState.Locked);
        await rig.Send(SessionSignal.Lock);
        Assert.True(WindowsSessionState.Locked);
        rig.Enabled = false;
        Assert.False(WindowsSessionState.Locked);
        rig.Enabled = true;
        await rig.Send(SessionSignal.Unlock);
        Assert.False(WindowsSessionState.Locked);
    }

    private sealed class FakeEvents : ISessionEventSource
    {
        public event Action<SessionSignal>? Signal;
        public bool Disposed;
        public int Listeners => Signal?.GetInvocationList().Length ?? 0;
        public void Raise(SessionSignal s) => Signal?.Invoke(s);
        public void Dispose() => Disposed = true;
    }

    [Fact]
    public async Task TheFollowerPassesTheEventsOnAndLetsGoWhenDisposed()
    {
        var rig = new Rig();
        var events = new FakeEvents();
        var follower = new WindowsSessionFollower(events, rig.Policy);
        events.Raise(SessionSignal.Lock);
        await WaitFor(() => rig.Phones.Calls.Count == 1);
        Assert.Equal(["sleep:P1"], rig.Phones.Calls);
        Assert.Same(rig.Policy, WindowsSessionState.Active);
        follower.Dispose();
        Assert.True(events.Disposed);
        Assert.Equal(0, events.Listeners);
        Assert.Null(WindowsSessionState.Active);
    }

    [Fact]
    public async Task TheFollowerWaitsAMomentForTheSleepKeyOfASuspend()
    {
        var rig = new Rig(budget: TimeSpan.FromSeconds(2));
        var events = new FakeEvents();
        using var follower = new WindowsSessionFollower(events, rig.Policy);
        rig.Phones.OnSleep = async (_, _) => await Task.Delay(300);
        events.Raise(SessionSignal.Suspend); // returns only after the key was sent: Windows then goes to sleep
        Assert.Equal(["sleep:P1"], rig.Phones.Calls);
        Assert.Equal(["P1"], rig.Policy.Slept);
        await Task.CompletedTask;
    }

    private static async Task WaitFor(Func<bool> done)
    {
        for (var i = 0; i < 200 && !done(); i++) await Task.Delay(25);
        Assert.True(done());
    }

    // ---- the phone side against a fake adb

    /// <summary>A fake adb that logs its calls, plus an AdbReverse that has these devices attached.</summary>
    private sealed class Temp : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "phonebox-winsession-" + Guid.NewGuid().ToString("N"));
        public Temp() => Directory.CreateDirectory(_dir);
        public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

        /// <summary>
        /// <paramref name="chosen"/> is "Phone to use" (null: none chosen). With <paramref name="refuseKeyguard"/> the fake
        /// phone refuses "wm dismiss-keyguard" with a failure, as a phone with a PIN, pattern or password does.
        /// </summary>
        public AdbReverse Adb(string[] devices, string? chosen, bool refuseKeyguard = false)
        {
            string path;
            if (OperatingSystem.IsWindows())
            {
                path = Path.Combine(_dir, "adb.cmd");
                File.WriteAllText(path, string.Join("\r\n", "@echo off", ">>\"%~dp0calls.log\" echo %*",
                    refuseKeyguard ? "if \"%6\"==\"dismiss-keyguard\" exit /b 1" : "rem", "exit /b 0", ""));
            }
            else
            {
                path = Path.Combine(_dir, "adb");
                File.WriteAllText(path, string.Join("\n", "#!/bin/sh", "echo \"$*\" >> \"$(dirname \"$0\")/calls.log\"",
                    refuseKeyguard ? "if [ \"$6\" = dismiss-keyguard ]; then exit 1; fi" : ":", "exit 0", ""));
                File.SetUnixFileMode(path, (UnixFileMode)0b111_101_101);
            }
            var cfgPath = Path.Combine(_dir, "config.json");
            File.WriteAllText(cfgPath, System.Text.Json.JsonSerializer.Serialize(new { adbPath = path, deviceSerial = chosen ?? "" }));
            var adb = new AdbReverse(new ConfigStore(cfgPath), NullLogger<AdbReverse>.Instance) { Finder = _ => path };
            foreach (var field in new[] { "_devices", "_all" })
                typeof(AdbReverse).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(adb, devices);
            return adb;
        }

        public string[] Calls()
        {
            var log = Path.Combine(_dir, "calls.log");
            return File.Exists(log) ? File.ReadAllLines(log).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray() : [];
        }
    }

    [Fact]
    public async Task OnlyThePhoneChosenInPhoneToUseIsTouched()
    {
        using var t = new Temp();
        var adb = t.Adb(["P1", "P2"], chosen: "P1");
        Assert.Equal(["P1"], adb.ChosenPhones());
        Assert.Equal(["P1"], await adb.SleepChosenAsync(null, default));
        Assert.Equal(["-s P1 shell input keyevent KEYCODE_SLEEP"], t.Calls());
    }

    [Fact]
    public async Task WithNoPhoneChosenNoAdbCallIsMade()
    {
        using var t = new Temp();
        var adb = t.Adb(["P1", "P2"], chosen: null);
        Assert.Empty(adb.ChosenPhones());
        Assert.Empty(await adb.SleepChosenAsync(null, default));
        await adb.WakeChosenAsync(["P1", "P2"], default); // nothing is chosen: they are dropped from the list, untouched
        Assert.Empty(t.Calls());
    }

    [Fact]
    public async Task WakeSendsTheWakeKeyStepsOverTheKeyguardAndBringsThePanelForwardAndNothingElse()
    {
        using var t = new Temp();
        var adb = t.Adb(["P1"], chosen: "P1");
        Assert.Equal(["P1"], await adb.WakeChosenAsync(["P1"], default));
        Assert.Equal(
        [
            "-s P1 shell input keyevent KEYCODE_WAKEUP",
            "-s P1 shell wm dismiss-keyguard",
            "-s P1 shell am start -n " + AdbReverse.PanelActivity,
        ], t.Calls());
    }

    [Fact]
    public async Task ASecureLockScreenIsNeverPassedAndStillGetsThePanel()
    {
        using var t = new Temp();
        var adb = t.Adb(["P1"], chosen: "P1", refuseKeyguard: true); // the phone refuses: PIN, pattern or password
        Assert.Equal(["P1"], await adb.WakeChosenAsync(["P1"], default));
        var calls = t.Calls();
        // no text, swipe, tap or keycode that could enter a code: only the wake key, the phone's own dismiss request and the panel
        Assert.All(calls, c => Assert.DoesNotMatch(@"input (text|swipe|tap|keyevent KEYCODE_(?!WAKEUP|SLEEP))", c));
        Assert.Equal(3, calls.Length);
    }

    [Fact]
    public async Task APhoneThatIsNotConnectedYetStaysPendingAndOnlyAClearedChoiceDropsIt()
    {
        using var t = new Temp();
        var adb = t.Adb(["P1"], chosen: "P1");
        Assert.Empty(await adb.WakeChosenAsync(["P9"], default)); // re-enumerating after a resume: asked again later
        Assert.Empty(t.Calls());

        using var none = new Temp();
        var unchosen = none.Adb(["P1"], chosen: null);
        Assert.Equal(["P9"], await unchosen.WakeChosenAsync(["P9"], default)); // no phone chosen any more: dropped
        Assert.Empty(none.Calls());
    }

    [Fact]
    public async Task ANewPhoneWhileLockedIsHeldDarkInsteadOfLit()
    {
        using var t = new Temp();
        var adb = t.Adb(["P1"], chosen: "P1");
        var hold = typeof(AdbReverse).GetMethod("HoldWhileLockedAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
        Task<bool> Ask() => (Task<bool>)hold.Invoke(adb, ["P1", CancellationToken.None])!;

        Assert.False(await Ask());                       // no follower running: the caller lights the phone as before
        Assert.Empty(t.Calls());

        var enabled = true;
        var policy = new WindowsSessionPolicy(() => enabled, () => false, adb.ChosenPhoneControl, NullLogger.Instance) { ResumeSettle = TimeSpan.Zero };
        using var follower = new WindowsSessionFollower(new FakeEvents(), policy);
        Assert.False(await Ask());                       // running, but the session is not locked
        await policy.HandleAsync(SessionSignal.Lock);
        Assert.Single(t.Calls());                        // the lock itself put the chosen phone to sleep
        Assert.True(await Ask());                        // locked: the phone is slept again and not lit
        Assert.Equal(2, t.Calls().Count(c => c.EndsWith("KEYCODE_SLEEP")));
        Assert.DoesNotContain(t.Calls(), c => c.Contains("am start"));
    }
}
