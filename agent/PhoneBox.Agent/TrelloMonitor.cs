using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PhoneBox.Agent;

/// <summary>A card's label as the phone gets it: its name (may be empty) and Trello's colour name (null: no colour).</summary>
public sealed record TrelloLabel(string Name, string? Color);

/// <summary>
/// A card as the phone gets it: its id (to ask the agent to open it), title, due date (ms since the epoch, null without
/// one), whether it is marked done, its board and list names and its labels. Never its description, comments, members,
/// attachments or link.
/// </summary>
public sealed record TrelloCard(string Id, string Name, long? Due, bool Done, string Board, string List, IReadOnlyList<TrelloLabel> Labels);

/// <summary>Connected: the last reading worked. Updated: when the cards were read (ms). Checked: when the last attempt ended.</summary>
public sealed record TrelloSnapshot(bool Connected, string? Error, long? Updated, IReadOnlyList<TrelloCard> Cards, long? Checked = null);

/// <summary>
/// Reads the open Trello cards assigned to the user, read-only, with the key and token in Settings › General › Trello:
/// only while Trello is on and a Task board widget is on an enabled page or an enabled "a Trello card is due" rule uses it,
/// every <see cref="PollEvery"/>, one reading however many phones ask. Two GET requests to api.trello.com a reading (the
/// cards, then the boards with their lists, for the names). Nothing is created, moved or commented on. Everything stays in
/// memory; a phone request only reads the last snapshot.
/// </summary>
public sealed class TrelloMonitor : BackgroundService
{
    internal const string Api = "https://api.trello.com/1/";
    internal const string WidgetType = "trello";
    internal const string RuleTrigger = "trello-due";
    internal const int MaxCards = 200;
    internal const int MaxName = 200;
    internal const int MaxLabels = 6;
    internal static readonly TimeSpan PollEvery = TimeSpan.FromMinutes(5);

    /// <summary>
    /// <paramref name="Value"/> is what the phone gets (at most <see cref="MaxCards"/> cards); <paramref name="Dated"/> is
    /// every not-done card with a due date that Trello returned, for the rule, which the phone's cap never shortens.
    /// </summary>
    private sealed record Published(TrelloSnapshot Value, string? Account, IReadOnlyList<TrelloCard>? Dated = null);

    private readonly ConfigStore _config;
    private readonly ILogger<TrelloMonitor> _log;
    private readonly HttpClient _http;
    private readonly TimeProvider _time;
    private volatile Published _published = new(Empty(null), null);
    private string? _account;
    private DateTimeOffset _nextPoll = DateTimeOffset.MinValue;
    private int _failures;
    private volatile bool _rejected; // Trello refused the key or token: no call until they change or Trello is off and on

    /// <summary>Test seam: opens a card's link on this computer.</summary>
    internal Action<Uri> Opener { get; init; } = FeedMonitor.OpenInBrowser;

    public TrelloMonitor(ConfigStore config, ILogger<TrelloMonitor> log)
        : this(config, log, new HttpClientHandler { AllowAutoRedirect = false }, TimeProvider.System) { }

