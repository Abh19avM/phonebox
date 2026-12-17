using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// The browser panel (#41): the phone's panel in any browser (an iPhone or iPad without the app, an old tablet, a desktop
/// browser), served on the Wi-Fi / Tailscale HTTPS port while Settings › Wi-Fi &amp; Tailscale › Browser panel is on.
/// <list type="bullet">
/// <item>The panel's files (<c>/panel/…</c>) are the open-source panel itself and need no key, so the pairing screen and
/// the web app manifest load before a session exists.</item>
/// <item>A browser pairs with a short one-time code shown in Settings (<c>POST /api/pair/browser</c>, never the phone's
/// claim path) and gets a key of its own, separate from the phone's key and the webhook key, in an HttpOnly, Secure,
/// SameSite=Strict <c>__Host-</c> cookie. The agent keeps only the key's SHA-256 (<see cref="BrowserSessions"/>).</item>
/// <item>Every request on that cookie must come from the panel's own origin (Origin, when sent, is <c>https://</c> + the
/// Host; Sec-Fetch-Site, when sent, is <c>same-origin</c>; <c>Origin: null</c> is refused) and name one of this computer's
/// own addresses in Host (no DNS rebinding).</item>
/// <item>It reaches only <see cref="AllowedForBrowser"/>: the phone's Wi-Fi list without what a browser must not do.</item>
/// </list>
/// </summary>
public static class BrowserPanel
{
    /// <summary>The session cookie. The <c>__Host-</c> prefix makes browsers accept it only Secure, for Path=/ and
    /// without a Domain, so no other name or port can set one for this host.</summary>
    public const string CookieName = "__Host-phonebox-browser";

    /// <summary>The browser's claim path (POST, with the code from Settings). Not on the phone's lists.</summary>
    public const string ClaimPath = "/api/pair/browser";

    /// <summary>Answers 200 with a valid session and 401 without one: the panel shows its pairing screen on 401.</summary>
    public const string SessionPath = "/api/browser/session";

    /// <summary>The cookie's lifetime from pairing, in days (the most browsers keep a cookie). Revoke ends it sooner.</summary>
    public const int CookieDays = 400;

    /// <summary>Extra host names (or IPv4 addresses) a browser may use, e.g. the Tailscale name; at most this many.</summary>
    internal const int MaxHosts = 6;

    /// <summary>
    /// What a paired browser may reach: the phone's Wi-Fi list (<see cref="Lan.AllowedOverLan"/>) without the paths that
    /// only the phone app uses or that a browser tab must not have:
    /// <list type="bullet">
    /// <item>the webhook API (push, notify, goto, refresh, Copilot bridge): other machines' key, not a panel's. Reading
    /// the pushed values is the exception (see <see cref="IsPushRead"/>): the panel's own widgets show them;</item>
    /// <item>the phone bridge (<c>/api/bridge/*</c>) and <c>/api/clipboard</c>: this computer's clipboard;</item>
    /// <item><c>/api/console</c> (a terminal on this computer), <c>/api/trackpad</c> (mouse and keyboard),
    /// <c>/api/dictate</c> (typing text into the front window) and <c>/api/conversation/process</c> (free text to Home
    /// Assistant);</item>
    /// <item><c>/api/controls/listen</c> (the computer's sound; the phone app plays it natively, and an open capture is not
    /// cut when a browser is revoked);</item>
    /// <item><c>/api/widget/{page}/{widget}/place</c> (resizing a card is the phone panel's edit mode, not a browser tab's);</item>
    /// <item><c>/api/pair/claim</c> (the phone's pairing), <c>/api/app/apk</c> (the phone app's update),
    /// <c>/api/wake/macs</c> (the adapters' MAC addresses) and <c>/api/phone/battery</c> (a phone's own report).</item>
    /// </list>
    /// Everything else the panel's buttons use stays: shortcuts (<c>/api/run</c>), media, volume, the control deck, approvals,
    /// state and the live stream, the phone-safe config view, quotas, widgets' data and pictures.
    /// Plus <see cref="SessionPath"/>, which only says whether the cookie is valid.
    /// </summary>
    public static bool AllowedForBrowser(PathString path, string method) => IsPushRead(path, method) || AllowedForBrowser(path);

