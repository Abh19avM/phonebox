using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>Per-provider cost and token usage over <see cref="QuotaOverview.WindowDays"/>.</summary>
public sealed record QuotaSubscriptionCost(string Id, string Name, long Tokens, double Cost,
    string CurrencyCode = "USD", double SessionCost = 0, long SessionTokens = 0);

/// <summary>Per-model cost and token usage over <see cref="QuotaOverview.WindowDays"/>.</summary>
public sealed record QuotaTopModelCost(string ModelName, string ProviderId, string ProviderName,
    double Cost, long Tokens, string CurrencyCode = "USD");

/// <summary>Aggregated CodexBar cost overview over one stated rolling window (<see cref="WindowDays"/>).</summary>
public sealed record QuotaOverview(long TotalTokens, double TotalCost, string CurrencyCode, int WindowDays,
    int ProviderCount, long UpdatedAt, IReadOnlyList<QuotaSubscriptionCost> Subscriptions,
    IReadOnlyList<QuotaTopModelCost> TopModels);

internal static class CodexBar
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["claude"] = "Claude",
        ["codex"] = "Codex",
        ["antigravity"] = "Antigravity",
        ["cursor"] = "Cursor",
        ["copilot"] = "Copilot",
        ["gemini"] = "Gemini",
        ["windsurf"] = "Windsurf",
        ["zai"] = "z.ai",
        ["openrouter"] = "OpenRouter",
        ["alibaba"] = "Alibaba Coding Plan",
        ["alibabatokenplan"] = "Alibaba Token Plan",
        ["deepseek"] = "DeepSeek",
        ["perplexity"] = "Perplexity",
        ["warp"] = "Warp",
        ["kimi"] = "Kimi",
        ["longcat"] = "LongCat",
        ["minimax"] = "MiniMax",
        ["moonshot"] = "Moonshot",
        ["amp"] = "Amp",
        ["augment"] = "Augment",
        ["factory"] = "Factory",
        ["jetbrains"] = "JetBrains AI",
        ["kilo"] = "Kilo",
        ["kiro"] = "Kiro",
        ["ollama"] = "Ollama",
        ["opencode"] = "OpenCode",
        ["opencodego"] = "OpenCode Go",
        ["opencodex"] = "OpenCodex",
        ["synthetic"] = "Synthetic",
        ["vertexai"] = "Vertex AI",
        ["abacus"] = "Abacus",
    };

    /// <summary>Maps a CodexBar provider identifier to its display name.</summary>
    internal static string DisplayName(string rawId) => Names.TryGetValue(rawId, out var known) ? known : FormatName(rawId);

    internal static string? FindCli() => FindCli(
        OperatingSystem.IsWindows(),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        ToolProcess.Find,
        File.Exists);

    internal static string? FindCli(bool isWindows, string? localAppData, Func<string, string?> findOnPath, Func<string, bool> fileExists)
    {
        if (isWindows)
        {
            var cli = findOnPath("codexbar-cli.exe");
            if (cli is not null) return cli;
            if (!string.IsNullOrEmpty(localAppData))
            {
                var installed = Path.Combine(localAppData, "Programs", "CodexBar", "codexbar-cli.exe");
                if (fileExists(installed)) return installed;
            }
            // Do not fall back to codexbar.exe: that is the Win-CodexBar desktop tray app, not the CLI.
            return null;
        }

        return findOnPath("codexbar");
    }

    internal const long OverviewStaleMs = 3_600_000;

    /// <summary>Returns the cached cost overview only while enabled and within the 1-hour freshness window.</summary>
    internal static QuotaOverview? SelectOverview(QuotaOverview? overview, bool enabled, long now) =>
        enabled && overview is { UpdatedAt: var updated } && now - updated <= OverviewStaleMs ? overview : null;

    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(25);

    private static bool IsWinCodexBarCli(string path) =>
        string.Equals(Path.GetFileNameWithoutExtension(path), "codexbar-cli", StringComparison.OrdinalIgnoreCase);

    internal static IReadOnlyList<string> BuildCostArguments(string path)
    {
        var args = new List<string> { "cost" };
        // Win-CodexBar defaults `cost` to Claude only; request both local log providers without changing upstream `codexbar`.
        if (IsWinCodexBarCli(path))
        {
            args.Add("--provider");
            args.Add("both");
        }
        args.Add("--days");
        args.Add("30");
        args.Add("--format");
        args.Add("json");
        return args;
    }

    internal static Task<ToolProcess.Result> RunCliAsync(string path, IReadOnlyList<string> args, TimeSpan timeout, CancellationToken ct)
    {
        var start = new ProcessStartInfo(path);
        foreach (var arg in args) start.ArgumentList.Add(arg);
        return ToolProcess.RunAsync(start, timeout, ct);
    }

    /// <summary>
    /// Runs `codexbar cost --days 30 --format json` (with `--provider both` on `codexbar-cli`) and parses the cost overview.
    /// </summary>
    public static async Task<QuotaOverview?> ReadCostAsync(string path, CancellationToken ct)
    {
        var result = await RunCliAsync(path, BuildCostArguments(path), CommandTimeout, ct);
        return ParseCost(result.Output, result.ExitCode);
    }

    /// <summary>
    /// Parses CodexBar CLI cost JSON into an overview over one consistent window and primary currency.
    /// </summary>
    public static QuotaOverview? ParseCost(string json, int exitCode = 0, DateOnly? referenceDate = null)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) throw new JsonException("Expected a CodexBar cost array");

        var items = new List<(JsonElement Item, string RawId, string Id)>();
        int? minWindow = null;
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            var rawId = Str(item, "provider")?.Trim();
            if (string.IsNullOrEmpty(rawId) || string.Equals(rawId, "cli", StringComparison.OrdinalIgnoreCase)) continue;
            var id = rawId.ToLowerInvariant();
            items.Add((item, rawId, id));

            var totals = Prop(item, "totals");
            var costObj = Prop(item, "cost");
            var daily = Prop(item, "daily");
            var hasData = (Num(item, "last30DaysCostUSD") ?? Num(totals, "totalCost") ?? Num(costObj, "totalUsd") ?? 0) > 0
                || (Num(item, "last30DaysTokens") ?? Num(totals, "totalTokens") ?? 0) > 0
                || (daily.ValueKind == JsonValueKind.Array && daily.GetArrayLength() > 0);
            if (!hasData) continue;
            var itemWin = (Num(item, "historyDays") ?? Num(item, "daysScanned")) is { } hd && hd >= 1 ? Math.Min((int)hd, 30) : 30;
            minWindow = minWindow is { } cur ? Math.Min(cur, itemWin) : itemWin;
        }

        var windowDays = minWindow ?? 30;
        var subs = new List<QuotaSubscriptionCost>();
        var models = new Dictionary<(string Id, string Model, string Currency), (string ModelName, string ProviderId, string ProviderName, double Cost, long Tokens, string CurrencyCode)>();

        foreach (var (item, rawId, id) in items)
        {
            var name = DisplayName(rawId);
            var costObj = Prop(item, "cost");
            var currency = (Str(item, "currencyCode") ?? Str(costObj, "currency"))?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(currency)) currency = "USD";

            var totals = Prop(item, "totals");
            var dailyEl = Prop(item, "daily");
            var parsedDaily = new List<(DateOnly Date, double Cost, long Tokens, JsonElement Breakdowns)>();
            if (dailyEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var d in dailyEl.EnumerateArray())
                {
                    if (Str(d, "date") is not { } ds || !DateOnly.TryParse(ds, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                        continue;
                    parsedDaily.Add((date, Num(d, "totalCost") ?? 0, (long)(Num(d, "totalTokens") ?? 0), Prop(d, "modelBreakdowns")));
                }
            }

            var anchorDate = referenceDate
                ?? (Date(Str(item, "updatedAt")) is { } updMs ? DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(updMs).UtcDateTime) : (DateOnly?)null)
                ?? (parsedDaily.Count > 0 ? (DateOnly?)parsedDaily.Max(x => x.Date) : null)
                ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var windowStart = anchorDate.AddDays(-(windowDays - 1));
            var filteredDaily = parsedDaily.Where(d => d.Date >= windowStart && d.Date <= anchorDate).ToList();
            var hasFilteredDaily = filteredDaily.Count > 0;

            double dailyCost = 0;
            long dailyTokens = 0;
            var itemModels = new List<(string ModelName, double Cost, long Tokens)>();
            foreach (var d in filteredDaily)
            {
                dailyCost += d.Cost;
                dailyTokens += d.Tokens;
                if (d.Breakdowns.ValueKind != JsonValueKind.Array) continue;
                foreach (var m in d.Breakdowns.EnumerateArray())
                {
                    var mName = Str(m, "modelName")?.Trim();
                    if (string.IsNullOrEmpty(mName)) continue;
                    itemModels.Add((mName, Math.Max(0, Num(m, "cost") ?? 0), Math.Max(0, (long)(Num(m, "totalTokens") ?? 0))));
                }
            }

            int? histDays = (Num(item, "historyDays") ?? Num(item, "daysScanned")) is { } h && h >= 1 ? (int)h : null;
            double? rawCost;
            long? rawTok;
            if (histDays == windowDays || (histDays is null && windowDays == 30))
            {
                rawCost = Num(item, "last30DaysCostUSD") ?? Num(totals, "totalCost") ?? Num(costObj, "totalUsd") ?? (hasFilteredDaily ? dailyCost : null);
                rawTok = (Num(item, "last30DaysTokens") ?? Num(totals, "totalTokens")) is { } t ? (long)t : (hasFilteredDaily ? dailyTokens : null);
                if (itemModels.Count == 0)
                    AddSummaryModels(item, itemModels);
            }
            else if (histDays > 30 && windowDays == 30)
            {
                rawCost = Num(item, "last30DaysCostUSD") ?? (hasFilteredDaily ? dailyCost : null);
                rawTok = Num(item, "last30DaysTokens") is { } t ? (long)t : (hasFilteredDaily ? dailyTokens : null);
            }
            else
            {
                if (!hasFilteredDaily) continue;
                rawCost = dailyCost;
                rawTok = dailyTokens;
            }

            if (rawCost is null && rawTok is null) continue;
            var cost = Math.Max(0, rawCost ?? 0);
            var tok = Math.Max(0, rawTok ?? 0);
            if (cost <= 0 && tok <= 0 && !hasFilteredDaily) continue;

            var sessCost = Math.Max(0, Num(item, "sessionCostUSD") ?? 0);
            var sessTok = Math.Max(0, (long)(Num(item, "sessionTokens") ?? 0));
            subs.Add(new QuotaSubscriptionCost(id, name, tok, cost, currency, sessCost, sessTok));

            foreach (var (mName, mCost, mTok) in itemModels)
            {
                var key = (id, mName.ToLowerInvariant(), currency);
                if (!models.TryGetValue(key, out var cur))
                    cur = (mName, id, name, 0, 0, currency);
                models[key] = (cur.ModelName, cur.ProviderId, cur.ProviderName, cur.Cost + mCost, cur.Tokens + mTok, currency);
            }
        }

        if (subs.Count == 0)
        {
            if (exitCode != 0) throw new IOException("CodexBar cost exited with code " + exitCode);
            return null;
        }

        var overviewCurrency = subs
            .GroupBy(s => s.CurrencyCode, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => string.Equals(g.Key, "USD", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(g => g.Sum(s => s.Cost))
            .Select(g => g.Key)
            .First();

        var totalCost = subs.Where(s => s.CurrencyCode == overviewCurrency).Sum(s => s.Cost);
        var totalTokens = subs.Where(s => s.CurrencyCode == overviewCurrency).Sum(s => s.Tokens);
        var sortedSubs = subs
            .OrderByDescending(s => s.CurrencyCode == overviewCurrency)
            .ThenByDescending(s => s.Cost)
            .ThenByDescending(s => s.Tokens)
            .ToList();
        var topModels = models.Values
            .Where(m => m.CurrencyCode == overviewCurrency)
            .OrderByDescending(m => m.Cost)
            .ThenByDescending(m => m.Tokens)
            .Take(6)
            .Select(m => new QuotaTopModelCost(m.ModelName, m.ProviderId, m.ProviderName, m.Cost, m.Tokens, m.CurrencyCode))
            .ToList();

        return new QuotaOverview(totalTokens, totalCost, overviewCurrency, windowDays, sortedSubs.Count,
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), sortedSubs, topModels);
    }

    /// <summary>
    /// Runs `codexbar usage --json` (or per-provider non-Claude `usage -p` calls for Win-CodexBar) and parses the quota snapshot.
    /// </summary>
    public static Task<IReadOnlyList<QuotaProvider>> ReadAsync(string path, CancellationToken ct) =>
        ReadAsync(path, RunCliAsync, ct);

    internal static async Task<IReadOnlyList<QuotaProvider>> ReadAsync(
        string path,
        Func<string, IReadOnlyList<string>, TimeSpan, CancellationToken, Task<ToolProcess.Result>> runProcess,
        CancellationToken ct)
    {
        if (!IsWinCodexBarCli(path))
        {
            var result = await runProcess(path, ["usage", "--json"], CommandTimeout, ct);
            return Parse(result.Output, result.ExitCode);
        }

        // The Claude OAuth token is read-only and must never be refreshed: Win-CodexBar's plain `usage --json`
        // (and `-p claude` / `both` / `all`) can refresh Claude's token, so query enabled providers explicitly
        // and exclude Claude instead of ever calling `usage` without `-p`.
        var config = await runProcess(path, ["config", "providers", "--json"], CommandTimeout, ct);
        var enabled = ParseEnabledProviders(config.Output, config.ExitCode);
        if (enabled.Count == 0) return [];

        using var gate = new SemaphoreSlim(3, 3);
        var perProvider = new IReadOnlyList<QuotaProvider>[enabled.Count];
        await Task.WhenAll(Enumerable.Range(0, enabled.Count).Select(async i =>
        {
            await gate.WaitAsync(ct);
            try { perProvider[i] = await ReadWinProviderAsync(path, enabled[i], runProcess, ct); }
            finally { gate.Release(); }
        }));

        return perProvider.SelectMany(items => items).GroupBy(p => p.Id).Select(g => g.First()).ToList();
    }

    internal static IReadOnlyList<string> ParseEnabledProviders(string json, int exitCode = 0)
    {
        if (exitCode != 0) throw new IOException("CodexBar config providers exited with code " + exitCode);
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            throw new JsonException("Expected a CodexBar providers array");

        var enabled = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (Bool(item, "enabled") != true) continue;
            var rawId = Str(item, "provider")?.Trim();
            if (string.IsNullOrEmpty(rawId)) continue;
            var id = rawId.ToLowerInvariant();
            if (id is "claude" or "both" or "all" or "cli"
                || id.StartsWith('-')
                || id.Any(char.IsWhiteSpace))
                continue;
            if (seen.Add(id)) enabled.Add(id);
        }
        return enabled;
    }

    private static async Task<IReadOnlyList<QuotaProvider>> ReadWinProviderAsync(
        string path,
        string id,
        Func<string, IReadOnlyList<string>, TimeSpan, CancellationToken, Task<ToolProcess.Result>> runProcess,
        CancellationToken ct)
    {
        int? exitCode = null;
        string errorMessage;
        try
        {
            var result = await runProcess(path, ["usage", "-p", id, "--json"], CommandTimeout, ct);
            exitCode = result.ExitCode;
            using var doc = JsonDocument.Parse(result.Output);
            var parsed = doc.RootElement.ValueKind switch
            {
                JsonValueKind.Array => Parse(result.Output),
                JsonValueKind.Object => Parse("[" + result.Output + "]"),
                _ => [],
            };
            var filtered = parsed.Where(p => !string.Equals(p.Id, "claude", StringComparison.OrdinalIgnoreCase)).ToList();
            if (filtered.Count > 0) return filtered;
            errorMessage = exitCode != 0 ? $"CodexBar exited with code {exitCode}" : "CodexBar returned no measured limits";
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (TimeoutException) { errorMessage = "CodexBar timed out"; }
        catch (Exception)
        {
            errorMessage = exitCode is { } code && code != 0
                ? $"CodexBar exited with code {code}"
                : "CodexBar refresh failed";
        }

        var name = DisplayName(id);
        return [new QuotaProvider(id, name, name, [], null, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), errorMessage, Source: "codexbar")];
    }

    /// <summary>
    /// Parses CodexBar CLI JSON output into normalized <see cref="QuotaProvider"/> records.
    /// </summary>
    public static IReadOnlyList<QuotaProvider> Parse(string json, int exitCode = 0)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) throw new JsonException("Expected a CodexBar provider array");
        var providers = new List<QuotaProvider>();
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            var rawId = Str(item, "provider")?.Trim();
            if (string.IsNullOrEmpty(rawId) || string.Equals(rawId, "cli", StringComparison.OrdinalIgnoreCase)) continue;
            var id = rawId.ToLowerInvariant();
            var name = DisplayName(rawId);
            var usage = Prop(item, "usage");
            var itemPace = Prop(item, "pace");
            var error = Prop(item, "error");
            var message = error.ValueKind == JsonValueKind.String ? error.GetString() : Str(error, "message");
            if (error.ValueKind == JsonValueKind.Object && message is null) message = "CodexBar provider unavailable";
            var limits = new List<QuotaLimit>();
            var labels = Prop(item, "rateWindowLabels");
            void Add(JsonElement window, string label, JsonElement providerPace = default)
            {
                if (Prop(window, "isSyntheticPlaceholder").ValueKind == JsonValueKind.True || Num(window, "usedPercent") is not { } percent) return;
                var minutes = Num(window, "windowMinutes");
                var title = Str(labels, label) ?? (label is "primary" or "secondary" or "tertiary"
                    ? minutes switch { 300 => "5-hour session", 10080 => "Weekly", 43200 => "Monthly", > 0 => string.Create(CultureInfo.InvariantCulture, $"{minutes / 60:0.#}-hour"), _ => label switch { "primary" => "Primary limit", "secondary" => "Secondary limit", _ => "Additional limit" } } : label);
                percent = Math.Max(0, percent);
                var resetDesc = Str(window, "resetDescription")?.Trim();
                if (string.IsNullOrEmpty(resetDesc)) resetDesc = null;
                var deltaPct = Num(providerPace, "deltaPercent");
                var expectedPct = Num(providerPace, "expectedUsedPercent");
                var onTrack = Bool(providerPace, "willLastToReset");
                limits.Add(new QuotaLimit(title, percent, Date(Str(window, "resetsAt")),
                    minutes is > 0 and <= 525600 ? (long)(minutes.Value * 60) : null,
                    percent >= 95 ? "critical" : percent >= 80 ? "warning" : "normal",
                    resetDesc, deltaPct, expectedPct, onTrack));
            }
            Add(Prop(usage, "primary"), "primary", Prop(itemPace, "primary"));
            Add(Prop(usage, "secondary"), "secondary", Prop(itemPace, "secondary"));
            Add(Prop(usage, "tertiary"), "tertiary", Prop(itemPace, "tertiary"));
            var extra = Prop(usage, "extraRateWindows");
            if (extra.ValueKind == JsonValueKind.Array)
                foreach (var w in extra.EnumerateArray()) Add(Prop(w, "window"), Str(w, "title") ?? "Additional limit");
            var plan = Str(usage, "loginMethod") ?? Str(Prop(usage, "planObservation"), "rawPlan") ?? name;
            var credits = Num(Prop(item, "credits"), "remaining");
            providers.Add(new QuotaProvider(id, name, plan, limits, credits is { } c ? string.Create(CultureInfo.InvariantCulture, $"Credits: {c:0.##}") : null,
                Date(Str(usage, "updatedAt")) ?? Date(Str(item, "updatedAt")) ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                message ?? (limits.Count == 0 ? "CodexBar returned no measured limits" : null), Source: "codexbar"));
        }
        if (exitCode != 0 && providers.Count == 0) throw new IOException("CodexBar exited with code " + exitCode);
        return providers.GroupBy(p => p.Id).Select(g => g.First()).ToList();
    }

    /// <summary>
    /// How long a successful CodexBar reading may still drive the ring after a later poll fails
    /// (Cursor cookie / Keychain blips when the agent runs <c>codexbar</c> from launchd).
    /// </summary>
    internal const long LastGoodHoldMs = 6 * 3_600_000;

    /// <summary>Fresh CodexBar data wins over local for ten minutes.</summary>
    internal const long FreshExternalMs = 600_000;

    /// <summary>
    /// A prior healthy CodexBar reading that may still be shown: within <see cref="LastGoodHoldMs"/>, with any
    /// window whose <see cref="QuotaLimit.ResetsAt"/> has passed removed (a 5-hour session from 6 hours ago must not linger).
    /// </summary>
    internal static QuotaProvider? HeldReading(QuotaProvider? previous, long now)
    {
        if (previous is not { Error: null, Limits.Count: > 0, UpdatedAt: { } at }) return null;
        if (now - at > LastGoodHoldMs) return null;
        var limits = previous.Limits.Where(l => l.ResetsAt is not { } r || r > now).ToList();
        if (limits.Count == 0) return null;
        return limits.Count == previous.Limits.Count ? previous : previous with { Limits = limits };
    }

    /// <summary>
    /// Merges a CodexBar poll into the previous snapshot. A failed or empty provider keeps the last
    /// good limits (without the error) so Cursor / Grok rings do not go blank on a transient session miss.
    /// </summary>
    internal static IReadOnlyList<QuotaProvider> Merge(IReadOnlyList<QuotaProvider> previous, IReadOnlyList<QuotaProvider> latest, long now)
    {
        var list = new List<QuotaProvider>(latest.Count);
        foreach (var p in latest)
        {
            var old = previous.FirstOrDefault(o => o.Id == p.Id);
            if (p is { Error: null, Limits.Count: > 0 })
            {
                list.Add(p);
                continue;
            }
            // Only promote a prior reading that was itself healthy — never clear an error that arrived with limits.
            if (HeldReading(old, now) is { } held)
            {
                list.Add(held);
                continue;
            }
            list.Add(p.Limits.Count == 0 && old is not null
                ? old with { Error = p.Error ?? "CodexBar returned no data" }
                : p);
        }
        foreach (var old in previous.Where(o => latest.All(p => p.Id != o.Id)))
            list.Add(old with { Limits = [], Error = "CodexBar omitted this provider" });
        return list;
    }

    // Cached limits are usable only while the provider's latest result is healthy and recent.
    /// <summary>Chooses between local direct quota readings and CodexBar output for a provider.</summary>
    internal static QuotaProvider? Select(QuotaProvider? local, QuotaProvider? external, long now)
    {
        if (external is { Error: null, Limits.Count: > 0, UpdatedAt: { } updated } && now - updated <= FreshExternalMs)
            return external with { Codex = local?.Codex };
        if (local is { Error: null, Limits.Count: > 0 }) return local;
        // Cursor has no local reader: keep the last good CodexBar reading across transient session failures.
        if (HeldReading(external, now) is { } held)
            return held with { Codex = local?.Codex };
        if (external is not null) return external with { Error = external.Error ?? "CodexBar data is stale", Codex = local?.Codex };
        return local;
    }

    private static readonly ConcurrentDictionary<string, string?> SnakeCaseKeys = new(StringComparer.Ordinal);

    /// <summary>Populates model cost entries from Win-CodexBar's top-level summary fields when daily breakdowns are absent.</summary>
    private static void AddSummaryModels(JsonElement item, List<(string ModelName, double Cost, long Tokens)> target)
    {
        var spendModels = Prop(Prop(item, "spendContract"), "models");
        if (spendModels.ValueKind == JsonValueKind.Array)
        {
            foreach (var m in spendModels.EnumerateArray())
            {
                var mName = (Str(m, "model") ?? Str(m, "modelName"))?.Trim();
                if (string.IsNullOrEmpty(mName)) continue;
                var mCost = Math.Max(0, Num(m, "costUsd") ?? Num(m, "cost") ?? 0);
                var mTok = Math.Max(0, (long)(Num(m, "totalTokens") ?? 0));
                if (mCost > 0 || mTok > 0) target.Add((mName, mCost, mTok));
            }
            if (target.Count > 0) return;
        }

        var byModel = Prop(item, "byModel");
        if (byModel.ValueKind != JsonValueKind.Object) return;
        var byModelTokens = Prop(item, "byModelTokens");
        foreach (var entry in byModel.EnumerateObject())
        {
            var mName = entry.Name.Trim();
            if (string.IsNullOrEmpty(mName)) continue;
            var mCost = entry.Value.ValueKind == JsonValueKind.Number && entry.Value.TryGetDouble(out var c) && double.IsFinite(c)
                ? Math.Max(0, c) : 0;
            var mTok = byModelTokens.ValueKind == JsonValueKind.Object
                && byModelTokens.TryGetProperty(entry.Name, out var tokEl)
                && tokEl.ValueKind == JsonValueKind.Number
                && tokEl.TryGetDouble(out var t)
                && double.IsFinite(t)
                ? Math.Max(0, (long)t) : 0;
            if (mCost > 0 || mTok > 0) target.Add((mName, mCost, mTok));
        }
    }

    /// <summary>Formats an unknown provider identifier as a capitalized label.</summary>
    private static string FormatName(string id) => char.ToUpperInvariant(id[0]) + id[1..];
    /// <summary>Returns the object property <paramref name="key"/> or a default element.</summary>
    private static JsonElement Prop(JsonElement e, string key)
    {
        if (e.ValueKind != JsonValueKind.Object) return default;
        if (e.TryGetProperty(key, out var value)) return value;
        // Win-CodexBar uses snake_case for usage windows and other metadata.
        var snake = SnakeCaseKeys.GetOrAdd(key, static k =>
            k.Any(char.IsUpper) ? JsonNamingPolicy.SnakeCaseLower.ConvertName(k) : null);
        return snake is not null && e.TryGetProperty(snake, out value) ? value : default;
    }
    /// <summary>Returns a string property value when present.</summary>
    private static string? Str(JsonElement e, string key) => Prop(e, key) is var value && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    /// <summary>Returns a finite numeric property value when present.</summary>
    private static double? Num(JsonElement e, string key) => Prop(e, key) is var value && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var n) && double.IsFinite(n) ? n : null;
    /// <summary>Returns a boolean property value when present.</summary>
    private static bool? Bool(JsonElement e, string key) => Prop(e, key) is var value && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : null;
    /// <summary>Parses an ISO-8601 timestamp string into Unix milliseconds.</summary>
    private static long? Date(string? value) => DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? d.ToUnixTimeMilliseconds() : null;
}
