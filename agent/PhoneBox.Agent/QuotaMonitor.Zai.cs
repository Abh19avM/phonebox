namespace PhoneBox.Agent;

public sealed partial class QuotaMonitor
{
    /// <summary>
    /// Where the Z.ai API key comes from: the key saved in Settings, else ZAI_API_KEY. Tests give a key of their own
    /// instead of the settings and the environment.
    /// </summary>
    internal Func<string?> ZaiKeySource { get; init; } = () => ZaiQuota.PickKey(config?.Get().Zai.ApiKey, ZaiQuota.ReadKey);

    /// <summary>Z.ai's interval. The usage endpoint is asked every 3 minutes at most.</summary>
    internal const long ZaiHealthyMs = 180_000;
    internal const int ZaiOfflineRetries = KeyedQuotaReader.OfflineRetries;
    internal const string ZaiNoKeyMessage = "Add a Z.ai API key in Settings › AI quotas & CodexBar, or set ZAI_API_KEY";

    /// <summary>What is Z.ai's own: the address (the key is sent to api.z.ai and nowhere else), the user agent, what a reply holds.</summary>
    private static readonly KeyedQuotaSpec ZaiSpec = new()
    {
        Id = "zai",
        Name = "Z.ai",
        DefaultPlan = "GLM Coding Plan",
        NoKeyMessage = ZaiNoKeyMessage,
        Url = () => ZaiQuota.UsageUrl,
        HealthyMs = ZaiHealthyMs,
        Decorate = req => req.Headers.UserAgent.ParseAdd(ZaiQuota.UserAgent),
        Parse = (body, _) => ZaiQuota.Parse(body) is { } r ? new KeyedReading(r.Limits, r.Plan, r.Extra) : null,
    };

    private KeyedQuotaReader? _zaiReader;
    private KeyedQuotaReader ZaiReader => LazyInitializer.EnsureInitialized(ref _zaiReader, () => new KeyedQuotaReader(ZaiSpec, () => Http, () => ZaiKeySource(), IsZaiEnabled, log));
    private QuotaProvider? _zai { get => _zaiReader?.Current; set => ZaiReader.Current = value; }

    /// <summary>Z.ai is polled only while an enabled page shows Z.ai quotas. Unit tests without a config poll it.</summary>
    internal bool IsZaiEnabled() => config is null || config.Get().ShowZaiQuota();

    /// <summary>One pass of the usage loop for Z.ai (see <see cref="KeyedQuotaReader"/>).</summary>
    internal Task ZaiTickAsync(long nowMs, CancellationToken ct) => ZaiReader.TickAsync(nowMs, ct);
}