    /// <summary>
    /// A GET (or HEAD) of the pushed values, all of them or one by key: what the panel reads to draw a Push value or a Custom
    /// HTML widget (<c>phonebox.on('push')</c>), the same values the phone gets. Pushing, replacing and deleting stay the
    /// webhook's.
    /// </summary>
    internal static bool IsPushRead(PathString path, string method)
    {
        if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method)) return false;
        if (path == "/api/push") return true;
        return path.StartsWithSegments("/api/push", out var rest) && rest.Value is { Length: > 1 } key && key.IndexOf('/', 1) < 0;
    }

    public static bool AllowedForBrowser(PathString path)
    {
        if (path == SessionPath) return true;
        if (!Lan.AllowedOverLan(path) || Lan.IsWebhook(path) || RequestGate.IsBridgePath(path) || IsPlaceEdit(path)) return false;
        return !(path.StartsWithSegments("/api/console") || path.StartsWithSegments("/api/trackpad")
            || path.StartsWithSegments("/api/clipboard") || path == "/api/dictate" || path == "/api/conversation/process"
            || path == "/api/controls/listen" || path == "/api/pair/claim" || path == "/api/app/apk"
            || path == "/api/wake/macs" || path.StartsWithSegments("/api/phone/battery"));
    }

    /// <summary>The narrow write that resizes one card (<see cref="PlaceEdit"/>). Routing ignores a trailing slash,
    /// so this does too.</summary>
    public static bool IsPlaceEdit(PathString path) =>
        path.StartsWithSegments("/api/widget")
        && (path.Value ?? "").TrimEnd('/').EndsWith("/place", StringComparison.OrdinalIgnoreCase);

    /// <summary>A file of the panel, for the browser panel and the local live preview.</summary>
    public static bool IsPanelPath(PathString path) => path.StartsWithSegments("/panel");

    /// <summary>
    /// The configured extra names: host names (letters, digits, '-' and '.') or IPv4 addresses, lower case, without
    /// duplicates, at most <see cref="MaxHosts"/>. A port, a scheme or a path is not a host and is dropped.
    /// </summary>
    internal static List<string> NormalizeHosts(IEnumerable<string>? hosts)
    {
        var result = new List<string>();
        foreach (var raw in hosts ?? [])
        {
            var host = raw?.Trim().TrimEnd('.').ToLowerInvariant();
            if (string.IsNullOrEmpty(host) || host.Length > 253) continue;
            if (!host.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '.')) continue;
            if (host.Split('.').Any(label => label.Length is 0 or > 63 || label.StartsWith('-') || label.EndsWith('-'))) continue;
            if (!result.Contains(host)) result.Add(host);
            if (result.Count == MaxHosts) break;
        }
        return result;
    }

    /// <summary>
    /// The names a browser may use for this computer: its addresses (<see cref="Lan.Addresses"/>, the extra addresses
    /// included), its own name (and name.local), the configured browser host names (e.g. the Tailscale name) and loopback.
    /// </summary>
    public static HashSet<string> OwnHosts(LanConfig lan, IEnumerable<string> addresses)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "127.0.0.1", "localhost" };
        foreach (var a in addresses) set.Add(a);
        foreach (var h in NormalizeHosts(lan.BrowserHosts)) set.Add(h);
        var machine = Environment.MachineName;
        if (!string.IsNullOrEmpty(machine)) { set.Add(machine); set.Add(machine + ".local"); }
        return set;
    }

    /// <summary>A browser request's parts the checks read, captured once so a long response can be checked again later.</summary>
    public sealed record Request(string Method, PathString Path, string Host, string HostHeader, string Origin, string? SecFetchSite,
        string? Cookie, bool HasAuthorization)
    {
        public static Request From(HttpRequest req) => new(req.Method, req.Path, req.Host.Host, req.Host.Value ?? "",
            req.Headers.Origin.ToString(), req.Headers.TryGetValue("Sec-Fetch-Site", out var s) ? s.ToString() : null,
            req.Cookies[CookieName], !string.IsNullOrEmpty(req.Headers.Authorization));
    }

    public enum Verdict
    {
        /// <summary>Not a browser panel request: the phone and webhook checks decide, unchanged.</summary>
        NotBrowser,
        /// <summary>Refused; the status says how.</summary>
        Denied,
        /// <summary>A file of the panel (GET), served without a session.</summary>
        PanelFile,
        /// <summary>The pairing claim: the endpoint checks the code.</summary>
        Claim,
        /// <summary>A paired browser's request to a path it may reach.</summary>
        Session,
    }

    /// <summary>
    /// Whether this Wi-Fi request belongs to the browser panel, and if so whether it may go on. A request that carries an
    /// Authorization header is the phone's or a webhook sender's (never a browser's), and stays with their checks.
    /// </summary>
    public static (Verdict Verdict, int Status, string? Id) Decide(LanConfig lan, BrowserSessions sessions,
        IReadOnlySet<string> ownHosts, Request r, long nowMs)
    {
        var panel = IsPanelPath(r.Path);
        var claim = r.Path == ClaimPath;
        var browserPath = panel || claim || r.Path == SessionPath;
        if (!browserPath && (r.HasAuthorization || string.IsNullOrEmpty(r.Cookie))) return (Verdict.NotBrowser, 0, null);
        // invisible while off: the page, the claim and every cookie request
        if (!lan.Enabled || !lan.BrowserPanel) return (Verdict.Denied, StatusCodes.Status404NotFound, null);
        // DNS rebinding: a foreign name that resolves to this computer is not this computer's origin
        if (string.IsNullOrEmpty(r.Host) || !ownHosts.Contains(r.Host)) return (Verdict.Denied, StatusCodes.Status403Forbidden, null);
        if (panel)
            return HttpMethods.IsGet(r.Method) || HttpMethods.IsHead(r.Method)
                ? (Verdict.PanelFile, 0, null) : (Verdict.Denied, StatusCodes.Status405MethodNotAllowed, null);
        if (!SameOrigin(r)) return (Verdict.Denied, StatusCodes.Status403Forbidden, null);
        if (claim)
            return HttpMethods.IsPost(r.Method) ? (Verdict.Claim, 0, null) : (Verdict.Denied, StatusCodes.Status405MethodNotAllowed, null);
        if (sessions.Find(r.Cookie, nowMs) is not { } id) return (Verdict.Denied, StatusCodes.Status401Unauthorized, null);
        return AllowedForBrowser(r.Path, r.Method) ? (Verdict.Session, 0, id) : (Verdict.Denied, StatusCodes.Status403Forbidden, null);
    }

    /// <summary>
    /// The request comes from the panel's own page. <c>Origin: null</c> (a sandboxed frame, a file) is refused; any other
    /// Origin must be <c>https://</c> + the Host the request was sent to; Sec-Fetch-Site, when the browser sends it, must be
    /// <c>same-origin</c> (<c>same-site</c> is another port or name of the same site, <c>none</c> a typed address). Browsers
    /// from before Fetch Metadata (Safari before 16.4) send no Sec-Fetch-Site; their Origin, which no page can forge, then
    /// decides, and a GET with neither is a same-origin read (an image, the live stream). Anything else (a POST) must
    /// carry Origin: every browser that runs the panel sends it on a fetch that writes, so a write without it is not the
    /// panel's (it could be a form from another port of the same host in a browser without fetch metadata).
    /// </summary>
    internal static bool SameOrigin(Request r)
    {
        if (r.Origin != "" && !string.Equals(r.Origin, "https://" + r.HostHeader, StringComparison.OrdinalIgnoreCase)) return false;
        if (r.Origin == "" && !HttpMethods.IsGet(r.Method) && !HttpMethods.IsHead(r.Method)) return false;
        return r.SecFetchSite is null || r.SecFetchSite == "same-origin";
    }

    /// <summary>
    /// POST /api/pair/browser on the Wi-Fi port: a good code (once, within its five minutes, see
    /// <see cref="PairingCodes.ForBrowsers"/>) adds the browser and answers with its cookie. Anyone on the network can
    /// send this without a key, so every bad body ends as a plain 403, and the switch is read again once the body is in.
    /// </summary>
    internal static async Task<IResult> ClaimAsync(HttpRequest req, HttpResponse res, ConfigStore cfg, PairingCodes codes,
        BrowserSessions sessions, int? lanPort, ILogger log)
    {
        if (req.HttpContext.Connection.LocalPort != lanPort || !req.IsHttps || !cfg.Get().Lan.BrowserPanel) return Results.NotFound();
        BrowserClaim? body = null;
        try { body = await req.ReadFromJsonAsync<BrowserClaim>(); }
        catch (Exception e) when (e is JsonException or BadHttpRequestException or IOException or InvalidOperationException) { }
        var code = NormalizeCode(body?.Code);
        var lan = cfg.Get().Lan;
        var now = DateTimeOffset.UtcNow;
        if (code is not { Length: > 0 and <= 64 } || !lan.Enabled || !lan.BrowserPanel || !codes.Claim(code, now.ToUnixTimeMilliseconds()))
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        var (id, key) = sessions.Add(body!.Name ?? "", now.ToUnixTimeMilliseconds());
        SetCookie(res, key, now);
        log.LogInformation("browser panel: browser {Id} paired", id);
        return Results.Json(new { ok = true });
    }

    /// <summary>Sets the session cookie (see <see cref="CookieName"/>).</summary>
    public static void SetCookie(HttpResponse response, string key, DateTimeOffset now) =>
        response.Cookies.Append(CookieName, key, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = now.AddDays(CookieDays),
            IsEssential = true,
        });

    /// <summary>The headers every browser panel answer carries: never cached, never framed by another site.</summary>
    public static void SecureHeaders(HttpResponse response)
    {
        response.Headers.CacheControl = "no-store";
        response.Headers["X-Frame-Options"] = "DENY";
        response.Headers["Content-Security-Policy"] = "frame-ancestors 'none'";
        response.Headers["Referrer-Policy"] = "no-referrer";
        response.Headers["X-Content-Type-Options"] = "nosniff";
    }

    /// <summary>A short one-time code for typing on another device: 8 characters without look-alikes (I, L, O, 0, 1),
    /// about 39 bits; <see cref="PairingCodes.MaxFailures"/> wrong tries drop it.</summary>
    internal static string NewCode()
    {
        const string alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        return string.Create(8, 0, (span, _) =>
        {
            for (var i = 0; i < span.Length; i++) span[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        });
    }

    /// <summary>A typed code as it is compared: upper case, without spaces and dashes.</summary>
    internal static string? NormalizeCode(string? code) =>
        code is null ? null : new string(code.Where(c => !char.IsWhiteSpace(c) && c != '-').Select(char.ToUpperInvariant).ToArray());

    /// <summary>The code as Settings shows it: ABCD-EFGH.</summary>
    internal static string DisplayCode(string code) => code.Length == 8 ? code[..4] + "-" + code[4..] : code;

    /// <summary>A browser's own name for its entry in Settings: printable, at most 40 characters; "Browser" otherwise.</summary>
    internal static string CleanName(string? name)
    {
        var clean = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (clean.Length > 40) clean = clean[..40].Trim();
        return clean.Length == 0 ? "Browser" : clean;
    }

    /// <summary>The addresses to open on another device: https://&lt;address&gt;:&lt;port&gt;/panel/ for each address, and
    /// for a Tailscale name (*.ts.net) https://&lt;name&gt;/panel/, the address <c>tailscale serve</c> gives it.</summary>
    internal static List<string> Urls(IEnumerable<string> hosts, int port) =>
        hosts.Select(h => h.EndsWith(".ts.net", StringComparison.OrdinalIgnoreCase) ? $"https://{h}/panel/" : $"https://{h}:{port}/panel/").ToList();
}

