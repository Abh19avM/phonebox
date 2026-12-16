# AI accounts and quotas: target architecture

Status: agreed direction for the quota series ([#1711](https://github.com/ersinkoc/phonebox/pull/1711),
[#1712](https://github.com/ersinkoc/phonebox/pull/1712), [#1716](https://github.com/ersinkoc/phonebox/pull/1716),
[#1717](https://github.com/ersinkoc/phonebox/pull/1717), [#1718](https://github.com/ersinkoc/phonebox/pull/1718),
[#1744](https://github.com/ersinkoc/phonebox/pull/1744)). Not built yet; the steps in section 7 build it. The fixes
already requested in those reviews stay requested; this only changes where the code lands.

Progress: step 1 (#1711), the `layout` option of step 5 (#1716) and the first part of step 2 (#1837 and the per-site follow-up: `KeyedQuotaReader` and `KeyedQuotaSpec` for Z.ai and Ollama) are merged; #1716 went in before #1717, which it does not depend on. Still to do: MiniMax on the keyed reader, the registry that replaces the lists, `ShowsQuota` / `QuotaMatch` (#1717), the Settings table, `IQuotaReader` adapters for Claude and Codex (#1744).

### 1. What is wrong today

- **One reader per provider, copied.** `QuotaMonitor.Zai.cs`, `.Ollama.cs`, `.MiniMax.cs`, `.Grok.cs`, `.Vibe.cs` and
  `.Cline.cs` are 1,220 lines. After renaming the provider, Ollama differs from Z.ai in 27 of 166 lines, and the pending
  OpenCode Go (162 lines) and Kimi (153 lines) readers in 33 and 34: the same fields, constants, result enum, tick,
  fetch and back-off. MiniMax (140 differing), Vibe (97), Grok (163) and Cline (168) share the skeleton but carry their
  own key, site or token logic. Claude (schedule files, cache, Keychain), Codex (a child process), Antigravity (947
  lines) and Command Code (a local file) are different machines.
- **A new provider touches twelve lists:** the whitelist (`Config.cs:1849`), the `Snapshot` core array and its
  exclusion list (`QuotaMonitor.cs:325,345`), the try/catch ladder in `RunUsageLoopAsync` (`:588-609`), a `Show*Quota`
  method (`Config.cs:293-352`), `KeepApiKey` and `Redact`, `SetStateForTest`, three `widgets.json` choice lists
  (`:53,54,56`), the `cb_*` boxes and key fields in `settings.html` (`:1494-1520`), `Q_STYLE`, locale, PRIVACY, GUIDE.
  #1712 changes 21 files for one provider.
- **Every account is a whole `QuotaMonitor`** (`_extraClaude`, #1711's `_extraAccounts`, #1744's `ExtraCodex`), each
  with its own lazily created `HttpClient` that nothing disposes when the account is removed.
- **Behaviour drifts:** parking the last reading while a provider is hidden exists for MiniMax and Cline only (the
  pending PRs copy it); the refusal window ignores the site (#1718, review item 3).

### 2. Data model: provider, account, id

- **Card id stays `<provider>[@<label>]`** (`claude`, `claude@work`, `zai@work`, `codex@work`). The panel, rules, rings
  and saved widgets already use it; it is never renamed.
- `AccountRef(Provider, Label?)` with `CardId`; a null label is the provider's own account (CLI sign-in or the saved
  key). `QuotaAccount(Ref, Id, Credential)`: `Id` is the stable random id that keeps a key through a rename (#1711),
  `Credential` is one of `CliSignIn`, `Folder(dir)` (Claude `CLAUDE_CONFIG_DIR`, Codex `CODEX_HOME`), `ApiKey(key)`
  (write-only) or later `External` (the ai-usagebar source of #371).
- **No migration of shipped keys.** `claude.extraCredentialDirs` (it also drives sessions, hooks and the pet),
  `zai.apiKey`, `ollama.apiKey` and `minimax.apiKey` stay where they are. `quotaAccounts` (#1711) is the one store for
  every account added from now on: `{ provider, label, id, apiKey? | dir? }`. #1744's `codexBar.extraCodexHomes` and the
  pending `opencodeGo` / `kimi` objects are unshipped and become rows of `quotaAccounts` or tiny `{ apiKey }` classes
  that the registry reads and redacts generically. `AiAccounts.All(config)` is the one view over all of these.

### 3. One reader interface and registry

New files in `agent/PhoneBox.Agent`:

- `QuotaReader.cs`: `interface IQuotaReader { AccountRef Ref; QuotaProvider? Current; Task TickAsync(long now, CancellationToken ct); }`
  and `QuotaProviderDef(Id, Name, Hosts, Wanted, Merge, Create)`. `Merge` is the per-provider CodexBar policy that
  `Snapshot` applies today (`GrokSelect`, `AntigravitySelect`, `CodexSnapshot`, `CodexBar.Select`); the default is
  `GrokSelect`. `QuotaRegistry.Providers` is the ordered list that replaces the core array, the exclusion list, the
  whitelist, the ladder and `SetStateForTest` parameters (tests seed `registry.Seed(ref, reading)`).
- `KeyedQuotaReader.cs`: the one copy of the scaffold: next-check time with the clock-set-back guard, consecutive
  failures and back-off (1 to 15 minutes), offline retries, 429/503 with `Retry-After`, the refusal window (30 minutes,
  identity = key fingerprint + site), unrecognized reply (15 minutes), `Keep(error)`, the parked reading while the
  provider is hidden (not yet shared: today only MiniMax and Cline), one shared `HttpClient`. As built, a provider is a `KeyedQuotaSpec`: `Id`, `Name`, `DefaultPlan`, `NoKeyMessage`,
  `Url()` (a function, so a site can follow a setting; the refusal window counts the address), `HealthyMs` (milliseconds), `Parse(body, nowMs)`, and only where a
  provider differs `Decorate(request)`, `IsRefused(status)` and `StatusMessage(status)`. The key source and the "is this provider shown" check stay outside the spec, in the
  provider's partial of `QuotaMonitor` (`ZaiKeySource`, `IsZaiEnabled`), until the registry takes them. `QuotaMonitor.Zai.cs` is the example (45 lines); the parsers
  (`ZaiQuota.Parse`, `OpenCodeQuota.Parse`) stay as they are.
- **Fits the keyed reader:** Z.ai, Ollama, MiniMax, OpenCode Go, Kimi. **Later, as key-source variants, only if the
  diff shrinks:** Vibe, Grok, Cline. **Adapters behind `IQuotaReader`, not rewritten:** Claude (`ClaudeReader`, replacing
  `_extraClaude`), Codex (`CodexReader` per `CODEX_HOME`, replacing `ExtraCodex`), Antigravity, Command Code.
- `QuotaMonitor` keeps `ExecuteAsync`, `Wake`, the overview and the CodexBar merge; the loop becomes
  `foreach reader in registry.Readers(config)` with one try/catch. The registry builds one reader per
  `AccountRef` and drops it when the account goes (nothing nested, one `HttpClient`).
- **Who is asked:** `AgentConfig.ShowsQuota(AccountRef)` is the one predicate (#1717's seed: the exact account id first,
  then the provider; a ring with no provider is `claude`). It replaces the nine `Show*Quota` methods and is used both by
  the readers and by the `quota-stale` rule, so "not polled on purpose" and "not stale" can never disagree.
- Guard test: registry ids equal the three `widgets.json` choice lists and the Settings list.

### 4. One Settings home

The existing card (`data-area="ai"`, slug `quotas`, `settings.html:1490`) becomes **AI accounts & quotas**. Keep the
heading key `s.quotas.title` so `#s/ai/quotas` links survive; change only the text, and add `data-keywords="api key token
account profile claude codex zai ollama minimax kimi opencode"` (card bodies are not searched today, SETTINGS-REDESIGN
section 1). Inside it:

1. **Tracked services** (today's checkboxes, generated from the registry).
2. **Accounts**, one table: Provider | Label | Credential | Status. Each provider's own account is the first, fixed row
   (its key is the existing write-only field, or "CLI sign-in"). "Add an account" adds a row: key providers take a
   write-only key, Claude and Codex a folder. Status is the card's own `error` from `/api/quotas` (no key, refused,
   rate limited, stale). This replaces the three key inputs, #1711's "Other accounts" block, #1712's and #1718's key
   fields and #1744's profile list. Claude rows still read and write `claude.extraCredentialDirs`; the Claude Code card
   keeps a link to them. A save writes each row to its own store, so nothing is migrated.
3. **Display** (rotation, cards at a time, live Codex quota): unchanged.

### 5. The widget: a List layout on the existing widgets

No `subscriptions` widget. `quotas` and `codexbar` (`widgets.json:53,54`; `W.codexbar = W.quotas`) get
`layout: cards | list`, default `cards` (today's paging and rotation). `list` shows every card in one vertical scroll,
never rotates or pages, and ignores the rotation options. Keep #1716's `quotaCard()` extraction, the 200 px / 262 px
list heights, the Smart Stack scroller exclusion, the kept `scrollTop` and its tests. The id `subscriptions` never
ships, so there is nothing to migrate. Accounts need nothing else: `quotaWanted` already shows every `zai@...` card
for a widget set to `zai`.

### 6. Rules on the same model

Keep the three conditions of #1717 (`quota-below`, `quota-error`, `quota-stale`, minutes 1 to 10080, age counted whatever
the `error`). The four copies of the `names.Any(Contains(...))` loop (with `quota-above`) become `QuotaMatch.Cards(quotas,
names)`: an exact card id first, then the provider, then the display name. `quota-stale` asks `ShowsQuota`.

### 7. Order, owners, and what each author changes

1. **#1711** (contributor): merge as is; the requested fix is in. It gives the model, `quotaAccounts`, the write-only
   keys and the account tests that guard step 2.
2. **Shared quota abstraction** (maintainer, agent only, no behaviour change): section 3 for Z.ai, Ollama, MiniMax and
   #1711's `QuotaMonitor.Accounts.cs`; the existing tests and `QuotaAccountTests` pass unchanged. Net about -600 lines.
3. **Settings: AI accounts & quotas** (maintainer): section 4, `GET /api/quota-providers` for the registry, the
   retitled card and the one account table.
4. **#1712, then #1718** (contributor): each drops its tick file and config plumbing for a `KeyedQuotaSpec` registration,
   keeping the parser, tests, endpoint, PRIVACY and GUIDE. #1718 keeps its review items (`api.kimi.com`, site in the
   refusal identity, blank environment variables, `OptInBoolJsonConverter` on `China`, plan name from the embedded JSON).
5. **#1717, then #1716** (contributor): #1717 uses `ShowsQuota` and `QuotaMatch`; #1716 becomes the `list` layout.
6. **#1744** (contributor): Codex profiles as `quotaAccounts` rows `{ provider: "codex", dir }` with a `CodexReader`
   adapter (no nested monitor); the session marking and the path redaction stay. Then the maintainer moves
   `_extraClaude` to `ClaudeReader`.

Each provider after this is one spec, one parser, one registration, tests and docs.
