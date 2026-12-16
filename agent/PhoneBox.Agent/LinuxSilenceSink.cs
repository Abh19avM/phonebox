using System.Diagnostics;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>OS tool abstraction for <see cref="LinuxSilenceSink"/> so unit tests run without a sound server.</summary>
internal interface ISilenceSinkSystem
{
    bool IsLinux { get; }
    bool Has(string tool);
    Task<string?> RunAsync(string tool, CancellationToken ct, params string[] args);
    /// <summary>Starts the silent virtual sink process and returns (pid, startTime), or null on failure.</summary>
    (int Pid, long? StartTime)? StartVirtualSink(string nodeName, string description);
    bool IsOurSinkProcess(int pid, string nodeName, long? startTime);
    void Kill(int pid);
}

internal sealed class RealSilenceSinkSystem : ISilenceSinkSystem
{
#if WINDOWS
    // Linux only: Sh lives in Unix/, which the Windows build leaves out.
    public bool IsLinux => false;
    public bool Has(string tool) => false;
    public Task<string?> RunAsync(string tool, CancellationToken ct, params string[] args) => Task.FromResult<string?>(null);
    public (int Pid, long? StartTime)? StartVirtualSink(string nodeName, string description) => null;
    public bool IsOurSinkProcess(int pid, string nodeName, long? startTime) => false;
    public void Kill(int pid) { }
#else
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, Process> _children = new();

    public bool IsLinux => OperatingSystem.IsLinux();
    public bool Has(string tool) => Sh.Which(tool) is not null;

    public async Task<string?> RunAsync(string tool, CancellationToken ct, params string[] args)
    {
        if (Sh.Which(tool) is not { } path) return null;
        try
        {
            var psi = new ProcessStartInfo(path)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = AppPaths.NeutralCwd,
            };
            psi.Environment["LC_ALL"] = "C";
            foreach (var a in args) psi.ArgumentList.Add(a);
            var result = await ToolProcess.RunAsync(psi, TimeSpan.FromMilliseconds(3000), ct);
            return result.ExitCode == 0 ? result.Output : null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return null; }
    }

    public (int Pid, long? StartTime)? StartVirtualSink(string nodeName, string description)
    {
        if (Sh.Which("pw-cat") is not { } path) return null;
        Process? proc = null;
        var pid = 0;
        try
        {
            var psi = new ProcessStartInfo(path)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = AppPaths.NeutralCwd,
            };
            psi.ArgumentList.Add("--record");
            psi.ArgumentList.Add("--raw");
            psi.ArgumentList.Add("--format=s16");
            psi.ArgumentList.Add("--rate=48000");
            psi.ArgumentList.Add("--channels=2");
            psi.ArgumentList.Add("--latency=40ms");
            psi.ArgumentList.Add("-P");
            psi.ArgumentList.Add($"{{ media.class=Audio/Sink node.name=\"{nodeName}\" node.description=\"{description}\" }}");
            psi.ArgumentList.Add("-");
            proc = Process.Start(psi);
            if (proc is null) return null;
            pid = proc.Id;
            _children[pid] = proc;
            // Drain both pipes so pw-cat never stalls on a full pipe buffer; capture runs via parec on its monitor.
            _ = proc.StandardOutput.BaseStream.CopyToAsync(Stream.Null).ContinueWith(t => _ = t.Exception, TaskScheduler.Default);
            _ = proc.StandardError.BaseStream.CopyToAsync(Stream.Null).ContinueWith(t => _ = t.Exception, TaskScheduler.Default);
            var id = pid;
            proc.Exited += (_, _) => { if (_children.TryRemove(id, out var done)) done.Dispose(); };
            proc.EnableRaisingEvents = true;
            try { if (proc.HasExited) { if (_children.TryRemove(id, out var done)) done.Dispose(); return null; } }
            catch (InvalidOperationException) { return null; }
            return (pid, ReadStartTime(pid));
        }
        catch
        {
            try { proc?.Kill(entireProcessTree: true); } catch { }
            if (proc is not null) { _children.TryRemove(pid, out _); try { proc.Dispose(); } catch { } }
            return null;
        }
    }

    public bool IsOurSinkProcess(int pid, string nodeName, long? startTime)
    {
        try
        {
            var cmd = File.ReadAllText($"/proc/{pid}/cmdline");
            if (!cmd.Contains("pw-cat", StringComparison.Ordinal) || !cmd.Contains(nodeName, StringComparison.Ordinal)) return false;
            return startTime is not { } wanted || ReadStartTime(pid) == wanted;
        }
        catch { return false; }
    }

    public void Kill(int pid)
    {
        try
        {
            if (_children.TryRemove(pid, out var child))
            {
                try { if (!child.HasExited) child.Kill(entireProcessTree: true); } catch { }
                try { child.Dispose(); } catch { }
                return;
            }
            using var p = Process.GetProcessById(pid);
            p.Kill(entireProcessTree: true);
        }
        catch { }
    }

    private static long? ReadStartTime(int pid)
    {
        try
        {
            var stat = File.ReadAllText($"/proc/{pid}/stat");
            var close = stat.LastIndexOf(')');
            if (close < 0 || close + 2 >= stat.Length) return null;
            var fields = stat[(close + 2)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return fields.Length > 19 && long.TryParse(fields[19], out var ticks) ? ticks : null;
        }
        catch { return null; }
    }
#endif
}

