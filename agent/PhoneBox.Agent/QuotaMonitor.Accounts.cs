namespace PhoneBox.Agent;

/// <summary>
/// The other accounts of the plans that are read with an API key (Z.ai, Ollama Cloud, the MiniMax Token Plan).
/// <para>
/// Each account is read by a monitor of its own (its own key, schedule, back-off and reading), so that one account
/// that is refused or rate limited never stands in for another. Its card is the provider's card with the account's
/// label on it: "Z.ai · work". The widget shows every account of a provider when it is set to that provider, the
/// way it shows every Claude Code account.
/// </para>
/// </summary>
public sealed partial class QuotaMonitor
{
    private readonly Dictionary<string, QuotaMonitor> _extraAccounts = [];
    private readonly Dictionary<string, string?> _extraAccountKeys = []; // the key each reader was made with
    private volatile IReadOnlyList<QuotaProvider> _extraAccountView = [];

    /// <summary>
    /// One pass of the usage loop for the other accounts. Nothing is asked for a provider that no enabled page
    /// shows, and an account without a key gets a card that says so, like a Claude Code folder without a sign-in.
    /// </summary>
    internal async Task ExtraAccountsTickAsync(IReadOnlyList<QuotaAccount> accounts, long nowMs, CancellationToken ct)
    {
        var view = new List<QuotaProvider>();
        var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var clock = System.Diagnostics.Stopwatch.StartNew(); // each account gets the time its own request starts
        foreach (var a in accounts)
        {
            if (!QuotaAccount.Providers.Contains(a.Provider)) continue;
            // one reader per account, kept across a rename and while its provider is hidden, so a refused key is not
            // asked again just because a label changed or a widget was switched off and on; a new key starts a new reader
            var key = a.Provider + "|" + (a.Id.Length > 0 ? a.Id : a.Label);
            keep.Add(key);
            if (!_extraAccounts.TryGetValue(key, out var m) || !_extraAccountKeys.TryGetValue(key, out var made) || !string.Equals(made, a.ApiKey, StringComparison.Ordinal))
            {
                // each reader asks its own provider with the key of this account
                m = a.Provider switch
                {
                    "zai" => new QuotaMonitor(log) { HttpHandler = HttpHandler, SharedHttp = Http, ZaiKeySource = () => a.ApiKey },
                    "ollama" => new QuotaMonitor(log) { HttpHandler = HttpHandler, SharedHttp = Http, OllamaKeySource = () => a.ApiKey },
                    "minimax" => new QuotaMonitor(log)
                    {
                        HttpHandler = HttpHandler,
                        SharedHttp = Http,
                        MiniMaxKeySource = () => string.IsNullOrWhiteSpace(a.ApiKey)
                            ? null
                            : new MiniMaxQuota.KeyInfo(a.ApiKey.Trim(), false),
                    },
                    _ => new QuotaMonitor(log) { HttpHandler = HttpHandler, SharedHttp = Http },
                };
                _extraAccounts[key] = m;
                _extraAccountKeys[key] = a.ApiKey;
            }
            if (!IsProviderEnabled(a.Provider)) continue;
            if (string.IsNullOrWhiteSpace(a.ApiKey))
            {
                // an account without a key is asked nothing: its card says so
                view.Add(new QuotaProvider(a.Provider, QuotaAccount.NameOf(a.Provider), "", [], null, null,
                    "This account has no API key. Add one in Settings › AI quotas & CodexBar.")
                { Id = a.Provider + "@" + a.Label, Name = QuotaAccount.NameOf(a.Provider) + " · " + a.Label });
                continue;
            }
            // the settings are read again before each request: an account removed (or given another key) while this pass
            // was waiting on an earlier one is not asked
            if (!StillConfigured(a)) continue;
            try { await TickAccountAsync(m, a.Provider, nowMs + clock.ElapsedMilliseconds, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) { log.LogWarning("quota ({Provider} {Label}): {Msg}", a.Provider, a.Label, ex.Message); }
            if (AccountReading(m, a.Provider) is not { } reading) continue;
            view.Add(reading with { Id = a.Provider + "@" + a.Label, Name = reading.Name + " · " + a.Label });
        }
        foreach (var gone in _extraAccounts.Keys.Where(k => !keep.Contains(k)).ToList())
        {
            _extraAccounts.Remove(gone);
            _extraAccountKeys.Remove(gone);
        }
        _extraAccountView = view;
    }

    /// <summary>
    /// Whether the saved settings (read from the file, not from the short stat cache) still hold this account with this
    /// key; always true without settings, as in unit tests. The account counts as the same by its id or by its label: a
    /// hand-edited row without an id gets a new generated id on every reload, and the exact provider and key are what
    /// decide that this request may still be sent.
    /// </summary>
    private bool StillConfigured(QuotaAccount a) =>
        config is null || config.GetLive().Config.QuotaAccounts.Any(c =>
            c.Provider == a.Provider
            && string.Equals(c.ApiKey, a.ApiKey, StringComparison.Ordinal)
            && ((a.Id.Length > 0 && c.Id == a.Id) || string.Equals(c.Label, a.Label, StringComparison.OrdinalIgnoreCase)));

    /// <summary>Asks the provider of this account for its quota.</summary>
    private static Task TickAccountAsync(QuotaMonitor m, string provider, long nowMs, CancellationToken ct) => provider switch
    {
        "zai" => m.ZaiTickAsync(nowMs, ct),
        "ollama" => m.OllamaTickAsync(nowMs, ct),
        "minimax" => m.MiniMaxTickAsync(nowMs, ct),
        _ => Task.CompletedTask,
    };

    /// <summary>The reading of this account's provider, or null when there is none yet.</summary>
    private static QuotaProvider? AccountReading(QuotaMonitor m, string provider) => provider switch
    {
        "zai" => m._zai,
        "ollama" => m._ollama,
        "minimax" => m._minimax,
        _ => null,
    };

    /// <summary>Whether an enabled page shows this provider's quotas: nothing is asked for the others.</summary>
    private bool IsProviderEnabled(string provider) => provider switch
    {
        "zai" => IsZaiEnabled(),
        "ollama" => IsOllamaEnabled(),
        "minimax" => IsMiniMaxEnabled(),
        _ => false,
    };
}