namespace PhoneBox.Agent;

// Follow the computer lock, sleep and resume on Windows (see WindowsSessionPolicy): the phone side of it.
public sealed partial class AdbReverse
{
    /// <summary>
    /// The phones a session follower may touch: the one chosen in "Phone to use" (by its adb serial, or by the serial
    /// number of the remembered phone it is) that the agent uses now. With no phone chosen there is none, as for Standby.
    /// </summary>
    internal string[] ChosenPhones()
    {
        var c = cfg.Get();
        return [.. _devices.Where(d => Pinned(c, d) && UsesDevice(d))];
    }

    private IChosenPhones? _chosenPhones;
    /// <summary>The follower's view of <see cref="ChosenPhones"/>.</summary>
    internal IChosenPhones ChosenPhoneControl => _chosenPhones ??= new ChosenPhoneControl(this);

    /// <summary>
    /// A phone that connects while the Windows session is locked and the option is on goes to sleep like the others, and is
    /// not lit. True when it was taken care of that way (the caller then skips its own wake).
    /// </summary>
    private async Task<bool> HoldWhileLockedAsync(string device, CancellationToken ct)
    {
        if (WindowsSessionState.Active is not { } session || !WindowsSessionState.Locked || !ChosenPhones().Contains(device)) return false;
        await session.PhoneConnectedAsync(StableIdOf(device), ct);
        return true;
    }

    /// <summary>
    /// Sends the sleep key to the chosen phones, or to those of <paramref name="only"/> (ids, see <see cref="StableIdOf"/>)
    /// that are chosen. Not part of an adb round: it never waits for one (the lock shortcut's sleep does, up to 30 s), since
    /// a connecting phone asks from inside it. Returns the ids of the phones that took the key.
    /// </summary>
    internal async Task<string[]> SleepChosenAsync(IReadOnlyCollection<string>? only, CancellationToken ct)
    {
        var adb = ResolveAdb();
        if (adb is null) return [];
        List<string> done = [];
        foreach (var d in ChosenPhones().Where(d => only is null || only.Contains(StableIdOf(d))))
        {
            try
            {
                await Adb(adb, ["-s", d, "shell", "input", "keyevent", "KEYCODE_SLEEP"], ct);
                done.Add(StableIdOf(d));
                log.LogInformation("{Device}: phone screen asleep (computer lock or sleep)", d);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { log.LogWarning(ex, "{Device}: failed to sleep phone screen", d); }
        }
        return [.. done];
    }

    /// <summary>
    /// Wakes the phones in <paramref name="ids"/> that are connected and chosen: wake key, <c>wm dismiss-keyguard</c> (the
    /// phone itself refuses a PIN, pattern or password, so a secure lock screen stays and asks) and the panel in front.
    /// Nothing else is ever sent to a lock screen. Returns the ids that need no further try: a phone that is not connected
    /// right now (a USB phone is often still re-enumerating after a resume) or did not answer stays pending, unless no
    /// phone is chosen any more.
    /// </summary>
    internal async Task<string[]> WakeChosenAsync(IReadOnlyCollection<string> ids, CancellationToken ct)
    {
        var adb = ResolveAdb();
        if (adb is null) return [];
        var chosen = ChosenPhones();
        var anyChosen = !string.IsNullOrEmpty(cfg.Get().DeviceSerial);
        List<string> done = [];
        foreach (var id in ids)
        {
            var d = chosen.FirstOrDefault(c => StableIdOf(c) == id);
            if (d is null)
            {
                if (!anyChosen) done.Add(id); // "Phone to use" was cleared: nothing to wake any more
                continue;                     // unplugged, or still coming back: tried again
            }
            try
            {
                await Adb(adb, ["-s", d, "shell", "input", "keyevent", "KEYCODE_WAKEUP"], ct);
                try { await Adb(adb, ["-s", d, "shell", "wm", "dismiss-keyguard"], ct); }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) when (ex is IOException or TimeoutException or System.ComponentModel.Win32Exception)
                {
                    log.LogInformation("{Device}: the lock screen could not be stepped over ({Why})", d, ex.Message);
                }
                await Adb(adb, ["-s", d, "shell", "am", "start", "-n", PanelActivity], ct);
                done.Add(id);
                log.LogInformation("{Device}: phone screen awake, panel opened (computer unlock or resume)", d);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { log.LogWarning(ex, "{Device}: failed to wake phone screen", d); }
        }
        return [.. done];
    }
}

internal sealed class ChosenPhoneControl(AdbReverse adb) : IChosenPhones
{
    public Task<string[]> SleepAsync(IReadOnlyCollection<string>? only, CancellationToken ct) => adb.SleepChosenAsync(only, ct);
    public Task<string[]> WakeAsync(IReadOnlyCollection<string> serials, CancellationToken ct) => adb.WakeChosenAsync(serials, ct);
}
