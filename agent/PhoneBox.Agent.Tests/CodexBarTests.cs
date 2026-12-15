using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

public sealed class CodexBarTests
{
    [Fact]
    public void ParsesWindowsOpenCodeGoQuotaWindows()
    {
        var provider = Assert.Single(CodexBar.Parse("""
            [{"provider":"opencodego","usage":{"login_method":"Go","updated_at":"2026-12-14T10:00:00Z",
            "primary":{"used_percent":0,"window_minutes":300,"resets_at":"2026-12-14T15:00:00Z"},
            "secondary":{"used_percent":20,"window_minutes":10080},"tertiary":{"used_percent":35,"window_minutes":43200}}}]
            """));
        Assert.Equal("opencodego", provider.Id);
        Assert.Equal("Go", provider.Plan);
        Assert.Null(provider.Error);
        Assert.Collection(provider.Limits,
            limit =>
            {
                Assert.Equal("5-hour session", limit.Label);
                Assert.Equal(0, limit.Percent);
                Assert.Equal(DateTimeOffset.Parse("2026-12-14T15:00:00Z").ToUnixTimeMilliseconds(), limit.ResetsAt);
            },
            limit =>
            {
                Assert.Equal("Weekly", limit.Label);
                Assert.Equal(20, limit.Percent);
            },
            limit =>
            {
                Assert.Equal("Monthly", limit.Label);
                Assert.Equal(35, limit.Percent);
            });
    }

    [Fact]
    public void ParsesPrimarySecondaryAndSupplementalWindowsWithoutPlanMetadata()
    {
        var p = Assert.Single(CodexBar.Parse("""
            [{"provider":"claude","usage":{"primary":{"usedPercent":0,"windowMinutes":300},
            "secondary":{"usedPercent":80,"windowMinutes":10080},
            "extraRateWindows":[{"title":"Model pool","window":{"usedPercent":25}}]}}]
            """));
        Assert.Equal(3, p.Limits.Count);
        Assert.Equal(0, p.Limits[0].Percent);
        Assert.Equal("Weekly", p.Limits[1].Label);
        Assert.Equal("Model pool", p.Limits[2].Label);
        Assert.Null(p.Error);
    }

    [Fact]
    public void SyntheticAndMalformedWindowsAreSkippedWithoutDroppingLaterProviders()
    {
        var p = CodexBar.Parse("""
            [{"provider":"claude","usage":{"primary":{"usedPercent":0,"isSyntheticPlaceholder":true},"secondary":{"usedPercent":"unknown"}}},
            {"provider":"antigravity","usage":{"secondary":{"usedPercent":0}}}]
            """);
        Assert.Empty(p[0].Limits);
        Assert.NotNull(p[0].Error);
        Assert.Equal("Secondary limit", Assert.Single(p[1].Limits).Label);
    }

    [Fact]
    public void UsesLocalFallbackOnProviderErrorAndKeepsItFresh()
    {
        var external = Assert.Single(CodexBar.Parse("""[{"provider":"codex","error":{"message":"Signed out"}}]"""));
        var first = new QuotaProvider("codex", "Codex", "Plan", [new("Weekly", 10, null, null, "normal")], null, 1, null);
        var next = first with { Limits = [new("Weekly", 40, null, null, "normal")], UpdatedAt = 2 };
        Assert.Equal(10, CodexBar.Select(first, external, 2)!.Limits[0].Percent);
        Assert.Equal(40, CodexBar.Select(next, external, 3)!.Limits[0].Percent);
        Assert.Equal("Signed out", CodexBar.Select(null, external, 3)!.Error);
        var healthy = next with { Source = "codexbar", UpdatedAt = 3 };
        Assert.Equal("codexbar", CodexBar.Select(first, healthy, 4)!.Source);
        Assert.Equal("local", CodexBar.Select(first, healthy, 600004)!.Source);
    }

    [Fact]
    public void MergeKeepsLastGoodLimitsWhenCodexBarReportsNoSession()
    {
        var good = Assert.Single(CodexBar.Parse("""
            [{"provider":"cursor","usage":{"loginMethod":"Pro","primary":{"usedPercent":42,"windowMinutes":10080},"updatedAt":"2026-01-01T00:00:00Z"}}]
            """));
        Assert.Null(good.Error);
        Assert.NotEmpty(good.Limits);
        var failed = Assert.Single(CodexBar.Parse("""[{"provider":"cursor","error":{"message":"No Cursor session found."}}]"""));
        var now = good.UpdatedAt ?? 1;
        var merged = Assert.Single(CodexBar.Merge([good], [failed], now));
        Assert.Null(merged.Error);
        Assert.Equal(42, merged.Limits[0].Percent);
        // Still shown for Cursor (no local reader) within the hold window — must stay error-free (not the stale fallback).
        var held = CodexBar.Select(null, merged, now + CodexBar.FreshExternalMs + 1);
        Assert.NotNull(held);
        Assert.Null(held.Error);
        Assert.Equal(42, held.Limits[0].Percent);

        // A prior reading that already had an error is not promoted to healthy.
        var tainted = good with { Error = "No Cursor session found." };
        var afterTainted = Assert.Single(CodexBar.Merge([tainted], [failed], now));
        Assert.NotNull(afterTainted.Error);
    }

