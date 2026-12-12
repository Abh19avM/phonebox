using System.Collections.Concurrent;
using System.Net.Security;
using System.Net.Sockets;
using System.Text.Json;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Security;

namespace PhoneBox.Agent;

/// <summary>One folder's unread count as the phone gets it.</summary>
public sealed record MailFolderCount(string Name, int Unread);

/// <summary>
/// An account as the phone gets it: its name, its state (off, checking, ok or error), the kind of a failure, the unread
/// counts of its folders and when it was counted. Never the server, the user name or the password.
/// </summary>
public sealed record MailAccountStatus(string Name, string State, string? ErrorKind, int Unread, IReadOnlyList<MailFolderCount> Folders, long? Checked);

/// <summary>Settings › Mail › Test: whether the account signs in, and each folder's unread count or why it failed.</summary>
public sealed record MailTestResult(bool Ok, string? ErrorKind, IReadOnlyList<MailFolderCount> Folders);

/// <summary>
/// Counts the unread messages of the IMAP accounts in the settings, each one only while a Mail widget on an enabled page
/// or an enabled "unread mail" rule uses it: every <see cref="MailConfig.EverySec"/> seconds (120 by default, never less
/// than 60), one count at a time per account however many phones look. A count signs in over TLS (validated, never
/// skipped), asks <c>STATUS folder (UNSEEN)</c> for each folder and signs out. STATUS does not open the folder, so nothing
/// is ever marked read, and no message, header or body is fetched. After the server refuses the password, the account is
/// not asked again until its settings change. Only the kind of a failure is kept: its text can name the server or the user.
/// </summary>
public sealed class MailMonitor(ConfigStore config, ILogger<MailMonitor> log) : BackgroundService
{
    public const string WidgetType = "mail";
    public const string RuleTrigger = "mail-unread";
    internal const string Off = "off", Checking = "checking", Ok = "ok", Error = "error";

    private sealed class Link
    {
        public required string Signature;
        public required CancellationTokenSource Stop;
        private readonly object _gate = new();
        private bool _ended;

        public void Cancel() { lock (_gate) if (!_ended) Stop.Cancel(); }
        public void End() { lock (_gate) { _ended = true; Stop.Dispose(); } }
        public volatile MailAccountStatus? Last;
        public Task? Work;
    }

    private readonly ConcurrentDictionary<string, Link> _links = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>
    /// Accounts whose password the server refused, with the settings it refused and the status shown since. Kept apart from
    /// the counts in use, so a widget's page turned off and on again does not try the same password again: only a change
    /// of the account does.
    /// </summary>
    private readonly ConcurrentDictionary<string, (string Signature, MailAccountStatus Status)> _refused = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>For tests: how often the settings are read again, and a count interval below the settings' minimum.</summary>
    internal TimeSpan ConfigCheck { get; init; } = TimeSpan.FromSeconds(1);
    internal TimeSpan? CheckEvery { get; init; }
    /// <summary>For tests only: the certificate check of an in-process fake server. Null: the system's own check.</summary>
    internal RemoteCertificateValidationCallback? CertificateCheck { get; init; }

    /// <summary>The widget's answer: every account in the settings, in their order.</summary>
    public IReadOnlyList<MailAccountStatus> Snapshot() => Snapshot(config.Get().Mail);

    /// <summary>The widget's answer for <paramref name="cfg"/>, the configuration the caller also reads its switch from.</summary>
    public IReadOnlyList<MailAccountStatus> Snapshot(MailConfig cfg) => cfg.Accounts.Select(a =>
    {
        var link = cfg.Enabled ? _links.GetValueOrDefault(a.Name!) : null;
        if (link is null) return new MailAccountStatus(a.Name!, Off, null, 0, [], null);
        if (link.Signature != Signature(a, cfg) || link.Last is not { } last) return new MailAccountStatus(a.Name!, Checking, null, 0, [], null);
        // the name as the settings have it now: a change of its letter case alone keeps the count
        return last with { Name = a.Name! };
    }).ToList();

    /// <summary>
    /// The unread messages of the accounts <paramref name="names"/> names (any letter case; empty = every account), for the
    /// "unread mail" rule: the number and the accounts that have some. An account not counted yet has none.
    /// </summary>
    public (int Unread, IReadOnlyList<string> Accounts) Unread(IReadOnlyCollection<string> names)
    {
        var with = Snapshot().Where(s => s.State == Ok && s.Unread > 0
            && (names.Count == 0 || names.Any(n => string.Equals(n, s.Name, StringComparison.OrdinalIgnoreCase)))).ToList();
        return (with.Sum(s => s.Unread), with.Select(s => s.Name).ToList());
    }

