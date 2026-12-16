using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace PhoneBox.Agent;

/// <summary>
/// Forwards Linux system notifications to the panel. Text is held in memory only and never logged.
/// The listener runs only while <see cref="ComputerNotificationsConfig.Enabled"/> is on and the allow-list names at
/// least one app; only apps on the allow-list are forwarded.
/// </summary>
public sealed class ComputerNotifications : IHostedService, IDisposable
{
    private const int MaxTitle = 200, MaxText = 2000, MaxApp = 100;
    /// <summary>The longest icon path kept with a queued notification; a longer one is dropped, the notification is not.</summary>
    private const int MaxIcon = 4096;
    private const int MaxQueued = 50;
    /// <summary>Lines one Notify call may take before its buffer is dropped (a body can span lines).</summary>
    private const int MaxCallLines = 200;
    private const int BurstLimit = 10, BurstWindowMs = 10_000;
    private const int SwitchCheckMs = 5000;

    private readonly ConfigStore _config;
    private readonly PushStore _push;
    private readonly ILogger<ComputerNotifications> _log;
    private DesktopNotifications? _listener;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, BurstWindow> _burstWindows = [];
    private readonly HashSet<string> _dedupKeys = [];
    private readonly Queue<PendingNotification> _queue = new();
    private readonly List<string> _lineBuffer = [];
    /// <summary>A call read up to its actions array, held until its hints have gone by (see <see cref="OnDbusLine"/>).</summary>
    private NotificationData? _held;
    private string _heldIndent = "";
    private bool _heldAfterDictEntry;
    /// <summary>The top-level hint whose value is on the next line: image-path or image_path.</summary>
    private bool _heldImagePathKey;
    private CancellationTokenSource? _stop;
    private Task? _worker;
    private long _droppedCount;
    private long _seenVersion = long.MinValue;
    private long _completedVersion = long.MinValue;

    /// <summary>The settings version the worker's latest finished round had seen; tests wait on it instead of a guessed delay.</summary>
    internal long CompletedVersion => Interlocked.Read(ref _completedVersion);

    public ComputerNotifications(ConfigStore config, PushStore push, ILogger<ComputerNotifications> log)
    {
        _config = config;
        _push = push;
        _log = log;
        _listener = DesktopNotifications.TryCreate(OnDbusLine);
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _worker = Task.Run(WorkerAsync);
        // Start listener only if enabled with apps to allow - respects privacy guarantee
        if (ShouldListen(_config.Get().ComputerNotifications)) EnsureListenerRunning();
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _stop?.Cancel();
        _listener?.Stop();
        // the worker may be stuck reading an icon on a stalled mount: shutdown does not wait for it past its own deadline
        if (_worker is not null)
            try { await _worker.WaitAsync(cancellationToken); } catch (OperationCanceledException) { }
        // and a worker that was past its check when the stop came may have started the listener again
        _listener?.Stop();
    }

