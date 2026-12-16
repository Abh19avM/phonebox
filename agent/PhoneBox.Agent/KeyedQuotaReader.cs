using System.Net;
using System.Net.Http.Headers;

namespace PhoneBox.Agent;

/// <summary>What a provider's reply holds: the limits, the plan's name when the reply has one, and a line of extra text.</summary>
internal readonly record struct KeyedReading(IReadOnlyList<QuotaLimit> Limits, string? Plan, string? Extra);

/// <summary>
/// One provider that is read with a single API key over one GET request (Z.ai, Ollama Cloud, later OpenCode Go and
/// Kimi): what is different between them. Everything else (the schedule, the back-off, the refusal window, the parked
/// reading) is <see cref="KeyedQuotaReader"/>.
/// </summary>
internal sealed record KeyedQuotaSpec
{
    /// <summary>The card id and the log prefix: <c>zai</c>.</summary>
    public required string Id { get; init; }

    /// <summary>The name on the card and in messages: <c>Z.ai</c>.</summary>
    public required string Name { get; init; }

    /// <summary>The plan shown when the reply has no plan of its own.</summary>
    public required string DefaultPlan { get; init; }

    /// <summary>What a card with no key says (it names the Settings field and the environment variable).</summary>
    public required string NoKeyMessage { get; init; }

    /// <summary>
    /// The address that is asked, read at each pass so a provider with more than one site (an international and a China
    /// one) can pick it from its settings. The key is sent to this host and nowhere else, and a key refused by one site
    /// is not held back from another (the refusal window counts the address too).
    /// </summary>
    public required Func<string> Url { get; init; }

    /// <summary>Milliseconds between two checks while the readings come back well (180_000 for three minutes).</summary>
    public required long HealthyMs { get; init; }

    /// <summary>Reads the reply, or null when this version does not recognize it. <paramref name="nowMs"/> is the clock of the pass.</summary>
    public required Func<string, long, KeyedReading?> Parse { get; init; }

    /// <summary>Adds the headers beyond the key and <c>Accept: application/json</c> (a user agent, say).</summary>
    public Action<HttpRequestMessage>? Decorate { get; init; }

    /// <summary>Whether this status means the key was not accepted. Default: 401 and 403.</summary>
    public Func<HttpStatusCode, bool> IsRefused { get; init; } = status => status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;

    /// <summary>A message for a failed status in place of "Could not fetch quota (HTTP n)", or null for that default.</summary>
    public Func<HttpStatusCode, string?>? StatusMessage { get; init; }

    public string RefusedMessage => Name + " did not accept the API key";
}

/// <summary>
/// The scaffold every key-read provider shares, one instance per account: when to ask next (with a guard for a clock set
/// back), the back-off after failures (1 to 15 minutes), offline retries, 429/503 with <c>Retry-After</c>, the refusal
/// window for a key that was not accepted (30 minutes, by the key's fingerprint), the reply this version does not
/// recognize (15 minutes) and the last good reading kept beside an error. The key is sent only to the spec's address and
/// is never written into the reading or the log.
/// </summary>
internal sealed class KeyedQuotaReader(KeyedQuotaSpec spec, Func<HttpClient> http, Func<string?> keySource, Func<bool> enabled, ILogger log)
{
    internal const int OfflineRetries = 3;
    private const long KeyRecheckMs = 60_000;
    private const long RefusedRetryMs = 1_800_000;
    private const long OfflineRetryMs = 30_000;
    private const long UnrecognizedMs = 900_000;
    private const long MaxWaitMs = 3_605_000;

    private enum Result { Ok, Limited, Refused, Offline, Unrecognized, Failed }

    private long _nextAt;
    private int _failures;
    private int _offline;
    private string? _refused;
    private long _refusedAt;

    /// <summary>The reading (or the card with only an error) as of the last pass; null before the first and while the provider is not shown.</summary>
    public QuotaProvider? Current { get => _current; set => _current = value; }
    private volatile QuotaProvider? _current;