    /// <summary>No redirects: the key and the token go to api.trello.com and nowhere else.</summary>
    internal TrelloMonitor(ConfigStore config, ILogger<TrelloMonitor> log, HttpMessageHandler handler, TimeProvider time)
    {
        _config = config;
        _log = log;
        _time = time;
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 4 * 1024 * 1024 };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("PhoneBox/" + AppPaths.Version);
    }

    internal static TrelloSnapshot Empty(string? error) => new(false, error, null, []);

    /// <summary>A Task board widget on an enabled page, or an enabled "a Trello card is due" rule.</summary>
    internal static bool Wanted(AgentConfig c) =>
        c.Widgets(enabledPagesOnly: true).Any(w => w.Type == WidgetType) || c.Rules.Any(r => r.Enabled && r.Uses(RuleTrigger));

    /// <summary>A Task board widget on an enabled page has "Open cards on the PC" on (off by default).</summary>
    internal static bool OpenAllowed(AgentConfig c) =>
        c.Widgets(enabledPagesOnly: true).Any(w => w.Type == WidgetType && w.Bool("open") == true);

    /// <summary>
    /// The Task board widget <paramref name="widgetId"/> is on the enabled page <paramref name="pageId"/> (or is an enabled card of a Smart Stack there,
    /// "stack-id:card-id" as the panel names it) and has "Open cards on the PC" on. Another widget's option never counts.
    /// </summary>
    internal static bool OpenAllowed(AgentConfig c, string? pageId, string? widgetId)
    {
        // a widget id is unique on its page only: the page that asks is named too
        if (string.IsNullOrEmpty(widgetId) || string.IsNullOrEmpty(pageId)) return false;
        foreach (var w in c.Pages.Where(p => p.Enabled && p.Id == pageId).SelectMany(p => p.Widgets ?? []))
        {
            if (w.Id == widgetId) return w.Type == WidgetType && w.Bool("open") == true;
            foreach (var child in StackWidgets.Children(w))
                if (w.Id + ":" + child.Id == widgetId)
                    return child.Enabled && child.Type == WidgetType && child.Options?.TryGetValue("open", out var open) == true && open.ValueKind == JsonValueKind.True;
        }
        return false;
    }

    private static string AccountOf(AgentConfig c) => (c.Trello.Key ?? "") + ":" + (c.Trello.Token ?? "");

    private static bool IsActive(AgentConfig c, string account) => c.Trello.Enabled && Wanted(c) && AccountOf(c) == account;

    /// <summary>The cached snapshot for the phone; never calls Trello. Empty while Trello is off or unused, or after the key or token changed.</summary>
    public TrelloSnapshot Snapshot()
    {
        var c = _config.Get();
        var published = _published;
        return c.Trello.Enabled && Wanted(c) && published.Account == AccountOf(c) ? published.Value : Empty(null);
    }

    /// <summary>
    /// The not-done cards with a due date before the end of today on this computer's clock (overdue ones included), on the
    /// boards <paramref name="boards"/> names (any letter case, part of a name; empty = any board), soonest first.
    /// </summary>
    public IReadOnlyList<TrelloCard> Due(IReadOnlyCollection<string> boards)
    {
        var endOfToday = EndOfToday();
        var c = _config.Get();
        var published = _published;
        if (!(c.Trello.Enabled && Wanted(c) && published.Account == AccountOf(c))) return [];
        return (published.Dated ?? published.Value.Cards).Where(c => !c.Done && c.Due is { } due && due < endOfToday
                && (boards.Count == 0 || boards.Any(b => c.Board.Contains(b, StringComparison.OrdinalIgnoreCase))))
            .OrderBy(c => c.Due).ToList();
    }

    /// <summary>
    /// The next local midnight (ms), with the offset in force then: on the day the clocks change it differs from today's.
    /// </summary>
    internal long EndOfToday()
    {
        var zone = _time.LocalTimeZone;
        var midnight = TimeZoneInfo.ConvertTime(_time.GetUtcNow(), zone).Date.AddDays(1);
        // a midnight the clocks skip (a few zones move them at 00:00) is the first moment after it
        while (zone.IsInvalidTime(midnight)) midnight = midnight.AddMinutes(30);
        // a midnight that comes twice (clocks put back at 00:00) ends the day the first time: the larger offset
        var offset = zone.IsAmbiguousTime(midnight) ? zone.GetAmbiguousTimeOffsets(midnight).Max() : zone.GetUtcOffset(midnight);
        return new DateTimeOffset(midnight, offset).ToUnixTimeMilliseconds();
    }

    /// <summary>
    /// Opens a card from the current list on this computer, by its id: the agent opens only the trello.com link it read for
    /// that card itself. Returns an error message, or null when it worked.
    /// </summary>
    public string? Open(string? id, string? pageId, string? widgetId)
    {
        if (!OpenAllowed(_config.Get(), pageId, widgetId)) return "Opening cards is off: turn on \"Open cards on the PC\" in the Task board widget's settings";
        if (string.IsNullOrEmpty(id) || !_links.TryGetValue(id, out var link) || Snapshot().Cards.All(c => c.Id != id))
            return "That card is no longer in the list";
        try { Opener(link); }
        catch (Exception ex) { _log.LogWarning("trello: could not open a card: {Msg}", ex.GetType().Name); return "Could not open it on the computer"; }
        _log.LogInformation("trello card opened from the phone");
        return null;
    }

    private volatile Dictionary<string, Uri> _links = new(StringComparer.Ordinal);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await Tick(ct);
            try { await Task.Delay(TimeSpan.FromSeconds(5), _time, ct); } catch (OperationCanceledException) { return; }
        }
    }

    /// <summary>One turn of the loop: start, stop or switch account, and read when a reading is due.</summary>
    internal async Task Tick(CancellationToken ct)
    {
        var c = _config.Get();
        if (!c.Trello.Enabled || !Wanted(c))
        {
            Reset(null);
            return;
        }
        var account = AccountOf(c);
        if (account != _account) Reset(account);
        if (!TrelloConfig.ValidKey(c.Trello.Key) || !TrelloConfig.ValidToken(c.Trello.Token))
        {
            _published = new(Empty(c.Trello.Key is null || c.Trello.Token is null
                ? "Paste your Trello API key and token in Settings › General › Trello."
                : "The Trello API key or token does not look right. See docs/TRELLO.md."), account);
            return;
        }
        if (_rejected || _time.GetUtcNow() < _nextPoll) return;
        try
        {
            // null: turned off, the widget and rule removed, or a new key or token while it read: the next turn starts over
            if (await Read(c.Trello.Key!, c.Trello.Token!, account, ct) is not var (cards, dated, links) || !IsActive(_config.Get(), account)) return;
            var end = _time.GetUtcNow();
            _links = links;
            _published = new(new(true, null, end.ToUnixTimeMilliseconds(), cards, end.ToUnixTimeMilliseconds()), account, dated);
            _failures = 0;
            _nextPoll = end + PollEvery;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            if (!IsActive(_config.Get(), account)) return;
            var end = _time.GetUtcNow();
            if (ex is TrelloErrorException { Auth: true })
            {
                Reset(account); // the cards leave the phone
                _rejected = true;
            }
            _failures++;
            _nextPoll = end + SteamMonitor.RateLimitDelay(_failures, null);
            var message = UserError(ex);
            var kept = _published.Account == account ? _published.Value : Empty(null);
            _published = new(kept with { Connected = false, Error = message, Checked = end.ToUnixTimeMilliseconds() }, account,
                _published.Account == account ? _published.Dated : null);
            _log.LogInformation("trello: {Msg}", message); // never the key, the token or a card
        }
    }

    private void Reset(string? account)
    {
        _account = account;
        _rejected = false;
        _failures = 0;
        _nextPoll = DateTimeOffset.MinValue;
        _links = new(StringComparer.Ordinal);
        _published = new(Empty(null), account);
    }

    /// <summary>One reading: the open cards assigned to the user, then their boards and lists for the names.</summary>
    private async Task<(List<TrelloCard> Cards, List<TrelloCard> Dated, Dictionary<string, Uri> Links)?> Read(string key, string token, string account, CancellationToken ct)
    {
        var cards = await Get("members/me/cards?filter=open&fields=name,due,dueComplete,idBoard,idList,labels,shortUrl", key, token, ct) as JsonArray ?? [];
        // checked again before the second request: once Trello is turned off, nothing more is asked with these credentials
        if (!IsActive(_config.Get(), account)) return null;
        var boards = await Get("members/me/boards?filter=open&fields=name&lists=open&list_fields=name", key, token, ct) as JsonArray ?? [];
        var boardNames = new Dictionary<string, string>(StringComparer.Ordinal);
        var listNames = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var b in boards.OfType<JsonObject>())
        {
            if (Text(b["id"]) is not { } boardId) continue;
            boardNames[boardId] = Clean(Text(b["name"])) ?? "…";
            foreach (var l in (b["lists"] as JsonArray ?? []).OfType<JsonObject>())
                if (Text(l["id"]) is { } listId) listNames[listId] = Clean(Text(l["name"])) ?? "…";
        }
        var links = new Dictionary<string, Uri>(StringComparer.Ordinal);
        var list = new List<TrelloCard>();
        foreach (var card in cards.OfType<JsonObject>())
        {
            if (Text(card["id"]) is not { } id || !IsId(id)) continue;
            // a card on a board the user is no longer on (or one that is closed) has no name here: it is left out
            if (Text(card["idBoard"]) is not { } boardId || !boardNames.TryGetValue(boardId, out var board)) continue;
            var due = DateTimeOffset.TryParse(Text(card["due"]), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d)
                ? d.ToUnixTimeMilliseconds() : (long?)null;
            var labels = (card["labels"] as JsonArray ?? []).OfType<JsonObject>()
                .Select(l => new TrelloLabel(Clean(Text(l["name"])) ?? "", ColorName(Text(l["color"])))).Take(MaxLabels).ToArray();
            list.Add(new(id, Clean(Text(card["name"])) ?? "…", due, card["dueComplete"] is JsonValue v && v.TryGetValue<bool>(out var done) && done,
                board, Text(card["idList"]) is { } listId && listNames.TryGetValue(listId, out var name) ? name : "…", labels));
            if (CardLink(Text(card["shortUrl"])) is { } link) links[id] = link;
        }
        // soonest due first, cards without a due date last; ties keep Trello's order. The rule reads every not-done card
        // with a due date (Dated), whatever the cap. The phone gets at most MaxCards: the not-done cards due by the end of
        // today first, then the other not-done cards, then the done ones
        var endOfToday = EndOfToday();
        var byDue = list.Select((c, i) => (c, i)).OrderBy(x => x.c.Due ?? long.MaxValue).ThenBy(x => x.i).ToList();
        var dated = byDue.Where(x => !x.c.Done && x.c.Due is not null).Select(x => x.c).ToList();
        var ordered = byDue.OrderBy(x => x.c.Done ? 2 : x.c.Due < endOfToday ? 0 : 1).Take(MaxCards)
            .OrderBy(x => x.c.Due ?? long.MaxValue).ThenBy(x => x.i).Select(x => x.c).ToList();
        var kept = ordered.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        return (ordered, dated, links.Where(l => kept.Contains(l.Key)).ToDictionary(l => l.Key, l => l.Value, StringComparer.Ordinal));
    }

    private async Task<JsonNode?> Get(string path, string key, string token, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Api + path);
        // in a header, never in the address: an address can end up in a proxy's or a crash report's log
        request.Headers.TryAddWithoutValidation("Authorization", $"OAuth oauth_consumer_key=\"{key}\", oauth_token=\"{token}\"");
        using var response = await _http.SendAsync(request, ct);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new TrelloErrorException("Trello refused the API key or token. Make a new token in Settings › General › Trello (tokens can expire).", auth: true);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            throw new TrelloErrorException("Trello is rate limiting requests. The agent will retry automatically.");
        if (!response.IsSuccessStatusCode)
            throw new TrelloErrorException($"Trello is temporarily unavailable (HTTP {(int)response.StatusCode}).");
        try { return JsonNode.Parse(await response.Content.ReadAsStringAsync(ct)); }
        catch (JsonException) { throw new TrelloErrorException("Trello returned an unreadable response."); }
    }

    internal static string UserError(Exception ex) => ex switch
    {
        TrelloErrorException safe => safe.Message,
        HttpRequestException => "Could not reach Trello. Check the internet connection and try again.",
        OperationCanceledException => "Trello did not respond in time. Try again later.",
        _ => "Could not read Trello. Check the Trello settings and try again.",
    };

    /// <summary>A card id: 24 hex digits, as Trello makes them.</summary>
    internal static bool IsId(string id) => id.Length == 24 && id.All(char.IsAsciiHexDigit);

    /// <summary>Only an https link on trello.com itself, as Trello gives it; anything else is never opened.</summary>
    internal static Uri? CardLink(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host == "trello.com"
            && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo) && uri.AbsolutePath.StartsWith("/c/", StringComparison.Ordinal) ? uri : null;

    /// <summary>Trello's own colour names only ("green", "red_dark", …); anything else is no colour.</summary>
    internal static string? ColorName(string? color) =>
        color is { Length: > 0 and <= 16 } c && c.All(ch => char.IsAsciiLetterLower(ch) || ch == '_') ? c : null;

    /// <summary>One line, at most <see cref="MaxName"/> characters, never cut inside a surrogate pair; null when empty.</summary>
    internal static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var folded = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Where(ch => !char.IsControl(ch)).ToArray();
        var s = new string(folded);
        return s.Length <= MaxName ? s : s[..(char.IsHighSurrogate(s[MaxName - 1]) ? MaxName - 1 : MaxName)];
    }

    private static string? Text(JsonNode? value) => value is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
}

internal sealed class TrelloErrorException(string message, bool auth = false) : Exception(message)
{
    /// <summary>The key or the token no longer works: the cards are cleared and no call is made until they change.</summary>
    public bool Auth { get; } = auth;
}