    private async Task WorkerAsync()
    {
        var delay = TimeSpan.FromMilliseconds(SwitchCheckMs);
        try
        {
            while (!_stop?.Token.IsCancellationRequested == true)
            {
                // any save since the last check may have turned mirroring off and on again in between: what was read
                // before it is dropped, so a notification read while off is never sent once it is on again
                var (live, version) = _config.GetLive();
                if (version != _seenVersion)
                {
                    if (_seenVersion != long.MinValue) Discard();
                    _seenVersion = version;
                }
                if (ShouldListen(live.ComputerNotifications))
                {
                    // Ensure listener is running only when enabled
                    EnsureListenerRunning();
                    // Process queued notifications
                    ProcessQueue();
                }
                else
                {
                    // Stop listener when disabled or the allow-list is empty, and drop what was read but not sent
                    _listener?.Stop();
                    Discard();
                }

                Interlocked.Exchange(ref _completedVersion, version);
                await Task.Delay(delay, _stop?.Token ?? CancellationToken.None);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _log.LogWarning("ComputerNotifications worker error: {Type}", ex.GetType().Name);
        }
    }

    /// <summary>Notifications are read only while the switch is on and the allow-list names an app.</summary>
    internal static bool ShouldListen(ComputerNotificationsConfig config) => config.Enabled && config.Apps is { Count: > 0 };

    private static bool Allows(ComputerNotificationsConfig config, string app) =>
        ShouldListen(config) && config.Apps.Contains(app, StringComparer.OrdinalIgnoreCase);

    /// <summary>Drops queued notifications and a partly read call, so nothing read before a switch-off is sent later.</summary>
    private void Discard()
    {
        lock (_gate)
        {
            _queue.Clear();
            _lineBuffer.Clear();
            _held = null;
            // a held burst count is a notification read before the switch-off too
            _burstWindows.Clear();
        }
    }

    private void EnsureListenerRunning()
    {
        if (_listener is null) return;
        if (!_listener.IsRunning) _listener.Start();
    }

    private void ProcessQueue()
    {
        // Collect items to process outside the lock
        PendingNotification[] toProcess;
        lock (_gate)
        {
            // Clean up old burst window entries
            var now = Environment.TickCount64;
            foreach (var app in _burstWindows.Keys.ToList())
            {
                var window = _burstWindows[app];
                window.Times.RemoveAll(t => now - t >= BurstWindowMs);
                // a window that still holds notifications stays until its summary is sent
                if (window.Times.Count == 0 && window.Held == 0) _burstWindows.Remove(app);
            }

            // Clean up old dedup keys (keep last MaxQueued)
            while (_dedupKeys.Count > MaxQueued) _dedupKeys.Remove(_dedupKeys.First());

            // Take a snapshot of queued notifications
            toProcess = _queue.ToArray();
            _queue.Clear();
        }

        // Process notifications outside the lock (especially important for icon reading)
        foreach (var pending in toProcess)
        {
            // The settings are read before the pictures, so a notification that is no longer wanted costs no file read, and
            // again after them, without the short cache: the switch, the allow-list or Title only may have changed while it
            // was queued or while the files were read, and the notification is emitted under the settings of that moment.
            var config = _config.Get().ComputerNotifications;
            if (!Allows(config, pending.App)) continue;

            // Load the pictures - do this OUTSIDE the lock and off the dbus reader thread. Both files are read (two reads at
            // most), so that the one that goes out can be chosen from the settings of the moment the notification is emitted
            // and not from the ones it was read under: the notification's own picture goes with the body, so with Title only
            // on the app's icon is sent in its place, and an own picture never is. The app was already allow-list checked
            // at enqueue time.
            var ownBytes = pending.Picture.Length > 0 ? TryReadIcon(pending.Picture) : null;
            var appBytes = pending.AppIcon.Length > 0 ? TryReadIcon(pending.AppIcon) : null;

            config = _config.GetLive().Config.ComputerNotifications;
            if (!Allows(config, pending.App)) continue;
            // a notification that names a picture of its own gets no icon at all when that one fails, as before
            var iconBytes = pending.Picture.Length > 0 && !config.TitleOnly ? ownBytes : appBytes;

            // Apply dedup and burst limit checks, then emit. The picture's bytes count as content: an update that only
            // changes the picture is not a repeat (the same path may hold a new picture).
            var content = new HashCode();
            content.Add(pending.Title);
            content.Add(pending.Text);
            if (iconBytes is not null) content.AddBytes(iconBytes);
            lock (_gate)
            {
                if (!CanForwardInternal(pending.App, pending.Key, pending.ReplacesId, content.ToHashCode())) continue;

                var summary = pending.Title; // Already capped at enqueue
                var body = config.TitleOnly ? "" : pending.Text; // Already capped at enqueue
                var app = pending.App; // Already capped at enqueue

                // Build the notification payload
                var payloadObj = new
                {
                    title = summary,
                    text = body,
                    app,
                    source = "computer",
                    key = pending.Key,
                    icon = iconBytes is not null ? Convert.ToBase64String(iconBytes) : null
                };

                _push.Emit("notify", JsonSerializer.SerializeToElement(payloadObj));
            }
        }

        // Send burst summaries (still inside lock for consistency). An app taken off the allow-list since gets none:
        // its held count is dropped.
        var current = _config.Get().ComputerNotifications;
        lock (_gate)
        {
            var nowMs = Environment.TickCount64;
            foreach (var (app, window) in _burstWindows)
            {
                if (window.Held == 0) continue;
                if (!Allows(current, app)) { window.Held = 0; continue; }
                if (nowMs - window.HeldSince >= BurstWindowMs)
                {
                    var summary = Cut(app, MaxApp);
                    // "more" lets the phone say it in its own language; the English title is for a phone that predates it
                    var payload = new
                    {
                        title = $"{window.Held} more from {summary}",
                        text = "",
                        app = summary,
                        more = window.Held,
                        source = "computer",
                        key = $"burst-{app}-{window.HeldSince}"
                    };
                    _push.Emit("notify", JsonSerializer.SerializeToElement(payload));
                    window.Held = 0;
                }
            }
            foreach (var app in _burstWindows.Where(w => w.Value.Times.Count == 0 && w.Value.Held == 0).Select(w => w.Key).ToList())
                _burstWindows.Remove(app);
        }
    }

    private bool CanForwardInternal(string app, string key, uint replacesId, int content)
    {
        // Check dedup. replaces_id names the notification an app updates (Desktop Notifications 1.3, 9.1.2): only a call
        // that repeats its content is a duplicate, an update with new content ("Building" to "Build failed") is sent
        if (replacesId != 0)
        {
            var dedupKey = $"{app}-{replacesId}-{content}";
            if (_dedupKeys.Contains(dedupKey)) return false;
            _dedupKeys.Add(dedupKey);
            while (_dedupKeys.Count > MaxQueued) _dedupKeys.Remove(_dedupKeys.First());
        }
        else if (_dedupKeys.Contains(key)) return false;
        _dedupKeys.Add(key);

        // Check burst limit
        var window = DictionaryExtensions.GetValueOrCreate(_burstWindows, app, _ => new BurstWindow());
        var now = Environment.TickCount64;
        window.Times.RemoveAll(t => now - t >= BurstWindowMs);
        if (window.Times.Count >= BurstLimit)
        {
            if (window.Held++ == 0) window.HeldSince = now;
            return false;
        }
        window.Times.Add(now);

        return true;
    }



    private static string Cut(string value, int max) => value.Length > max ? value[..max] : value;

    /// <summary>Called when a D-Bus line is received.</summary>
    public void OnDbusLine(string line)
    {
        try
        {
            lock (_gate)
            {
                // Check if this is a Notify call start or continuation
                if (line.Contains("member=Notify") && line.Contains("interface=org.freedesktop.Notifications"))
                {
                    // a held call whose last line never came is sent as it is
                    ReleaseHeld();
                    // Start of a new Notify call - clear buffer and add header
                    _lineBuffer.Clear();
                    _lineBuffer.Add(line);
                }
                else if (_held is not null)
                {
                    // GNOME's notification service (gjs) passes every call on to gnome-shell as a Notify call of its own,
                    // naming the app's connection in an x-shell-sender hint: that copy was read already, as the app sent it.
                    // Only the key of a top-level hint counts: it follows a dict entry one level in, and dbus-monitor
                    // indents each level by three spaces. An action of that name or a key inside a hint's value is not it.
                    line = line.TrimEnd();
                    if (_heldImagePathKey)
                    {
                        // the value line: "variant             string "/path/to/picture.png""
                        _heldImagePathKey = false;
                        if (_held is { } held && DesktopNotifications.HintString(line, _heldIndent) is { Length: > 0 } path)
                            _held = held with { ImagePath = path };
                    }
                    else if (_heldAfterDictEntry && (line == _heldIndent + "      string \"image-path\"" || line == _heldIndent + "      string \"image_path\""))
                        _heldImagePathKey = true;
                    else if (_heldAfterDictEntry && line == _heldIndent + "      string \"x-shell-sender\"") _held = null;
                    // the expire timeout is the last argument; the hints before it are not kept (image-data runs long)
                    else if (line.StartsWith(_heldIndent + "int32 ", StringComparison.Ordinal)) ReleaseHeld();
                    _heldAfterDictEntry = line == _heldIndent + "   dict entry(";
                }
                else if (_lineBuffer.Count > 0)
                {
                    // Continuation of a Notify call
                    _lineBuffer.Add(line);

                    // The call is complete once its actions array has arrived; a body may span several lines
                    var data = DesktopNotifications.ParseNotifyCall(_lineBuffer);
                    if (data is not null)
                    {
                        _held = data;
                        _heldAfterDictEntry = false;
                        _heldImagePathKey = false;
                        _heldIndent = _lineBuffer[1][..(_lineBuffer[1].Length - _lineBuffer[1].TrimStart().Length)];
                        _lineBuffer.Clear();
                    }
                    // If we have too many lines without a complete call, clear buffer to avoid memory issues
                    else if (_lineBuffer.Count > MaxCallLines)
                    {
                        _lineBuffer.Clear();
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning("Failed to process dbus line: {Type}", ex.GetType().Name);
            lock (_gate) { _lineBuffer.Clear(); }
        }
    }

    private void ReleaseHeld()
    {
        if (_held is not { } data) return;
        _held = null;
        ProcessNotification(data);
    }

    private void ProcessNotification(NotificationData data)
    {
        var config = _config.Get().ComputerNotifications;
        // Check allow-list BEFORE doing any file I/O (security: prevent path traversal)
        if (!Allows(config, data.AppName)) return;

        var key = data.ReplacesId != 0 ? $"{data.AppName}-{data.ReplacesId}" : Guid.NewGuid().ToString();

        // Apply caps at ENQUEUE time (defense in depth: prevent large strings in bounded queue)
        var title = Cut(data.Summary, MaxTitle);
        var body = Cut(data.Body, MaxText);
        var app = Cut(data.AppName, MaxApp);
        // the image-path hint is the notification's own picture, app_icon the app's: the specification ranks the hint first.
        // A picture of its own is often part of the message (a photo, a sender's avatar), so Title only keeps it off the
        // phone with the body and leaves the app's icon
        // Both are kept and one is picked when the notification is emitted, under the settings of that moment
        var picture = data.ImagePath.Length <= MaxIcon ? data.ImagePath : "";
        var icon = data.AppIcon.Length <= MaxIcon ? data.AppIcon : "";

        lock (_gate)
        {
            // Bounded queue - drop and count if full
            if (_queue.Count >= MaxQueued)
            {
                _droppedCount++;
                if (_droppedCount % 10 == 1)
                {
                    _log.LogWarning("ComputerNotifications queue full, dropped {Count} notifications", _droppedCount);
                }
                return;
            }
            
            // Queue the notification without icon (icon will be loaded later, off the dbus thread)
            _queue.Enqueue(new PendingNotification(app, title, body, key, data.ReplacesId, icon, picture));
        }
    }

    /// <summary>
    /// Attempts to read and validate a notification icon from a file path.
    /// Only accepts existing regular PNG files that meet the size constraints.
    /// Theme icon names, remote file:// URIs, symlinks, FIFOs, devices and the raw image-data hint are skipped.
    /// </summary>
    internal static byte[]? TryReadIcon(string path)
    {
        // Skip non-file paths: file:// URIs and theme icon names (e.g., "notification-message") are not rooted paths.
        // Path.IsPathRooted accepts both "/usr/share/..." (Linux) and "C:\..." (Windows), which a ":"-based check would misclassify.
        // a file:// URI names a local file when it has no host (or localhost); it is turned into the path it stands for,
        // and that path goes through every check below like any other, symlinks and size included
        if (path.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(path, UriKind.Absolute, out var uri) || !uri.IsFile || uri.Host is not ("" or "localhost")) return null;
            path = uri.LocalPath;
        }
        if (!Path.IsPathRooted(path))
            return null; // Theme icon name, not a file path

        try
        {
            var fileInfo = new FileInfo(path);
            
            // Must be a regular file (not symlink, device, FIFO, etc.)
            if (!fileInfo.Exists || (fileInfo.Attributes & FileAttributes.ReparsePoint) != 0)
                return null;
            // and reached without a link on the way: O_NOFOLLOW below only covers the last part of the path (the
            // notifications are read on Linux only)
            if (OperatingSystem.IsLinux())
                for (var dir = fileInfo.Directory; dir is not null; dir = dir.Parent)
                    if (dir.LinkTarget is not null) return null;
            
            // Check size before opening: prevent OOM from huge files or /dev/zero
            if (fileInfo.Length > NotificationIcon.MaxBytes)
                return null;
            
            // Read with a size limit, outside any lock. On Linux the file is opened without blocking and without
            // following a link: opening a FIFO for reading would otherwise wait for a writer and stall the worker.
            // A FIFO or a socket can't seek, so it is refused before anything is read from it.
            using var handle = OpenForIcon(path);
            if (handle is null || handle.IsInvalid) return null;
            using var stream = new FileStream(handle, FileAccess.Read, 1);
            if (!stream.CanSeek) return null;
            var bytes = new byte[NotificationIcon.MaxBytes + 1];
            var total = 0;
            while (total < bytes.Length)
            {
                var read = stream.Read(bytes, total, bytes.Length - total);
                if (read <= 0) break;
                total += read;
            }
            if (total > NotificationIcon.MaxBytes) return null;
            var png = bytes.AsSpan(0, total).ToArray();
            // Validate it's a small PNG
            return NotificationIcon.IsSmallPng(png) ? png : null;
        }
        catch
        {
            return null;
        }
    }

    private static SafeFileHandle? OpenForIcon(string path)
    {
        if (!OperatingSystem.IsLinux()) return File.OpenHandle(path, FileMode.Open, FileAccess.Read);
        // O_NOFOLLOW differs between architectures; O_NONBLOCK and O_CLOEXEC are the same on the ones .NET runs on
        var noFollow = RuntimeInformation.ProcessArchitecture is Architecture.Arm64 or Architecture.Arm ? 0x8000 : 0x20000;
        const int ONonBlock = 0x800, OCloExec = 0x80000;
        var fd = open(path, ONonBlock | OCloExec | noFollow);
        return fd < 0 ? null : new SafeFileHandle(fd, ownsHandle: true);
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int open(string path, int flags);

    public void Dispose()
    {
        // the host disposes this twice, as the singleton and as the hosted service it is also registered as: a second
        // Cancel on the disposed source would throw on the way out
        var stop = Interlocked.Exchange(ref _stop, null);
        stop?.Cancel();
        stop?.Dispose();
        _listener?.Dispose();
    }

    private sealed class BurstWindow
    {
        public readonly List<long> Times = [];
        public int Held;
        public long HeldSince;
    }

    private sealed record PendingNotification(string App, string Title, string Text, string Key, uint ReplacesId, string AppIcon, string Picture);
}

/// <summary>Extension method to get or create a value in a dictionary.</summary>
internal static class DictionaryExtensions
{
    public static TValue GetValueOrCreate<TKey, TValue>(this Dictionary<TKey, TValue> dict, TKey key, Func<TKey, TValue> creator)
        where TKey : notnull
    {
        if (dict.TryGetValue(key, out var value)) return value;
        value = creator(key);
        dict[key] = value;
        return value;
    }
}
