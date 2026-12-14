using PhoneBox.Agent;
using Xunit;

/// <summary>
/// #1647: a combo's keys stay down for a moment (a game polls the keyboard once per frame and never saw a key that went
/// down and up in one SendInput batch), the releases always happen, and game mode sends hardware scan codes.
/// The tests use the pure parts of the Windows sender, so they run on any machine.
/// </summary>
public class KeySenderHoldTests
{
    // MapVirtualKeyW(vk, MAPVK_VK_TO_VSC_EX) for the keys used below, as Windows answers it on a US layout
    private static uint Scan(byte vk) => vk switch
    {
        0xA2 => 0x1D,   // left Ctrl
        0xA0 => 0x2A,   // left Shift
        0xA4 => 0x38,   // left Alt
        0x5B => 0xE05B, // left Windows
        0x4D => 0x32,   // M
        0x26 => 0x48,   // Up (shares its code with keypad 8)
        0x0D => 0x1C,   // Enter and keypad Enter
        0x6F => 0xE035, // keypad /
        0xA3 => 0xE01D, // right Ctrl
        0xA5 => 0xE038, // right Alt
        0x62 => 0x50,   // keypad 2
        _ => 0x10,
    };

    private static List<KeySender.WinKeyEvent> Events(string spec, bool up, bool scanCodes) =>
        KeySender.WinKeyEvents(KeySender.Parse(spec)[0], up, scanCodes, Scan);

    [Fact]
    public void KeysGoDownInOrderAndUpInReverse()
    {
        Assert.Equal<ushort>([0xA2, 0xA0, 0x4D], Events("ctrl+shift+m", up: false, scanCodes: false).Select(e => e.Vk));
        Assert.Equal<ushort>([0x4D, 0xA0, 0xA2], Events("ctrl+shift+m", up: true, scanCodes: false).Select(e => e.Vk));
        Assert.All(Events("ctrl+shift+m", up: false, scanCodes: false), e => Assert.Equal(0u, e.Flags & KeySender.KeyEventUp));
        Assert.All(Events("ctrl+shift+m", up: true, scanCodes: false), e => Assert.Equal(KeySender.KeyEventUp, e.Flags & KeySender.KeyEventUp));
    }

    [Fact]
    public void VirtualKeyEventsKeepTheVirtualKeyAndTheScanCode()
    {
        var down = Events("m", up: false, scanCodes: false).Single();
        Assert.Equal((ushort)0x4D, down.Vk);
        Assert.Equal((ushort)0x32, down.Scan);
        Assert.Equal(0u, down.Flags); // not a scan-code event
    }

    [Fact]
    public void ScanCodeEventsHaveNoVirtualKeyAndTheScanCodeFlag()
    {
        var events = Events("ctrl+m", up: false, scanCodes: true);
        Assert.All(events, e => Assert.Equal(KeySender.KeyEventScanCode, e.Flags & KeySender.KeyEventScanCode));
        Assert.All(events, e => Assert.Equal((ushort)0, e.Vk));
        Assert.Equal<ushort>([0x1D, 0x32], events.Select(e => e.Scan));
        var up = Events("ctrl+m", up: true, scanCodes: true);
        Assert.Equal<ushort>([0x32, 0x1D], up.Select(e => e.Scan));
        Assert.All(up, e => Assert.Equal(KeySender.KeyEventScanCode | KeySender.KeyEventUp, e.Flags & (KeySender.KeyEventScanCode | KeySender.KeyEventUp)));
    }

    [Theory]
    [InlineData("up", true)]          // the arrows, Insert/Delete and Home/End/PageUp/PageDown share codes with the keypad
    [InlineData("delete", true)]
    [InlineData("home", true)]
    [InlineData("pagedown", true)]
    [InlineData("win", true)]
    [InlineData("numpadenter", true)] // VK_RETURN with the extended flag
    [InlineData("numpaddivide", true)]
    [InlineData("enter", false)]
    [InlineData("numpad2", false)]
    [InlineData("m", false)]
    [InlineData("ctrl", false)]
    public void ExtendedKeysCarryTheE0Flag(string key, bool extended)
    {
        foreach (var scanCodes in new[] { false, true })
        {
            var e = Events(key, up: false, scanCodes).Single();
            Assert.Equal(extended, (e.Flags & KeySender.KeyEventExtended) != 0);
            Assert.Equal(scanCodes, (e.Flags & KeySender.KeyEventScanCode) != 0);
        }
    }