    [Fact]
    public void HeldReadingDropsExpiredSessionLimitButKeepsWeekly()
    {
        const long now = 10_000_000L;
        var prior = new QuotaProvider("cursor", "Cursor", "Pro",
        [
            new("5-hour session", 80, now - 1, 300 * 60, "warning"),
            new("Weekly", 42, now + 7 * 24 * 3600_000L, 10080 * 60, "normal"),
        ], null, now - CodexBar.FreshExternalMs - 1, null, Source: "codexbar");
        var failed = Assert.Single(CodexBar.Parse("""[{"provider":"cursor","error":{"message":"No Cursor session found."}}]"""));

        var merged = Assert.Single(CodexBar.Merge([prior], [failed], now));
        var weekly = Assert.Single(merged.Limits);
        Assert.Equal("Weekly", weekly.Label);
        Assert.Equal(42, weekly.Percent);
        Assert.Null(merged.Error);

        var selected = CodexBar.Select(null, merged, now);
        Assert.NotNull(selected);
        Assert.Null(selected.Error);
        Assert.Equal(42, Assert.Single(selected.Limits).Percent);

        // When every window has already reset, there is nothing left to hold.
        var allExpired = prior with
        {
            Limits = [new("5-hour session", 80, now - 1, 300 * 60, "warning")],
        };
        Assert.Null(CodexBar.HeldReading(allExpired, now));
        Assert.NotNull(Assert.Single(CodexBar.Merge([allExpired], [failed], now)).Error);
    }

    [Fact]
    public void InvalidRootIsAnError() => Assert.Throws<System.Text.Json.JsonException>(() => CodexBar.Parse("{}"));

    [Fact]
    public void AFailedProviderDoesNotDiscardOtherProvidersFromANonzeroExit()
    {
        // CodexBar 0.84.0 merges provider outputs but returns failure if any provider fails.
        var providers = CodexBar.Parse("""
            [{"provider":"claude","error":{"message":"Not signed in"}},
             {"provider":"codex","usage":{"primary":{"usedPercent":32,"windowMinutes":300}}}]
            """, exitCode: 1);
        Assert.Equal(2, providers.Count);
        Assert.Equal("Not signed in", providers[0].Error);
        Assert.Null(providers[1].Error);
        Assert.Equal(32, Assert.Single(providers[1].Limits).Percent);
    }

    [Fact]
    public void FatalCliErrorsRemainFailures() => Assert.Throws<IOException>(() => CodexBar.Parse(
        """[{"provider":"cli","error":{"message":"Invalid arguments"}}]""", exitCode: 1));

    [Fact]
    public void TertiaryWindowsAreRetainedAlongsidePrimaryAndSecondary()
    {
        var provider = Assert.Single(CodexBar.Parse("""
            [{"provider":"claude","rateWindowLabels":{"tertiary":"Opus"},"usage":{
            "primary":{"usedPercent":10},"secondary":{"usedPercent":20},"tertiary":{"usedPercent":30}}}]
            """));
        Assert.Equal(3, provider.Limits.Count);
        Assert.Equal("Opus", provider.Limits[2].Label);
        Assert.Equal(30, provider.Limits[2].Percent);
    }

    /// <summary>
    /// Verifies that documented CLI pace metadata, reset descriptions, and expanded provider names are parsed.
    /// </summary>
    [Fact]
    public void ParsesResetDescriptionPaceAndAdditionalProviders()
    {
        var providers = CodexBar.Parse("""
            [{"provider":"cursor","pace":{"primary":{"stage":"ahead","deltaPercent":12.5,"expectedUsedPercent":30,"willLastToReset":true}},
              "usage":{"loginMethod":"Pro","primary":{
                "usedPercent":42.5,
                "windowMinutes":10080,
                "resetDescription":"Resets Sunday 12:00"
              },
              "extraRateWindows":[{"title":"Fuel pack: 750/1000","window":{"usedPercent":25,"resetDescription":"   "}}]}},
            {"provider":"alibabatokenplan","usage":{"primary":{"usedPercent":10}}},
            {"provider":"alibaba","usage":{"primary":{"usedPercent":20}}},
            {"provider":"custom_ai","displayName":"Ignored Name","usage":{"primary":{"usedPercent":75}}}]
            """);
        Assert.Equal(4, providers.Count);

        var cursor = providers[0];
        Assert.Equal("cursor", cursor.Id);
        Assert.Equal("Cursor", cursor.Name);
        Assert.Equal("Pro", cursor.Plan);
        Assert.Equal(2, cursor.Limits.Count);
        var limit = cursor.Limits[0];
        Assert.Equal("Weekly", limit.Label);
        Assert.Equal("Resets Sunday 12:00", limit.ResetDescription);
        Assert.Equal(12.5, limit.DeltaPercent);
        Assert.Equal(30, limit.ExpectedPercent);
        Assert.True(limit.PaceOnTrack);

        var fuelPack = cursor.Limits[1];
        Assert.Equal("Fuel pack: 750/1000", fuelPack.Label);
        Assert.Null(fuelPack.ResetDescription);
        Assert.Null(fuelPack.DeltaPercent);
        Assert.Null(fuelPack.PaceOnTrack);

        Assert.Equal("Alibaba Token Plan", providers[1].Name);
        Assert.Equal("Alibaba Coding Plan", providers[2].Name);
        Assert.Equal("Custom_ai", providers[3].Name);
    }

