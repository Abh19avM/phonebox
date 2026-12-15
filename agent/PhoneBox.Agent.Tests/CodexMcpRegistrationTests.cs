using Microsoft.AspNetCore.Http;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public sealed class CodexMcpRegistrationTests : IDisposable
{
    private const string Url = "http://127.0.0.1:9876/api/codex/mcp";
    private const string Entry = $$"""
        {"name":"phonebox","enabled":true,"disabled_reason":null,
         "transport":{"type":"streamable_http","url":"{{Url}}","bearer_token_env_var":"PHONEBOX_MCP_KEY",
                      "http_headers":null,"http_headers_helper_env_vars":[]},
         "enabled_tools":null,"disabled_tools":null,"tool_timeout_sec":null}
        """;
    private static readonly ToolProcess.Result Absent = new(1, "", "Error: No MCP server named 'phonebox' found.\n");
    private static readonly ToolProcess.Result Installed = new(0, Entry, "");
    private static readonly ToolProcess.Result Supported = new(0, "codex-cli 0.174.0\n", "");
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("pb-codex-mcp-");
    private readonly ConfigStore _cfg;
    private string KeyFile => Path.Combine(_dir.FullName, "codex-mcp.key");

    public CodexMcpRegistrationTests()
    {
        _cfg = new ConfigStore(Path.Combine(_dir.FullName, "config.json"));
        _cfg.Get().Claude.PhoneApprovals = _cfg.Get().Claude.CodexQuestions = true;
    }

    public void Dispose() => _dir.Delete(recursive: true);

    [Theory]
    [InlineData("codex-cli 0.166.0", false)]
    [InlineData("codex-cli 0.173.0", false)]
    [InlineData("codex-cli 0.174.0-alpha.1", false)]
    [InlineData("codex-cli 0.174.0.0-alpha.1", false)]
    [InlineData("codex-cli 0.178.0-", false)]
    [InlineData("codex-cli 0.174.0\r\n", true)]
    [InlineData("codex-cli 0.178.0-alpha.5", true)]
    [InlineData("codex-cli unknown", false)]
    [InlineData("another-tool 1.2.3", false)]
    public async Task RequireACliThatEditsOnlyOneServer(string version, bool supported)
    {
        var calls = 0;
        foreach (var method in new[] { "POST", "DELETE" })
        {
            var state = await CodexMcpRegistration.ConfigureAsync(method, 9876, _cfg, args =>
            {
                if (args is ["--version"]) return Task.FromResult(new ToolProcess.Result(0, version, ""));
                calls++;
                Assert.Equal(["mcp", "get", "phonebox", "--json"], args);
                return Task.FromResult(method == "POST" ? Installed : Absent);
            });
            Assert.Equal(supported ? (method == "POST" ? "installed" : "absent") : "missing", state);
        }
        Assert.Equal(supported ? 2 : 0, calls);
        Assert.False(File.Exists(KeyFile));
    }

    [Fact]
    public async Task CheckAndChangesRequireLocalSettingsBeforeLookingForCodex()
    {
        var registration = new CodexMcpRegistration(() => throw new InvalidOperationException("Unexpected CLI lookup"));
        var ctx = new DefaultHttpContext();
        foreach (var path in new[] { CodexMcpRegistration.Route, CodexMcpRegistration.Route + "/status" })
        {
            Assert.False(Lan.AllowedOverLan(path));
            Assert.False(UsbLink.Allowed("POST", path));
            Assert.False(UsbLink.Allowed("DELETE", path));
        }
        var req = ctx.Request;
        req.Host = new HostString("127.0.0.1", 9876);
        req.Headers["Sec-Fetch-Mode"] = "cors";
        req.Headers["Sec-Fetch-Site"] = "same-origin";
        req.Headers["Sec-Fetch-Dest"] = "empty";
        foreach (var (port, origin) in new[] { (9876, ""), (9876, "http://other.test"), (9999, "http://127.0.0.1:9876") })
        {
            ctx.Connection.LocalPort = port;
            req.Headers.Origin = origin;
            foreach (var method in new[] { "status", "POST", "DELETE" })
            {
                req.Method = method == "status" ? "POST" : method;
                var response = await registration.HandleAsync(req, 9876, _cfg, method == "status");
                Assert.Equal(404, Assert.IsAssignableFrom<IStatusCodeHttpResult>(response).StatusCode);
            }
        }
        Assert.False(File.Exists(KeyFile));
    }

    [Fact]
    public async Task InstallUsesBearerVariableAndRemoveStillWorksWithQuestionsOffAndKeyGone()
    {
        var installed = false;
        var writes = 0;
        Task<ToolProcess.Result> Run(string[] args)
        {
            var start = CodexQuota.StartInfo("codex.exe", args);
            Assert.Equal(args, start.ArgumentList);
            if (args is ["--version"]) return Task.FromResult(Supported);
            if (args is ["mcp", "get", "phonebox", "--json"])
                return Task.FromResult(installed ? Installed : Absent);
            if (installed) Assert.Equal(["mcp", "remove", "phonebox"], args);
            else Assert.Equal(["mcp", "add", "phonebox", "--url", Url, "--bearer-token-env-var", "PHONEBOX_MCP_KEY"], args);
            installed = !installed;
            writes++;
            return Task.FromResult(new ToolProcess.Result(0, "", ""));
        }

        Task<string> Act(string method) => CodexMcpRegistration.ConfigureAsync(method, 9876, _cfg, Run);
        Assert.Equal("absent", await Act("status"));
        Assert.False(File.Exists(KeyFile));
        Assert.Equal("installed", await Act("POST"));
        var key = File.ReadAllText(KeyFile);
        Assert.Equal(43, key.Length);
        Assert.Equal("installed", await Act("POST"));
        Assert.Equal(key, File.ReadAllText(KeyFile));
        _cfg.Get().Claude.PhoneApprovals = _cfg.Get().Claude.CodexQuestions = false;
        File.Delete(KeyFile);
        Assert.Equal("installed", await Act("status"));
        Assert.Equal("absent", await Act("DELETE"));
        Assert.Equal("absent", await Act("DELETE"));
        Assert.Equal(2, writes);
        Assert.False(File.Exists(KeyFile));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task InstallRequiresBothSavedSwitches(bool prompts, bool questions)
    {
        _cfg.Get().Claude.PhoneApprovals = prompts;
        _cfg.Get().Claude.CodexQuestions = questions;
        Assert.Equal("disabled", await CodexMcpRegistration.ConfigureAsync("POST", 9876, _cfg, _ => throw new InvalidOperationException()));
        Assert.False(File.Exists(KeyFile));
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task NeverChangeMismatchedEntriesOrAssumeReadErrorsMeanAbsent(string method)
    {
        foreach (var existing in new[] { Entry.Replace("9876", "8765"), Entry.Replace("true", "false"),
            Entry.Replace(Url, Url + "?key=private"), Entry.Replace("phonebox", "another"),
            Entry.Replace("PHONEBOX_MCP_KEY", "OTHER_KEY"), Entry.Replace("streamable_http", "stdio"),
            Entry.Replace("\"http_headers\":null", "\"http_headers\":{\"X\":\"custom\"}"),
            Entry.Replace("\"enabled_tools\":null", "\"enabled_tools\":[\"ask_on_phone\"]"),
            Entry.Replace("\"tool_timeout_sec\":null", "\"tool_timeout_sec\":120"), "null", "" })
        {
            var result = await CodexMcpRegistration.ConfigureAsync(method, 9876, _cfg, args =>
            {
                if (args is ["--version"]) return Task.FromResult(Supported);
                Assert.Equal(["mcp", "get", "phonebox", "--json"], args);
                return Task.FromResult(new ToolProcess.Result(existing == "" ? 1 : 0, existing, "private diagnostic"));
            });
            Assert.Equal(existing == "" ? "failed" : "conflict", result);
        }
        Assert.False(File.Exists(KeyFile));
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task InvalidJsonStopsBeforeAnyWrite(string method)
    {
        foreach (var output in new[] { "{", Entry.Replace("\"enabled\":true", "\"enabled\":false,\"enabled\":true"),
            Entry.Replace("\"url\":", "\"url\":\"https://other.test/\",\"url\":") })
        {
            // HandleAsync turns a JSON error into a generic failure without echoing the CLI output.
            await Assert.ThrowsAnyAsync<System.Text.Json.JsonException>(() =>
                CodexMcpRegistration.ConfigureAsync(method, 9876, _cfg, args =>
                {
                    if (args is ["--version"]) return Task.FromResult(Supported);
                    Assert.Equal(["mcp", "get", "phonebox", "--json"], args);
                    return Task.FromResult(Installed with { Output = output });
                }));
        }
        Assert.False(File.Exists(KeyFile));
    }

    [Fact]
    public async Task InstallDoesNotOverwriteAnInvalidKeyOrRegisterAnUnusableServer()
    {
        File.WriteAllText(KeyFile, "incomplete");
        var state = await CodexMcpRegistration.ConfigureAsync("POST", 9876, _cfg, args =>
        {
            if (args is ["--version"]) return Task.FromResult(Supported);
            Assert.Equal(["mcp", "get", "phonebox", "--json"], args);
            return Task.FromResult(Absent);
        });
        Assert.Equal("failed", state);
        Assert.Equal("incomplete", File.ReadAllText(KeyFile));
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task LookupMustBeUnambiguousBeforeChangingTheProfile(string method)
    {
        foreach (var result in new[] { Absent with { ExitCode = 2 }, Absent with { Output = "unexpected" },
            Absent with { Error = "invalid config\n" + Absent.Error } })
        {
            var state = await CodexMcpRegistration.ConfigureAsync(method, 9876, _cfg, args =>
            {
                if (args is ["--version"]) return Task.FromResult(Supported);
                Assert.Equal(["mcp", "get", "phonebox", "--json"], args);
                return Task.FromResult(result);
            });
            Assert.Equal("failed", state);
        }
        Assert.False(File.Exists(KeyFile));
    }

    [Fact]
    public async Task DisablingQuestionsDuringPreflightPreventsKeyCreationAndAdd()
    {
        var state = await CodexMcpRegistration.ConfigureAsync("POST", 9876, _cfg, args =>
        {
            if (args is ["--version"]) return Task.FromResult(Supported);
            Assert.Equal(["mcp", "get", "phonebox", "--json"], args);
            _cfg.Get().Claude.CodexQuestions = false;
            return Task.FromResult(Absent);
        });
        Assert.Equal("disabled", state);
        Assert.False(File.Exists(KeyFile));
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task ZeroExitAloneDoesNotProveTheProfileChanged(string method)
    {
        var reads = 0;
        var state = await CodexMcpRegistration.ConfigureAsync(method, 9876, _cfg, args =>
        {
            if (args is ["--version"]) return Task.FromResult(Supported);
            if (args[1] != "get") return Task.FromResult(new ToolProcess.Result(0, "ok", ""));
            reads++;
            return Task.FromResult(method == "POST" ? Absent : Installed);
        });
        Assert.Equal(2, reads);
        Assert.Equal("failed", state);
    }
}
