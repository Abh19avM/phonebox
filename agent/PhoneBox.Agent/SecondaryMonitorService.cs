using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace PhoneBox.Agent;

public sealed record MonitorStatus(
    bool Enabled,
    bool Active,
    string Backend,
    bool DriverInstalled,
    string? DriverName,
    string? InstallHint,
    bool FfmpegAvailable,
    int Width,
    int Height,
    int Fps,
    int BitrateMbps,
    bool TouchInput,
    bool AlwaysOnPhone,
    DisplayBounds? DisplayBounds,
    int ConnectedClients,
    string? Error);

/// <summary>
/// Manages the extended secondary monitor lifecycle on Windows and Linux, streams H.264 NAL units
/// over WebSocket to connected PhoneBox clients (USB or Wi-Fi), and injects touch/pointer input.
/// </summary>
public sealed class SecondaryMonitorService : IHostedService, IDisposable
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private readonly ConfigStore _config;
    private readonly ILogger<SecondaryMonitorService> _log;
    private readonly IVirtualDisplayBackend _backend;
    private readonly Func<string?> _findFfmpeg;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ConcurrentDictionary<Guid, Channel<byte[]>> _clients = new();
    private readonly H264NalBuffer _nalBuffer = new();

    private CancellationTokenSource? _captureCts;
    private Task? _captureTask;
    private Process? _ffmpegProcess;
    private DisplayBounds? _bounds;
    private string? _lastError;
    private bool _disposed;

    public event Action<MonitorStatus>? StatusChanged;

    public SecondaryMonitorService(ConfigStore config, ILogger<SecondaryMonitorService> log)
        : this(config, log, CreateDefaultBackend(), null) { }

    internal SecondaryMonitorService(
        ConfigStore config,
        ILogger<SecondaryMonitorService> log,
        IVirtualDisplayBackend backend,
        Func<string?>? findFfmpeg = null)
    {
        _config = config;
        _log = log;
        _backend = backend;
        _findFfmpeg = findFfmpeg ?? (() => FindFfmpegWithFallback(_config.Get().Cameras.Ffmpeg));
    }

    private static string? FindFfmpegWithFallback(string? configured)
    {
        if (CameraFeeds.FindFfmpeg(configured) is { } found) return found;
        if (!OperatingSystem.IsWindows()) return null;

        var localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var link = Path.Combine(localApp, "Microsoft", "WinGet", "Links", "ffmpeg.exe");
        if (File.Exists(link)) return link;

        var pkgs = Path.Combine(localApp, "Microsoft", "WinGet", "Packages");
        if (Directory.Exists(pkgs))
        {
            try
            {
                var match = Directory.EnumerateFiles(pkgs, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault();
                if (match is not null) return match;
            }
            catch { }
        }
        return null;
    }

    private static IVirtualDisplayBackend CreateDefaultBackend() =>
        OperatingSystem.IsWindows() ? new WindowsVirtualDisplay()
        : OperatingSystem.IsLinux() ? new LinuxVirtualDisplay()
        : new UnsupportedVirtualDisplay();

    public Task StartAsync(CancellationToken ct)
    {
        if (_config.Get().Monitor.Enabled)
            _ = Task.Run(() => SetEnabledAsync(true, ct), ct);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken ct)
    {
        await StopCaptureAndDetachAsync(ct);
    }

    public MonitorStatus GetStatus()
    {
        var cfg = _config.Get().Monitor;
        var probe = _backend.Probe();
        var ffmpeg = _findFfmpeg() is not null;
        return new MonitorStatus(
            Enabled: cfg.Enabled,
            Active: _bounds is not null && _captureTask is { IsCompleted: false },
            Backend: probe.Backend,
            DriverInstalled: probe.DriverInstalled,
            DriverName: probe.DriverName,
            InstallHint: probe.InstallHint,
            FfmpegAvailable: ffmpeg,
            Width: cfg.Width,
            Height: cfg.Height,
            Fps: cfg.Fps,
            BitrateMbps: cfg.BitrateMbps,
            TouchInput: cfg.TouchInput,
            AlwaysOnPhone: cfg.AlwaysOnPhone,
            DisplayBounds: _bounds,
            ConnectedClients: _clients.Count,
            Error: _lastError);
    }

    public async Task<MonitorStatus> SetEnabledAsync(bool enabled, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            _config.UpdateMonitor(m => m.Enabled = enabled);

            if (!enabled)
            {
                _lastError = null;
                await StopCaptureAndDetachNoLockAsync(ct);
            }
            else
            {
                await StartCaptureAndAttachNoLockAsync(ct);
            }
        }
        finally
        {
            _gate.Release();
        }

        var status = GetStatus();
        StatusChanged?.Invoke(status);
        return status;
    }

    public async Task<MonitorStatus> UpdateSettingsAsync(MonitorConfig updated, CancellationToken ct = default)
    {
        updated.Normalize();
        var wasEnabled = _config.Get().Monitor.Enabled;

        await _gate.WaitAsync(ct);
        try
        {
            _config.UpdateMonitor(m =>
            {
                m.Enabled = updated.Enabled;
                m.Width = updated.Width;
                m.Height = updated.Height;
                m.Fps = updated.Fps;
                m.BitrateMbps = updated.BitrateMbps;
                m.TouchInput = updated.TouchInput;
                m.AlwaysOnPhone = updated.AlwaysOnPhone;
            });

            if (updated.Enabled)
            {
                await StopCaptureAndDetachNoLockAsync(ct);
                await StartCaptureAndAttachNoLockAsync(ct);
            }
            else if (wasEnabled)
            {
                _lastError = null;
                await StopCaptureAndDetachNoLockAsync(ct);
            }
        }
        finally
        {
            _gate.Release();
        }

        var status = GetStatus();
        StatusChanged?.Invoke(status);
        return status;
    }

    public async Task HandleWebSocketAsync(WebSocket ws, Func<bool> stillAuthorized, CancellationToken ct)
    {
        var clientId = Guid.NewGuid();
        var channel = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(256)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });
        _clients[clientId] = channel;

        try
        {
            var cfg = _config.Get().Monitor;
            var hello = JsonSerializer.Serialize(new
            {
                type = "config",
                width = _bounds?.Width ?? cfg.Width,
                height = _bounds?.Height ?? cfg.Height,
                fps = cfg.Fps,
                alwaysOn = cfg.AlwaysOnPhone
            }, WebJson);
            await ws.SendAsync(Encoding.UTF8.GetBytes(hello), WebSocketMessageType.Text, true, ct);

            // Send cached SPS/PPS immediately so late-joining MediaCodec initializes right away.
            if (_nalBuffer.Sps is { } sps)
                await ws.SendAsync(sps, WebSocketMessageType.Binary, true, ct);
            if (_nalBuffer.Pps is { } pps)
                await ws.SendAsync(pps, WebSocketMessageType.Binary, true, ct);

            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var recvTask = ReceiveInputLoopAsync(ws, stillAuthorized, linkedCts.Token);
            var sendTask = SendVideoLoopAsync(ws, channel.Reader, stillAuthorized, linkedCts.Token);

            await Task.WhenAny(recvTask, sendTask);
            linkedCts.Cancel();
            try { await Task.WhenAll(recvTask, sendTask); } catch { }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        finally
        {
            _clients.TryRemove(clientId, out _);
            channel.Writer.TryComplete();
            if (ws.State == WebSocketState.Open || ws.State == WebSocketState.CloseReceived)
            {
                try { await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "closed", CancellationToken.None); }
                catch { }
            }
        }
    }

    private async Task SendVideoLoopAsync(WebSocket ws, ChannelReader<byte[]> reader, Func<bool> stillAuthorized, CancellationToken ct)
    {
        await foreach (var nal in reader.ReadAllAsync(ct))
        {
            if (!stillAuthorized() || ws.State != WebSocketState.Open) break;
            await ws.SendAsync(nal, WebSocketMessageType.Binary, true, ct);
        }
    }

    private async Task ReceiveInputLoopAsync(WebSocket ws, Func<bool> stillAuthorized, CancellationToken ct)
    {
        var buf = new byte[4096];
        while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open && stillAuthorized())
        {
            var res = await ws.ReceiveAsync(buf, ct);
            if (res.MessageType == WebSocketMessageType.Close) break;
            if (res.MessageType != WebSocketMessageType.Text || res.Count == 0) continue;

            if (!_config.Get().Monitor.TouchInput || _bounds is not { } bounds) continue;
            try
            {
                var evt = JsonSerializer.Deserialize<MonitorInputEvent>(buf.AsSpan(0, res.Count), WebJson);
                if (evt is not null) _backend.InjectInput(bounds, evt);
            }
            catch { }
        }
    }

    private async Task StartCaptureAndAttachNoLockAsync(CancellationToken ct)
    {
        var cfg = _config.Get().Monitor;
        var ffmpeg = _findFfmpeg();
        if (ffmpeg is null)
        {
            _lastError = "ffmpeg was not found. Install ffmpeg (or set its path in Settings -> Cameras) to stream the secondary monitor.";
            return;
        }

        var (bounds, error) = await _backend.AttachAsync(cfg.Width, cfg.Height, cfg.Fps, ct);
        if (bounds is null)
        {
            _lastError = error ?? "Could not create virtual extended display.";
            return;
        }

        _bounds = bounds;
        _lastError = null;
        _nalBuffer.Reset();

        _captureCts = new CancellationTokenSource();
        var captureToken = _captureCts.Token;
        _captureTask = Task.Run(() => CaptureLoopAsync(ffmpeg, bounds, cfg, captureToken), captureToken);
    }

    private async Task StopCaptureAndDetachAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            await StopCaptureAndDetachNoLockAsync(ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task StopCaptureAndDetachNoLockAsync(CancellationToken ct)
    {
        try { _captureCts?.Cancel(); } catch { }
        try { _ffmpegProcess?.Kill(entireProcessTree: true); } catch { }
        if (_captureTask is not null)
        {
            try { await _captureTask.WaitAsync(TimeSpan.FromSeconds(2), ct); } catch { }
        }
        _captureCts?.Dispose();
        _captureCts = null;
        _captureTask = null;
        _ffmpegProcess?.Dispose();
        _ffmpegProcess = null;
        _bounds = null;
        _nalBuffer.Reset();

        await _backend.DetachAsync(ct);
    }

    private async Task CaptureLoopAsync(string ffmpegPath, DisplayBounds bounds, MonitorConfig cfg, CancellationToken ct)
    {
        var args = _backend.BuildFfmpegArgs(bounds, cfg);
        var psi = new ProcessStartInfo(ffmpegPath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        try
        {
            using var proc = Process.Start(psi);
            if (proc is null)
            {
                _lastError = "Failed to start ffmpeg.";
                return;
            }
            _ffmpegProcess = proc;

            var stderrTask = proc.StandardError.ReadToEndAsync(ct);
            var stdout = proc.StandardOutput.BaseStream;
            var readBuf = new byte[32768];

            while (!ct.IsCancellationRequested)
            {
                var n = await stdout.ReadAsync(readBuf, ct);
                if (n <= 0) break;

                var units = _nalBuffer.Push(readBuf.AsSpan(0, n));
                foreach (var nal in units)
                {
                    foreach (var client in _clients.Values)
                        client.Writer.TryWrite(nal);
                }
            }

            if (!ct.IsCancellationRequested)
            {
                var err = await stderrTask;
                if (!string.IsNullOrWhiteSpace(err))
                    _lastError = err.Split('\n').LastOrDefault(l => !string.IsNullOrWhiteSpace(l))?.Trim();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _lastError = ex.Message;
            _log.LogWarning("Secondary monitor capture stopped: {Msg}", ex.Message);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { StopCaptureAndDetachAsync(CancellationToken.None).GetAwaiter().GetResult(); } catch { }
        _gate.Dispose();
    }

    private sealed class UnsupportedVirtualDisplay : IVirtualDisplayBackend
    {
        public VirtualDisplayProbe Probe() =>
            new(false, false, "unsupported", null, "Extended virtual monitor is supported on Windows and Linux.");
        public Task<(DisplayBounds? Bounds, string? Error)> AttachAsync(int width, int height, int fps, CancellationToken ct) =>
            Task.FromResult<(DisplayBounds?, string?)>((null, "Extended virtual monitor is supported on Windows and Linux."));
        public Task DetachAsync(CancellationToken ct) => Task.CompletedTask;
        public void InjectInput(DisplayBounds bounds, MonitorInputEvent input) { }
        public string[] BuildFfmpegArgs(DisplayBounds bounds, MonitorConfig cfg) => [];
    }
}
