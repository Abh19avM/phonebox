using System.Text.Json;
using PhoneBox.Agent;
using Xunit;

/// <summary>The picture a mirrored computer notification carries: the image-path hint and file:// app icons, read through
/// the same checks as a plain icon path (a regular file, no links on the way, a small PNG).</summary>
public sealed class ComputerNotificationPictureTests : IDisposable
{
    private readonly string _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"phonebox-pic-{Guid.NewGuid():N}")).FullName;

    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    // the signature and an IHDR for a w x h picture: all the agent checks of a PNG before the phone draws it
    private static byte[] Png(int w, int h, byte fill = 1)
    {
        var png = new byte[40];
        Array.Fill(png, fill);
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(png, 0);
        png[16] = (byte)(w >> 24); png[17] = (byte)(w >> 16); png[18] = (byte)(w >> 8); png[19] = (byte)w;
        png[20] = (byte)(h >> 24); png[21] = (byte)(h >> 16); png[22] = (byte)(h >> 8); png[23] = (byte)h;
        return png;
    }

    private string Save(string name, byte[] bytes)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    [Fact]
    public void AFileUriNamesTheSameFileAsItsPath()
    {
        var path = Save("a.png", Png(48, 48));
        Assert.Equal(File.ReadAllBytes(path), ComputerNotifications.TryReadIcon(new Uri(path).AbsoluteUri));
    }

    [Fact]
    public void APercentEncodedFileUriIsDecoded()
    {
        if (OperatingSystem.IsWindows()) return; // "file://" + a drive path is not a URI there; the other tests use new Uri(path)
        var path = Save("two words.png", Png(48, 48));
        var uri = "file://" + path.Replace(" ", "%20");
        Assert.Equal(File.ReadAllBytes(path), ComputerNotifications.TryReadIcon(uri));
    }

    [Theory]
    [InlineData("file://example.com/tmp/a.png")] // a file on another machine
    [InlineData("file:///etc/../etc/passwd")] // not a PNG
    [InlineData("file://")]
    [InlineData("file:relative.png")]
    public void ANonLocalOrNonPngFileUriIsIgnored(string uri) => Assert.Null(ComputerNotifications.TryReadIcon(uri));

    [Fact]
    public void AFileUriToALinkIsIgnored()
    {
        if (OperatingSystem.IsWindows()) return; // creating a symlink there often needs admin (the older link tests skip too)
        var target = Save("real.png", Png(48, 48));
        var link = Path.Combine(_dir, "link.png");
        File.CreateSymbolicLink(link, target);
        Assert.Null(ComputerNotifications.TryReadIcon(new Uri(link).AbsoluteUri));
    }

    [Fact]
    public void AFileUriToABigPictureIsIgnored()
    {
        var path = Save("big.png", Png(300, 300));
        Assert.Null(ComputerNotifications.TryReadIcon(new Uri(path).AbsoluteUri));
    }

    private static string[] Call(string appIcon, params string[] hints) => CallReplacing(0, appIcon, hints);

    private static string[] CallReplacing(uint replacesId, string appIcon, params string[] hints) =>
    [
        "method call time=1797300189.731379 sender=:1.5 -> destination=org.freedesktop.Notifications serial=3 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
        "   string \"PicApp\"",
        $"   uint32 {replacesId}",
        $"   string \"{appIcon}\"",
        "   string \"title\"",
        "   string \"body\"",
        "   array [",
        "   ]",
        "   array [",
        .. hints,
        "   ]",
        "   int32 -1",
    ];

    private static string[] Hint(string key, string value) =>
        ["      dict entry(", $"         string \"{key}\"", $"         variant             {value}", "      )"];

    private JsonElement Forward(string[] lines)
    {
        var configPath = Path.Combine(_dir, "config.json");
        File.WriteAllText(configPath, "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"PicApp\"]}}");
        var push = new PushStore(new MockLogger<PushStore>(), Path.Combine(_dir, "push.json"));
        var cn = new ComputerNotifications(new ConfigStore(configPath), push, new MockLogger<ComputerNotifications>());
        foreach (var line in lines) cn.OnDbusLine(line);
        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);
        var events = push.Since(0);
        Assert.Single(events);
        return events[0].Data!.Value;
    }

    [Fact]
    public void TheImagePathHintIsSentAsTheNotificationPicture()
    {
        var path = Save("photo.png", Png(64, 64));
        var data = Forward(Call("", Hint("image-path", $"string \"{path}\"")));
        Assert.Equal(Convert.ToBase64String(File.ReadAllBytes(path)), data.GetProperty("icon").GetString());
    }

    [Fact]
    public void TheOlderImageUnderscorePathHintCountsToo()
    {
        var path = Save("photo.png", Png(64, 64));
        var data = Forward(Call("", Hint("image_path", $"string \"{path}\"")));
        Assert.Equal(Convert.ToBase64String(File.ReadAllBytes(path)), data.GetProperty("icon").GetString());
    }

    [Fact]
    public void TheImagePathHintWinsOverTheAppIcon()
    {
        var photo = Save("photo.png", Png(64, 64, 7));
        var appIcon = Save("app.png", Png(32, 32, 9));
        var data = Forward(Call(appIcon, Hint("image-path", $"string \"{photo}\"")));
        Assert.Equal(Convert.ToBase64String(File.ReadAllBytes(photo)), data.GetProperty("icon").GetString());
    }

    [Fact]
    public void AnAppIconFileUriIsSentWhenThereIsNoHint()
    {
        var appIcon = Save("app.png", Png(32, 32, 9));
        var data = Forward(Call(new Uri(appIcon).AbsoluteUri));
        Assert.Equal(Convert.ToBase64String(File.ReadAllBytes(appIcon)), data.GetProperty("icon").GetString());
    }

    [Fact]
    public void AnImagePathThatIsNotUsableFallsBackToNoPicture()
    {
        // the hint wins even when it fails: the notification is still sent, without a picture
        var data = Forward(Call("", Hint("image-path", "string \"/nonexistent/photo.png\"")));
        Assert.Equal(JsonValueKind.Null, data.GetProperty("icon").ValueKind);
        Assert.Equal("title", data.GetProperty("title").GetString());
    }

    [Fact]
    public void AnImagePathInsideAnotherHintsValueIsNotTheHint()
    {
        var photo = Save("photo.png", Png(64, 64));
        string[] nested = ["      dict entry(", "         string \"x-vendor-metadata\"", "         variant             array [",
            .. Hint("image-path", $"string \"{photo}\"").Select(l => "         " + l), "            ]", "      )"];
        var data = Forward(Call("", nested));
        Assert.Equal(JsonValueKind.Null, data.GetProperty("icon").ValueKind);
    }

    [Fact]
    public void TitleOnlyKeepsTheNotificationsOwnPictureOffThePhoneButNotTheAppIcon()
    {
        var photo = Save("photo.png", Png(64, 64, 7));
        var appIcon = Save("app.png", Png(32, 32, 9));
        var configPath = Path.Combine(_dir, "title-only.json");
        File.WriteAllText(configPath, "{\"computerNotifications\": {\"enabled\": true, \"titleOnly\": true, \"apps\": [\"PicApp\"]}}");
        var push = new PushStore(new MockLogger<PushStore>(), Path.Combine(_dir, "push2.json"));
        var cn = new ComputerNotifications(new ConfigStore(configPath), push, new MockLogger<ComputerNotifications>());
        foreach (var line in Call(appIcon, Hint("image-path", $"string \"{photo}\""))) cn.OnDbusLine(line);
        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);
        var data = push.Since(0).Single().Data!.Value;
        Assert.Equal("", data.GetProperty("text").GetString());
        Assert.Equal(Convert.ToBase64String(File.ReadAllBytes(appIcon)), data.GetProperty("icon").GetString());
    }

    private static readonly System.Reflection.MethodInfo ProcessQueue =
        typeof(ComputerNotifications).GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

    [Fact]
    public void TitleOnlyTurnedOnWhileTheNotificationWasQueuedKeepsItsOwnPictureOffThePhone()
    {
        var photo = Save("photo.png", Png(64, 64, 7));
        var configPath = Path.Combine(_dir, "late.json");
        File.WriteAllText(configPath, "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"PicApp\"]}}");
        // the store reloads when the file's write time changes; two writes in a few milliseconds can share one, so the
        // first gets a time in the past and the second one in the future
        File.SetLastWriteTimeUtc(configPath, DateTime.UtcNow.AddMinutes(-1));
        var store = new ConfigStore(configPath);
        var push = new PushStore(new MockLogger<PushStore>(), Path.Combine(_dir, "push3.json"));
        var cn = new ComputerNotifications(store, push, new MockLogger<ComputerNotifications>());
        foreach (var line in Call("", Hint("image-path", $"string \"{photo}\""))) cn.OnDbusLine(line);
        // queued with its picture; the switch is turned on before the worker emits it
        File.WriteAllText(configPath, "{\"computerNotifications\": {\"enabled\": true, \"titleOnly\": true, \"apps\": [\"PicApp\"]}}");
        File.SetLastWriteTimeUtc(configPath, DateTime.UtcNow.AddMinutes(1));
        // what the worker will read: if this fails the store missed the write, if the checks below fail ProcessQueue is at fault
        Assert.True(store.Get().ComputerNotifications.TitleOnly, "the config store did not see the second write");
        ProcessQueue.Invoke(cn, null);
        var data = push.Since(0).Single().Data!.Value;
        Assert.Equal("", data.GetProperty("text").GetString());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("icon").ValueKind);
    }

    [Fact]
    public void AReplacementThatOnlyChangesThePictureIsNotARepeat()
    {
        var photo = Save("photo.png", Png(64, 64, 7));
        var configPath = Path.Combine(_dir, "replace.json");
        File.WriteAllText(configPath, "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"PicApp\"]}}");
        var push = new PushStore(new MockLogger<PushStore>(), Path.Combine(_dir, "push4.json"));
        var cn = new ComputerNotifications(new ConfigStore(configPath), push, new MockLogger<ComputerNotifications>());
        void Send()
        {
            foreach (var line in CallReplacing(5, "", Hint("image-path", $"string \"{photo}\""))) cn.OnDbusLine(line);
            ProcessQueue.Invoke(cn, null);
        }
        Send();
        Send(); // exact repeat: suppressed
        Assert.Single(push.Since(0));
        File.WriteAllBytes(photo, Png(64, 64, 8)); // the app overwrites the same file with a new picture
        Send();
        var events = push.Since(0);
        Assert.Equal(2, events.Count);
        Assert.Equal(Convert.ToBase64String(File.ReadAllBytes(photo)), events[1].Data!.Value.GetProperty("icon").GetString());
    }

    [Fact]
    public void TitleOnlyTurnedOnWhileQueuedSendsTheAppIconInPlaceOfThePicture()
    {
        var photo = Save("photo.png", Png(64, 64, 7));
        var appIcon = Save("app.png", Png(32, 32, 9));
        var configPath = Path.Combine(_dir, "late-icon.json");
        File.WriteAllText(configPath, "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"PicApp\"]}}");
        File.SetLastWriteTimeUtc(configPath, DateTime.UtcNow.AddMinutes(-1));
        var push = new PushStore(new MockLogger<PushStore>(), Path.Combine(_dir, "push5.json"));
        var cn = new ComputerNotifications(new ConfigStore(configPath), push, new MockLogger<ComputerNotifications>());
        foreach (var line in Call(appIcon, Hint("image-path", $"string \"{photo}\""))) cn.OnDbusLine(line);
        File.WriteAllText(configPath, "{\"computerNotifications\": {\"enabled\": true, \"titleOnly\": true, \"apps\": [\"PicApp\"]}}");
        File.SetLastWriteTimeUtc(configPath, DateTime.UtcNow.AddMinutes(1));
        ProcessQueue.Invoke(cn, null);
        var data = push.Since(0).Single().Data!.Value;
        Assert.Equal("", data.GetProperty("text").GetString());
        // the same as when Title only was on before the notification was queued
        Assert.Equal(Convert.ToBase64String(File.ReadAllBytes(appIcon)), data.GetProperty("icon").GetString());
    }
}
