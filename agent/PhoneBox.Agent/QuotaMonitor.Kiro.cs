namespace PhoneBox.Agent;

public sealed partial class QuotaMonitor
{
    /// <summary>The Kiro IDE's logs folder (read only). Tests point it at a folder of their own.</summary>
    internal string KiroLogsRoot { get; init; } = KiroQuota.DefaultLogsRoot;

    private volatile QuotaProvider? _kiro;
    private long _kiroNextAt;

    /// <summary>How often the logs are looked at. The IDE refreshes its usage about once an hour, so this only has to keep up.</summary>
    internal const long KiroIntervalMs = 60_000;
    private const string KiroName = "Kiro";

    /// <summary>Kiro is read only while an enabled page shows Kiro quotas. Unit tests without a config read it.</summary>
    internal bool IsKiroEnabled() => config is null || config.Get().ShowKiroQuota();

    /// <summary>
    /// One pass of the usage loop for Kiro. The usage is a line the Kiro IDE wrote in its own log on this computer:
    /// nothing is sent anywhere.
    /// </summary>
    internal Task KiroTickAsync(long nowMs, CancellationToken ct)
    {
        if (!IsKiroEnabled())
        {
            _kiro = null;
            // turned off: the next read is due at once, so turning it back on shows the plan without waiting a minute
            _kiroNextAt = 0;
            return Task.CompletedTask;
        }
        if (nowMs < _kiroNextAt) return Task.CompletedTask;
        _kiroNextAt = nowMs + KiroIntervalMs;
        ct.ThrowIfCancellationRequested();

        if (KiroQuota.FindLatest(KiroLogsRoot) is not { } line)
        {
            _kiro = KeepKiro("Kiro has not reported its usage on this computer yet (it does while the IDE runs)");
            return Task.CompletedTask;
        }
        if (KiroQuota.Parse(line.Json, line.At) is not { } reading)
        {
            _kiro = KeepKiro("Kiro wrote a usage answer this version doesn't recognize");
            return Task.CompletedTask;
        }
        _kiro = new QuotaProvider("kiro", KiroName, reading.Plan ?? KiroName, reading.Limits, reading.Extra, reading.FetchedAt, null);
        return Task.CompletedTask;
    }

    /// <summary>The last good reading stays on the card with the error beside it; with none, a card with only the error.</summary>
    private QuotaProvider KeepKiro(string error) =>
        _kiro is { UpdatedAt: not null } prev ? prev with { Error = error }
            : new QuotaProvider("kiro", KiroName, KiroName, [], null, null, error);
}