    /// <summary>
    /// Verifies that quota-above fires for cached limits carrying an error while ignoring omitted providers.
    /// </summary>
    [Fact]
    public void QuotaAboveRuleKeepsFiringForCachedLimitsWithErrorAndSkipsOmittedProviders()
    {
        var dir = Path.Combine(Path.GetTempPath(), "phonebox-codexbar-rule-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var cfgPath = Path.Combine(dir, "config.json");
            File.WriteAllText(cfgPath, """
                {"rules":[
                  {"id":"q-claude","name":"Claude High","when":"quota-above","match":"claude","value":80,"then":"push","key":"q_claude","pushValue":"hot","whileActive":true},
                  {"id":"q-cursor","name":"Cursor High","when":"quota-above","match":"cursor","value":80,"then":"push","key":"q_cursor","pushValue":"hot","whileActive":true}
                ]}
                """);
            var cfg = new ConfigStore(cfgPath);
            using var push = new PushStore(NullLogger<PushStore>.Instance, Path.Combine(dir, "data.json"));
            var quotas = new QuotaMonitor(NullLogger<QuotaMonitor>.Instance);
            quotas.SetStateForTest(
                claude: new QuotaProvider("claude", "Claude", "Max",
                    [new QuotaLimit("5-hour session", 92, null, 18000, "warning")],
                    null, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), "Could not fetch quota (HTTP 500)"),
                external: [new QuotaProvider("cursor", "Cursor", "Pro", [], null,
                    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), "CodexBar omitted this provider", Source: "codexbar")]);

            var engine = new RuleEngine(cfg, push,
                new SessionMonitor(NullLogger<SessionMonitor>.Instance),
                new MediaMonitor(NullLogger<MediaMonitor>.Instance),
                new SystemMonitor(NullLogger<SystemMonitor>.Instance),
                new PrivacyMonitor(NullLogger<PrivacyMonitor>.Instance),
                new CalendarMonitor(cfg, NullLogger<CalendarMonitor>.Instance),
                new ObsMonitor(cfg, NullLogger<ObsMonitor>.Instance),
                quotas,
                new GitHubMonitor(NullLogger<GitHubMonitor>.Instance),
                new BatteryMonitor(NullLogger<BatteryMonitor>.Instance),
                new PingMonitor(),
                new AudioControl(),
                NullLogger<RuleEngine>.Instance);

            engine.Evaluate();