    /// <summary>One pass of the usage loop. Nothing is read or sent while the provider is not shown.</summary>
    public async Task TickAsync(long nowMs, CancellationToken ct)
    {
        var started = Environment.TickCount64;
        // Only while an enabled page shows this provider's quotas: otherwise the key is not read and nothing is sent.
        if (!enabled())
        {
            _current = null;
            return;
        }
        // A clock set back would otherwise hold the next check for as long as it moved.
        if (_nextAt - nowMs > MaxWaitMs) _nextAt = nowMs + MaxWaitMs;
        if (nowMs < _nextAt) return;

        var key = keySource();
        if (key is null)
        {
            _current = Keep(spec.NoKeyMessage);
            _nextAt = nowMs + KeyRecheckMs;
            return;
        }

        var url = spec.Url();
        var print = QuotaMonitor.Fingerprint(key + "|" + url);
        if (print == _refused && nowMs - _refusedAt is >= 0 and < RefusedRetryMs)
        {
            _current = Keep(spec.RefusedMessage);
            _nextAt = nowMs + KeyRecheckMs;
            return;
        }

        var (result, retryAfter) = await FetchAsync(key, url, nowMs, ct);
        // Retry-After counts from the answer, not from when the request left.
        var answeredMs = nowMs + Math.Max(0, Environment.TickCount64 - started);
        long next;
        switch (result)
        {
            case Result.Ok:
                _failures = _offline = 0;
                next = nowMs + spec.HealthyMs;
                break;
            case Result.Refused:
                _refused = print;
                _refusedAt = nowMs;
                next = nowMs + KeyRecheckMs;
                break;
            case Result.Offline when _offline <= OfflineRetries:
                next = nowMs + OfflineRetryMs;
                break;
            case Result.Unrecognized:
                next = nowMs + UnrecognizedMs;
                break;
            case Result.Limited:
                next = answeredMs + (long)Math.Clamp((retryAfter ?? TimeSpan.FromMinutes(5)).TotalMilliseconds, 0, 3_600_000);
                _current = Keep($"{spec.Name} is limiting quota checks; trying again at {DateTimeOffset.FromUnixTimeMilliseconds(next).ToLocalTime():HH:mm}");
                break;
            default:
                if (result != Result.Offline) _offline = 0;
                next = nowMs + BackoffMs(++_failures);
                break;
        }
        _nextAt = next;
    }

    private async Task<(Result Result, TimeSpan? RetryAfter)> FetchAsync(string key, string url, long nowMs, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            req.Headers.Accept.ParseAdd("application/json");
            spec.Decorate?.Invoke(req);
            using var res = await http().SendAsync(req, ct);
            _offline = 0;
            if (res.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
                return (Result.Limited, QuotaMonitor.RetryAfter(res.Headers.RetryAfter) ?? TimeSpan.FromMinutes(5));
            if (spec.IsRefused(res.StatusCode))
            {
                _current = Keep(spec.RefusedMessage);
                return (Result.Refused, null);
            }
            if (!res.IsSuccessStatusCode)
            {
                log.LogDebug("{Id} quota: HTTP {Status}", spec.Id, (int)res.StatusCode);
                _current = Keep(spec.StatusMessage?.Invoke(res.StatusCode) ?? $"Could not fetch quota (HTTP {(int)res.StatusCode})");
                return (Result.Failed, null);
            }
            var body = await res.Content.ReadAsStringAsync(ct);
            if (spec.Parse(body, nowMs) is not { } reading)
            {
                log.LogDebug("{Id} quota: unrecognized reply ({Length} bytes)", spec.Id, body.Length);
                _current = Keep($"{spec.Name} sent a quota reply this version doesn't recognize");
                return (Result.Unrecognized, null);
            }
            _current = new QuotaProvider(spec.Id, spec.Name, reading.Plan ?? spec.DefaultPlan, reading.Limits, reading.Extra, nowMs, null);
            return (Result.Ok, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (HttpRequestException ex) when (ex.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError)
        {
            log.LogDebug("{Id} quota: {Msg}", spec.Id, ex.Message);
            if (++_offline > OfflineRetries || _current is not { UpdatedAt: not null })
                _current = Keep($"Could not reach {spec.Name}: " + ex.Message);
            return (Result.Offline, null);
        }
        catch (Exception ex)
        {
            log.LogDebug("{Id} quota: {Msg}", spec.Id, ex.Message);
            _current = Keep("Could not fetch quota: " + ex.Message);
            return (Result.Failed, null);
        }
    }

    private static long BackoffMs(int failures) =>
        (long)TimeSpan.FromMinutes(Math.Min(15, Math.Pow(2, Math.Clamp(failures, 1, 10) - 1))).TotalMilliseconds;

    /// <summary>
    /// The last good reading stays on the card with the error beside it (only a good reading has
    /// <see cref="QuotaProvider.UpdatedAt"/>, so a purchased balance without limits stays too); with none, a card with only the error.
    /// </summary>
    private QuotaProvider Keep(string error) =>
        _current is { UpdatedAt: not null } prev ? prev with { Error = error }
            : new QuotaProvider(spec.Id, spec.Name, spec.DefaultPlan, [], null, null, error);
}
