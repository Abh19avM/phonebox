using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>Manage just the phonebox server in the local Codex CLI profile, on explicit Settings actions.</summary>
internal sealed class CodexMcpRegistration(Func<string?> findCli)
{
    internal const string Route = PhoneQuestions.Endpoint + "/registration";
    private const string TokenVariable = "PHONEBOX_MCP_KEY";
    private readonly SemaphoreSlim _gate = new(1, 1);

    internal async Task<IResult> HandleAsync(HttpRequest request, int port, ConfigStore cfg, bool checkOnly)
    {
        if (!PhoneQuestions.FromSettings(request, port)) return Results.NotFound();
        var ct = request.HttpContext.RequestAborted;
        await _gate.WaitAsync(ct);
        try
        {
            var path = findCli();
            if (path is null) return Results.Json(new { state = "missing" });
            Task<ToolProcess.Result> Run(string[] args)
            {
                var start = CodexQuota.StartInfo(path, args);
                // The CLI needs only the variable name to manage the registration.
                start.Environment.Remove(TokenVariable);
                return ToolProcess.RunAsync(start, CodexQuota.Timeout, ct, "");
            }
            var state = await ConfigureAsync(checkOnly ? "status" : request.Method, port, cfg, Run);
            return Results.Json(new { state });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception
            or TimeoutException or JsonException)
        {
            // CLI diagnostics and the existing entry may contain credentials. Never echo or log them.
            return Results.Json(new { state = "failed" });
        }
        finally { _gate.Release(); }
    }

    // Earlier Codex CLIs rewrite every MCP entry on add/remove, dropping comments and unknown options
    // from other servers (openai/codex#45432). The first stable single-entry writer is 0.174.0.
    private static bool SupportsSingleEntryEdits(string output)
    {
        const string prefix = "codex-cli ";
        if (!output.StartsWith(prefix, StringComparison.Ordinal)) return false;
        var parts = output[prefix.Length..].Trim().Split('-', 2);
        var first = new Version(0, 174, 0);
        // Version accepts a fourth component, which would put 0.174.0.0-alpha above 0.174.0.
        return parts is not [_, ""] && Version.TryParse(parts[0], out var version)
            && version.Build >= 0 && version.Revision < 0
            && (version > first || (version == first && parts.Length == 1));
    }

    internal static async Task<string> ConfigureAsync(string method, int port, ConfigStore cfg,
        Func<string[], Task<ToolProcess.Result>> run)
    {
        bool Enabled() => cfg.Get().Claude is { PhoneApprovals: true, CodexQuestions: true };
        if (method == "POST" && !Enabled()) return "disabled";
        var version = await run(["--version"]);
        if (version.ExitCode != 0 || !SupportsSingleEntryEdits(version.Output)) return "missing";
        var url = $"http://127.0.0.1:{port}{PhoneQuestions.Endpoint}";

        async Task<string> ReadAsync()
        {
            var result = await run(["mcp", "get", "phonebox", "--json"]);
            // Only the explicit not-found diagnostic permits an add. Other failures may hide an existing server.
            if (result.ExitCode != 0)
                return result.ExitCode == 1 && string.IsNullOrWhiteSpace(result.Output)
                    && result.Error.Trim() == "Error: No MCP server named 'phonebox' found."
                    ? "absent" : "failed";

            // A repeated field makes the target ambiguous. Never let the last value authorize removal.
            using var doc = JsonDocument.Parse(result.Output, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var entry = doc.RootElement;
            return Has(entry, "name", "phonebox") && entry.TryGetProperty("enabled", out var enabled)
                && enabled.ValueKind == JsonValueKind.True && entry.TryGetProperty("transport", out var transport)
                && Has(transport, "type", "streamable_http") && Has(transport, "url", url)
                && Has(transport, "bearer_token_env_var", TokenVariable)
                && DefaultsOnly(entry, "name", "enabled", "transport")
                && DefaultsOnly(transport, "type", "url", "bearer_token_env_var")
                ? "installed" : "conflict";
        }

        // Recheck on every click. The Settings page may have been open while the profile changed.
        var state = await ReadAsync();
        if (method == "POST" && state == "absent")
        {
            if (!Enabled()) return "disabled";
            if (PhoneQuestions.SetupKey(cfg) is null) return "failed";
            var add = await run(["mcp", "add", "phonebox", "--url", url, "--bearer-token-env-var", TokenVariable]);
            return add.ExitCode == 0 && await ReadAsync() == "installed" ? "installed" : "failed";
        }
        if (method == "DELETE" && state == "installed")
        {
            var remove = await run(["mcp", "remove", "phonebox"]);
            return remove.ExitCode == 0 && await ReadAsync() == "absent" ? "absent" : "failed";
        }
        return state;
    }

    // Preserve entries with non-default headers, tool lists, timeouts or other overrides reported by Codex.
    private static bool DefaultsOnly(JsonElement obj, params string[] required) =>
        obj.EnumerateObject().All(p => required.Contains(p.Name) || p.Value.ValueKind == JsonValueKind.Null
            || (p.Name == "http_headers_helper_env_vars" && p.Value.ValueKind == JsonValueKind.Array && p.Value.GetArrayLength() == 0));

    private static bool Has(JsonElement obj, string key, string value) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var item)
        && item.ValueKind == JsonValueKind.String && item.ValueEquals(value);
}