            Assert.Contains("q-claude", engine.Active());
            Assert.DoesNotContain("q-cursor", engine.Active());
            Assert.True(push.Snapshot().ContainsKey("q_claude"));
            Assert.False(push.Snapshot().ContainsKey("q_cursor"));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    /// <summary>
    /// Verifies that cost overview slices 90-day daily records to the stated window, avoids cross-period totals fallback,
    /// narrows mixed windows, and keeps currencies segregated.
    /// </summary>
    [Fact]
    public void ParsesCostOverviewWithConsistentWindowAndCurrency()
    {
        var sliced90dAndEur = CodexBar.ParseCost("""
            [
              {
                "provider": "claude",
                "historyDays": 90,
                "currencyCode": "EUR",
                "updatedAt": "2026-04-20T12:00:00Z",
                "totals": { "totalCost": 135.0, "totalTokens": 5900000 },
                "daily": [
                  {
                    "date": "2026-02-01",
                    "totalCost": 100.0,
                    "totalTokens": 5000000,
                    "modelBreakdowns": [
                      { "modelName": "claude-old", "cost": 100.0, "totalTokens": 5000000 }
                    ]
                  },
                  {
                    "date": "2026-04-18",
                    "totalCost": 20.0,
                    "totalTokens": 600000,
                    "modelBreakdowns": [
                      { "modelName": "claude-sonnet-4-5", "cost": 15.0, "totalTokens": 500000 },
                      { "modelName": "claude-opus-4-6", "cost": 5.0, "totalTokens": 100000 }
                    ]
                  },
                  {
                    "date": "2026-04-19",
                    "totalCost": 15.0,
                    "totalTokens": 300000,
                    "modelBreakdowns": [
                      { "modelName": "claude-sonnet-4-5", "cost": 15.0, "totalTokens": 300000 }
                    ]
                  }
                ]
              },
              {
                "provider": "codex",
                "historyDays": 90,
                "totals": { "totalCost": 50.0, "totalTokens": 500000 }
              },
              {
                "provider": "alibabatokenplan",
                "historyDays": 30,
                "currencyCode": "eur",
                "last30DaysCostUSD": 10.0,
                "last30DaysTokens": 200000
              },
              {
                "provider": "cursor",
                "historyDays": 30,
                "currencyCode": "USD",
                "last30DaysCostUSD": 99.0,
                "last30DaysTokens": 400000,
                "updatedAt": "2026-04-20T12:00:00Z",
                "daily": [
                  {
                    "date": "2026-04-19",
                    "totalCost": 99.0,
                    "totalTokens": 400000,
                    "modelBreakdowns": [
                      { "modelName": "gpt-5", "cost": 99.0, "totalTokens": 400000 }
                    ]
                  }
                ]
              }
            ]
            """, referenceDate: new DateOnly(2026, 4, 20));

        Assert.NotNull(sliced90dAndEur);
        Assert.Equal(30, sliced90dAndEur.WindowDays);
        Assert.Equal("EUR", sliced90dAndEur.CurrencyCode);
        Assert.Equal(3, sliced90dAndEur.ProviderCount);
        Assert.DoesNotContain(sliced90dAndEur.Subscriptions, s => s.Id == "codex");
        Assert.Equal(45.0, sliced90dAndEur.TotalCost, 3);
        Assert.Equal(1_100_000, sliced90dAndEur.TotalTokens);
        Assert.Equal("Alibaba Token Plan", sliced90dAndEur.Subscriptions.First(s => s.Id == "alibabatokenplan").Name);
        Assert.DoesNotContain(sliced90dAndEur.TopModels, m => m.ModelName == "claude-old");
        Assert.DoesNotContain(sliced90dAndEur.TopModels, m => m.ModelName == "gpt-5");
        Assert.Equal(2, sliced90dAndEur.TopModels.Count);
        Assert.Equal("claude-sonnet-4-5", sliced90dAndEur.TopModels[0].ModelName);
        Assert.Equal(30.0, sliced90dAndEur.TopModels[0].Cost, 3);
        Assert.Equal("EUR", sliced90dAndEur.TopModels[0].CurrencyCode);

        var sevenDay = CodexBar.ParseCost("""
            [
              {
                "provider": "codex",
                "historyDays": 7,
                "last30DaysCostUSD": 12.5,
                "last30DaysTokens": 250000
              },
              {
                "provider": "claude",
                "historyDays": 30,
                "updatedAt": "2026-04-20T12:00:00Z",
                "last30DaysCostUSD": 80.0,
                "daily": [
                  { "date": "2026-04-01", "totalCost": 70.0, "totalTokens": 700000 },
                  { "date": "2026-04-18", "totalCost": 10.0, "totalTokens": 100000 }
                ]
              }
            ]
            """, referenceDate: new DateOnly(2026, 4, 20));

        Assert.NotNull(sevenDay);
        Assert.Equal(7, sevenDay.WindowDays);
        Assert.Equal("USD", sevenDay.CurrencyCode);
        Assert.Equal(22.5, sevenDay.TotalCost, 3);
        Assert.Equal(350_000, sevenDay.TotalTokens);
    }

