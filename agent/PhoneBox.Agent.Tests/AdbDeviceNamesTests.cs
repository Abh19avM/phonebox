using PhoneBox.Agent;
using Xunit;

/// <summary>Choosing the phone, made clearer (#951): the names read over adb, one entry per phone, the app version per phone.</summary>
[Collection("adb session")]
public sealed class AdbDeviceNamesTests
{
    public AdbDeviceNamesTests() => AdbReverse.ResetSessionEnding();

    [Fact]
    public void TheNameSetOnThePhoneComesFirstThenTheModel()
    {
        var named = AdbDeviceNames.Parse("R58M12345\r\nSM-S921B\r\nAnna's S24\r\n")!.Value;
        Assert.Equal("Anna's S24", named.Name);
        Assert.Equal("SM-S921B", named.Model);
        Assert.Equal("R58M12345", named.Hw);

        // an unset name prints "null" (or nothing at all, when the settings service refused)
        Assert.Null(AdbDeviceNames.Parse("R58M12345\nSM-S921B\nnull\n")!.Value.Name);
        Assert.Null(AdbDeviceNames.Parse("R58M12345\nSM-S921B\n")!.Value.Name);
        Assert.Null(AdbDeviceNames.Parse("R58M12345\nSM-S921B\n\n")!.Value.Name);
        Assert.Equal("SM-S921B", Single(AdbDeviceNames.Parse("R58M12345\nSM-S921B\nnull\n"), "x")?.Name);
    }

    private static DeviceEntry? Single(AdbDeviceNames.Info? info, string serial) =>
        info is { } i ? AdbDeviceNames.Group([serial], new Dictionary<string, AdbDeviceNames.Info> { [serial] = i }, null).Single() : null;

    [Fact]
    public void NothingReadMeansNoInfoAndOddCharactersAreDropped()
    {
        Assert.Null(AdbDeviceNames.Parse(""));
        Assert.Null(AdbDeviceNames.Parse("\n\n\n"));
        var hostile = AdbDeviceNames.Parse("R58M12345\nPixel 8\n<img src=x onerror=alert(1)>" + new string('a', 100) + "\n")!.Value;
        Assert.DoesNotContain('<', hostile.Name!);
        Assert.DoesNotContain('>', hostile.Name!);
        Assert.True(hostile.Name!.Length <= 40);
        Assert.Equal("Tab", AdbDeviceNames.Parse("S1\nm\nTa\u0007b\n")!.Value.Name);
        // a serial number adb would refuse as an argument is not kept
        Assert.Null(AdbDeviceNames.Parse("-bad\nPixel 8\n\n")!.Value.Hw);
        // nor is a placeholder many phones report: two phones must not become one entry because of it
        foreach (var placeholder in new[] { "unknown", "UNKNOWN", "0123456789ABCDEF", "00000000", "null" })
            Assert.Null(AdbDeviceNames.Parse(placeholder + "\nPixel 8\n\n")!.Value.Hw);
    }

    [Fact]
    public void TheMdnsNameCarriesThePhonesSerialNumber()
    {
        Assert.Equal("R58M12345", AdbDeviceNames.MdnsSerialNumber("adb-R58M12345-AbCdEf._adb-tls-connect._tcp"));
        Assert.Equal("R58M-12345", AdbDeviceNames.MdnsSerialNumber("adb-R58M-12345-AbCdEf._adb-tls-connect._tcp"));
        Assert.Null(AdbDeviceNames.MdnsSerialNumber("192.168.1.20:41555"));
        Assert.Null(AdbDeviceNames.MdnsSerialNumber("R58M12345"));
    }

    private static readonly IReadOnlyDictionary<string, AdbDeviceNames.Info> Names = new Dictionary<string, AdbDeviceNames.Info>
    {
        ["192.168.1.20:41555"] = new("Anna's S24", "SM-S921B", "R58M12345"),
        ["adb-R58M12345-AbCdEf._adb-tls-connect._tcp"] = new(null, "SM-S921B", "R58M12345"),
        ["R58M12345"] = new("Anna's S24", "SM-S921B", "R58M12345"),
        ["emulator-5554"] = new(null, "sdk_gphone64", "EMU1"),
    };

