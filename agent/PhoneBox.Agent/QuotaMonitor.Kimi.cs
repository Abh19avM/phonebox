namespace PhoneBox.Agent;

public sealed partial class QuotaMonitor
{
    /// <summary>
    /// Where the Kimi for Coding API key comes from: the key saved in Settings, else KIMI_CODE_API_KEY. Tests give a key
    /// of their own instead of the settings and the environment.
    /// </summary>
    internal Func<string?> KimiKeySource { get; init; } = () => KimiQuota.PickKey(config?.Get().Kimi.ApiKey, KimiQuota.ReadKey);

    /// <summary>Kimi for Coding's interval. The usage endpoint is asked every 3 minutes at most.</summary>
    internal const long KimiHealthyMs = 180_000;
    internal const int KimiOfflineRetries = KeyedQuotaReader.OfflineRetries;
    internal const string KimiNoKeyMessage = "Add a Kimi for Coding API key in Settings › AI quotas & CodexBar, or set KIMI_CODE_API_KEY";

    /// <summary>What Kimi's own: the address (the key is sent to api.kimi.com and nowhere else) and what a reply holds.</summary>
    private static readonly KeyedQuotaSpec KimiSpec = new()
    {
        Id = "kimi",
        Name = "Kimi",
        DefaultPlan = "Kimi",
        NoKeyMessage = KimiNoKeyMessage,
        Url = () => KimiQuota.UsageUrl,
        HealthyMs = KimiHealthyMs,
        Parse = (body, _) => KimiQuota.Parse(body) is { } r ? new KeyedReading(r.Limits, r.Plan, r.Extra) : null,
    };

    private KeyedQuotaReader? _kimiReader;
    private KeyedQuotaReader KimiReader => LazyInitializer.EnsureInitialized(ref _kimiReader, () => new KeyedQuotaReader(KimiSpec, () => Http, () => KimiKeySource(), IsKimiEnabled, log));
    private QuotaProvider? _kimi { get => _kimiReader?.Current; set => KimiReader.Current = value; }

    /// <summary>Kimi for Coding is polled only while an enabled page shows its quotas. Unit tests without a config poll it.</summary>
    internal bool IsKimiEnabled() => config is null || config.Get().ShowKimiQuota();

    /// <summary>One pass of the usage loop for Kimi for Coding (see <see cref="KeyedQuotaReader"/>).</summary>
    internal Task KimiTickAsync(long nowMs, CancellationToken ct) => KimiReader.TickAsync(nowMs, ct);
}
