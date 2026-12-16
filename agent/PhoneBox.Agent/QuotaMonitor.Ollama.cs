namespace PhoneBox.Agent;

public sealed partial class QuotaMonitor
{
    /// <summary>
    /// Where the Ollama API key comes from: the key saved in Settings, else OLLAMA_API_KEY. Tests give a key of their own
    /// instead of the settings and the environment.
    /// </summary>
    internal Func<string?> OllamaKeySource { get; init; } = () => OllamaQuota.PickKey(config?.Get().Ollama.ApiKey, OllamaQuota.ReadKey);

    /// <summary>Ollama's interval. Ollama allows 10 requests a minute per user, shared with every key and device.</summary>
    internal const long OllamaHealthyMs = 180_000;
    internal const int OllamaOfflineRetries = KeyedQuotaReader.OfflineRetries;
    internal const string OllamaNoKeyMessage = "Add an Ollama API key in Settings › AI quotas & CodexBar, or set OLLAMA_API_KEY";

    /// <summary>What is Ollama's own: the address (the key is sent to ollama.com and nowhere else), what a reply holds, and that only 401 refuses the key.</summary>
    private static readonly KeyedQuotaSpec OllamaSpec = new()
    {
        Id = "ollama",
        Name = "Ollama",
        DefaultPlan = "Ollama Cloud",
        NoKeyMessage = OllamaNoKeyMessage,
        Url = () => OllamaQuota.BalanceUrl,
        HealthyMs = OllamaHealthyMs,
        IsRefused = status => status == System.Net.HttpStatusCode.Unauthorized,
        // 403 is a suspended account in Ollama's docs: say so rather than a bare status code.
        StatusMessage = status => status == System.Net.HttpStatusCode.Forbidden
            ? "Ollama refused the request: the account may be suspended (HTTP 403)"
            : null,
        Parse = (body, now) => OllamaQuota.Parse(body, now) is { } r ? new KeyedReading(r.Limits, r.Plan, r.Extra) : null,
    };

    private KeyedQuotaReader? _ollamaReader;
    private KeyedQuotaReader OllamaReader => LazyInitializer.EnsureInitialized(ref _ollamaReader, () => new KeyedQuotaReader(OllamaSpec, () => Http, () => OllamaKeySource(), IsOllamaEnabled, log));
    private QuotaProvider? _ollama { get => _ollamaReader?.Current; set => OllamaReader.Current = value; }

    /// <summary>Ollama is polled only while an enabled page shows Ollama quotas. Unit tests without a config poll it.</summary>
    internal bool IsOllamaEnabled() => config is null || config.Get().ShowOllamaQuota();

    /// <summary>One pass of the usage loop for Ollama (see <see cref="KeyedQuotaReader"/>).</summary>
    internal Task OllamaTickAsync(long nowMs, CancellationToken ct) => OllamaReader.TickAsync(nowMs, ct);
}
