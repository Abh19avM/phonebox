namespace PhoneBox.Agent;

/// <summary>
/// Which source the Windows CPU temperature loop reads, and how long it waits after. LibreHardwareMonitor while it
/// answers; after <see cref="SystemMonitor.LhmKeepFailures"/> failures in a row it is down, and MSI Afterburner's
/// shared memory fills in: read every 2 s while it has readings, every 30 s while it has none (Afterburner not
/// running), as LibreHardwareMonitor alone was. LibreHardwareMonitor is asked again every 30 s and takes over as soon
/// as it answers. A port change starts over from <c>default</c>.
/// </summary>
internal struct CpuSensorSchedule
{
    internal static readonly TimeSpan Fast = TimeSpan.FromSeconds(2);
    internal static readonly TimeSpan Slow = TimeSpan.FromSeconds(30);

    private int _failures;
    private DateTime _nextLhmTry;

    /// <summary>LibreHardwareMonitor counts as not running, so Afterburner is read.</summary>
    public bool LhmDown { readonly get; private set; }

    /// <summary>Whether this round asks LibreHardwareMonitor: always while it is up, every 30 s while it is down.</summary>
    public readonly bool AskLhm(DateTime now) => !LhmDown || now >= _nextLhmTry;

    /// <summary>LibreHardwareMonitor answered: it is the source again.</summary>
    public void LhmAnswered() => this = default;

    /// <summary>
    /// LibreHardwareMonitor failed to answer. True when it has just gone down, so its readings are to be replaced;
    /// a slow answer now and then (see <see cref="SystemMonitor.LhmFailed"/>) or a failed retry while down is false.
    /// </summary>
    public bool LhmFailed(DateTime now)
    {
        if (LhmDown)
        {
            _nextLhmTry = now + Slow;
            return false;
        }
        var (down, _) = SystemMonitor.LhmFailed(ref _failures);
        if (!down) return false;
        LhmDown = true;
        _nextLhmTry = now + Slow;
        return true;
    }

    /// <summary>
    /// The wait before the next round, given whether Afterburner had readings in this one. Without them it is 30 s, but
    /// never past the next LibreHardwareMonitor try, so Afterburner stopping just before that try does not put it off.
    /// </summary>
    public readonly TimeSpan Delay(DateTime now, bool afterburnerRead)
    {
        if (!LhmDown || afterburnerRead) return Fast;
        var untilLhm = _nextLhmTry - now;
        return untilLhm <= TimeSpan.Zero ? TimeSpan.Zero : untilLhm < Slow ? untilLhm : Slow;
    }
}