/// <summary>
/// Manages a temporary PipeWire virtual sink on Linux while one or more phones listen to PC audio with
/// "Silence the computer's speakers while listening" enabled. Moves only playback streams that were on the
/// previous default sink (leaving streams explicitly routed elsewhere via Application routing untouched),
/// restores each moved stream and the previous default sink on release, and persists recovery metadata so a
/// crash or SIGKILL is cleaned up on the next agent startup.
/// </summary>
internal sealed class LinuxSilenceSink : IDisposable
{
    public const string SinkNodeName = "phonebox-phone-audio";
    private const string SinkDescription = "PhoneBox (Phone)";

    private readonly ISilenceSinkSystem _sys;
    private readonly ILogger _log;
    private readonly string _recoveryPath;
    private readonly int _pollDelayMs;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private int _refCount;
    private int? _sinkPid;
    private long? _sinkStartTime;
    private int? _previousSinkId;
    private string? _previousSinkName;
    private List<int> _movedInputs = [];
    private bool _disposed;
    private int _disposeStarted;

    internal sealed record RecoveryState(int Pid, long? StartTime, int? PreviousSinkId, string? PreviousSinkName, List<int> MovedInputs);

    public LinuxSilenceSink(ILogger log)
        : this(new RealSilenceSinkSystem(), log, Path.Combine(AppPaths.LocalDir, "listen-silence-recovery.json"), pollDelayMs: 100) { }

    internal LinuxSilenceSink(ISilenceSinkSystem sys, ILogger log, string recoveryPath, int pollDelayMs = 10)
    {
        _sys = sys;
        _log = log;
        _recoveryPath = recoveryPath;
        _pollDelayMs = pollDelayMs;
    }

    public bool Supported => _sys.IsLinux && _sys.Has("pw-cat") && _sys.Has("wpctl") && _sys.Has("pw-dump");