    /// <summary>
    /// Verifies that cost polling is skipped unless an enabled page (or enabled Smart Stack child) sets showOverview.
    /// </summary>
    [Fact]
    public async Task OverviewSkipsPollingUnlessShowOverviewEnabledIncludingStackChildren()
    {
        var dir = Path.Combine(Path.GetTempPath(), "phonebox-cost-gate-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var cfgPath = Path.Combine(dir, "config.json");
            var stampBump = 0;
            void WriteCfg(string json)
            {
                File.WriteAllText(cfgPath, json);
                File.SetLastWriteTimeUtc(cfgPath, DateTime.UtcNow.AddSeconds(++stampBump));
            }

            WriteCfg("""{"pages":[{"id":"ai","enabled":true,"widgets":[{"id":"q1","type":"codexbar","options":{}}]}]}""");
            var cfg = new ConfigStore(cfgPath);
            var monitor = new QuotaMonitor(cfg, NullLogger<QuotaMonitor>.Instance);
            var calls = 0;

            Task<QuotaOverview?> FakeRead(string path, CancellationToken ct)
            {
                calls++;
                return Task.FromResult<QuotaOverview?>(new QuotaOverview(100, 1.5, "USD", 30, 1, 1000,
                    [new QuotaSubscriptionCost("claude", "Claude", 100, 1.5)], []));
            }

            Assert.False(cfg.Get().ShowQuotaOverview());
            Assert.False(await monitor.RefreshOverviewOnceAsync(() => "codexbar", FakeRead, 1000, CancellationToken.None));
            Assert.Equal(0, calls);

            WriteCfg("""
                {"pages":[
                  {"id":"home","enabled":true,"widgets":[]},
                  {"id":"ai","enabled":false,"widgets":[{"id":"q1","type":"codexbar","options":{"showOverview":true}}]}
                ]}
                """);
            Assert.False(cfg.Get().ShowQuotaOverview());
            Assert.False(await monitor.RefreshOverviewOnceAsync(() => "codexbar", FakeRead, 1000, CancellationToken.None));
            Assert.Equal(0, calls);

            WriteCfg("""
                {"pages":[{"id":"ai","enabled":true,"widgets":[
                  {"id":"s1","type":"stack","options":{"widgets":[{"id":"c1","type":"codexbar","enabled":true,"options":{"showOverview":true}}]}}
                ]}]}
                """);
            Assert.True(cfg.Get().ShowQuotaOverview());
            Assert.True(await monitor.RefreshOverviewOnceAsync(() => "codexbar", FakeRead, 1000, CancellationToken.None));
            Assert.Equal(1, calls);
            Assert.NotNull(monitor.Overview(2000));

            WriteCfg("""{"pages":[{"id":"ai","enabled":true,"widgets":[{"id":"q1","type":"codexbar","options":{"showOverview":true}}]}]}""");
            Assert.True(cfg.Get().ShowQuotaOverview());
            Assert.True(await monitor.RefreshOverviewOnceAsync(() => "codexbar", FakeRead, 3000, CancellationToken.None));
            Assert.Equal(2, calls);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    /// <summary>
    /// Verifies that a cached cost overview stays valid up to 1 hour on refresh errors and expires cleanly afterwards.
    /// </summary>
    [Fact]
    public async Task OverviewExpiresAfterOneHourWithoutSuccessfulRefresh()
    {
        var dir = Path.Combine(Path.GetTempPath(), "phonebox-cost-stale-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var cfgPath = Path.Combine(dir, "config.json");
            File.WriteAllText(cfgPath, """
                {"pages":[{"id":"ai","enabled":true,"widgets":[{"id":"q1","type":"codexbar","options":{"showOverview":true}}]}]}
                """);
            var cfg = new ConfigStore(cfgPath);
            var monitor = new QuotaMonitor(cfg, NullLogger<QuotaMonitor>.Instance);
            const long t0 = 1_000_000;

            Assert.True(await monitor.RefreshOverviewOnceAsync(
                () => "codexbar",
                (_, _) => Task.FromResult<QuotaOverview?>(new QuotaOverview(500, 5.0, "USD", 30, 1, t0,
                    [new QuotaSubscriptionCost("claude", "Claude", 500, 5.0)], [])),
                t0,
                CancellationToken.None));

            var at59Min = t0 + 59 * 60_000L;
            Assert.False(await monitor.RefreshOverviewOnceAsync(() => null, (_, _) => Task.FromResult<QuotaOverview?>(null), at59Min, CancellationToken.None));
            Assert.NotNull(monitor.Overview(at59Min));

            var at61Min = t0 + 61 * 60_000L;
            Assert.Null(monitor.Overview(at61Min));
            Assert.False(await monitor.RefreshOverviewOnceAsync(
                () => "codexbar",
                (_, _) => throw new IOException("timeout"),
                at61Min,
                CancellationToken.None));
            Assert.Null(monitor.Overview(t0));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void FindCliPrefersWindowsExeAndGuardsEmptyLocalAppData()
    {
        var localAppData = Path.Combine("users", "alice", "AppData", "Local");
        var installed = Path.Combine(localAppData, "Programs", "CodexBar", "codexbar-cli.exe");
        var pathCli = Path.Combine("tools", "codexbar-cli.exe");
        var trayApp = Path.Combine("tools", "codexbar.exe");

        // Windows prefers codexbar-cli.exe on PATH over the installed path and never falls back to codexbar.exe.
        Assert.Equal(pathCli, CodexBar.FindCli(
            isWindows: true,
            localAppData,
            name => name == "codexbar-cli.exe" ? pathCli : trayApp,
            p => p == installed));

        // Falls through to the installed .exe when PATH has no codexbar-cli.exe.
        Assert.Equal(installed, CodexBar.FindCli(
            isWindows: true,
            localAppData,
            name => name == "codexbar.exe" ? trayApp : null,
            p => p == installed));

        // Empty or null LocalApplicationData never checks a relative installed path and returns null (never codexbar.exe).
        var existsCalls = new List<string>();
        Assert.Null(CodexBar.FindCli(
            isWindows: true,
            "",
            name => name == "codexbar.exe" ? trayApp : null,
            p => { existsCalls.Add(p); return true; }));
        Assert.Empty(existsCalls);

        Assert.Null(CodexBar.FindCli(
            isWindows: true,
            null,
            name => name == "codexbar.exe" ? trayApp : null,
            p => { existsCalls.Add(p); return true; }));
        Assert.Empty(existsCalls);

        // Missing codexbar-cli.exe on PATH and missing installed exe returns null and never queries codexbar.exe.
        var windowsQueries = new List<string>();
        Assert.Null(CodexBar.FindCli(
            isWindows: true,
            localAppData,
            name => { windowsQueries.Add(name); return name == "codexbar.exe" ? trayApp : null; },
            _ => false));
        Assert.Equal(["codexbar-cli.exe"], windowsQueries);

        // Non-Windows looks up "codexbar" directly and does not check Windows paths.
        var queriedNames = new List<string>();
        Assert.Equal("/usr/local/bin/codexbar", CodexBar.FindCli(
            isWindows: false,
            localAppData,
            name => { queriedNames.Add(name); return "/usr/local/bin/codexbar"; },
            p => { existsCalls.Add(p); return true; }));
        Assert.Equal(["codexbar"], queriedNames);
        Assert.Empty(existsCalls);
    }

    [Fact]
    public void ToolProcessFindWithExeSuffixIgnoresExtensionlessFileOnWindows()
    {
        var dir1 = Path.Combine("bin1");
        var dir2 = Path.Combine("bin2");
        var extensionless = Path.Combine(dir1, "codexbar-cli");
        var exe = Path.Combine(dir2, "codexbar-cli.exe");
        var pathEnv = string.Join(Path.PathSeparator, dir1, dir2);

        var checkedPaths = new List<string>();
        var found = ToolProcess.Find(
            "codexbar-cli.exe",
            pathEnv,
            isWindows: true,
            p =>
            {
                checkedPaths.Add(p);
                return p == extensionless || p == exe;
            });

        Assert.Equal(Path.GetFullPath(exe), found);
        Assert.DoesNotContain(extensionless, checkedPaths);
        Assert.DoesNotContain(Path.Combine(dir1, "codexbar-cli.exe.exe"), checkedPaths);
    }

    [Fact]
    public void BuildCostArgumentsSelectsBothProvidersOnlyForWinCodexBarCli()
    {
        Assert.Equal(
            ["cost", "--provider", "both", "--days", "30", "--format", "json"],
            CodexBar.BuildCostArguments(Path.Combine("C:", "Programs", "CodexBar", "codexbar-cli.exe")));

        Assert.Equal(
            ["cost", "--days", "30", "--format", "json"],
            CodexBar.BuildCostArguments("/usr/local/bin/codexbar"));

        Assert.Equal(
            ["cost", "--days", "30", "--format", "json"],
            CodexBar.BuildCostArguments(Path.Combine("tools", "codexbar.exe")));
    }

    [Fact]
    public void ParsesCostOverviewFromSnakeCaseAndWinCodexBarOutput()
    {
        var snakeCaseDaily = CodexBar.ParseCost("""
            [
              {
                "provider": "claude",
                "history_days": 30,
                "currency_code": "EUR",
                "updated_at": "2026-12-14T12:00:00Z",
                "session_cost_usd": 1.25,
                "session_tokens": 5000,
                "totals": { "total_cost": 42.5, "total_tokens": 1200000 },
                "daily": [
                  {
                    "date": "2026-12-14",
                    "total_cost": 42.5,
                    "total_tokens": 1200000,
                    "model_breakdowns": [
                      { "model_name": "claude-opus-4-6", "cost": 30.0, "total_tokens": 800000 },
                      { "model_name": "claude-sonnet-4-5", "cost": 12.5, "total_tokens": 400000 }
                    ]
                  }
                ]
              }
            ]
            """, referenceDate: new DateOnly(2026, 12, 14));

        Assert.NotNull(snakeCaseDaily);
        Assert.Equal("EUR", snakeCaseDaily.CurrencyCode);
        Assert.Equal(42.5, snakeCaseDaily.TotalCost, 3);
        Assert.Equal(1_200_000, snakeCaseDaily.TotalTokens);
        var claudeSub = Assert.Single(snakeCaseDaily.Subscriptions);
        Assert.Equal(1.25, claudeSub.SessionCost, 3);
        Assert.Equal(5_000, claudeSub.SessionTokens);
        Assert.Collection(snakeCaseDaily.TopModels,
            m =>
            {
                Assert.Equal("claude-opus-4-6", m.ModelName);
                Assert.Equal(30.0, m.Cost, 3);
                Assert.Equal(800_000, m.Tokens);
            },
            m =>
            {
                Assert.Equal("claude-sonnet-4-5", m.ModelName);
                Assert.Equal(12.5, m.Cost, 3);
                Assert.Equal(400_000, m.Tokens);
            });

        var byModelOnly = CodexBar.ParseCost("""
            [
              {
                "provider": "codex",
                "days_scanned": 30,
                "cost": { "currency": "USD", "total_usd": 208.15 },
                "totals": { "totalCost": 208.15, "totalTokens": 962286693 },
                "by_model": {
                  "gpt-5-codex": 150.10,
                  "gpt-5-mini": 58.05
                }
              }
            ]
            """);

        Assert.NotNull(byModelOnly);
        Assert.Equal("USD", byModelOnly.CurrencyCode);
        Assert.Equal(208.15, byModelOnly.TotalCost, 2);
        Assert.Equal(962_286_693, byModelOnly.TotalTokens);
        Assert.Collection(byModelOnly.TopModels,
            m =>
            {
                Assert.Equal("gpt-5-codex", m.ModelName);
                Assert.Equal(150.10, m.Cost, 2);
            },
            m =>
            {
                Assert.Equal("gpt-5-mini", m.ModelName);
                Assert.Equal(58.05, m.Cost, 2);
            });

        var spendContractModels = CodexBar.ParseCost("""
            [
              {
                "provider": "claude",
                "days_scanned": 30,
                "cost": { "currency": "USD", "total_usd": 126.92 },
                "totals": { "totalCost": 126.92, "totalTokens": 304305594 },
                "by_model": {
                  "claude-opus-5-5": 119.91,
                  "claude-sonnet-5-5": 7.01
                },
                "spendContract": {
                  "models": [
                    { "model": "claude-opus-5-5", "costUsd": 119.91, "totalTokens": 280322705 },
                    { "model": "claude-sonnet-5-5", "costUsd": 7.01, "totalTokens": 23982889 }
                  ]
                }
              }
            ]
            """);

        Assert.NotNull(spendContractModels);
        Assert.Equal(126.92, spendContractModels.TotalCost, 2);
        Assert.Equal(304_305_594, spendContractModels.TotalTokens);
        Assert.Collection(spendContractModels.TopModels,
            m =>
            {
                Assert.Equal("claude-opus-5-5", m.ModelName);
                Assert.Equal(119.91, m.Cost, 2);
                Assert.Equal(280_322_705, m.Tokens);
            },
            m =>
            {
                Assert.Equal("claude-sonnet-5-5", m.ModelName);
                Assert.Equal(7.01, m.Cost, 2);
                Assert.Equal(23_982_889, m.Tokens);
            });
    }

    [Fact]
    public async Task ReadAsyncWinCodexBarQueriesOnlyEnabledNonClaudeProviders()
    {
        var calls = new List<IReadOnlyList<string>>();
        var cli = Path.Combine("C:", "Programs", "CodexBar", "codexbar-cli.exe");

        var providers = await CodexBar.ReadAsync(cli, (_, args, _, _) =>
        {
            lock (calls) calls.Add(args);
            if (args is ["config", "providers", "--json"])
            {
                return Task.FromResult(new ToolProcess.Result(0, """
                    [
                      {"provider":"claude","displayName":"Claude","enabled":true},
                      {"provider":"codex","displayName":"Codex","enabled":true},
                      {"provider":"opencodego","displayName":"OpenCode Go","enabled":true},
                      {"provider":"cursor","displayName":"Cursor","enabled":false},
                      {"provider":"both","displayName":"Both","enabled":true},
                      {"provider":"all","displayName":"All","enabled":true}
                    ]
                    """, ""));
            }
            if (args is ["usage", "-p", "codex", "--json"])
            {
                return Task.FromResult(new ToolProcess.Result(0, """
                    [{"provider":"codex","usage":{"primary":{"used_percent":12,"window_minutes":300}}}]
                    """, ""));
            }
            if (args is ["usage", "-p", "opencodego", "--json"])
            {
                return Task.FromResult(new ToolProcess.Result(0, """
                    [{"provider":"opencodego","usage":{"login_method":"Go","primary":{"used_percent":35,"window_minutes":300}}}]
                    """, ""));
            }
            throw new Xunit.Sdk.XunitException("Unexpected CLI invocation: " + string.Join(' ', args));
        }, CancellationToken.None);

        var usageCalls = calls.Where(a => a.Count > 0 && a[0] == "usage").ToList();
        Assert.Equal(2, usageCalls.Count);
        Assert.Contains(usageCalls, a => a.SequenceEqual(["usage", "-p", "codex", "--json"]));
        Assert.Contains(usageCalls, a => a.SequenceEqual(["usage", "-p", "opencodego", "--json"]));
        Assert.All(calls, args =>
        {
            Assert.DoesNotContain(args, a => string.Equals(a, "claude", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(args, a => string.Equals(a, "both", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(args, a => string.Equals(a, "all", StringComparison.OrdinalIgnoreCase));
        });

        Assert.Collection(providers,
            p => { Assert.Equal("codex", p.Id); Assert.Equal(12, Assert.Single(p.Limits).Percent); },
            p => { Assert.Equal("opencodego", p.Id); Assert.Equal(35, Assert.Single(p.Limits).Percent); });
    }

    [Fact]
    public async Task ReadAsyncWinCodexBarNeverCallsUsageWhenConfigProvidersFailsOrOnlyClaudeIsEnabled()
    {
        var cli = Path.Combine("C:", "Programs", "CodexBar", "codexbar-cli.exe");

        var failCalls = new List<IReadOnlyList<string>>();
        await Assert.ThrowsAsync<IOException>(() => CodexBar.ReadAsync(cli, (_, args, _, _) =>
        {
            failCalls.Add(args);
            return Task.FromResult(new ToolProcess.Result(1, "", "boom"));
        }, CancellationToken.None));
        Assert.Single(failCalls);
        Assert.Equal(["config", "providers", "--json"], failCalls[0]);

        var badJsonCalls = new List<IReadOnlyList<string>>();
        await Assert.ThrowsAnyAsync<System.Text.Json.JsonException>(() => CodexBar.ReadAsync(cli, (_, args, _, _) =>
        {
            badJsonCalls.Add(args);
            return Task.FromResult(new ToolProcess.Result(0, "not json", ""));
        }, CancellationToken.None));
        Assert.Single(badJsonCalls);
        Assert.Equal(["config", "providers", "--json"], badJsonCalls[0]);

        var claudeOnlyCalls = new List<IReadOnlyList<string>>();
        var empty = await CodexBar.ReadAsync(cli, (_, args, _, _) =>
        {
            claudeOnlyCalls.Add(args);
            return Task.FromResult(new ToolProcess.Result(0, """
                [{"provider":"Claude","enabled":true},{"provider":"codex","enabled":false}]
                """, ""));
        }, CancellationToken.None);
        Assert.Empty(empty);
        Assert.Single(claudeOnlyCalls);
        Assert.Equal(["config", "providers", "--json"], claudeOnlyCalls[0]);
    }

    [Fact]
    public async Task ReadAsyncWinCodexBarKeepsHealthyProvidersWhenOneProviderFails()
    {
        var cli = Path.Combine("C:", "Programs", "CodexBar", "codexbar-cli.exe");
        var providers = await CodexBar.ReadAsync(cli, (_, args, _, _) =>
        {
            if (args is ["config", "providers", "--json"])
            {
                return Task.FromResult(new ToolProcess.Result(0, """
                    [{"provider":"codex","enabled":true},{"provider":"opencodego","enabled":true}]
                    """, ""));
            }
            if (args is ["usage", "-p", "codex", "--json"])
                throw new TimeoutException("codexbar-cli.exe timed out");
            if (args is ["usage", "-p", "opencodego", "--json"])
            {
                return Task.FromResult(new ToolProcess.Result(0, """
                    [{"provider":"opencodego","usage":{"primary":{"used_percent":18,"window_minutes":300}}}]
                    """, ""));
            }
            throw new Xunit.Sdk.XunitException("Unexpected args");
        }, CancellationToken.None);

        Assert.Collection(providers,
            p =>
            {
                Assert.Equal("codex", p.Id);
                Assert.Empty(p.Limits);
                Assert.NotNull(p.Error);
            },
            p =>
            {
                Assert.Equal("opencodego", p.Id);
                Assert.Null(p.Error);
                Assert.Equal(18, Assert.Single(p.Limits).Percent);
            });
    }

    [Fact]
    public async Task ReadAsyncUpstreamCodexBarKeepsSingleUsageCall()
    {
        var calls = new List<(string Path, IReadOnlyList<string> Args)>();
        var providers = await CodexBar.ReadAsync("/usr/local/bin/codexbar", (path, args, _, _) =>
        {
            calls.Add((path, args));
            return Task.FromResult(new ToolProcess.Result(0, """
                [{"provider":"cursor","usage":{"primary":{"usedPercent":25,"windowMinutes":10080}}}]
                """, ""));
        }, CancellationToken.None);

        var call = Assert.Single(calls);
        Assert.Equal("/usr/local/bin/codexbar", call.Path);
        Assert.Equal(["usage", "--json"], call.Args);
        var provider = Assert.Single(providers);
        Assert.Equal("cursor", provider.Id);
        Assert.Equal(25, Assert.Single(provider.Limits).Percent);
    }

    [Fact]
    public async Task ReadAsyncWinCodexBarReturnsProviderErrorWhenJsonOmitsProvider()
    {
        var cli = Path.Combine("C:", "Programs", "CodexBar", "codexbar-cli.exe");
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var priorHealthy = new QuotaProvider(
            "opencodego",
            "OpenCode Go",
            "Go",
            [new QuotaLimit("5-hour session", 40, now + 3_600_000, 18_000, "normal")],
            null,
            now - 180_000,
            null,
            Source: "codexbar");

        var latest = await CodexBar.ReadAsync(cli, (_, args, _, _) =>
        {
            if (args is ["config", "providers", "--json"])
            {
                return Task.FromResult(new ToolProcess.Result(0, """[{"provider":"opencodego","enabled":true}]""", ""));
            }
            if (args is ["usage", "-p", "opencodego", "--json"])
            {
                return Task.FromResult(new ToolProcess.Result(1, """{"error":"session expired"}""", ""));
            }
            throw new Xunit.Sdk.XunitException("Unexpected args");
        }, CancellationToken.None);

        var errored = Assert.Single(latest);
        Assert.Equal("opencodego", errored.Id);
        Assert.Empty(errored.Limits);
        Assert.False(string.IsNullOrEmpty(errored.Error));

        var merged = Assert.Single(CodexBar.Merge([priorHealthy], latest, now));
        Assert.Null(merged.Error);
        Assert.Equal(40, Assert.Single(merged.Limits).Percent);

        var singleObject = await CodexBar.ReadAsync(cli, (_, args, _, _) =>
        {
            if (args is ["config", "providers", "--json"])
            {
                return Task.FromResult(new ToolProcess.Result(0, """[{"provider":"opencodego","enabled":true}]""", ""));
            }
            if (args is ["usage", "-p", "opencodego", "--json"])
            {
                return Task.FromResult(new ToolProcess.Result(0, """
                    {"provider":"opencodego","usage":{"primary":{"used_percent":22,"window_minutes":300}}}
                    """, ""));
            }
            throw new Xunit.Sdk.XunitException("Unexpected args");
        }, CancellationToken.None);

        var parsed = Assert.Single(singleObject);
        Assert.Equal("opencodego", parsed.Id);
        Assert.Null(parsed.Error);
        Assert.Equal(22, Assert.Single(parsed.Limits).Percent);
    }
}
