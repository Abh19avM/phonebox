namespace PhoneBox.Agent;

public sealed partial class QuotaMonitor
{
    /// <summary>
    /// Where the OpenCode Go API key comes from: the key saved in Settings, else OPENCODE_GO_API_KEY. Tests give a key
    /// of their own instead of the settings and the environment.
    /// </summary>
    internal Func<string?> OpenCodeGoKeySource { get; init; } = () => OpenCodeQuota.PickKey(config?.Get().OpenCodeGo.ApiKey, OpenCodeQuota.ReadKey);

    /// <summary>OpenCode Go's interval. The usage endpoint is asked every 3 minutes at most.</summary>
    internal const long OpenCodeGoHealthyMs = 180_000;
    internal const int OpenCodeGoOfflineRetries = KeyedQuotaReader.OfflineRetries;
    internal const string OpenCodeGoNoKeyMessage = "Add an OpenCode Go API key in Settings › AI quotas & CodexBar, or set OPENCODE_GO_API_KEY";

    /// <summary>What OpenCode Go's own: the address (the key is sent to opencode.ai and nowhere else) and what a reply holds.</summary>
    private static readonly KeyedQuotaSpec OpenCodeGoSpec = new()
    {
        Id = "opencodego",
        Name = "OpenCode Go",
        DefaultPlan = "OpenCode Go",
        NoKeyMessage = OpenCodeGoNoKeyMessage,
        Url = () => OpenCodeQuota.UsageUrl,
        HealthyMs = OpenCodeGoHealthyMs,
        Parse = (body, _) => OpenCodeQuota.Parse(body) is { } r ? new KeyedReading(r.Limits, r.Plan, r.Extra) : null,
    };

    private KeyedQuotaReader? _openCodeGoReader;
    private KeyedQuotaReader OpenCodeGoReader => LazyInitializer.EnsureInitialized(ref _openCodeGoReader, () => new KeyedQuotaReader(OpenCodeGoSpec, () => Http, () => OpenCodeGoKeySource(), IsOpenCodeGoEnabled, log));
    private QuotaProvider? _openCodeGo { get => _openCodeGoReader?.Current; set => OpenCodeGoReader.Current = value; }

    /// <summary>OpenCode Go is polled only while an enabled page shows its quotas. Unit tests without a config poll it.</summary>
    internal bool IsOpenCodeGoEnabled() => config is null || config.Get().ShowOpenCodeGoQuota();

    /// <summary>One pass of the usage loop for OpenCode Go (see <see cref="KeyedQuotaReader"/>).</summary>
    internal Task OpenCodeGoTickAsync(long nowMs, CancellationToken ct) => OpenCodeGoReader.TickAsync(nowMs, ct);
}