    /// <summary>
    /// Ref-counted lease on the silent virtual sink. Reuses the active sink when a second phone starts listening
    /// concurrently; tears down and restores the computer's speakers only when the last lease ends.
    /// </summary>
    public async Task<IAsyncDisposable> AcquireAsync(CancellationToken ct)
    {
        if (!Supported)
            throw new ListenDeviceUnavailableException(new InvalidOperationException("Silencing speakers requires PipeWire (pw-cat, wpctl, pw-dump) on Linux."));

        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposeStarted) != 0, this);
        await _gate.WaitAsync(ct);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_refCount > 0)
            {
                _refCount++;
                return new Lease(this);
            }

            // If a prior release failed to restore, retry before starting a new lease so recovery state is never overwritten.
            if (HasPendingRestoreState())
            {
                var cleaned = await RestoreAndCleanupLockedAsync(_sinkPid, _sinkStartTime, _previousSinkId, _previousSinkName, _movedInputs, restoreDefault: true);
                if (!cleaned)
                    throw new ListenDeviceUnavailableException(new InvalidOperationException("Previous audio output restoration is still pending."));
                ClearInMemoryState();
            }

            var (origId, origName) = await ReadDefaultSinkAsync(ct);
            if ((origId is null && string.IsNullOrEmpty(origName)) || (_sys.Has("pactl") && string.IsNullOrEmpty(origName)))
                throw new ListenDeviceUnavailableException(new InvalidOperationException("Cannot identify the current default PipeWire sink."));

            var started = _sys.StartVirtualSink(SinkNodeName, SinkDescription)
                ?? throw new ListenDeviceUnavailableException(new InvalidOperationException("Failed to start PipeWire virtual sink."));

            var pid = started.Pid;
            var startTime = started.StartTime;
            var moved = new List<int>();
            var defaultChanged = false;
            var recoveryWritten = false;
            try
            {
                var virtualId = await WaitForSinkNodeIdAsync(SinkNodeName, ct)
                    ?? throw new ListenDeviceUnavailableException(new InvalidOperationException("PipeWire virtual sink did not appear."));

                // Persist recovery state before modifying the system default so even an immediate SIGKILL can recover.
                SaveRecoveryOrThrow(new RecoveryState(pid, startTime, origId, origName, moved));
                recoveryWritten = true;

                // Mark before running so cancellation/timeout after PipeWire applies the change still restores the old default.
                defaultChanged = true;
                if (await _sys.RunAsync("wpctl", ct, "set-default", virtualId.ToString()) is null)
                    throw new ListenDeviceUnavailableException(new InvalidOperationException("Failed to set PipeWire virtual sink as default."));

                await _sys.RunAsync("wpctl", ct, "set-mute", virtualId.ToString(), "0");
                await _sys.RunAsync("wpctl", ct, "set-volume", virtualId.ToString(), "1.0");

                // Move only streams that were on the old default sink, preserving per-app routes to other outputs.
                if (!string.IsNullOrEmpty(origName) && _sys.Has("pactl"))
                {
                    var sinksShort = await _sys.RunAsync("pactl", ct, "list", "short", "sinks")
                        ?? throw new ListenDeviceUnavailableException(new InvalidOperationException("Failed to list PipeWire sinks."));
                    var inputsShort = await _sys.RunAsync("pactl", ct, "list", "short", "sink-inputs")
                        ?? throw new ListenDeviceUnavailableException(new InvalidOperationException("Failed to list PipeWire playback streams."));
                    var failedMoves = new List<int>();
                    foreach (var inputId in FilterSinkInputsOnSink(sinksShort, inputsShort, origName))
                    {
                        ct.ThrowIfCancellationRequested();
                        if (await _sys.RunAsync("pactl", ct, "move-sink-input", inputId.ToString(), SinkNodeName) is not null)
                            moved.Add(inputId);
                        else
                            failedMoves.Add(inputId);
                    }
                    if (moved.Count > 0) SaveRecoveryOrThrow(new RecoveryState(pid, startTime, origId, origName, moved));
                    if (failedMoves.Count > 0)
                    {
                        var recheckSinks = await _sys.RunAsync("pactl", ct, "list", "short", "sinks")
                            ?? throw new ListenDeviceUnavailableException(new InvalidOperationException("Failed to verify PipeWire sinks after moving streams."));
                        var recheckInputs = await _sys.RunAsync("pactl", ct, "list", "short", "sink-inputs")
                            ?? throw new ListenDeviceUnavailableException(new InvalidOperationException("Failed to verify PipeWire streams after moving streams."));
                        var stillOnOrig = new HashSet<int>(FilterSinkInputsOnSink(recheckSinks, recheckInputs, origName));
                        if (failedMoves.Any(stillOnOrig.Contains))
                            throw new ListenDeviceUnavailableException(new InvalidOperationException("Failed to move active playback stream off the computer speakers."));
                    }
                    if (!await WaitForPulseDefaultAsync(SinkNodeName, ct))
                        throw new ListenDeviceUnavailableException(new InvalidOperationException("PipeWire PulseAudio default sink did not switch to the virtual sink."));
                }

                _sinkPid = pid;
                _sinkStartTime = startTime;
                _previousSinkId = origId;
                _previousSinkName = origName;
                _movedInputs = moved;
                _refCount = 1;
                _log.LogInformation("listen silence sink active (node {SinkId}, previous {PrevId}/{PrevName}, moved {Count} stream(s))",
                    virtualId, origId, origName, moved.Count);
                return new Lease(this);
            }
            catch
            {
                var restored = await RestoreAndCleanupLockedAsync(pid, startTime, origId, origName, moved,
                    restoreDefault: defaultChanged, deleteRecovery: recoveryWritten);
                if (!restored && defaultChanged)
                {
                    _sinkPid = pid;
                    _sinkStartTime = startTime;
                    _previousSinkId = origId;
                    _previousSinkName = origName;
                    _movedInputs = moved;
                }
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task ReleaseAsync()
    {
        if (Volatile.Read(ref _disposeStarted) != 0) return;
        try { await _gate.WaitAsync(CancellationToken.None); }
        catch (ObjectDisposedException) { return; }
        try
        {
            if (_disposed || _refCount <= 0) return;
            if (--_refCount > 0) return;
            var restored = await RestoreAndCleanupLockedAsync(_sinkPid, _sinkStartTime, _previousSinkId, _previousSinkName, _movedInputs, restoreDefault: true);
            if (restored) ClearInMemoryState();
        }
        finally
        {
            try { _gate.Release(); } catch (ObjectDisposedException) { }
        }
    }

    /// <summary>
    /// Cleans up a virtual sink left behind if the previous agent run was killed (SIGKILL) while listening:
    /// restores the saved default sink and moved streams, kills our orphaned pw-cat, and clears the recovery file.
    /// </summary>
    public async Task RecoverOnStartupAsync(CancellationToken ct = default)
    {
        if (!Supported || Volatile.Read(ref _disposeStarted) != 0) return;
        try { await _gate.WaitAsync(ct); }
        catch (ObjectDisposedException) { return; }
        try
        {
            if (_refCount > 0 || _disposed) return;
            var saved = LoadRecovery();
            if (saved is not null)
            {
                _log.LogWarning("recovering computer audio output after unclean shutdown (previous sink {Id}/{Name})",
                    saved.PreviousSinkId, saved.PreviousSinkName);
                var moved = new List<int>(saved.MovedInputs ?? []);
                await RestoreAndCleanupLockedAsync(saved.Pid, saved.StartTime, saved.PreviousSinkId, saved.PreviousSinkName, moved, restoreDefault: true);
                return;
            }

            // Even without a recovery file, if WirePlumber persisted our virtual sink as default, switch back to a real sink.
            var inspect = await _sys.RunAsync("wpctl", ct, "inspect", "@DEFAULT_AUDIO_SINK@");
            if (inspect is not null && inspect.Contains(SinkNodeName, StringComparison.Ordinal))
            {
                var dump = await _sys.RunAsync("pw-dump", ct);
                if (ParseFirstNonVirtualSinkId(dump, SinkNodeName) is { } fallbackId)
                {
                    await _sys.RunAsync("wpctl", ct, "set-default", fallbackId.ToString());
                    _log.LogWarning("recovered persisted default sink from {Virtual} to node {FallbackId}", SinkNodeName, fallbackId);
                }
            }
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "listen silence sink startup recovery failed");
        }
        finally
        {
            try { _gate.Release(); } catch (ObjectDisposedException) { }
        }
    }

    private bool HasPendingRestoreState() =>
        _sinkPid is not null || _previousSinkId is not null || !string.IsNullOrEmpty(_previousSinkName) || _movedInputs.Count > 0;

    private void ClearInMemoryState()
    {
        _sinkPid = null;
        _sinkStartTime = null;
        _previousSinkId = null;
        _previousSinkName = null;
        _movedInputs = [];
    }

    private async Task<bool> RestoreAndCleanupLockedAsync(int? pid, long? startTime, int? prevId, string? prevName, List<int> moved, bool restoreDefault = true, bool deleteRecovery = true)
    {
        var defaultOk = true;
        if (restoreDefault && (prevId is not null || !string.IsNullOrEmpty(prevName)))
        {
            defaultOk = false;
            if (prevId is { } id && await _sys.RunAsync("wpctl", CancellationToken.None, "set-default", id.ToString()) is not null)
                defaultOk = true;
            if (!defaultOk && !string.IsNullOrEmpty(prevName) && _sys.Has("pactl")
                && await _sys.RunAsync("pactl", CancellationToken.None, "set-default-sink", prevName) is not null)
                defaultOk = true;
        }

        // Move back only the specific streams we moved that are still routed to our virtual sink,
        // preserving any per-app route the user changed explicitly while listening.
        var streamsOk = true;
        var remainingMoved = new List<int>();
        if (!string.IsNullOrEmpty(prevName) && moved.Count > 0 && _sys.Has("pactl"))
        {
            var sinksShort = await _sys.RunAsync("pactl", CancellationToken.None, "list", "short", "sinks");
            var inputsShort = await _sys.RunAsync("pactl", CancellationToken.None, "list", "short", "sink-inputs");
            if (sinksShort is null || inputsShort is null)
            {
                streamsOk = false;
                remainingMoved.AddRange(moved);
            }
            else
            {
                var stillOnVirtual = new HashSet<int>(FilterSinkInputsOnSink(sinksShort, inputsShort, SinkNodeName));
                foreach (var inputId in moved)
                {
                    if (!stillOnVirtual.Contains(inputId)) continue;
                    if (await _sys.RunAsync("pactl", CancellationToken.None, "move-sink-input", inputId.ToString(), prevName) is null)
                    {
                        streamsOk = false;
                        remainingMoved.Add(inputId);
                    }
                }
            }
        }

        var allRestored = defaultOk && streamsOk;
        if (allRestored)
        {
            if (pid is { } p && _sys.IsOurSinkProcess(p, SinkNodeName, startTime))
                _sys.Kill(p);
            if (deleteRecovery) DeleteRecovery();
            if (restoreDefault && (prevId is not null || !string.IsNullOrEmpty(prevName)))
                _log.LogInformation("listen silence sink stopped; restored computer sink {PrevId}/{PrevName}", prevId, prevName);
            return true;
        }

        // Keep recovery state on disk and update remaining streams so a later retry or next startup can finish restoring.
        moved.Clear();
        moved.AddRange(remainingMoved);
        if (deleteRecovery && pid is { } activePid)
        {
            try { SaveRecovery(new RecoveryState(activePid, startTime, prevId, prevName, remainingMoved)); }
            catch (Exception ex) { _log.LogDebug(ex, "failed to update silence sink recovery file"); }
        }
        _log.LogWarning("listen silence sink restoration incomplete (defaultOk={DefaultOk}, streamsOk={StreamsOk}); retaining recovery state", defaultOk, streamsOk);
        return false;
    }

    private async Task<(int? Id, string? Name)> ReadDefaultSinkAsync(CancellationToken ct)
    {
        int? id = null;
        string? name = null;
        var inspect = await _sys.RunAsync("wpctl", ct, "inspect", "@DEFAULT_AUDIO_SINK@");
        if (inspect is not null && !inspect.Contains(SinkNodeName, StringComparison.Ordinal))
            id = ParseDefaultSinkId(inspect);

        if (_sys.Has("pactl"))
        {
            var info = await _sys.RunAsync("pactl", ct, "info");
            var def = ParseDefaultSinkName(info);
            if (!string.IsNullOrEmpty(def) && !string.Equals(def, SinkNodeName, StringComparison.Ordinal))
                name = def;
        }
        return (id, name);
    }

    private async Task<int?> WaitForSinkNodeIdAsync(string nodeName, CancellationToken ct)
    {
        for (var i = 0; i < 20 && !ct.IsCancellationRequested; i++)
        {
            var dump = await _sys.RunAsync("pw-dump", ct);
            if (ParseSinkNodeId(dump, nodeName) is { } id) return id;
            await Task.Delay(_pollDelayMs, ct);
        }
        return null;
    }

    private async Task<bool> WaitForPulseDefaultAsync(string sinkName, CancellationToken ct)
    {
        for (var i = 0; i < 15 && !ct.IsCancellationRequested; i++)
        {
            var info = await _sys.RunAsync("pactl", ct, "info");
            if (string.Equals(ParseDefaultSinkName(info), sinkName, StringComparison.Ordinal)) return true;
            await Task.Delay(_pollDelayMs, ct);
        }
        return false;
    }

    private void SaveRecoveryOrThrow(RecoveryState state)
    {
        try { SaveRecovery(state); }
        catch (Exception ex)
        {
            throw new ListenDeviceUnavailableException(new InvalidOperationException("Failed to persist PipeWire recovery state.", ex));
        }
    }

    private void SaveRecovery(RecoveryState state)
    {
        var dir = Path.GetDirectoryName(_recoveryPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = _recoveryPath + ".tmp";
        try
        {
            File.WriteAllText(tmp, JsonSerializer.Serialize(state));
            File.Move(tmp, _recoveryPath, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            throw;
        }
    }

    private RecoveryState? LoadRecovery()
    {
        try
        {
            if (!File.Exists(_recoveryPath)) return null;
            return JsonSerializer.Deserialize<RecoveryState>(File.ReadAllText(_recoveryPath));
        }
        catch { return null; }
    }

    private void DeleteRecovery()
    {
        try { if (File.Exists(_recoveryPath)) File.Delete(_recoveryPath); } catch { }
    }

    internal static int? ParseDefaultSinkId(string? wpctlInspectOutput)
    {
        if (string.IsNullOrWhiteSpace(wpctlInspectOutput)) return null;
        var first = wpctlInspectOutput.Split('\n', 2)[0].Trim();
        if (!first.StartsWith("id ", StringComparison.Ordinal)) return null;
        var rest = first[3..];
        var comma = rest.IndexOf(',');
        var num = comma > 0 ? rest[..comma].Trim() : rest.Trim();
        return int.TryParse(num, out var id) && id > 0 ? id : null;
    }

    internal static string? ParseDefaultSinkName(string? pactlInfoOutput)
    {
        if (string.IsNullOrWhiteSpace(pactlInfoOutput)) return null;
        foreach (var raw in pactlInfoOutput.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (!line.StartsWith("Default Sink:", StringComparison.Ordinal)) continue;
            var val = line["Default Sink:".Length..].Trim();
            return val.Length > 0 && val != "(null)" && val != "n/a" ? val : null;
        }
        return null;
    }

    internal static int? ParseSinkNodeId(string? pwDumpJson, string nodeName)
    {
        if (string.IsNullOrWhiteSpace(pwDumpJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(pwDumpJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (!item.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.Number) continue;
                if (!item.TryGetProperty("info", out var info) || info.ValueKind != JsonValueKind.Object) continue;
                if (!info.TryGetProperty("props", out var props) || props.ValueKind != JsonValueKind.Object) continue;
                if (props.TryGetProperty("node.name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String
                    && string.Equals(nameEl.GetString(), nodeName, StringComparison.Ordinal))
                    return idEl.GetInt32();
            }
        }
        catch { }
        return null;
    }

    /// <summary>Finds the first non-virtual Audio/Sink PipeWire node ID, used as a fallback if recovery state is missing.</summary>
    internal static int? ParseFirstNonVirtualSinkId(string? pwDumpJson, string excludedNodeName)
    {
        if (string.IsNullOrWhiteSpace(pwDumpJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(pwDumpJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (!item.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.Number) continue;
                if (!item.TryGetProperty("info", out var info) || info.ValueKind != JsonValueKind.Object) continue;
                if (!info.TryGetProperty("props", out var props) || props.ValueKind != JsonValueKind.Object) continue;
                if (!props.TryGetProperty("media.class", out var cls) || cls.ValueKind != JsonValueKind.String
                    || !string.Equals(cls.GetString(), "Audio/Sink", StringComparison.Ordinal)) continue;
                var name = props.TryGetProperty("node.name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String ? nameEl.GetString() : null;
                if (string.Equals(name, excludedNodeName, StringComparison.Ordinal)) continue;
                return idEl.GetInt32();
            }
        }
        catch { }
        return null;
    }

    /// <summary>
    /// Returns only the sink-input IDs currently attached to <paramref name="targetSinkName"/>, from
    /// <c>pactl list short sinks</c> and <c>pactl list short sink-inputs</c>, leaving streams routed to other outputs untouched.
    /// </summary>
    internal static IReadOnlyList<int> FilterSinkInputsOnSink(string? sinksShort, string? inputsShort, string? targetSinkName)
    {
        if (string.IsNullOrWhiteSpace(sinksShort) || string.IsNullOrWhiteSpace(inputsShort) || string.IsNullOrWhiteSpace(targetSinkName))
            return [];

        int? targetSinkIndex = null;
        foreach (var raw in sinksShort.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var cols = raw.Trim().Split('\t', StringSplitOptions.RemoveEmptyEntries);
            if (cols.Length >= 2 && string.Equals(cols[1].Trim(), targetSinkName, StringComparison.Ordinal)
                && int.TryParse(cols[0].Trim(), out var idx))
            {
                targetSinkIndex = idx;
                break;
            }
        }
        if (targetSinkIndex is not { } wantedSink) return [];

        var ids = new List<int>();
        foreach (var raw in inputsShort.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var cols = raw.Trim().Split('\t', StringSplitOptions.RemoveEmptyEntries);
            if (cols.Length >= 2
                && int.TryParse(cols[0].Trim(), out var inputId) && inputId > 0
                && int.TryParse(cols[1].Trim(), out var sinkIdx) && sinkIdx == wantedSink)
            {
                ids.Add(inputId);
            }
        }
        return ids;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposeStarted, 1) != 0) return;
        _gate.Wait();
        try
        {
            _disposed = true;
            if (_refCount > 0 || HasPendingRestoreState())
            {
                _refCount = 0;
                var restored = RestoreAndCleanupLockedAsync(_sinkPid, _sinkStartTime, _previousSinkId, _previousSinkName, _movedInputs, restoreDefault: true).GetAwaiter().GetResult();
                if (restored) ClearInMemoryState();
            }
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
        }
    }

    private sealed class Lease(LinuxSilenceSink owner) : IAsyncDisposable
    {
        private int _released;
        public ValueTask DisposeAsync() =>
            Interlocked.Exchange(ref _released, 1) == 0 ? new ValueTask(owner.ReleaseAsync()) : ValueTask.CompletedTask;
    }
}