/// <summary>Body of POST /api/pair/browser.</summary>
internal sealed record BrowserClaim(string? Code, string? Name);

/// <summary>
/// The paired browsers, in <c>browsers.json</c> next to the settings (owner-only), not in config.json: a pairing or a
/// revocation must not race the settings page's save, and "last seen" must not move the settings' version. Each entry
/// keeps the SHA-256 of its key, never the key.
/// </summary>
public sealed class BrowserSessions
{
    public sealed class Entry
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public long Created { get; set; }
        public long LastSeen { get; set; }
        /// <summary>SHA-256 of the key, hex.</summary>
        public string KeyHash { get; set; } = "";
    }

    /// <summary>At most this many browsers; pairing one more replaces the one seen longest ago.</summary>
    public const int MaxBrowsers = 32;
    /// <summary>Last seen is written to the file at most this often per browser (it is kept exactly in memory).</summary>
    internal const long SaveSeenEveryMs = 10 * 60_000;

    private readonly Lock _lock = new();
    private readonly List<Entry> _entries = [];
    private readonly Dictionary<string, long> _savedSeen = new(StringComparer.Ordinal);
    private readonly string? _path;

    /// <summary>A browsers.json larger than this is not read (32 browsers take well under 10 KB).</summary>
    internal const long MaxFileBytes = 256 * 1024;

    private readonly ILogger? _log;
    private bool _saveBlocked;
    private bool _saveFailureLogged;

    /// <summary>
    /// Loads <paramref name="path"/>. A file that is empty, not JSON, not a list, too large or unreadable is treated as "no
    /// paired browsers": it is logged once and kept aside as <c>browsers.json.bad</c> (never deleted), and the next save
    /// writes a fresh file. A list with some bad entries keeps the good ones and a copy of the original aside. Nothing in
    /// here can throw: the agent must start, and answer requests, whatever is in the file.
    /// </summary>
    public BrowserSessions(string? path = null, ILogger? log = null)
    {
        _path = path;
        _log = log;
        if (path is null) return;
        try { Load(path); }
        catch (Exception e) when (e is not OutOfMemoryException) { Block(path, "unreadable (" + e.GetType().Name + ")"); }
    }

    private void Load(string path)
    {
        if (!File.Exists(path))
        {
            if (Directory.Exists(path)) Block(path, "a folder");
            return;
        }
        AppPaths.RestrictToOwner(path);
        var accepted = new List<Entry>();
        var skipped = 0;
        string? problem = null;
        try
        {
            if (new FileInfo(path).Length > MaxFileBytes) problem = "larger than " + MaxFileBytes / 1024 + " KB";
            else
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.ValueKind != JsonValueKind.Array) problem = "not a list of browsers";
                else
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var element in doc.RootElement.EnumerateArray())
                    {
                        if (accepted.Count >= MaxBrowsers) { skipped++; continue; }
                        var e = Valid(element);
                        if (e is null || !seen.Add(e.Id)) skipped++;
                        else accepted.Add(e);
                    }
                }
            }
        }
        catch (JsonException) { problem = "empty or not valid JSON"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { problem = "unreadable (" + e.GetType().Name + ")"; }
        if (problem is null && skipped == 0)
        {
            foreach (var e in accepted) { _entries.Add(e); _savedSeen[e.Id] = e.LastSeen; }
            return;
        }
        if (problem is null)
        {
            // Some entries are bad: keep the good ones, keep the original aside, then write the cleaned list once so the
            // next start does not copy again.
            var kept = KeepAside(path, move: false);
            _log?.LogWarning("browser panel: {Skipped} unusable entries in {File}; kept the rest, original saved as {Bad}", skipped, path, kept ?? "(could not be saved, file left as it is)");
            foreach (var e in accepted) { _entries.Add(e); _savedSeen[e.Id] = e.LastSeen; }
            if (kept is null) _saveBlocked = true; else Save();
            return;
        }
        Block(path, problem);
    }

    /// <summary>The entry if every field is the right type and size, else null (the name is cleaned like a new one).</summary>
    private static Entry? Valid(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object) return null;
        try
        {
            var e = element.Deserialize<Entry>(Json);
            if (e?.Id is not { Length: > 0 and <= 32 } || e.KeyHash is not { Length: 64 }) return null;
            e.Name = BrowserPanel.CleanName(e.Name);
            return e;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException) { return null; }
    }

    /// <summary>The whole file is unusable: no browsers, the file moved aside, saving works on a fresh file. If it cannot
    /// be moved, saving stays off for this run so the file is never overwritten.</summary>
    private void Block(string path, string problem)
    {
        var kept = KeepAside(path, move: true);
        _log?.LogWarning("browser panel: {File} is {Problem}; treating it as no paired browsers, kept as {Bad}", path, problem, kept ?? "(could not be moved, pairings of this run will not be saved)");
        if (kept is null) _saveBlocked = true;
    }

    /// <summary>Moves (or copies) the file to browsers.json.bad, or to a numbered name when that is taken, so an earlier
    /// bad file is never overwritten. Null when that fails.</summary>
    private static string? KeepAside(string path, bool move)
    {
        try
        {
            var bad = path + ".bad";
            for (var n = 2; File.Exists(bad) || Directory.Exists(bad); n++) bad = path + ".bad." + n;
            if (Directory.Exists(path)) { if (move) Directory.Move(path, bad); else return null; }
            else if (move) File.Move(path, bad);
            else File.Copy(path, bad);
            return bad;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException) { return null; }
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    internal static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))).ToLowerInvariant();

    /// <summary>Adds a browser and returns its key (for the cookie only; the file keeps its hash).</summary>
    public (string Id, string Key) Add(string name, long nowMs)
    {
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();
        lock (_lock)
        {
            while (_entries.Count >= MaxBrowsers)
                _entries.Remove(_entries.OrderBy(e => e.LastSeen).First());
            _entries.Add(new Entry { Id = id, Name = BrowserPanel.CleanName(name), Created = nowMs, LastSeen = nowMs, KeyHash = Hash(key) });
            _savedSeen[id] = nowMs;
            Save();
        }
        return (id, key);
    }

    /// <summary>The id of the browser whose key this is, or null; a match also marks it seen. Every entry is compared, in
    /// constant time, so the time taken says nothing about the key.</summary>
    public string? Find(string? key, long nowMs)
    {
        if (string.IsNullOrEmpty(key) || key.Length > 128) return null;
        var hash = Encoding.ASCII.GetBytes(Hash(key));
        lock (_lock)
        {
            Entry? found = null;
            foreach (var e in _entries)
                if (CryptographicOperations.FixedTimeEquals(hash, Encoding.ASCII.GetBytes(e.KeyHash))) found = e;
            if (found is null) return null;
            found.LastSeen = Math.Max(found.LastSeen, nowMs);
            if (!_savedSeen.TryGetValue(found.Id, out var saved) || nowMs - saved >= SaveSeenEveryMs)
            {
                _savedSeen[found.Id] = nowMs;
                Save();
            }
            return found.Id;
        }
    }

    /// <summary>Unpairs a browser: its cookie stops working at once, open live streams included.</summary>
    public bool Revoke(string id)
    {
        bool removed;
        lock (_lock)
        {
            removed = _entries.RemoveAll(e => e.Id == id) > 0;
            _savedSeen.Remove(id);
            if (removed) Save();
        }
        // after the lock is released: every open stream re-checks its own access (StillAuthorized) and the revoked
        // browser's one ends now, not at its next round; authorized and local streams are left alone
        if (removed) StateSignal.Poke();
        return removed;
    }

    /// <summary>The paired browsers for Settings: id, name, created and last seen (never the hash).</summary>
    public IReadOnlyList<object> List()
    {
        lock (_lock)
            return _entries.OrderByDescending(e => e.LastSeen)
                .Select(e => (object)new { id = e.Id, name = e.Name, created = e.Created, lastSeen = e.LastSeen }).ToList();
    }

    public int Count { get { lock (_lock) return _entries.Count; } }

    private void Save()
    {
        if (_path is not { } path || _saveBlocked) return;
        try
        {
            var tmp = path + ".tmp";
            AppPaths.WriteAllTextPrivate(tmp, JsonSerializer.Serialize(_entries, Json));
            File.Move(tmp, path, overwrite: true);
            _saveFailureLogged = false;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (_saveFailureLogged) return;
            _saveFailureLogged = true;
            _log?.LogWarning("browser panel: could not save {File} ({Error}); the paired browsers are kept for this run only", path, e.GetType().Name);
        }
    }
}