    /// <summary>
    /// The accounts in use: those a Mail widget on an enabled page (or in an enabled Smart Stack) lists, every one for a widget
    /// that lists none, and those an enabled "unread mail" rule names, every one for a rule that names none.
    /// </summary>
    internal static IEnumerable<MailAccount> InUse(AgentConfig c)
    {
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var all = false;
        foreach (var w in c.Widgets(enabledPagesOnly: true).Where(w => w.Type == WidgetType))
        {
            var names = Split(w.Str("accounts"), ',');
            if (names.Length == 0) all = true; else wanted.UnionWith(names);
        }
        foreach (var r in c.Rules.Where(r => r.Enabled).SelectMany(r => r.Leaves()).Where(l => l.When == RuleTrigger))
        {
            var names = Split(r.Match, '|');
            if (names.Length == 0) all = true; else wanted.UnionWith(names);
        }
        return all ? c.Mail.Accounts : c.Mail.Accounts.Where(a => wanted.Contains(a.Name!));
    }

    internal static string[] Split(string? text, char by) =>
        (text ?? "").Split(by, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // JSON keeps the field boundaries; the password is in it so a new one is tried at once (the signature never leaves memory)
    internal static string Signature(MailAccount a, MailConfig cfg) => JsonSerializer.Serialize(new[]
        { a.Host, a.Port.ToString(), a.StartTls.ToString(), a.Username, a.Password, string.Join('\n', MailConfig.FoldersOf(a)), cfg.EverySec.ToString() });

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var all = config.Get();
                var cfg = all.Mail;
                var wanted = cfg.Enabled ? InUse(all).ToDictionary(a => a.Name!, StringComparer.OrdinalIgnoreCase) : [];
                var finished = new List<Task>();
                foreach (var (name, link) in _links)
                    if (!wanted.TryGetValue(name, out var a) || Signature(a, cfg) != link.Signature)
                    {
                        link.Cancel();
                        _links.TryRemove(name, out _);
                        if (link.Work is { } work) finished.Add(work);
                    }
                // a settings edit replaces a count only once the old one has stopped: never two sessions for one account
                if (finished.Count > 0) await Task.WhenAll(finished);
                // a refusal is forgotten once its account changes or goes away
                foreach (var (name, refused) in _refused)
                    if (cfg.Accounts.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)) is not { } now
                        || Signature(now, cfg) != refused.Signature)
                        _refused.TryRemove(name, out _);
                foreach (var (name, a) in wanted)
                {
                    if (_links.ContainsKey(name)) continue;
                    var link = new Link { Signature = Signature(a, cfg), Stop = CancellationTokenSource.CreateLinkedTokenSource(ct) };
                    _links[name] = link;
                    if (_refused.TryGetValue(name, out var refusal) && refusal.Signature == link.Signature)
                    {
                        // the same password the server refused: shown as refused, never sent again
                        link.Last = refusal.Status;
                        link.End();
                        continue;
                    }
                    var token = link.Stop.Token;
                    var every = CheckEvery ?? TimeSpan.FromSeconds(cfg.EverySec);
                    link.Work = Task.Run(async () =>
                    {
                        try { await RunAsync(a, every, link, token); }
                        finally { link.End(); }
                    }, CancellationToken.None);
                }
                await Task.Delay(ConfigCheck, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        finally
        {
            foreach (var link in _links.Values) link.Cancel();
            _links.Clear();
        }
    }

    private async Task RunAsync(MailAccount a, TimeSpan every, Link link, CancellationToken ct)
    {
        var failures = 0;
        while (!ct.IsCancellationRequested)
        {
            MailAccountStatus status;
            try { status = await CountAsync(a, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            if (link.Last?.ErrorKind != status.ErrorKind || link.Last?.State != status.State)
                log.LogInformation("mail {Name}: {State} {Kind}", a.Name, status.State, status.ErrorKind ?? ""); // never the server or the user
            link.Last = status;
            // a refused password is not tried again until the settings change: a server may lock an account that keeps trying
            if (status.ErrorKind == "auth") { _refused[a.Name!] = (link.Signature, status); return; }
            failures = status.State == Error ? failures + 1 : 0;
            // after a failure: 60 s, then twice as long each time, up to the account's interval; never under the minimum
            var wait = failures == 0 ? every
                : TimeSpan.FromSeconds(Math.Min(every.TotalSeconds, MailConfig.MinEverySec * Math.Pow(2, Math.Min(failures - 1, 10))));
            try { await Task.Delay(wait, ct); } catch (OperationCanceledException) { return; }
        }
    }

    /// <summary>How long one count may take in all: past it, the account shows "timeout".</summary>
    internal static readonly TimeSpan CountLimit = TimeSpan.FromSeconds(30);

    /// <summary>One count of <paramref name="a"/>: sign in, STATUS (UNSEEN) for each folder, sign out.</summary>
    internal async Task<MailAccountStatus> CountAsync(MailAccount a, CancellationToken ct)
    {
        var (ok, kind, folders) = await CountFoldersAsync(a, CertificateCheck, ct);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return new(a.Name!, ok ? Ok : Error, kind, folders.Sum(f => f.Unread), folders, now);
    }

    private static async Task<(bool Ok, string? Kind, List<MailFolderCount> Folders)> CountFoldersAsync(MailAccount a,
        RemoteCertificateValidationCallback? check, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(CountLimit);
        using var client = new ImapClient { Timeout = 20_000, CheckCertificateRevocation = true };
        if (check is not null) client.ServerCertificateValidationCallback = check;
        var folders = new List<MailFolderCount>();
        try
        {
            if (string.IsNullOrEmpty(a.Password)) return (false, "auth", folders);
            // TLS from the start, or STARTTLS that must succeed: never a plain connection
            await client.ConnectAsync(a.Host!, a.Port, a.StartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.SslOnConnect, deadline.Token);
            // one sign-in attempt: given a user name and a password, MailKit tries each SASL mechanism the server offers and
            // then LOGIN, so one wrong password could count as three failures towards the server's lockout
            if (OneMechanism(client.AuthenticationMechanisms) is { } mechanism)
                await client.AuthenticateAsync(SaslMechanism.Create(mechanism, new System.Net.NetworkCredential(a.Username!, a.Password)), deadline.Token);
            else
            {
                client.AuthenticationMechanisms.Clear(); // the LOGIN command alone
                await client.AuthenticateAsync(a.Username!, a.Password, deadline.Token);
            }
            string? folderError = null;
            foreach (var name in MailConfig.FoldersOf(a))
            {
                try
                {
                    var folder = string.Equals(name, "INBOX", StringComparison.OrdinalIgnoreCase) ? client.Inbox : await client.GetFolderAsync(name, deadline.Token);
                    // STATUS, not SELECT or EXAMINE: the folder is never opened, so nothing in it can be marked read
                    await folder.StatusAsync(StatusItems.Unread, deadline.Token);
                    folders.Add(new(name, folder.Unread));
                }
                catch (FolderNotFoundException) { folderError ??= "folder"; }
                catch (ImapCommandException) { folderError ??= "folder"; }
            }
            try { await client.DisconnectAsync(true, deadline.Token); } catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested) { }
            // a sign-out that ran into the deadline swallows the cancellation: the count took too long all the same
            ct.ThrowIfCancellationRequested();
            if (deadline.IsCancellationRequested) return (false, "timeout", folders);
            return folderError is null ? (true, null, folders) : (folders.Count > 0, folderError, folders);
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return (false, deadline.IsCancellationRequested ? "timeout" : ErrorKind(e), folders);
        }
    }

    /// <summary>
    /// The one SASL mechanism a count signs in with: PLAIN, else SCRAM, else LOGIN when the server offers one of them, else
    /// any other password mechanism it offers that MailKit has (a server with LOGINDISABLED and only, say, CRAM-MD5). Null
    /// when it offers none: then the LOGIN command.
    /// </summary>
    internal static string? OneMechanism(IEnumerable<string> offered)
    {
        var list = offered.Select(m => m.ToUpperInvariant()).ToList();
        string[] preferred = ["PLAIN", "SCRAM-SHA-256", "SCRAM-SHA-1", "LOGIN"];
        return preferred.FirstOrDefault(list.Contains)
            ?? list.FirstOrDefault(m => m is not ("XOAUTH2" or "OAUTHBEARER" or "ANONYMOUS" or "EXTERNAL") && SaslMechanism.IsSupported(m));
    }

    /// <summary>The kind of a failure, for the phone and the settings page; never its text, which can name the server or the user.</summary>
    internal static string ErrorKind(Exception e) => e switch
    {
        MailKit.Security.AuthenticationException => "auth",
        SslHandshakeException => "tls",
        NotSupportedException => "tls", // STARTTLS asked for and not offered: the password is never sent in the clear
        _ when Find<System.Security.Authentication.AuthenticationException>(e) is not null => "tls",
        _ when Find<SocketException>(e) is { } s => s.SocketErrorCode switch
        {
            SocketError.HostNotFound or SocketError.TryAgain or SocketError.NoData => "dns",
            SocketError.ConnectionRefused => "refused",
            SocketError.TimedOut or SocketError.HostUnreachable or SocketError.NetworkUnreachable => "timeout",
            _ => "other",
        },
        ImapProtocolException or ImapCommandException => "server",
        OperationCanceledException or TimeoutException => "timeout",
        _ => "other",
    };

    private static T? Find<T>(Exception? e) where T : Exception
    {
        for (; e is not null; e = e.InnerException) if (e is T t) return t;
        return null;
    }

    /// <summary>Settings › Mail › Test: one count of the account typed on the page.</summary>
    internal static async Task<MailTestResult> TestAsync(MailAccount? account, CancellationToken ct, RemoteCertificateValidationCallback? check = null)
    {
        if (account is null) return new(false, "config", []);
        var (ok, kind, folders) = await CountFoldersAsync(account, check, ct);
        return new(ok && kind is null, kind, folders);
    }
}
