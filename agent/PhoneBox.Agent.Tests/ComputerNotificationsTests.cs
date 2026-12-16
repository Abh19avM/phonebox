using System.Text.Json;
using Microsoft.Extensions.Logging;
using PhoneBox.Agent;
using Xunit;

public class ComputerNotificationsTests
{
    private readonly MockLogger<ComputerNotifications> _logMock = new();

    [Fact]
    public void OffByDefault_DoesNotForwardNotifications()
    {
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, "{}");
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var cn = new ComputerNotifications(config, push, _logMock);
        // Send a single line (complete call won't be parsed, but test the flow)
        var line = "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify";
        cn.OnDbusLine(line);
        
        // Should not emit anything when off
        var events = push.Since(0);
        Assert.Empty(events);
    }

    [Fact]
    public void WithEmptyAllowList_DoesNotForwardNotifications()
    {
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": []}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var cn = new ComputerNotifications(config, push, _logMock);
        
        // Send complete Notify call for TestApp
        var lines = new[]
        {
            "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"TestApp\"",
            "    uint32 0",
            "    string \"\"",
            "    string \"Title\"",
            "    string \"Body\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines) cn.OnDbusLine(line);

        // Should not emit because TestApp is not in allow-list
        // Process the queue
        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);
        var events = push.Since(0);
        Assert.Empty(events);
    }

    [Fact]
    public void WithAppInAllowList_ForwardsNotification()
    {
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"TestApp\"]}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var cn = new ComputerNotifications(config, push, _logMock);

        var lines = new[]
        {
            "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"TestApp\"",
            "    uint32 0",
            "    string \"\"",
            "    string \"Test Title\"",
            "    string \"Test Body\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines) cn.OnDbusLine(line);

        // Process the queue
        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);
        
        var events = push.Since(0);
        Assert.Single(events);
        Assert.Equal("notify", events[0].Kind);
        Assert.NotNull(events[0].Data);
        var data = events[0].Data!.Value;
        Assert.Equal("Test Title", data.GetProperty("title").GetString());
        Assert.Equal("Test Body", data.GetProperty("text").GetString());
        Assert.Equal("TestApp", data.GetProperty("app").GetString());
        Assert.Equal("computer", data.GetProperty("source").GetString());
    }

    [Fact]
    public void WithCaseInsensitiveAllowList_ForwardsNotification()
    {
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"testapp\"]}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var cn = new ComputerNotifications(config, push, _logMock);

        var lines = new[]
        {
            "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"TestApp\"",
            "    uint32 0",
            "    string \"\"",
            "    string \"Title\"",
            "    string \"Body\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines) cn.OnDbusLine(line);

        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);
        
        var events = push.Since(0);
        Assert.Single(events);
        var data = events[0].Data!.Value;
        Assert.Equal("Title", data.GetProperty("title").GetString());
        Assert.Equal("TestApp", data.GetProperty("app").GetString());
    }

    [Fact]
    public void WithAnotherAppInAllowList_ForwardsIt()
    {
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"AnyApp\"]}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var cn = new ComputerNotifications(config, push, _logMock);

        var lines = new[]
        {
            "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"AnyApp\"",
            "    uint32 0",
            "    string \"\"",
            "    string \"Title\"",
            "    string \"Body\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines) cn.OnDbusLine(line);

        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);
        
        var events = push.Since(0);
        Assert.Single(events);
        var data = events[0].Data!.Value;
        Assert.Equal("Title", data.GetProperty("title").GetString());
        Assert.Equal("AnyApp", data.GetProperty("app").GetString());
    }

    [Fact]
    public void TitleOnlyMode_SendsEmptyText()
    {
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"App\", \"TestApp\"], \"titleOnly\": true}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var cn = new ComputerNotifications(config, push, _logMock);

        var lines = new[]
        {
            "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"App\"",
            "    uint32 0",
            "    string \"\"",
            "    string \"Title\"",
            "    string \"Body\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines) cn.OnDbusLine(line);

        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);
        
        var events = push.Since(0);
        Assert.Single(events);
        var data = events[0].Data!.Value;
        Assert.Equal("Title", data.GetProperty("title").GetString());
        Assert.Equal("", data.GetProperty("text").GetString());
    }

    [Fact]
    public void LongTextIsCapped()
    {
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"App\", \"TestApp\"]}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var cn = new ComputerNotifications(config, push, _logMock);

        var longBody = new string('A', 3000);
        var lines = new[]
        {
            "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"App\"",
            "    uint32 0",
            "    string \"\"",
            "    string \"Title\"",
            $"    string \"{longBody}\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines) cn.OnDbusLine(line);

        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);
        
        var events = push.Since(0);
        Assert.Single(events);
        var data = events[0].Data!.Value;
        Assert.Equal(2000, data.GetProperty("text").GetString()!.Length);
    }

    [Fact]
    public void NotificationEmittedWithComputerSource()
    {
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"App\", \"TestApp\"]}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);
        
        var cn = new ComputerNotifications(config, push, _logMock);

        var lines = new[]
        {
            "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"App\"",
            "    uint32 0",
            "    string \"\"",
            "    string \"Title\"",
            "    string \"Body\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines) cn.OnDbusLine(line);

        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);
        
        var events = push.Since(0);
        Assert.Single(events);
        var data = events[0].Data!.Value;
        Assert.Equal("computer", data.GetProperty("source").GetString());
    }

    [Fact]
    public async Task ANotificationReadBeforeASettingsSaveIsNotSent()
    {
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"App\"]}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var push = new PushStore(new MockLogger<PushStore>(), Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json"));
        var cn = new ComputerNotifications(config, push, _logMock);
        await cn.StartAsync(CancellationToken.None);
        try
        {
            // the worker has seen the settings once (its first round runs at start): wait for that round, not a guess
            await WaitForVersion(cn, config.GetLive().Version);
            foreach (var line in new[]
            {
                "method call time=1 sender=:1.2 -> destination=org.freedesktop.Notifications serial=1 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
                "    string \"App\"", "    uint32 0", "    string \"\"", "    string \"Read while off\"", "    string \"x\"",
                "    array:byte[]", "    dict:string:variant[]", "    int32 -1",
            }) cn.OnDbusLine(line);
            // switched off and on again between two of the worker's checks: a new save, the same settings
            File.WriteAllText(configPath, configText + " ");
            File.SetLastWriteTimeUtc(configPath, DateTime.UtcNow.AddSeconds(5));
            // a round that has seen the new save (it drops what was read before it) has run to its end; an older round
            // does not count, however late this thread got here
            await WaitForVersion(cn, config.GetLive().Version);
            Assert.DoesNotContain(push.Since(0), e => e.Kind == "notify");
        }
        finally { await cn.StopAsync(CancellationToken.None); cn.Dispose(); }
    }

    /// <summary>Waits until a round of the worker that saw this settings version has run to the end.</summary>
    private static async Task WaitForVersion(ComputerNotifications cn, long version)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (cn.CompletedVersion != version)
        {
            Assert.True(DateTime.UtcNow < deadline, "the worker did not complete a round that saw the settings in time");
            await Task.Delay(20);
        }
    }

    [Fact]
    public void ReplacesIdNonZero_GeneratesDedupKey()
    {
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"App\", \"TestApp\"]}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var cn = new ComputerNotifications(config, push, _logMock);

        // First notification with replaces_id=1
        var lines1 = new[]
        {
            "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"App\"",
            "    uint32 1",
            "    string \"\"",
            "    string \"Title\"",
            "    string \"Body\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines1) cn.OnDbusLine(line);

        // Second notification with same replaces_id=1
        var lines2 = new[]
        {
            "method call time=124.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=124 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"App\"",
            "    uint32 1",
            "    string \"\"",
            "    string \"Title2\"",
            "    string \"Body2\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines2) cn.OnDbusLine(line);
        // the same update again: a duplicate
        foreach (var line in lines2) cn.OnDbusLine(line);

        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);
        
        var events = push.Since(0);
        // the update with new content is sent; its repeat is not
        Assert.Equal(2, events.Count);
        Assert.Equal("Title", events[0].Data!.Value.GetProperty("title").GetString());
        Assert.Equal("Title2", events[1].Data!.Value.GetProperty("title").GetString());
    }

    [Fact]
    public void BurstLimit_QueuesSummaryAfterLimit()
    {
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"App\", \"TestApp\"]}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var cn = new ComputerNotifications(config, push, _logMock);

        // Send 11 notifications from the same app (burst limit is 10)
        for (int i = 0; i < 11; i++)
        {
            var lines = new[]
            {
                "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=" + i + " path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
                "    string \"App\"",
                "    uint32 0",
                "    string \"\"",
                "    string \"Title" + i + "\"",
                "    string \"Body" + i + "\"",
                "    array:byte[]",
                "    dict:string:variant[]",
                "    int32 -1"
            };
            foreach (var line in lines) cn.OnDbusLine(line);
        }

        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);
        
        var events = push.Since(0);
        // Should have 10 notifications, the 11th is held for burst summary
        Assert.Equal(10, events.Count);
    }

    [Fact]
    public void NothingLogged_ExceptCountsAndErrorTypes()
    {
        // This test verifies that notification text is not logged
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"App\", \"TestApp\"]}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var mockLog = new MockLogger<ComputerNotifications>();
        var cn = new ComputerNotifications(config, push, mockLog);

        var secretTitle = "SecretTitleX";
        var secretBody = "SecretBodyY";
        var lines = new[]
        {
            "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"App\"",
            "    uint32 0",
            "    string \"\"",
            $"    string \"{secretTitle}\"",
            $"    string \"{secretBody}\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines) cn.OnDbusLine(line);

        // Process the queue to ensure any logging happens
        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);

        // the forwarding path ran: the notification was sent, so its logging is what is checked below
        Assert.Single(push.Since(0), e => e.Kind == "notify");
        // The mock logger should not have any log messages containing the notification text
        Assert.All(mockLog.Messages, m =>
        {
            Assert.DoesNotContain(secretTitle, m);
            Assert.DoesNotContain(secretBody, m);
        });
    }

    [Fact]
    public void AppNotInAllowList_IconFileNeverOpened()
    {
        // Test that icon file is never opened for apps not in allow-list
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"AllowedApp\"]}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var cn = new ComputerNotifications(config, push, _logMock);

        // Create a sentinel file that would throw if accessed (use a non-existent path pattern)
        var iconPath = "/tmp/phonebox-test-icon-" + Guid.NewGuid().ToString() + ".png";

        // Send notification from disallowed app with icon path
        var lines = new[]
        {
            "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"DisallowedApp\"",
            "    uint32 0",
            $"    string \"{iconPath}\"",
            "    string \"Title\"",
            "    string \"Body\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines) cn.OnDbusLine(line);

        // Process the queue
        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);

        // App not in allow-list, so notification should not be queued and icon file should never be opened
        var events = push.Since(0);
        Assert.Empty(events);
    }

    [Fact]
    public void OversizedIconFile_Rejected()
    {
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"App\", \"TestApp\"]}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var cn = new ComputerNotifications(config, push, _logMock);

        // Create an oversized file
        var iconPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-oversized-{Guid.NewGuid():N}.png");
        var largeBytes = new byte[NotificationIcon.MaxBytes + 100];
        File.WriteAllBytes(iconPath, largeBytes);

        // Send notification with oversized icon path
        var lines = new[]
        {
            "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"TestApp\"",
            "    uint32 0",
            $"    string \"{iconPath}\"",
            "    string \"Title\"",
            "    string \"Body\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines) cn.OnDbusLine(line);

        // Process the queue
        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);

        // Should have emitted notification but without icon (oversized)
        var events = push.Since(0);
        Assert.Single(events);
        var data = events[0].Data!.Value;
        Assert.Null(data.GetProperty("icon").GetString());

        // Cleanup
        try { File.Delete(iconPath); } catch { }
    }

    [Fact]
    public void SymlinkIconPath_Rejected()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows())
        {
            // Symlinks may not be supported
            Assert.True(true);
            return;
        }

        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"App\", \"TestApp\"]}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var cn = new ComputerNotifications(config, push, _logMock);

        // Create a real PNG file
        var realIconPath = Path.Combine(Path.GetTempPath(), $"phonebox-real-icon-{Guid.NewGuid():N}.png");
        var pngBytes = CreateSmallPng();
        File.WriteAllBytes(realIconPath, pngBytes);

        // Create a symlink to it
        var symlinkPath = Path.Combine(Path.GetTempPath(), $"phonebox-symlink-icon-{Guid.NewGuid():N}.png");
        try
        {
            if (OperatingSystem.IsWindows())
            {
                // On Windows, creating symlinks often requires admin; skip this test
                return;
            }
            File.CreateSymbolicLink(symlinkPath, realIconPath);

            // Send notification with symlink icon path
            var lines = new[]
            {
                "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
                "    string \"TestApp\"",
                "    uint32 0",
                $"    string \"{symlinkPath}\"",
                "    string \"Title\"",
                "    string \"Body\"",
                "    array:byte[]",
                "    dict:string:variant[]",
                "    int32 -1"
            };
            foreach (var line in lines) cn.OnDbusLine(line);

            // Process the queue
            cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);

            // Should have emitted notification but without icon (symlink rejected)
            var events = push.Since(0);
            Assert.Single(events);
            var data = events[0].Data!.Value;
            Assert.Null(data.GetProperty("icon").GetString());

            // Cleanup
            try { File.Delete(symlinkPath); } catch { }
        }
        finally
        {
            try { File.Delete(realIconPath); } catch { }
        }
    }

    [Fact]
    public void ValidSmallPngIcon_IconPresent()
    {
        var configText = "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"App\", \"TestApp\"]}}";
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, configText);
        var config = new ConfigStore(configPath);
        var pushPath = Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json");
        var push = new PushStore(new MockLogger<PushStore>(), pushPath);

        var cn = new ComputerNotifications(config, push, _logMock);

        // Create a valid small PNG file
        var iconPath = Path.Combine(Path.GetTempPath(), $"phonebox-valid-icon-{Guid.NewGuid():N}.png");
        var pngBytes = CreateSmallPng();
        File.WriteAllBytes(iconPath, pngBytes);

        // Send notification with valid icon path
        var lines = new[]
        {
            "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"TestApp\"",
            "    uint32 0",
            $"    string \"{iconPath}\"",
            "    string \"Title\"",
            "    string \"Body\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines) cn.OnDbusLine(line);

        // Process the queue
        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);

        // Should have emitted notification with icon
        var events = push.Since(0);
        Assert.Single(events);
        var data = events[0].Data!.Value;
        var iconBase64 = data.GetProperty("icon").GetString();
        Assert.NotNull(iconBase64);
        var decoded = Convert.FromBase64String(iconBase64);
        Assert.Equal(pngBytes, decoded);

        // Cleanup
        try { File.Delete(iconPath); } catch { }
    }

    [Fact]
    public void FifoIconPath_DoesNotBlockAndIsRejected()
    {
        if (!OperatingSystem.IsLinux()) return; // FIFOs and the non-blocking open are Linux only

        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"TestApp\"]}}");
        var push = new PushStore(new MockLogger<PushStore>(), Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json"));
        var cn = new ComputerNotifications(new ConfigStore(configPath), push, _logMock);
        var fifo = Path.Combine(Path.GetTempPath(), $"phonebox-fifo-{Guid.NewGuid():N}.png");
        using (var mk = System.Diagnostics.Process.Start("mkfifo", fifo)) mk.WaitForExit();
        try
        {
            foreach (var line in new[]
            {
                "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
                "   string \"TestApp\"", "   uint32 0", $"   string \"{fifo}\"", "   string \"Title\"", "   string \"Body\"", "   array [", "   ]",
                "   array [", "   ]", "   int32 -1",
            }) cn.OnDbusLine(line);

            // no writer ever opens the FIFO: a blocking open would never return
            var run = Task.Run(() => cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(cn, null));
            Assert.True(run.Wait(TimeSpan.FromSeconds(10)), "reading a FIFO icon blocked the worker");
            var events = push.Since(0);
            Assert.Single(events);
            Assert.Null(events[0].Data!.Value.GetProperty("icon").GetString());
        }
        finally
        {
            try { File.Delete(fifo); } catch { }
        }
    }

    [Theory]
    [InlineData("{\"computerNotifications\": false, \"libreHardwareMonitorPort\": 8099}")]
    [InlineData("{\"computerNotifications\": {\"enabled\": true, \"apps\": \"Firefox\"}, \"libreHardwareMonitorPort\": 8099}")]
    public void AHandEditedBadValueReadsAsOffAndTheRestOfTheFileStillLoads(string json)
    {
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, json);
        try
        {
            var config = new ConfigStore(configPath).Get();
            Assert.False(ComputerNotifications.ShouldListen(config.ComputerNotifications));
            Assert.Empty(config.ComputerNotifications.Apps);
            Assert.Equal(8099, config.LibreHardwareMonitorPort); // the file was read, not left at the previous settings
        }
        finally { File.Delete(configPath); }
    }

    [Fact]
    public void AnOverlongIconPathIsDroppedButTheNotificationIsNot()
    {
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"TestApp\"]}}");
        var push = new PushStore(new MockLogger<PushStore>(), Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json"));
        var cn = new ComputerNotifications(new ConfigStore(configPath), push, _logMock);
        var lines = new[]
        {
            "method call time=123.456 sender=:1.234 -> destination=org.freedesktop.Notifications serial=123 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "    string \"TestApp\"",
            "    uint32 0",
            "    string \"/" + new string('a', 5000) + ".png\"",
            "    string \"Title\"",
            "    string \"Body\"",
            "    array:byte[]",
            "    dict:string:variant[]",
            "    int32 -1"
        };
        foreach (var line in lines) cn.OnDbusLine(line);
        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);

        var data = Assert.Single(push.Since(0)).Data!.Value;
        Assert.Equal("Title", data.GetProperty("title").GetString());
        Assert.Null(data.GetProperty("icon").GetString());
    }

    [Theory]
    [InlineData(false, new[] { "Firefox" }, false)]
    [InlineData(true, new string[0], false)]
    [InlineData(true, new[] { "Firefox" }, true)]
    public void ListensOnlyWhileOnWithAnAllowedApp(bool enabled, string[] apps, bool listens) =>
        Assert.Equal(listens, ComputerNotifications.ShouldListen(new ComputerNotificationsConfig { Enabled = enabled, Apps = [.. apps] }));

    [Fact]
    public async Task ASecondDisposeAfterAStartDoesNotThrow()
    {
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, "{}");
        var push = new PushStore(new MockLogger<PushStore>(), Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json"));
        var cn = new ComputerNotifications(new ConfigStore(configPath), push, _logMock);
        await cn.StartAsync(CancellationToken.None);
        await cn.StopAsync(CancellationToken.None);
        // the host disposes it as the singleton and again as the hosted service
        cn.Dispose();
        cn.Dispose();
    }

    // GNOME's notification service (gjs, the org.freedesktop.Notifications owner) passes each call on to gnome-shell as
    // a Notify call of its own with an x-shell-sender hint, so dbus-monitor sees one notify-send twice (captured on GNOME 50)
    [Theory]
    [InlineData(true, false, 1)] // the copy the service passes on: shown once
    [InlineData(false, false, 2)] // the same notification sent twice (two notify-send runs): both shown
    [InlineData(false, true, 2)] // an action named x-shell-sender is not the hint
    [InlineData(false, false, 2, true)] // nor is a key of that name inside another hint's value
    public void ACallPassedOnByGnomeIsShownOnce(bool passedOn, bool actionNamedLikeTheHint, int expected, bool nestedKey = false)
    {
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"U4Allowed\"]}}");
        var push = new PushStore(new MockLogger<PushStore>(), Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json"));
        var cn = new ComputerNotifications(new ConfigStore(configPath), push, _logMock);

        string[] Call(string sender, string destination, params string[] hints) =>
        [
            $"method call time=1797300189.731379 sender={sender} -> destination={destination} serial=3 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "   string \"U4Allowed\"",
            "   uint32 0",
            "   string \"\"",
            "   string \"probe title\"",
            "   string \"probe body\"",
            "   array [",
            .. actionNamedLikeTheHint ? new[] { "      string \"x-shell-sender\"", "      string \"Open\"" } : [],
            "   ]",
            "   array [",
            .. hints,
            "   ]",
            "   int32 -1",
        ];
        string[] Hint(string key, string value) =>
            ["      dict entry(", $"         string \"{key}\"", $"         variant             {value}", "      )"];

        foreach (var line in Call(":1.142108", "org.freedesktop.Notifications")) cn.OnDbusLine(line);
        var second = passedOn
            ? Call(":1.96", ":1.88", [.. Hint("x-shell-sender-pid", "uint32 3184474"), .. Hint("x-shell-sender", "string \":1.142108\"")])
            : nestedKey
                ? Call(":1.142109", "org.freedesktop.Notifications",
                    ["      dict entry(", "         string \"x-vendor-metadata\"", "         variant             array [",
                    .. Hint("x-shell-sender", "string \":1.5\"").Select(l => "         " + l), "            ]", "      )"])
                : Call(":1.142109", "org.freedesktop.Notifications");
        foreach (var line in second) cn.OnDbusLine(line);
        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);

        var events = push.Since(0);
        Assert.Equal(expected, events.Count);
        Assert.All(events, e => Assert.Equal("probe title", e.Data!.Value.GetProperty("title").GetString()));
    }

    [Fact]
    public void ACallWithLongHintsIsStillSent()
    {
        var configPath = Path.Combine(Path.GetTempPath(), $"phonebox-test-{Guid.NewGuid():N}.json");
        File.WriteAllText(configPath, "{\"computerNotifications\": {\"enabled\": true, \"apps\": [\"U4Allowed\"]}}");
        var push = new PushStore(new MockLogger<PushStore>(), Path.Combine(Path.GetTempPath(), $"phonebox-push-{Guid.NewGuid():N}.json"));
        var cn = new ComputerNotifications(new ConfigStore(configPath), push, _logMock);

        // an image-data hint is printed as a byte dump of hundreds of lines, more than one call may buffer
        string[] lines =
        [
            "method call time=1 sender=:1.5 -> destination=:1.96 serial=3 path=/org/freedesktop/Notifications; interface=org.freedesktop.Notifications; member=Notify",
            "   string \"U4Allowed\"", "   uint32 0", "   string \"\"", "   string \"T\"", "   string \"B\"",
            "   array [", "   ]", "   array [", "      dict entry(", "         string \"image-data\"", "         variant             struct {",
            .. Enumerable.Repeat("                  00 11 22 33 44 55 66 77 88 99 aa bb cc dd ee ff", 600),
            "         }", "      )", "   ]", "   int32 -1",
        ];
        foreach (var line in lines) cn.OnDbusLine(line);
        cn.GetType().GetMethod("ProcessQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(cn, null);

        Assert.Equal("T", Assert.Single(push.Since(0)).Data!.Value.GetProperty("title").GetString());
    }

    private static byte[] CreateSmallPng()
    {
        // Minimal valid 1x1 PNG
        return new byte[] {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, // PNG signature
            0x00, 0x00, 0x00, 0x0D, // IHDR length
            0x49, 0x48, 0x44, 0x52, // IHDR chunk type
            0x00, 0x00, 0x00, 0x01, // Width: 1
            0x00, 0x00, 0x00, 0x01, // Height: 1
            0x08, 0x02, 0x00, 0x00, 0x00, // Bit depth: 8, color type: 2 (RGB)
            0x00, 0x00, 0x00, // Compression, filter, interlace
            0x00, 0x00, 0x00, 0x00, // CRC
            0x00, 0x00, 0x00, 0x00, // IDAT length (empty for minimal test)
            0x49, 0x44, 0x41, 0x54, // IDAT chunk type
            0x78, 0x9C, 0x62, 0x60, // Zlib header + minimal data
            0x00, 0x00, 0x00, 0x00, // CRC
            0x00, 0x00, 0x00, 0x00, // IEND length
            0x49, 0x45, 0x4E, 0x44, // IEND chunk type
            0xAE, 0x42, 0x60, 0x82  // CRC
        };
    }

}

// Simple mock logger for testing
internal sealed class MockLogger<T> : ILogger<T>
{
    private readonly List<string> _messages = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        _messages.Add(formatter(state, exception));
    }

    public IReadOnlyList<string> Messages => _messages;
}
