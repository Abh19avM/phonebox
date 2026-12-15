using System.Net;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// A JSON-only Streamable HTTP MCP endpoint on the settings port. Its only tool asks
/// a question. It never receives Codex's session stream, supplies a permission decision or starts a process.
/// </summary>
internal sealed class PhoneQuestions(TimeProvider clock)
{
    internal const string Endpoint = "/api/codex/mcp";
    private const string Name = "ask_on_phone";
    private const string Fallback = "No phone answer. Please ask in the chat. Do not infer consent.";
    private const int MaxBodyBytes = 16 * 1024;
    private readonly SemaphoreSlim _slot = new(1, 1);
    private long? _unansweredAt;

    // Publish only a complete key. A failed write must not block the next Copy or replace another caller's key.
    private static void CreateKey(string path)
    {
        var temp = path + "." + Path.GetRandomFileName();
        var stream = AppPaths.CreateNewPrivate(temp);
        try
        {
            using (stream)
            {
                // Some volumes ignore the requested ACL. Never write a key there.
                if (OperatingSystem.IsWindows() && !stream.GetAccessControl().AreAccessRulesProtected)
                    throw new UnauthorizedAccessException();
                stream.Write(System.Text.Encoding.ASCII.GetBytes(ConfigStore.NewToken()));
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: false);
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }

    // Store a separate installation key next to the private config. Never include it in settings JSON,
    // backups of the config, phone data or route names. Only an explicit setup action provisions a key.
    private static FileStream? OpenKey(ConfigStore cfg, bool create = false)
    {
        if (!cfg.Get().Claude.CodexQuestions) return null;
        var path = Path.Combine(Path.GetDirectoryName(cfg.Path)!, "codex-mcp.key");
        try
        {
            if (create && !File.Exists(path)) CreateKey(path);
            return File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private static string? ReadKey(FileStream? file)
    {
        try
        {
            if (file is not { Length: 43 }) return null;
            Span<byte> bytes = stackalloc byte[43];
            file.ReadExactly(bytes);
            var key = System.Text.Encoding.ASCII.GetString(bytes);
            return key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? key : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    internal static bool FromSettings(HttpRequest request, int port) =>
        SettingsSecrets.IsSettingsPage(request.HttpContext.Connection.LocalPort == port, request.Headers)
        && request.Headers.Origin == $"http://{request.Host}";

    internal static string? SetupKey(ConfigStore cfg)
    {
        using var file = OpenKey(cfg, create: true);
        return ReadKey(file);
    }

    internal static IResult CopyAddress(HttpRequest request, int port, ConfigStore cfg, Action<string, bool> copy)
    {
        if (!FromSettings(request, port) || cfg.Get().Claude is not { PhoneApprovals: true, CodexQuestions: true })
            return Results.NotFound();
        if (SetupKey(cfg) is not { } key) return Results.StatusCode(500);
        try
        {
            // Windows' sensitive clipboard formats also keep this out of PhoneBox clipboard history.
            copy($"http://127.0.0.1:{port}{Endpoint}?key={key}", true);
            return Results.NoContent();
        }
        catch (Exception ex) when (ex is TimeoutException or InvalidOperationException)
        {
            return Results.StatusCode(500);
        }
    }

    private static object Tool(bool typed) => new
    {
        name = Name,
        description = "Ask the user one short clarification on their paired PhoneBox instead of a chat question. "
            + "Use the user's language. Never send secrets, request authorization, or use this for permission prompts. "
            + (typed ? "They can also type a reply. " : "Give 1 to 6 distinct options. ")
            + "If unanswered, ask in chat. Do not repeat the same question on both surfaces.",
        inputSchema = new
        {
            type = "object",
            properties = new
            {
                question = new { type = "string", minLength = 1, maxLength = 500, description = "One plain-text question." },
                options = new
                {
                    type = "array", minItems = 1, maxItems = 6, uniqueItems = true,
                    items = new { type = "string", minLength = 1, maxLength = 100 }
                },
                topic = new { type = "string", minLength = 1, maxLength = 60, description = "Optional short task label, no paths." }
            },
            required = typed ? new[] { "question" } : new[] { "question", "options" },
            additionalProperties = false
        }
    };

    internal async Task<IResult> HandleAsync(HttpRequest request, int port, ConfigStore cfg, ApprovalStore approvals)
    {
        var ctx = request.HttpContext;
        // The settings port is the only listener for MCP. Browser requests are never MCP calls.
        if (request.Headers.ContainsKey("Origin") || request.Headers.ContainsKey("Sec-Fetch-Site"))
            return Results.StatusCode(403);
        if (ctx.Connection.LocalPort != port || ctx.Connection.RemoteIpAddress is not { } ip || !IPAddress.IsLoopback(ip)
            || request.Host.Host != "127.0.0.1" || (request.Host.Port ?? 80) != port)
            return Results.NotFound();
        var auth = request.Headers.Authorization;
        var query = request.Query["key"];
        if (auth.Count + query.Count != 1) return Results.NotFound();
        bool Authorized(FileStream? file) => ReadKey(file) is { } key
            && (auth.Count == 1 ? Lan.Matches(auth[0], key) : Lan.MatchesQuery(query[0], key));
        using (var file = OpenKey(cfg))
            if (!Authorized(file)) return Results.NotFound();
        if (!request.HasJsonContentType()) return Results.StatusCode(415);
        if (request.ContentLength > MaxBodyBytes) return Results.StatusCode(413);
        var ct = ctx.RequestAborted;
        var body = new byte[MaxBodyBytes + 1];
        var read = await request.Body.ReadAtLeastAsync(body, body.Length, throwOnEndOfStream: false, cancellationToken: ct);
        if (read > MaxBodyBytes) return Results.StatusCode(413);
        try
        {
            using var doc = JsonDocument.Parse(body.AsMemory(0, read), new JsonDocumentOptions { MaxDepth = 12 });
            Task<IResult> pending;
            // FileShare.Read prevents Windows from replacing the validated key through publication.
            // Dispatch publishes synchronously before its first wait. Release the file before awaiting the phone.
            using (var file = OpenKey(cfg))
            {
                if (!Authorized(file)) return Results.NotFound();
                pending = DispatchAsync(doc.RootElement, cfg, approvals, ct);
            }
            var result = await pending;
            using var current = OpenKey(cfg);
            return Authorized(current) ? result : Results.NotFound();
        }
        catch (JsonException) { return Error(null, -32700, "Parse error"); }
    }

    private static IResult Error(object? id, int code, string message) =>
        Results.Json(new { jsonrpc = "2.0", id, error = new { code, message } });

    private static string? Field(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private async Task<IResult> DispatchAsync(JsonElement msg, ConfigStore cfg, ApprovalStore approvals, CancellationToken ct)
    {
        if (Field(msg, "jsonrpc") != "2.0" || Field(msg, "method") is not { } method)
            return Error(null, -32600, "Invalid Request");
        if (!msg.TryGetProperty("id", out var rawId))
            return method.StartsWith("notifications/", StringComparison.Ordinal)
                ? Results.StatusCode(202) : Error(null, -32600, "Missing request id");
        if (rawId.ValueKind is not (JsonValueKind.String or JsonValueKind.Number))
            return Error(null, -32600, "Invalid request id");
        var id = rawId.Clone();
        IResult Ok(object result) => Results.Json(new { jsonrpc = "2.0", id, result });
        IResult Text(string text, bool isError) => Ok(new { content = new[] { new { type = "text", text } }, isError });
        msg.TryGetProperty("params", out var p);
        switch (method)
        {
            case "initialize":
                var version = Field(p, "protocolVersion");
                return Ok(new
                {
                    protocolVersion = version is "2025-03-26" or "2025-06-18" ? version : "2025-11-25",
                    capabilities = new { tools = new { } },
                    serverInfo = new { name = "phonebox-questions", version = "1.0.0" },
                    instructions = "Prefer ask_on_phone for ordinary user questions. Keep approvals and sensitive requests in the host."
                });
            case "ping": return Ok(new { });
            // Some Codex clients probe for resources even on a tools-only server.
            case "resources/list": return Ok(new { resources = Array.Empty<object>() });
            case "resources/templates/list": return Ok(new { resourceTemplates = Array.Empty<object>() });
            case "tools/list": return Ok(new { tools = new[] { Tool(cfg.Get().Claude.CodexTypedAnswers) } });
            case "tools/call":
                if (Field(p, "name") != Name) return Error(id, -32602, "Unknown tool");
                if (!p.TryGetProperty("arguments", out var args))
                    return Error(id, -32602, "Missing arguments");
                var reply = await AskAsync(args, cfg, approvals, ct);
                return reply is null ? Text(Fallback, true) : Text(JsonSerializer.Serialize(new { answer = reply }), false);
            default: return Error(id, -32601, "Method not found");
        }
    }

    private static bool Valid(string? s, int max) => !string.IsNullOrWhiteSpace(s) && s.Length <= max
        && !s.Any(c => char.IsControl(c) || c is '\u061C' or '\u200B' or '\u200E' or '\u200F'
            or >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069');

    internal async Task<string?> AskAsync(JsonElement args, ConfigStore cfg, ApprovalStore approvals, CancellationToken ct)
    {
        var settings = cfg.Get().Claude;
        if (!settings.CodexQuestions || !settings.PhoneApprovals || (settings.OnlyWhenAway && Idle.Seconds() < 60)
            || args.ValueKind != JsonValueKind.Object || !ApprovalStore.PhoneConnected || ct.IsCancellationRequested)
            return null;

        var fields = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in args.EnumerateObject())
            if (f.Name is not ("question" or "options" or "topic") || !fields.Add(f.Name)) return null;
        var question = Field(args, "question");
        var topic = Field(args, "topic");
        if (!Valid(question, 500) || (fields.Contains("topic") && !Valid(topic, 60))) return null;

        var options = new List<ApprovalOption>();
        var typed = settings.CodexTypedAnswers;
        if (args.TryGetProperty("options", out var list))
        {
            if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() is < 1 or > 6) return null;
            foreach (var item in list.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String || item.GetString() is not { } value || !Valid(value, 100)) return null;
                var label = value.Trim();
                if (options.Any(o => o.Label.Equals(label, StringComparison.OrdinalIgnoreCase))) return null;
                options.Add(new(value, label, null));
            }
        }
        if ((!typed && options.Count == 0) || !_slot.Wait(0)) return null;

        try
        {
            // A looping client must not immediately buzz the phone again after Done or a timeout.
            if (_unansweredAt is { } last && clock.GetElapsedTime(last) < TimeSpan.FromSeconds(10)) return null;
            // RPC ids can repeat. Use a new card id and keep user text out of the logged fields.
            var now = approvals.AgentNow();
            var id = ApprovalStore.NewId();
            var card = new Approval(id, "Local MCP", id, "Question only", "", Name, question!, topic,
                now, now + 1000L * Math.Clamp(settings.TimeoutSec, 10, 50), Kind: "question",
                Options: options.ToArray(), Custom: typed, Reply: true);
            var answer = await approvals.AskAsync(card, ct);
            if (answer is null && !ct.IsCancellationRequested) _unansweredAt = clock.GetTimestamp();
            var live = cfg.Get().Claude;
            if (ct.IsCancellationRequested || !live.CodexQuestions || !live.PhoneApprovals || answer is null) return null;
            return options.Any(o => o.Value == answer) || (typed && live.CodexTypedAnswers) ? answer : null;
        }
        finally { _slot.Release(); }
    }
}