    [Fact]
    public void TheRightHandModifiersAreExtendedByTheirScanCode()
    {
        // MAPVK_VK_TO_VSC_EX answers 0xE01D / 0xE038: the E0 prefix becomes the flag and the scan code is the low byte
        var ctrl = KeySender.MakeKeyEvent(0xA3, up: false, forceExtended: false, scanCodes: true, Scan);
        Assert.Equal((ushort)0x1D, ctrl.Scan);
        Assert.Equal(KeySender.KeyEventScanCode | KeySender.KeyEventExtended, ctrl.Flags);
        var alt = KeySender.MakeKeyEvent(0xA5, up: true, forceExtended: false, scanCodes: false, Scan);
        Assert.Equal((ushort)0x38, alt.Scan);
        Assert.Equal((ushort)0xA5, alt.Vk);
        Assert.Equal(KeySender.KeyEventExtended | KeySender.KeyEventUp, alt.Flags);
    }

    [Fact]
    public void PrintScreenIsE037InScanCodeMode()
    {
        var e = KeySender.MakeKeyEvent(0x2C, up: false, forceExtended: false, scanCodes: true, _ => 0x54);
        Assert.Equal((ushort)0x37, e.Scan);
        Assert.Equal(KeySender.KeyEventScanCode | KeySender.KeyEventExtended, e.Flags);
    }

    [Fact]
    public void AKeyWithNoScanCodeOnThisLayoutStaysAVirtualKeyEvent()
    {
        var e = KeySender.MakeKeyEvent(0xBB, up: false, forceExtended: false, scanCodes: true, _ => 0);
        Assert.Equal((ushort)0xBB, e.Vk);
        Assert.Equal(0u, e.Flags & KeySender.KeyEventScanCode);
    }

    private sealed class Wire
    {
        public readonly List<string> Log = [];
        public int Accept = -1; // -1 takes everything
        public Exception? ThrowOnDown, ThrowOnSleep;

        public int Send(IReadOnlyList<KeySender.WinKeyEvent> events)
        {
            var up = (events[0].Flags & KeySender.KeyEventUp) != 0;
            Log.Add(up ? "up" : "down");
            if (!up && ThrowOnDown is not null) throw ThrowOnDown;
            return up || Accept < 0 ? events.Count : Math.Min(Accept, events.Count);
        }

        public void Sleep(int ms)
        {
            Log.Add("sleep " + ms);
            if (ThrowOnSleep is not null) throw ThrowOnSleep;
        }
    }

    private static (List<KeySender.WinKeyEvent> Down, List<KeySender.WinKeyEvent> Up) Combo(string spec) =>
        (Events(spec, false, false), Events(spec, true, false));

    [Fact]
    public void TheKeysAreHeldBeforeTheyAreReleased()
    {
        var wire = new Wire();
        var (down, up) = Combo("ctrl+shift+m");
        Assert.True(KeySender.PressCombo(down, up, wire.Send, wire.Sleep));
        Assert.Equal(["down", "sleep " + KeySender.KeyHoldMs, "up"], wire.Log);
        // long enough for a game's frame, short enough that a long combo stays quick: the hold is per combo, not per key
        Assert.InRange(KeySender.KeyHoldMs, 30, 60);
    }

    [Fact]
    public void KeysAreReleasedWhenTheHoldIsInterrupted()
    {
        var wire = new Wire { ThrowOnSleep = new OperationCanceledException() };
        var (down, up) = Combo("ctrl+m");
        Assert.Throws<OperationCanceledException>(() => KeySender.PressCombo(down, up, wire.Send, wire.Sleep));
        Assert.Equal(["down", "sleep " + KeySender.KeyHoldMs, "up"], wire.Log);
    }

    [Fact]
    public void KeysAreReleasedWhenTheDownBatchThrows()
    {
        // whether some of the downs went out is unknown, so every key gets its up
        var wire = new Wire { ThrowOnDown = new InvalidOperationException() };
        var (down, up) = Combo("ctrl+m");
        Assert.Throws<InvalidOperationException>(() => KeySender.PressCombo(down, up, wire.Send, wire.Sleep));
        Assert.Equal(["down", "up"], wire.Log);
    }

    [Fact]
    public void APartialBatchIsStillReleasedAndReportedAsFailed()
    {
        var wire = new Wire { Accept = 1 };
        var (down, up) = Combo("ctrl+m");
        Assert.False(KeySender.PressCombo(down, up, wire.Send, wire.Sleep));
        Assert.Equal(["down", "sleep " + KeySender.KeyHoldMs, "up"], wire.Log);
    }

    [Fact]
    public void NothingIsReleasedOrHeldWhenWindowsTookNothing()
    {
        var wire = new Wire { Accept = 0 }; // a window of a higher integrity level (UIPI)
        var (down, up) = Combo("ctrl+m");
        Assert.False(KeySender.PressCombo(down, up, wire.Send, wire.Sleep));
        Assert.Equal(["down"], wire.Log);
    }
}