    [Fact]
    public void APhoneAdbListsTwiceOverWifiIsOneEntry()
    {
        var entries = AdbDeviceNames.Group(["adb-R58M12345-AbCdEf._adb-tls-connect._tcp", "192.168.1.20:41555", "emulator-5554"], Names, null);
        Assert.Equal(2, entries.Length);
        var phone = entries[0];
        Assert.Equal("192.168.1.20:41555", phone.Serial); // the address form, even though the mDNS name came first
        Assert.Equal(["adb-R58M12345-AbCdEf._adb-tls-connect._tcp", "192.168.1.20:41555"], phone.Serials);
        Assert.Equal("Anna's S24", phone.Name);
        Assert.Equal("R58M12345", phone.Hw);
        Assert.Equal("sdk_gphone64", entries[1].Name); // no name set: the model
    }

    [Fact]
    public void TheSavedSerialStaysTheEntrysSerial()
    {
        const string mdns = "adb-R58M12345-AbCdEf._adb-tls-connect._tcp";
        var entry = AdbDeviceNames.Group(["192.168.1.20:41555", mdns], Names, mdns).Single();
        Assert.Equal(mdns, entry.Serial); // choosing it again must not rewrite what is saved
    }

    [Fact]
    public void AUsbSerialIsNeverMergedWithTheSamePhonesWifiOnes()
    {
        var entries = AdbDeviceNames.Group(["R58M12345", "192.168.1.20:41555"], Names, null);
        Assert.Equal(["R58M12345", "192.168.1.20:41555"], entries.Select(e => e.Serial));
    }

    [Fact]
    public void AMdnsNameIsMergedBeforeItsNameIsRead()
    {
        var entries = AdbDeviceNames.Group(["adb-R58M12345-AbCdEf._adb-tls-connect._tcp", "192.168.1.20:41555"],
            new Dictionary<string, AdbDeviceNames.Info> { ["192.168.1.20:41555"] = new(null, null, "R58M12345") }, null);
        Assert.Single(entries);
        Assert.Equal("R58M12345", entries[0].Hw);
        Assert.Null(entries[0].Name);
    }

    [Fact]
    public void PhonesWithUnknownSerialNumbersStayApart()
    {
        var entries = AdbDeviceNames.Group(["192.168.1.20:41555", "192.168.1.21:5555"], new Dictionary<string, AdbDeviceNames.Info>(), null);
        Assert.Equal(2, entries.Length);
        Assert.All(entries, e => Assert.Null(e.Name));
    }

    private sealed class FakeAdb
    {
        public readonly List<string> Calls = [];
        public Func<string, string> Answer = _ => "R1\nPixel 8\nDesk phone\n";
        public Task<string> Read(string adb, string serial, CancellationToken ct)
        {
            lock (Calls) Calls.Add(serial);
            var answer = Answer(serial);
            return answer == "!timeout" ? Task.FromException<string>(new TimeoutException()) : Task.FromResult(answer);
        }
    }

    [Fact]
    public async Task NamesAreReadInTheBackgroundOnceAndTheCallReturnsAtOnce()
    {
        var gate = new TaskCompletionSource<string>();
        var calls = 0;
        var names = new AdbDeviceNames((_, _, _) => { calls++; return gate.Task; }, () => 0);
        names.Observe("adb", ["A"]);
        Assert.Empty(names.Snapshot()); // Observe did not wait for the phone
        names.Observe("adb", ["A"]);    // a second poll while the read is out starts no second one
        gate.SetResult("R1\nPixel 8\nDesk phone\n");
        await names.Idle();
        Assert.Equal(1, calls);
        Assert.Equal("Desk phone", names.Snapshot()["A"].Name);
        names.Observe("adb", ["A"]);
        await names.Idle();
        Assert.Equal(1, calls); // known: not asked again
    }

    [Fact]
    public async Task ANameIsReadAgainAfterAWhileAndForgottenWhenTheSerialLeaves()
    {
        long now = 0;
        var adb = new FakeAdb();
        var names = new AdbDeviceNames(adb.Read, () => now);
        names.Observe("adb", ["A", "B"]);
        await names.Idle();
        Assert.Equal(2, adb.Calls.Count);

        now = AdbDeviceNames.RefreshMs - 1;
        names.Observe("adb", ["A", "B"]);
        await names.Idle();
        Assert.Equal(2, adb.Calls.Count);

        now = AdbDeviceNames.RefreshMs;
        adb.Answer = _ => "R1\nPixel 8\nRenamed\n";
        names.Observe("adb", ["A", "B"]);
        await names.Idle();
        Assert.Equal(4, adb.Calls.Count);
        Assert.Equal("Renamed", names.Snapshot()["A"].Name);

        names.Observe("adb", ["B"]); // A was unplugged: its Wi-Fi address may now be another phone
        Assert.DoesNotContain("A", names.Snapshot().Keys);
        Assert.Contains("B", names.Snapshot().Keys);
    }

    [Fact]
    public async Task RetainForgetsAGoneSerialWithoutAnySettingsPageAndNeverStoresOneThatLeftMidRead()
    {
        var gate = new TaskCompletionSource<string>();
        var names = new AdbDeviceNames((_, serial, _) => serial == "A" ? gate.Task : Task.FromResult("R1\nPixel 8\nDesk\n"), () => 0);
        names.Observe("adb", ["A", "B"]);
        // A's read is out (reads go one after the other, so B waits behind it)
        names.Retain(["B"]);  // the round: A was unplugged while its read was out
        gate.SetResult("R9\nOther\nSomeone else's phone\n");
        await names.Idle();
        Assert.Equal(["B"], names.Snapshot().Keys);
        names.Retain([]);
        Assert.Empty(names.Snapshot());
    }

    [Fact]
    public async Task ADeviceThatDoesNotAnswerIsAskedAgainOnlyAfterAGrowingWait()
    {
        long now = 1_000_000;
        var adb = new FakeAdb { Answer = s => s == "SLOW" ? "!timeout" : "R1\nPixel 8\nDesk phone\n" };
        var names = new AdbDeviceNames(adb.Read, () => now);
        names.Observe("adb", ["SLOW", "OK"]);
        await names.Idle();
        Assert.Equal(["SLOW", "OK"], adb.Calls); // one slow phone does not hold the other's name back
        Assert.Equal(["OK"], names.Snapshot().Keys);

        names.Observe("adb", ["SLOW", "OK"]); // at once: still waiting
        await names.Idle();
        Assert.Equal(2, adb.Calls.Count);

        now += AdbAutoConnect.RetryMs(1);
        names.Observe("adb", ["SLOW", "OK"]);
        await names.Idle();
        Assert.Equal(["SLOW", "OK", "SLOW"], adb.Calls);
    }

    [Fact]
    public async Task NothingIsReadWithoutAdbOrWhileTheSessionEnds()
    {
        var adb = new FakeAdb();
        var names = new AdbDeviceNames(adb.Read, () => 0);
        names.Observe(null, ["A"]);
        await names.Idle();
        Assert.Empty(adb.Calls);
        try
        {
            AdbReverse.MarkSessionEnding();
            names.Observe("adb", ["A"]);
            await names.Idle();
            Assert.Empty(adb.Calls);
        }
        finally { AdbReverse.ResetSessionEnding(); }
    }

    [Fact]
    public void EachPhoneKeepsItsOwnAppVersion()
    {
        var first = "ver" + Guid.NewGuid().ToString("N")[..12];
        var second = "ver" + Guid.NewGuid().ToString("N")[..12];
        PhoneRegistry.Touch(first, "Tablet", "USB", appVersion: "0.11.2");
        PhoneRegistry.Touch(second, "Phone", "Wi-Fi", appVersion: "0.11.0");
        Assert.Equal("0.11.2", PhoneRegistry.All().Single(p => p.Id == first).AppVersion);
        Assert.Equal("0.11.0", PhoneRegistry.All().Single(p => p.Id == second).AppVersion);

        // a request without it (a browser tab, an older app) leaves the version the phone last reported
        PhoneRegistry.Touch(first, "Tablet", "USB");
        Assert.Equal("0.11.2", PhoneRegistry.All().Single(p => p.Id == first).AppVersion);
        PhoneRegistry.Touch(first, "Tablet", "USB", appVersion: "0.11.3");
        Assert.Equal("0.11.3", PhoneRegistry.All().Single(p => p.Id == first).AppVersion);
        PhoneRegistry.Remove(first);
        PhoneRegistry.Remove(second);
    }

    [Theory]
    [InlineData("0.11.2", "0.11.2")]
    [InlineData("0.9.25+local", "0.9.25+local")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("<b>1</b>", null)]
    [InlineData("v1", null)]
    [InlineData("1.2.3 beta", null)]
    public void AnAppVersionIsShownOnlyInItsUsualShape(string? sent, string? kept) =>
        Assert.Equal(kept, PhoneRegistry.CleanAppVersion(sent));

    [Fact]
    public void AnOverlongAppVersionIsRefused() => Assert.Null(PhoneRegistry.CleanAppVersion("1." + new string('9', 40)));
}
