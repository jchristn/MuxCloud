# Mux requirements compliance audit (input to the v3.0.0 plan)

Repository: `~/Code/Mux`, branch `main`, HEAD `37d0c6a` (Mux 2.1.0). Read-only audit; nothing in the repository was
changed. Requirements: every document in `~/Code/Agents/requirements`. Paths are relative to `~/Code/Mux` unless noted.
Line numbers are as of this commit.

Companion files, not repeated here:

- Requirements digest with section references: `docs/v3/requirements-digest.md`
  (cited as "digest").
- Mux code-path analysis, god files with split proposals, and CODE_STYLE counts:
  `docs/v3/mux-endpoint-analysis.md` (cited as "analysis", with section numbers).

Abbreviations follow the digest: CS, RR, BA, BTA, FA, DSU, I18N, TEL, AUTH, INS, SUT, BEN, VER, WD, EX.

Effort scale (one engineer working with agents): **S** under a day, **M** one to three days, **L** one to two weeks,
**XL** more than two weeks. "Breaking" names the client contract a remediation breaks: REST, WS (the `/v1.0/ws`
events and the SSE stream), CLI flags, `settings.json`, `endpoints.json`, or "No". "Default" marks a changed default
value that is not a schema break.

---

## 0. Headline findings

1. **The local API key is readable by any website (S1 security).** `GET /`, `/dashboard`, and `/dashboard/*` are
   anonymous and inject the API key into the HTML (`src/Mux.Server/MuxServer.cs:372-383`,
   `src/Mux.Server/DashboardPage.cs:42`, `DashboardTemplate.cs:856`). CORS defaults to `Access-Control-Allow-Origin: *`
   (`src/Mux.Core/Models/RestServerSettings.cs:19`, applied in `MuxServer.cs:358-363` and Preflight `:313`). A page
   on any origin can `fetch('http://127.0.0.1:8710/dashboard')`, read the key, and then drive the API (chat with
   tools, endpoint base-URL rewrites that would ship stored provider keys elsewhere), unless the browser's
   private-network protection blocks it. There is also no `Host` header check, so DNS rebinding works against the
   anonymous page. This should be fixed before v3, as a 2.x patch if the owner approves a version for it.
2. **REST does not follow the BA hosting model.** All 94 routes use Watson's `app.Get/Put/Post/Delete(path, lambda,
   metadata)` surface returning objects, all sit in the PreAuthentication table, and each handler calls
   `ApiAuth.Authorize` itself (`src/Mux.Server/Routes/*.cs`, e.g. `EndpointRoutes.cs:46-48`). There is no
   `AuthenticateRequest` hook and no `RequestContext`; `ctx.Metadata` holds an `Activity` (`MuxServer.cs:268`).
3. **The wire contract is inconsistent and non-compliant.** REST is PascalCase (Watson default serializer, no naming
   policy), but `PricingTable` is camelCase, `{ ok = true }` is lowercase, the default 404 is a hand-written lowercase
   body, SSE payloads are PascalCase with nulls, and WebSocket frames are camelCase. Errors are
   `ApiError { Error, Message }` (`Models/ServerDtos.cs:264-280`) with ad hoc codes, not `ErrorResponse(code, message)`.
   Only 1 of 94 routes is paged (`GET /usage/events`, with `page` not `pageNumber`). Collections are
   `{ Items, Count }`.
4. **Identity is names and GUIDs, not PrettyId.** Sessions and runs are `Guid.NewGuid().ToString("N")`
   (`Sessions/SessionManager.cs:299`, `Agent/AgentLoop.cs:126`, `Routes/ChatRoutes.cs:456,515`); endpoints, MCP
   servers, prompts, subagents, hooks, and memories are keyed by name; processes are `p1, p2`. Seven collections are
   replaced wholesale by `PUT` (endpoints, MCP servers, prompts, subagents, hooks, keybindings, skills enable lists),
   which is also the data-loss vector in analysis section 0.
5. **No request history, no audit, no rate limiting, non-constant-time key comparison** (`Routes/ApiAuth.cs:29`,
   `Runs/WebSocketBridge.cs:345,352`), and the WebSocket accepts the key in the query string (`?apiKey=`,
   `WebSocketBridge.cs:351`).
6. **The web dashboard is a 3,387-line vanilla JavaScript string inside C#** (`src/Mux.Server/DashboardTemplate.cs`).
   It is better than its form suggests (grouped nav, shared table with column picker and above-table pagination,
   row menus with View JSON, custom confirm modal, light/dark, 11 locales, `lang`/`dir`, `th scope`, reduced motion),
   but it is not React/Vite/Router, has no login, no Request History, no API Explorer, client-side-only pagination,
   about 220 hard-coded English strings, and no frontend tests or visual QA.
7. **Telemetry is the strongest area.** Watson telemetry is on explicitly (`MuxServer.cs:165-168`), a `Mux` meter and
   activity source cover agent, LLM, tools, jobs, sessions, usage, and checkpoints with bounded labels
   (`TELEMETRY.md:143-221`), and six Grafana dashboards ship in `assets/grafana`. The gaps are the Mux Cloud tunnel
   and relay (no instruments at all) and auth outcomes.
8. **CI does not meet BTA.** Push-only to `main` and `feature/**` with no `pull_request` trigger
   (`.github/workflows/ci.yml:8-10`), no macOS job although Mux ships macOS installers, the Docker suite runs only on
   `main` behind `--suite DockerServices` (`ci.yml:121`), the Python SDK tests never run, the VS Code workflow is
   path-filtered, and README has no `AOT support` heading.
9. **i18n is fragmented across four runtimes.** Dashboard and desktop share a generated catalog (11 locales, no `ja`,
   no pseudo-locales); VS Code has its own bundles (12 locales including `ja`, plus `qps-ploc` in `package.nls` only);
   the TUI and CLI are English only; server error text has no stable-code strategy.
10. **Benchmarking, simulated user testing, and MCP_API.md do not exist.** No `benchmarks/`, no `src/*.Benchmark`, no
    `user-testing/`, and `mux mcp serve` exposes 8 tools with no `MCP_API.md`.
11. **v3 REST changes break Mux Cloud clients that are already in the app stores.** The Mux Cloud mobile app
    (`~/Code/MuxCloud/src/MuxCloud.Mobile/src/relay/muxApi.ts`, `src/types/mux.ts`, which states "Mux serializes
    PascalCase") and the Mux Cloud dashboard (`MuxCloud.Dashboard/src/api/relay.ts`, the iframe in
    `pages/machines/MachineDetailPage.tsx:144`) call about 40 mux routes through the relay. Machines upgrade
    independently of phones, so a phone must talk to 2.x and 3.x machines at once. This drives the recommendation in
    section 16 to version the path (`/v2.0/api`) and keep a frozen `/v1.0` adapter for the life of 3.x.

---

## 1. Surfaces and the applicability model

| Surface | What it is | Requirement families that apply |
|---|---|---|
| Mux.Core | Library (NuGet): agent loop, LLM client, tools, MCP client and server, sessions, settings, cloud tunnel | CS, BA (code standards, settings, IDs, persistence where it has SQLite), TEL, BTA, VER, WD |
| Mux.Server | Library (NuGet): Watson REST on `127.0.0.1:8710`, `/v1.0/ws`, SSE chat, embedded dashboard | All of BA hosting/API, AUTH (single-user subset), TEL, RR #13, DSU/FA (dashboard), I18N |
| Web dashboard | `DashboardTemplate.cs` served at `/dashboard`, also iframed by Mux Cloud through the relay | FA, DSU, I18N, TEL card, SUT |
| Mux.Cli | `mux` CLI, `mux serve`, `mux mcp serve`, and the TUI (`App/MuxTuiApp.cs`) | CS, I18N (TUI partially, CLI by documented exception), RR #14 (MCP), SUT, INS |
| Mux.Desktop, Mux.Desktop.Core | Avalonia desktop app with embedded server | CS, I18N, DSU accessibility and confirm/theme rules (partially), SUT, INS |
| Mux.Agent | Tray agent hosting the hub and the cloud tunnel | CS, TEL, INS, SUT |
| Mux.VSCode | TypeScript extension with webviews (chat, usage panel) | I18N, INS (Marketplace), BTA CI rules, FA/DSU partially for webviews, CS em-dash/loopback rules |
| Mux.Search, Mux.Publisher, ObservabilityShared | Library, release tool, telemetry host | CS, TEL (ObservabilityShared), INS (Publisher) |
| Installers | Inno, pkg/dmg, deb/rpm/AppImage, package managers via `Mux.Publisher` | INS, VER |
| Tests | Test.Shared, Test.Automated, Test.Xunit, Test.Nunit, VS Code unit/integration, `sdk/python/tests` | BTA, RR #15 |
| Docs and Postman | `README.md`, `docs/*.md`, `WEBSOCKETS_API.md`, `TELEMETRY.md`, `assets/postman/*` | RR #3-5, #13-14, WD, CS em-dash rule |
| SDK | `sdk/python` (wraps the CLI's JSONL contract) | RR #7, #15 |

Requirements that are **not applicable** to Mux as a single-user local product, with the reason. The plan should
restate these in `docs/REST_API.md` as documented deviations (the current "Conformance" section,
`docs/REST_API.md:365-376`, is stale: it says "no dashboard" and claims "typed DTOs").

| Requirement | Why not applicable |
|---|---|
| Multi-tenancy: TenantId on rows, tenant-scoped queries, tenant RBAC, roles, permissions, credentials tables, effective-permissions endpoints, account hierarchy [BA > Architectural Principles #2, Multi-Tenancy in the Database; AUTH > Tenant through Role Permission Map, Effective Permissions Inspection] | One user on one machine. Mux Cloud is the multi-tenant layer and already implements accounts. |
| Four-provider database layer, `DatabaseDriverFactory`, provider folders, provider matrix tests [BA > Database Architecture, Provider Matrix Rules; BTA CI rule 7] | Mux persists JSON config files and two local SQLite stores (`usage.db`, proposed `requests.db`). A server database would add an install dependency with no user benefit. Keep SQLite with the BA migration and concurrency rules. |
| Session tokens, login envelope headers, access/secret key pairs, signed requests [AUTH > Session Token Authentication, Access Key And Secret Key Authentication] | The local API is single-principal. A single local key (plus the cloud relay principal) is the whole identity model. |
| DOCKERHUB_README.md, `.dockerignore`, server Dockerfile, server healthcheck and restart policy [RR #2, #4; BA > Docker and Operations #7] | Mux publishes no container image; `docker/` holds only the observability stack. Becomes applicable if v3 ships a `mux serve` image. |
| Mobile app sections [INS > Mobile apps, Apple App Store, Google Play] | Mux has no mobile app (Mux Cloud does). |
| FA Docker/nginx build for the dashboard [FA > Docker Configuration] | The dashboard is served by Mux.Server itself; the equivalent is embedding the Vite build as resources. |

---

## 2. CODE_STYLE.md

Counts come from analysis section 7.2 unless a new command is shown. "Production" means non-test C# projects.

| # | Requirement [CS] | Applies to | Status | Evidence | Remediation | Breaking | Effort |
|---|---|---|---|---|---|---|---|
| CS-1 | Namespace first, `using` inside the namespace | All C# | Partial | 1 production violation (`src/Mux.Cli/Properties/AssemblyInfo.cs:1`), 3 in tests (`TestMcpServer.cs:153-155`). `ImplicitUsings` is **enabled** for every project in `src/Directory.Build.props:5`, which adds global usings outside any namespace. | Fix the 4 files. Set `ImplicitUsings` to `disable` in `Directory.Build.props` and add explicit usings (mechanical, tool-assisted). | No | M |
| CS-2 | System and Microsoft usings first, then others, alphabetical | All C# | Compliant (sampled) | `Routes/EndpointRoutes.cs:3-11` | Add an analyzer or `dotnet format` rule to CI so it stays true. | No | S |
| CS-3 | XML docs on all public members | All C# | Likely compliant, not verified | `GenerateDocumentationFile` true (`Directory.Build.props:7`) and a comment forbids suppressing CS1591; no `TreatWarningsAsErrors` anywhere (`grep TreatWarningsAsErrors src/*/*.csproj`: none). Not built during this read-only audit. | Add `TreatWarningsAsErrors` in `Directory.Build.props` and fix what surfaces. | No | S to M |
| CS-4 | No XML docs on private members | All C# | Gap (small) | 45 private members carry `///` docs, e.g. `Mux.Cli/App/MuxTuiApp.cs:2512, 3648, 3680` (awk scan of production projects). `ApiAuth` is `internal` with docs (`Routes/ApiAuth.cs:6-17`), which is acceptable. | Remove the private docs. | No | S |
| CS-5 | Backing fields with null checks and `Math.Clamp` for validated public properties | All C# | Partial | Settings models comply (`RestServerSettings.cs:41-77`, `ObservabilitySettings.cs:99`). Server DTOs are bare auto-properties with no validation (`Models/SettingsDto.cs:21`, `Models/ConfigDtos.cs`). | Apply the rule to the new `Requests/` DTOs in the REST rewrite (validation on request DTOs, plain response DTOs). | No | M (inside W2) |
| CS-6 | `_PascalCase` private fields | All C# | Gap (small) | 5 in `src/Mux.Publisher/Orchestrator.cs:21-23` (`_publishService`, `_runner`, `_log`). | Rename. | No | S |
| CS-7 | No tuples | All C# | Gap | 53 production (25 generic args, 10 return types, 9 literal returns, 8 deconstructions, 1 `.Item1`), 48 in tests. Examples `Utility/EndpointModelLister.cs:93-100`, `Desktop.Core/Services/UsageChartShaping.cs`, `Desktop/Views/UsageDashboardWindow.cs:979, 1019, 1120`, `Sessions/SessionStoreWatcher.cs` field. | Replace with named types (`SeriesStackEntry`, `ClassifiedError`, ...). | No (public `Classify` signature in Mux.Core changes, a NuGet API break only) | M |
| CS-8 | `.ConfigureAwait(false)` where appropriate | Libraries | Partial | Library: 18 awaits in 7 files (`Routes/ChatRoutes.cs` 8, `ContextRoutes.cs:125, 163, 194`, `McpToolManager.cs` 2, `AgentLoop.cs` 2). App/UI: 158 (`MainWindow.cs` 91) which need the UI context. | Fix the 18 library awaits. Document the Avalonia and TUI UI-thread exemption in CONTRIBUTING (CS says "where appropriate"; BA #14 says every await in library and server code). | No | S |
| CS-9 | Every async method takes a `CancellationToken` unless the class owns one | All C# | Gap | 135 production methods in 30 files; real gaps include `Server/Cloud/CloudTunnelHost.cs:309` `PushStatusAsync`, `Core/Cloud/CloudTunnelClient.cs:122` `StopAsync`, `MuxServer.cs:365` `DefaultRouteAsync`. `MuxTuiApp.cs` (67) and `MainWindow.cs` (30) own a CTS but use fire-and-forget calls without it. | Add tokens; route handlers pass `ctx.Token` after W2. | NuGet API only | M |
| CS-10 | Check cancellation at appropriate points | All C# | Partial (not measured) | Long loops in `AgentLoop.RunCoreAsync` (`AgentLoop.cs:214-878`) check the token; other loops were not audited. | Review during the god-file splits (analysis 7.1). | No | inside W8 |
| CS-11 | Do not assume members of opaque classes | Process rule | N/A to code | | | | |
| CS-12 | No `var` | All C# | Gap (small) | 12 production in 6 files (`Routes/ChatRoutes.cs:841`, `Sessions/SessionStoreWatcher.cs:173, 175`, `Telemetry/UsageQueryService.cs` 4, `Skills/DefaultHygieneSkills.cs` 3), 103 in tests (`McpServerToolsSuite.cs` 20, `LlmBridgeSuite.cs` 17). The 470 JavaScript `var` in the dashboard go away with the rewrite. | Replace; add an `.editorconfig` rule (`csharp_style_var_* = false:error`). | No | S |
| CS-13 | Hand-written SQL is intentional | Mux.Core SQLite | Compliant | `Telemetry/SqliteUsageStore.cs:45-47` | Keep for `requests.db` and `audit` tables. | No | n/a |
| CS-14 | Keep README accurate | Docs | Partial | `docs/REST_API.md:365-376` "Conformance" says there is no dashboard and that DTOs are typed (`SettingsRoutes.cs:117-125` uses `JsonNode`); README claims desktop "full localization in 11 languages" while the baseline is 12. | Rewrite with the v3 docs (W10). | No | S |
| CS-15 | Compile free of errors and warnings | All | Not verified | Read-only audit did not build. No warnings-as-errors gate. | See CS-3. | No | S |
| CS-16 | Exactly one class or enum per file | All C# | Gap | 34 production files with several top-level types (`Server/Models/ConfigDtos.cs` 15, `ChatDtos.cs` 14, `ServerDtos.cs` 12, `RunDtos.cs` 4, `SettingsDto.cs` 3, `UsageDtos.cs` 3, `Routes/EndpointRoutes.cs` 3, `Cli/Commands/EndpointCommand.cs` 6, `PrintCommand.cs` 2); 18 with nested types (`Settings/SettingsLoader.cs` 7 nested wrappers, `Tools/McpToolManager.cs:815`, `Routes/SkillRoutes.cs:216, 275` private DTOs). | Split; the server DTOs are rewritten anyway in W2. | No | M |
| CS-17 | Async variant for methods returning `IEnumerable` | Mux.Core | Partial (not exhaustively measured) | `SettingsLoader.LoadEndpoints()` and the other config loaders are synchronous only (`SettingsLoader.cs:450`). | Add async variants on the new store classes from analysis 7.1 item 5 (`EndpointStore`, `PromptStore`, ...). | NuGet API only | M |
| CS-18 | Configurable public members instead of constants | All C# | Partial | Seed endpoint URL and fallback are constants (`SettingsLoader.cs:81, 1180`); `MuxServer._Header` constant is fine. | Expose the seed base URL as a setting default. | Default | S |
| CS-19 | Document defaults, min, max, and effects | All C# | Partial | Good in settings (`ObservabilitySettings.cs:91`), thin in DTOs. | Document in the new request DTOs and OpenAPI schemas. | No | inside W2 |
| CS-20 | Specific exception types, contextual messages | All C# | Partial | `throw new Exception(`: 0 production, 1 test. `catch (Exception)`: 383 production sites, many deliberate best-effort catches (telemetry, file watchers, `MuxServer.cs:297`). | Narrow catches where a specific type is known; keep documented best-effort catches with a comment. | No | M |
| CS-21 | Custom domain exceptions | Mux.Core | Compliant | `Settings/ConfigFileJsonException`, `Cloud/CloudEnrollmentException.cs` | Add `MuxApiException(code, status)` for routes. | No | inside W2 |
| CS-22 | `<exception>` tags on public methods | All C# | Partial (sampled) | Present on some (`EndpointRoutes` constructor documents `ArgumentNullException` implicitly only). | Add during the splits. | No | M |
| CS-23 | Exception filters where appropriate | All C# | Partial | Few `when` filters; SQLite busy handling uses retries. | Opportunistic. | No | S |
| CS-24 | IDisposable/IAsyncDisposable and full Dispose pattern | All C# | Partial | `MuxServer` is `sealed IDisposable` (`MuxServer.cs:24`); sealed classes do not need the protected virtual pattern. Not exhaustively audited. | Audit unsealed disposables during W8. | No | S |
| CS-25 | `using` statements or declarations | All C# | Compliant with CS (BA is stricter, see BA-35) | 114 using declarations, 104 using blocks in production (grep). | See BA-35. | No | n/a |
| CS-26 | Nullable reference types enabled | All C# | Compliant | `Directory.Build.props:6` | | | |
| CS-27 | Guard clauses, `ArgumentNullException.ThrowIfNull` | All C# | Compliant (sampled) | `EndpointRoutes.cs:35, 44` | | | |
| CS-28 | Document nullability and thread safety | All C# | Partial | Thread-safety remarks are rare outside `RunRegistry` and `SqliteUsageStore`. | Add on public stateful types (stores, registries, hosts). | No | M |
| CS-29 | `Interlocked`, `ReaderWriterLockSlim` where fitting | All C# | Compliant (sampled) | `CloudRoutePolicy` uses `volatile`; usage store uses `SemaphoreSlim`. | | | |
| CS-30 | LINQ preferences (`.Any()`, `FirstOrDefault`) | All C# | Compliant | `.Count() > 0` and `.Count() == 0`: 0 hits. | | | |
| CS-31 | Regions in files over 500 lines | All C# | Gap | 12 or more production files over 500 lines without regions: `Desktop.Core/I18n/DesktopStrings.cs` (10,826, generated), `Desktop/Shell/MainWindow.cs` (4,738), `Server/DashboardTemplate.cs` (3,387), `Desktop.Core/I18n/DashboardStrings.cs` (2,478), `Desktop/Views/UsageDashboardWindow.cs` (1,891), `Server/Routes/ChatRoutes.cs` (1,161), `Cli/Commands/SkillCommand.cs` (701), `EndpointCommand.cs` (630), `Desktop/Shell/MarkdownRenderer.cs` (621), `CommandRuntimeResolver.cs` (612), `CliArgumentParser.cs` (517), `Core/Agent/AgentEventSerializer.cs` (511). | Mostly resolved by the god-file splits (analysis 7.1); add regions to whatever stays over 500 lines; have `tools/i18n/gen.js` emit per-locale files. | No | inside W8 |
| CS-32 | No `Console.WriteLine` in library code | Libraries | Compliant | 0 in `Mux.Core`, `Mux.Server`, `Mux.Desktop.Core`, `Mux.Search`, `ObservabilityShared`. | | | |
| CS-33 | No em-dashes anywhere | Everything | Gap | `git grep -c` for U+2014: 2,108 lines in 258 tracked files (C# 539, Markdown 1,404, TypeScript 56, JavaScript 24, JSON 79 including 6 in `assets/postman/mux.postman_collection.json` and the VS Code `package.json` description, YAML 1). 103 of the last 300 commit messages contain one (history is not rewritable; forward-only rule). `DesktopStrings.cs` has 115 from the authored source `tools/i18n/desktop-i18n.js`. | Purge mechanically with per-sentence rewrites; fix sources before regenerating catalogs; add a CI grep that fails on U+2014 in tracked text files and a commit-msg hook. Translated catalogs change text only. | No | M |
| CS-34 (CLAUDE and RR #7) | Loopback is `127.0.0.1`, never `localhost` | All code, docs, tests | Gap | 46 lines in production C#, 74 in Test.Shared, 8 in VS Code TS, 72 in Markdown, 1 in `docker/compose.yaml:8`. Defaults persisted into user data: seed endpoint `http://localhost:11434` (`SettingsLoader.cs:81`), fallback (`:1180`), desktop/TUI/wizard defaults (`Desktop/Views/EndpointsWindow.cs:124`, `SetupWizardWindow.cs:139`, `Cli/App/EndpointFormModal.cs:37-38`, `MuxTuiApp.cs:5137`), `mux mcp serve --http` default host (`Core/McpServer/MuxMcpServerHost.cs:107`, `Cli/Commands/McpServeArguments.cs:16`), VS Code setup check (`src/Mux.VSCode/src/setup/SetupWizard.ts:85`). | Change every default to `127.0.0.1`; make `IsSeedEndpoint`, dashboard `epIsSeed` (`DashboardTemplate.cs:2162`), and VS Code `SetupWizard.ts:85` accept both spellings so existing `endpoints.json` files still count as the seed. | Default (`endpoints.json` seed, `mux mcp serve` bind) | S to M |

---

## 3. REPOSITORY_REQUIREMENTS.md

| # | Requirement [RR] | Applies | Status | Evidence | Remediation | Breaking | Effort |
|---|---|---|---|---|---|---|---|
| RR-1 | Reasonable `.gitignore` | Repo | Compliant | `.gitignore`, `src/Mux.VSCode/.gitignore` ignores `*.vsix`, `node_modules/`, `out/` | Add `user-testing/evidence/`, `benchmarks/.run/`, `benchmarks/data/`, `benchmarks/results/*` when W12/W13 land; `sdk/python/**/__pycache__/` if not already ignored. | No | S |
| RR-2 | `.dockerignore` for Docker projects | n/a | N/A | No Dockerfile; `docker/` is the observability stack only. | Applies if v3 ships an image. | | |
| RR-3 | README.md | Repo | Compliant (accuracy partial) | `README.md` | Add `AOT support` heading (RR-15); refresh feature and conformance claims. | No | S |
| RR-4 | DOCKERHUB_README.md | n/a | N/A | No Docker Hub image. | | | |
| RR-5 | CHANGELOG.md | Repo | Compliant | `CHANGELOG.md:6` `## [Unreleased]`, `:8` `## [2.1.0] - 2026-12-02` (matches INS release step 2). 79 lines contain em-dashes. | Em-dash purge (CS-33). v3 needs a "Breaking changes" and migration subsection. | No | S |
| RR-6 | Source only under `src/`, `test/`, `dashboard/`, `sdk/` | Repo | Partial | Executable source outside those roots: `tools/i18n/*.js` (catalog generator, consumed by `I18nCatalogsSuite`), `postman/mocks/*/default.js`, `scripts/common/generate-builtin-skills.py`, `.github/scripts`. `archive/` holds 33 tracked planning docs. The dashboard source is a C# string, not `dashboard/`. | Move the generator to `src/Tools.I18n` (or `dashboard/scripts` once the dashboard moves), the dashboard to top-level `dashboard/` (W6). Treat `scripts/` and `.github/` as build tooling and say so in CONTRIBUTING. | No | S |
| RR-7 | SDKs in `sdk/{language}` with harness, README, `127.0.0.1` | sdk/python | Partial | `sdk/python` has `README.md`, `tests/test_client.py`, `tests/fake_mux.py` (`baseUrl: "http://localhost:0"` at `:45`). The harness is not in CI. A TypeScript client exists four times (dashboard `api()`, VS Code `src/api/ApiClient.ts`, Mux Cloud mobile `relay/muxApi.ts`, Mux Cloud dashboard `api/relay.ts`) but none is an SDK. | Fix loopback; run the harness in CI; add `sdk/typescript` (typed v2 REST client) as the one client the dashboard, VS Code, and Mux Cloud share (W6). **Note 2026-12-03 (phase 0):** this row missed that `sdk/typescript` already exists. It is `@mux/sdk` 1.5.0, a TypeScript driver for the CLI's JSONL contract (`mux print --output-format jsonl`), the sibling of `sdk/python` (also 1.5.0), and has its own `test/` harness, also not in CI. The typed REST client this row calls for is new work and needs a home that does not collide with it; see ENDPOINT_SYNC_PLAN.md D22 and P4.1. | No | M |
| RR-8 | LICENSE.md, MIT | Repo | Compliant | `LICENSE.md` | | | |
| RR-9 | Docker `.yaml`, build contexts | docker/ | Compliant | `docker/compose.yaml`, `otel-collector.yaml`, `prometheus.yaml`, `tempo.yaml`, `prometheus-alerts.yaml` | | | |
| RR-10 | `docker/update.bat` (pull, down, up -d, ps -a) | docker/ | Partial | `docker/update.bat`, `update.sh` exist. No `docker/factory/reset.bat`, which RR-10 assumes as the destructive counterpart. | Add `docker/factory/reset.bat` and `.sh` (down -v for the observability stack). | No | S |
| RR-11 | cURL healthcheck, `interval: 5s`, `retries: 2`, timeout no greater than interval, `127.0.0.1` | docker/compose.yaml | Partial | Intervals and retries comply (`compose.yaml:33-38, 49-54, 93-98, 122-126`). Tempo, Loki, Prometheus probe with `wget` because their images ship without curl; Grafana uses curl; the OpenTelemetry Collector has no healthcheck (`:59-71`). | Document the wget exception for distroless images in `docker/README` or the compose comments (RR requires curl in the image, which these upstream images cannot satisfy); enable the collector `health_check` extension and probe it from a sidecar or document the gap. | No | S |
| RR-12 | `depends_on` with `service_healthy` | docker/compose.yaml | Compliant | `compose.yaml:67-71, 90-92, 115-121` | | | |
| RR-13 | `REST_API.md` covering every endpoint fully, plus a documented Postman collection with variables and folders, both in sync | Mux.Server | Partial | `docs/REST_API.md` (398 lines) is a summary table per route; it lacks per-endpoint request and response bodies, status codes, and examples, and defers to `/openapi.json`. It also mixes casing (`{ "items": [...] }` at `:100` while the wire is `Items`). Postman `assets/postman/mux.postman_collection.json`: 75 requests for 94 routes plus WebSocket; collection description present; 4 of 22 folders have no description (Memory, Processes, Trust, Web Search); variables `baseUrl`, `apiKey`, `endpointName`, `sessionId`, `skillId`, `runId`, `workingDirectory`, `cloudEmail`, `cloudPassword` (good). | Rewrite `REST_API.md` for the v2 contract with every route's parameters, bodies, codes, and an example; regenerate the Postman collection to cover every route with folder descriptions; add a test that every OpenAPI operation appears in both (W10). | No (docs) | L |
| RR-14 | `MCP_API.md` for MCP servers | `mux mcp serve` | Gap | Tools `run`, `list_sessions`, `get_session`, `list_endpoints`, `list_skills`, `bash`, `powershell`, `run_skill` (`src/Mux.Core/McpServer/MuxMcpTools.cs:70-73, 91-187`), stdio and Streamable HTTP with optional bearer key (`MuxMcpServerHost.cs:97-160`). Documented only in `docs/USAGE.md` and `archive/MCP_SERVER_PLAN.md`. | Write `MCP_API.md` with each tool's input schema, output, errors, and examples; add a test comparing advertised tools to the doc. | No | M |
| RR-15 | CI runs the full suite on every push and PR; AOT decision recorded in README | Repo | Gap | See BTA-10 to BTA-16. README has no `AOT support` heading (`grep AOT README.md`: none). | W9. | No | M |

---

## 4. BACKEND_ARCHITECTURE.md

### 4.1 Matrix

| # | Requirement [BA section] | Applies | Status | Evidence | Remediation | Breaking | Effort |
|---|---|---|---|---|---|---|---|
| BA-1 | Watson 7 only [Principles #1] | Mux.Server | Compliant | `src/Mux.Server/Mux.Server.csproj:28` Watson 7.3.2 | | | |
| BA-2 | Multi-tenancy first-class [Principles #2] | | N/A | Single user (section 1) | Document deviation. | | |
| BA-3 | Provider-neutral database, four providers [Principles #3, Database Architecture] | | N/A | Section 1 | Document deviation. | | |
| BA-4 | Domain method interfaces, no generic CRUD repository [Principles #4] | Mux.Core stores | Partial | Stores are concrete static helpers (`SettingsLoader`, 1,939 lines) rather than domain interfaces. | The `EndpointStore`, `SettingsStore`, `PromptStore`, ... split (analysis 7.1 item 5) behind small interfaces where a seam is real (tests, sync). | NuGet API | L (W3) |
| BA-5 | Structured persistence, no JSON blob columns [Principles #5, Structured Persistence Rule] | `usage.db`, future `requests.db` | Compliant for SQLite | `usage_events` uses typed columns (`SqliteUsageStore.cs:47`). JSON config files are files, not relational rows. | Keep typed columns for request history and audit; bodies in request history are the named unmanaged exception (`RequestBody`, `ResponseBody`, truncated). | No | n/a |
| BA-6 | Typed request and response models; no `JsonElement`/`JsonNode` for fixed contracts [Principles #6, API Rules #2, JSON Rule, Models and DTOs #4] | Mux.Server | Partial | `PUT /settings` deserializes into `JsonNode`/`JsonObject` and merges (`Routes/SettingsRoutes.cs:117-125`); `POST /chat/answer` and `/chat/approve` return anonymous `{ ok = true }` (`ChatRoutes.cs:128, 163`); processes return anonymous `{ Stopped }` and `{ Removed }` (`ProcessRoutes.cs:83, 110`); the SSE `plan` event is an anonymous lowercase object (`ChatRoutes.cs:700`); `GET/PUT /usage/pricing` exposes `PricingTable` (a Core dictionary model); several routes return Core types directly (`BackgroundProcessInfo`, `WorktreeInfo`, `CloudStatus`). Private request DTOs inside route files (`SkillRoutes.cs:216, 275`). | Named `Requests/` and `Responses/` DTOs for every route, no anonymous objects, no Core models on the wire. | REST | L (W2) |
| BA-7 | PrettyId with central prefixes in `Constants.cs`, `IdGenerator` [Principles #7, Identifier Strategy] | All Mux-minted records | Gap | No PrettyId package; no `Constants.cs`. GUID-N for sessions and runs (`SessionManager.cs:299`, `AgentLoop.cs:126`, `ChatRoutes.cs:456, 515`, `SessionRoutes.cs:193`, `JobManager.cs:59`); `q_` + GUID for questions (`ChatRoutes.cs:1051`); `p1, p2` for processes (`Core/Processes/BackgroundProcessRegistry.cs:161`); names for endpoints, MCP servers, prompts, subagents, hooks, commands, memories, search providers; `long` row ids for usage events. | Add PrettyId and `Mux.Core/Constants.cs` with prefixes (`ses_`, `run_`, `ep_`, `mcp_`, `prm_`, `sub_`, `hk_`, `cmd_`, `mem_`, `sp_`, `proc_`, `job_`, `q_`, `req_`, `aud_`, `use_`). Mint ids on save when missing (additive field in each JSON config file); keep reading GUID session ids. Natural keys stay for externally defined identifiers (skill folder, skill pack id, palette id, keybinding command id, prompt catalog key, worktree name, file paths), documented as such. | REST, WS (id formats in paths and payloads), `endpoints.json` and other config files (additive `id`) | L (W3) |
| BA-8 | Thin `Program.cs`, instance-based host [Principles #8, Application Entry Point] | Executables | Partial | `Mux.Cli/Program.cs` is 936 lines; `Mux.Agent/Program.cs` 99 and `Mux.Desktop/Program.cs` 132 are fine. `MuxServer` is a proper instance host. Static mutable services remain (`Cloud/CloudAccountService.cs` static, `SettingsLoader` static with an `AsyncLocal` override). | Move CLI orchestration into a `MuxCliHost`; keep `SettingsLoader` as a thin facade over instance stores (analysis 7.1 item 5). | No | M |
| BA-9 | Route registrar classes per feature [Principles #9, API Rules #7] | Mux.Server | Compliant (registrar count), partial (size) | 24 registrars wired in `MuxServer.cs:328-356`; `ChatRoutes.cs` is 1,161 lines with a 390-line `StreamChatAsync` (analysis 7.1 item 8). | Split `ChatRoutes` (analysis 7.1 item 8). | No | M |
| BA-10 | Interfaces only at real boundaries [Principles #10] | All | Compliant (sampled) | `ICloudTunnelSender`, `IMcpRunExecutor`, `IUsageRecorder` | | | |
| BA-11 | Project layout: `Models/`, `Requests/`, `Responses/`, `Settings/`, `Middleware/`, `Serialization/` [Project Structure, Models and DTOs #1-3] | Mux.Server | Gap | All DTOs in `Mux.Server/Models/` (44 files, several multi-type); no `Requests/`, `Responses/`, `Middleware/`, `Serialization/`. | Reorganize in W2. | No | M |
| BA-12 | Routes in `server.Routes.{PreAuthentication,PostAuthentication}.{Static,Parameter}.Add(...)` with `OpenApiRouteMetadata`; no `server.Get/Post` [Web Hosting with Watson 7, Hosting Rules #2] | Mux.Server | Gap | Every route uses `app.Get/Put/Post/Delete(path, async (req) => object, ApiDoc.X)` (e.g. `EndpointRoutes.cs:46, 67, 77, 129, 157, 197`). All 94 are registered with Watson's default `auth: false`, so all live in PreAuthentication. | Re-register through the route tables: `/health`, `/openapi.json`, `/swagger`, `/dashboard` assets, and `POST /ws-tickets` (authenticated) placement decided per route; everything else PostAuthentication. Static vs Parameter tables follow the new path-id routes. | REST (through the path changes in section 4.3) | L (W2) |
| BA-13 | Handler `async Task HandlerAsync(HttpContextBase ctx)`, explicit status, `await ctx.Response.Send(...)`, no return values [Hosting Rules #5, API Rules #4-5] | Mux.Server | Gap | Lambdas return `object` and rely on Watson's serializer and default 200; `POST /model/load` never sets a status (`ChatRoutes.cs:213`); `DELETE /usage/events` returns an `ApiError` with 200 when telemetry is off (`UsageRoutes.cs:194`). | Handler methods per route with a shared `ResponseWriter` (serialize camelCase, set content type, explicit status). | REST (status codes) | inside W2 |
| BA-14 | `AuthenticateRequest` hook builds a typed `RequestContext` in `ctx.Metadata` [Hosting Rules #3, Authentication Flow] | Mux.Server | Gap | No hook; per-handler `ApiAuth.Authorize` (`Routes/ApiAuth.cs:18-36`); `ctx.Metadata` holds an `Activity` for log correlation (`MuxServer.cs:268`). | `RequestContext { RequestId, CorrelationId, TraceId, Principal (LocalKey, CloudRelay, Open), IsRelayed, RelayBasePath, SourceAddress, ReceivedUtc }` set in `AuthenticateRequest`; keep the log Activity inside it. Tenant and admin fields are N/A. | No (internal) | M (W1/W2) |
| BA-15 | Deserialize `ctx.Request.DataAsString` into typed DTOs; validate early [Hosting Rules #4, Request Validation] | Mux.Server | Partial | Most routes deserialize into DTOs with `PropertyNameCaseInsensitive` (`EndpointRoutes.cs:22`); `PUT /settings` uses `JsonNode`. Validation is ad hoc per handler with `BadRequest` messages. | Typed request DTOs with a `Validate()` that returns field errors; 400 with `ErrorResponse` plus `errors[]`. | REST (error body) | inside W2 |
| BA-16 | Pass `ctx.Token` to all async work [Hosting Rules #6, API Rules #6] | Mux.Server | Partial | Lambdas receive `req` (Watson's API request wrapper); token pass-through not consistent (`ChatRoutes.cs` 8 awaits without ConfigureAwait; analysis 7.2). | Pass `ctx.Token` everywhere in the new handlers. | No | inside W2 |
| BA-17 | Preflight and PostRouting registered [Preflight and PostRouting] | Mux.Server | Compliant (mechanics), gap (policy) | `MuxServer.cs:264-318`. CORS origin defaults to `*`; allowed headers omit `X-Api-Key`. | Default to no CORS (same-origin dashboard needs none; VS Code and Mux Cloud are not browsers calling cross-origin); `rest.allowedOrigins` list for explicit opt-in. See AUTH-3. | `settings.json` (`corsAllowOrigin` to `allowedOrigins`), Default | S (W1) |
| BA-18 | Loopback `127.0.0.1` bind [Hosting Rules #9] | Mux.Server | Compliant | `RestServerSettings.cs:15` | | | |
| BA-19 | WebSockets on the same server, auth inside the handler [WebSockets] | `/v1.0/ws` | Compliant (placement), gap (key in query) | `MuxServer.cs:175-176`; auth at `WebSocketBridge.cs:74, 334-353` accepts Bearer or `?apiKey=`; the upgrade is accepted before auth and an error frame is sent on failure. | Replace `?apiKey=` with a short-lived single-use ticket from `POST /v2.0/api/ws-tickets` (the pattern Mux Cloud already uses, `MuxCloud.Dashboard/src/api` `ws-tickets`), keep Bearer for non-browser clients; close with policy-violation 1008 on failure. | WS | M (W5) |
| BA-20 | OpenAPI metadata on every route, `UseOpenApi` [API Layer, Request Capture > API Surface] | Mux.Server | Compliant | 94 of 94 routes pass `ApiDoc.X`; `UseOpenApi` at `Documentation/ApiDoc.cs:176` serves `/openapi.json` and `/swagger`. `ApiDoc.cs` is a 2,347-line god file (analysis 7.1 item 4). | Regenerate metadata for v2 routes; split per tag as analysis proposes; add a test that every registered route has metadata and every schema is referenced. | No | inside W2 |
| BA-21 | Mandatory `HealthRoutes`, `RequestHistoryRoutes` [API Layer] | Mux.Server | Partial | `HealthRoutes.cs:36` exists; no request history. | See BA-27. | No (additive) | |
| BA-22 | Versioned paths [API Rules #1] | Mux.Server | Compliant | `/v1.0/api/...` (BA itself conflicts: `/api/v1` in the rule, `/v1.0/api` in every example; digest conflict 4). | v2 contract at `/v2.0/api` (section 4.3). | REST | inside W2 |
| BA-23 | Error body `ErrorResponse(code, message)`; not-found for unauthorized reads [Route Registrar Example] | Mux.Server | Gap | `ApiError { Error, Message }` (`Models/ServerDtos.cs:264-280`); codes are PascalCase literals scattered in handlers (`Unauthorized`, `BadRequest`, `NotFound`, `Conflict`, `Forbidden`, `SaveFailed`, `DeleteFailed`, `CreateFailed`, `UpstreamError`, `UndoFailed`, `RedoFailed`, `StopFailed`, `PackFailed`, `CompactionFailed`, `Unavailable`, `CloudError`), cloud login passes upstream codes through (`CloudRoutes.cs:88`); default 404 is lowercase `{"error","message"}` (`MuxServer.cs:386-388`); WS uses snake_case `unauthorized`, `not_found`, `forbidden`. | One `ErrorResponse { code, message, requestId, errors? }` with a central `ErrorCodes` class of stable snake_case codes, used by REST, SSE `error` events, and WS `error` frames. | REST, WS | M (W2/W5) |
| BA-24 | Status codes set explicitly and correctly | Mux.Server | Partial | Create returns 200 (`POST /skills`, `PUT /sessions` on create), deletes of missing items return 200 (`DELETE /endpoints`, `/sessions`), `DELETE /usage/events` returns 200 with an error body. `POST /memory` correctly returns 201. | 201 on create, 404 on missing id, 409 on name conflicts, 400 with field errors, 502 for upstream provider failures (outside AUTH's table but correct; document it). | REST | inside W2 |
| BA-25 | Settings: JSON file plus env overrides, typed, validated, clamped, secrets via env [Settings and Configuration] | `settings.json` | Compliant | `SettingsLoader.ApplyEnvironmentOverrides` (`SettingsLoader.cs:1703`), `RestServerSettings` clamps (`:54`), `MUX_REST_APIKEY` (`Cli/Commands/ServeCommand.cs:205`). `settings.json` writes are not atomic (`SettingsLoader.cs:739, 773, 796`) and a load can write. | Atomic writes (analysis 7.1 item 5 `AtomicFile`). | No | S |
| BA-26 | Runtime settings API: masked read, validated update with per-field errors, live apply, restart-required metadata, restart endpoint, env-overridden read-only, audit [Runtime settings management API #1-6] | Mux.Server | Partial | `GET/PUT /v1.0/api/settings` masks secrets (`ApiKeySet`, `MachineSecretSet`; `Models/SettingsDto.cs:21-23`); dashboard shows "Restart required" badges (5 occurrences in `DashboardTemplate.cs`). No per-field error shape, no restart endpoint, env-overridden fields are not reported, changes are not audited, update merges an untyped `JsonNode`. | Typed `SettingsUpdateRequest`; response carries per-field `restartRequired`, `envOverridden`, `secretSet`; `POST /v2.0/api/server/restart` (applies when the host can relaunch: tray agent and desktop restart the embedded server, `mux serve` exits with a documented code); write an audit record per change (AUTH-8). | REST | M (W4) |
| BA-27 | Request capture and history: PostRouting capture, truncation, header redaction, retention, five routes, summary with every bucket, opt-out returns empty sets [Request Capture and History] | Mux.Server | Gap | None. PostRouting logs method, path, status only (`MuxServer.cs:274-311`). `docs/REST_API.md:372` calls this a justified deviation. | Implement on SQLite (`~/.mux/requests.db`, typed columns, `SemaphoreSlim` writer, `schema_version` migrations like `SqliteUsageStore`). Capture metadata always; capture bodies truncated (default 64 KB) except for routes that carry conversation content or secrets (`/chat*`, `/sessions*` bodies, `/cloud/login`, `/settings` PUT bodies), which store only lengths, mirroring the Mux Cloud "relay bodies excluded" rule and keeping the parity rule (the user's own machine may keep it, but the default should be conservative). Mark relayed requests (`X-Mux-Relay`) in a column. Add the five `/v2.0/api/request-history` routes and a retention setting. | No (additive) | L (W4) |
| BA-28 | RequestContext fields (TenantId, UserId, IsAdmin, ...) [Required RequestContext Fields] | | N/A (tenant fields) | Single user | See BA-14 for the applicable subset. | | |
| BA-29 | Database components, migrations, seeding, SQLite concurrency [Database Architecture] | `usage.db`, `requests.db` | Partial | `usage.db`: `schema_version` table and idempotent migrations (`SqliteUsageStore.cs:45, 661-694`), WAL, `busy_timeout`, `SemaphoreSlim` write gate (`:42, 725-729`). No `SchemaMigration` type with `Version`/`Description`/`Statements`, no `schema_migrations` table name. First-boot seeding of config files is idempotent (`SettingsLoader.EnsureConfigDirectory`). | Introduce a small shared `SchemaMigration` runner for both SQLite stores; log migrations applied. Provider matrix N/A. | No | M |
| BA-30 | Timestamps in UTC with `...Utc` names; filters `FromUtc`/`ToUtc` [RequestHistoryEntry Model, IRequestHistoryMethods] | Mux.Server | Compliant (DateTime fields), partial (usage) | All 11 DateTime DTO properties end in `Utc` (`HealthResponse.StartedUtc`, `SessionSummary.CreatedUtc`, ...). Usage APIs use Unix milliseconds (`TimestampUnixMs`, `BucketStartUnixMs`, `from`/`to` query in ms). Watson writes every DateTime with a literal `Z` even for local times (`DefaultSerializationHelper.cs:415-416` in Watson). | v2 usage routes take `fromUtc`/`toUtc` ISO 8601 and return `bucketStartUtc`/`bucketEndUtc`; ensure every DateTime is `DateTimeKind.Utc` before serialization. | REST | M (W2) |
| BA-31 | Paged enumeration with typed filter DTOs (`PageNumber`, `PageSize`, `FromUtc`, `ToUtc`), normalized `items, pageNumber, pageSize, totalCount` [IRequestHistoryMethods; DSU > Backend Resource Consumption Standard] | Mux.Server | Gap | 1 of 94 routes paged (`GET /usage/events`, query `page`/`pageSize`, response `UsageEventPage { Items, TotalCount, PageNumber, PageSize }`, `UsageRoutes.cs:176`). Every other list is `ListResponse<T> { Items, Count }` (`Models/ServerDtos.cs:286-301`) with no paging, sorting, or filtering. | `PagedResult<T> { items, pageNumber, pageSize, totalCount, totalPages }` with `EnumerationQuery` (pageNumber default 1, pageSize default 50 clamped 1 to 500, `order`, `q`, resource filters) on every collection route. Aggregates (usage summary, timeseries, heatmap, breakdown, errors, filters) and capped completions (`/files/complete`, `/workspaces`) are exempt and documented as such. | REST | L (W2) |
| BA-32 | Server emits every time bucket, including empty ones [Summary Response Shape] | Usage, request history | Compliant for usage (fixed bucket count, `UsageRoutes.cs:74`) | | Same rule for request-history summary. | No | inside W4 |
| BA-33 | Do not expose persistence-only fields; prefer PrettyId strings in contracts [Models and DTOs #5-6] | Mux.Server | Partial | Core types returned directly; numeric row ids in usage. | Response DTOs only (BA-6), PrettyId (BA-7). | REST | inside W2 |
| BA-34 | Required test layers including route and auth tests [Testing Strategy] | Tests | Partial | `MuxServerRouteSuite.cs` (1,065 lines), `MobileParityRoutesSuite.cs` (619 lines). No test exercises `PUT` or `DELETE /v1.0/api/endpoints` (analysis section 5). Coverage per route not tracked. | Per-route contract tests for every v2 route (status codes, shape, auth required, 404, paging), generated from the route table so a new route without a test fails. | No | L (W9) |
| BA-35 | Classic `using (...) { }` blocks, not using declarations [Code Standards #5, Disposal Rule] | All C# | Gap | 114 using declarations vs 104 blocks in production (grep). | Convert mechanically. CS allows both; BA is stricter and wins. | No | M |
| BA-36 | Every await in library and server code uses `ConfigureAwait(false)` [Code Standards #14] | Libraries | Partial | See CS-8. | | | |
| BA-37 | Repository housekeeping: default settings file such as `projectname.json`, `LICENSE` [Repository Housekeeping] | Repo | Partial | Settings are generated in `~/.mux`; no checked-in default `settings.json` example. `LICENSE.md` (RR says LICENSE.md; BA says LICENSE; RR is the specific rule). | Ship `docs/examples/settings.json` and `endpoints.json` generated from defaults and tested for drift. | No | S |
| BA-38 | NuGet packages: symbols, README, icon, license file [NuGet Package Requirements] | Mux.Core, Mux.Server, Mux.Search | Partial | `IncludeSymbols`, `snupkg`, `PackageReadmeFile`, `PackageIcon` present (`Mux.Core.csproj:9-12`, `Mux.Server.csproj:10-16`, `Mux.Search.csproj:9-12`); license is `PackageLicenseExpression` MIT in `Directory.Build.props:17`, not `PackageLicenseFile`. | Pack `LICENSE.md` and set `PackageLicenseFile`. | No | S |
| BA-39 | Docker and operations, health and observability logging [Docker and Operations] | Mux.Server | Partial | Health route exists; startup config logged by `mux serve`; no server container. | Log startup configuration without secrets in every host (tray, desktop, serve) consistently. | No | S |

### 4.2 Current REST contract (summary of the inventory)

94 routes under `/v1.0/api` in 24 registrars, plus `/openapi.json`, `/swagger`, `/`, `/dashboard*`, the default 404,
OPTIONS preflight, and `WS /v1.0/ws`. The full per-route inventory (file:line, auth, request and response types,
identifiers, status codes) was produced for this audit; the properties that matter for v3 are:

- Serializer: Watson's default, no naming policy (PascalCase), `WhenWritingNull`, enums as strings, DateTime with a
  forced `Z`. Request bodies are read case-insensitively, so v2 can accept both casings on input during migration.
- Collections: `{ Items, Count }`; only usage events are paged.
- Identifiers: names (`?name=`), GUID-N (`?id=` or `{id}`), `p1`-style process ids, numeric usage ids, file paths,
  natural keys (skill folder, pack id, palette id, command id, prompt key, worktree name).
- Query-string ids where a path id is expected: `GET /sessions/detail?id=`, `GET /sessions/export?id=`,
  `DELETE /sessions?id=`, `DELETE /endpoints?name=`, `GET /endpoints/models?name=`, `DELETE /mcp-servers?name=`,
  `DELETE /palettes?id=`, `GET /skills/detail?id=`, `DELETE /skills?id=`, `DELETE /memory?name=`,
  `DELETE /worktrees?name=`, `DELETE /usage/events?id=`.
- Whole-collection replacement: `PUT /endpoints`, `/mcp-servers`, `/prompts`, `/subagents`, `/hooks`
  (hooks and commands together), `/keybindings`, `/usage/pricing`.
- Mixed verbs: `POST /sessions/{id}/metadata` (documented as PATCH in `Models/ServerDtos.cs:110`),
  `POST /skills/packs/install` and `/remove`, `POST /processes/{id}/stop` with the magic id `all`.

### 4.3 Proposed v3 REST route table

Conventions for every row (the "Change" column lists only what is specific to the route):

- **Path:** `/v2.0/api/...` and `/v2.0/ws`. `/v1.0/*` stays as a frozen compatibility adapter for all of 3.x (it maps
  to the same services, keeps PascalCase and the old shapes, and is excluded from new features), removed in 4.0.
  `GET /v1.0/api/health` and `GET /v2.0/api/health` both report `contractVersions: [1, 2]`.
- **JSON:** camelCase everywhere (REST, SSE, WS), nulls omitted, ISO 8601 UTC timestamps named `...Utc`.
- **Enumeration:** `?pageNumber=&pageSize=&order=&q=` plus resource filters, returning
  `{ items, pageNumber, pageSize, totalCount, totalPages }`.
- **Errors:** `{ code, message, requestId, errors?: [{ field, code, message }] }` with stable snake_case codes;
  relay-policy denials (`403`) add `reason` and `requiredPermission` per AUTH > Authorization Failure Response.
- **Ids:** PrettyId for Mux-minted records, natural keys where noted, always in the path.
- **Writes:** `POST` collection creates (201, returns the record), `PUT /{id}` replaces one record (blank secret keeps
  the stored secret; a rename keeps secrets because identity is the id), `DELETE /{id}` returns 200 with the deleted
  record or 404. AUTH's code table has no 204, so 200 is used.
- **Auth:** everything in PostAuthentication except `GET /health`, `/openapi.json`, `/swagger`, and the dashboard's
  static assets.

| # | v1 method and path | v3 method and path | Change |
|---|---|---|---|
| 1 | GET `/health` | GET `/v2.0/api/health` | camelCase; add `contractVersions`. Anonymous. |
| 2 | GET `/overview` | GET `/v2.0/api/overview` | camelCase; `recentSessions` capped at 10 (summary, not paged); notices become `{ code, params }` (I18N-9). |
| 3 | GET `/endpoints` | GET `/v2.0/api/endpoints` | Paged; returns the masked full record (`id`, `name`, ..., `apiKeySet`); filters `name`, `adapterType`, `isDefault`. Replaces the separate summary list. |
| 4 | GET `/endpoints/detail` | GET `/v2.0/api/endpoints/{id}` | Single masked record; list detail removed. |
| 5 | PUT `/endpoints` (whole list) | POST `/v2.0/api/endpoints`; PUT `/v2.0/api/endpoints/{id}` | Per-record create and replace; 409 on duplicate name; setting `isDefault` demotes others server-side. Ends the stale-list data loss. |
| 6 | DELETE `/endpoints?name=` | DELETE `/v2.0/api/endpoints/{id}` | 404 when missing; returns the deleted record. |
| 7 | GET `/endpoints/models?name=` | GET `/v2.0/api/endpoints/{id}/models` | Path id; upstream failure as `502` with `code: upstream_error` instead of `Success: false` in a 200. |
| 8 | POST `/endpoints/import` `{Source, Models}` | POST `/v2.0/api/endpoints/{id}/import-models` `{ models }` | Returns the created endpoints (201). |
| new | (dashboard `dupOf` client copy) | POST `/v2.0/api/endpoints/{id}/duplicate` `{ name }` | Server-side copy keeps secrets (fixes the dashboard duplicate losing keys, analysis 1.3). |
| 9 | GET `/sessions` | GET `/v2.0/api/sessions` | Paged; filters `label`, `tag`, `q`, `fromUtc`, `toUtc`, `workingDirectory`; ids `ses_` for new sessions, GUID ids still valid. |
| 10 | GET `/sessions/detail?id=` | GET `/v2.0/api/sessions/{id}` | Path id; camelCase messages. Optionally `GET /sessions/{id}/messages` paged for very long transcripts. |
| 11 | PUT `/sessions` (upsert) | POST `/v2.0/api/sessions`; PUT `/v2.0/api/sessions/{id}` | Split create (201) and replace (200). |
| 12 | POST `/sessions/{id}/metadata` | PUT `/v2.0/api/sessions/{id}/metadata` | Verb aligned with semantics; typed `SessionMetadataUpdateRequest`. |
| 13 | GET `/sessions/export?id=&format=` | GET `/v2.0/api/sessions/{id}/export?format=md\|html` | Returns the file itself with `Content-Type` and `Content-Disposition` instead of a JSON wrapper. |
| 14 | DELETE `/sessions?id=` | DELETE `/v2.0/api/sessions/{id}` | 404 when missing; returns the deleted summary, not the remaining list. |
| new | (dashboard loops deletes) | POST `/v2.0/api/sessions/delete` `{ ids }` | Bulk delete for the DSU bulk-action bar; returns `{ deletedCount }`. |
| 15 | POST `/sessions/{id}/compact` | POST `/v2.0/api/sessions/{id}/compact` | camelCase; errors as `ErrorResponse` (`compaction_failed`, `upstream_error`). |
| 16 | GET `/workspaces` | GET `/v2.0/api/workspaces` | camelCase; documented capped list (suggestions), not paged. |
| 17 | POST `/chat/stream` (SSE) | POST `/v2.0/api/chat/stream` (SSE) | SSE event names and payloads aligned with the WS run envelopes (`run_started`, `assistant_text`, `assistant_thinking`, `tool_call_proposed`, `approval_requested`, `ask_user`, `context_compacted`, `task_plan_updated`, `error`, `run_completed`, `run_canceled`); camelCase; typed `plan` payload; `error` events carry `ErrorResponse`. |
| 18 | GET `/chat/capabilities` | GET `/v2.0/api/chat/capabilities` | camelCase. |
| 19 | POST `/chat/answer` | POST `/v2.0/api/runs/{runId}/questions/{questionId}/answer` | Path ids; typed response `{ runId, questionId, accepted }` instead of `{ ok }`. |
| 20 | POST `/chat/approve` | POST `/v2.0/api/runs/{runId}/approvals/{toolCallId}` `{ decision }` | Path ids; relay-policy 403 uses the AUTH denial body (`reason: remote_tool_approval_disabled`, `requiredPermission: cloud.allowRemoteToolApproval`). |
| 21 | POST `/model/load` | POST `/v2.0/api/endpoints/{id}/load` | Path id instead of a `ChatRequest` body used only for `Endpoint`; explicit 200. |
| 22 | POST `/chat` | POST `/v2.0/api/chat` | camelCase; `502 upstream_error`. |
| 23 | GET `/processes` | GET `/v2.0/api/processes` | Paged; ids `proc_`; response DTO instead of Core `BackgroundProcessInfo`. |
| 24 | GET `/processes/{id}/output?chars=` | GET `/v2.0/api/processes/{id}/output?chars=` | camelCase. |
| 25 | POST `/processes/{id}/stop` (`id=all` magic) | POST `/v2.0/api/processes/{id}/stop`; POST `/v2.0/api/processes/stop-all` | Remove the magic id; typed results. |
| 26 | DELETE `/processes` | DELETE `/v2.0/api/processes?state=exited` | Returns `{ deletedCount }`. |
| 27 | GET `/trust?workingDirectory=` | GET `/v2.0/api/trust?workingDirectory=` | camelCase (paths stay in the query; they are not ids). |
| 28 | PUT `/trust` | PUT `/v2.0/api/trust` | camelCase. |
| 29 | GET `/search` | GET `/v2.0/api/search/settings`; GET `/v2.0/api/search/providers` | Split the settings object from the provider collection; providers paged with ids `sp_`. |
| 30 | PUT `/search` | PUT `/v2.0/api/search/settings`; POST and PUT `/v2.0/api/search/providers[/{id}]` | Per-provider writes. |
| 31 | DELETE `/search/providers/{name}` | DELETE `/v2.0/api/search/providers/{id}` | Id instead of name. |
| 32 | GET `/cloud/status` | GET `/v2.0/api/cloud/status` | camelCase; reason codes from `CloudReasonCodes` documented as stable. |
| 33 | POST `/cloud/login` | POST `/v2.0/api/cloud/login` | camelCase; upstream codes mapped to the error code table; failed attempts rate limited (429, AUTH-6) and audited. |
| 34 | POST `/cloud/logout` | POST `/v2.0/api/cloud/logout` | camelCase; audited. |
| 35 | GET `/checkpoints?workingDirectory=` | GET `/v2.0/api/checkpoints?workingDirectory=` | camelCase. |
| 36 | POST `/checkpoints/undo` | POST `/v2.0/api/checkpoints/undo` | camelCase. |
| 37 | POST `/checkpoints/redo` | POST `/v2.0/api/checkpoints/redo` | camelCase. |
| 38 | GET `/settings` | GET `/v2.0/api/settings` | camelCase; per-field metadata `restartRequired`, `envOverridden`, `secretSet`. |
| 39 | PUT `/settings` (`JsonNode` merge) | PUT `/v2.0/api/settings` | Typed partial `SettingsUpdateRequest`; 400 with per-field `errors[]`; audited. |
| new | | POST `/v2.0/api/server/restart` | BA restart endpoint (host-dependent behavior documented). |
| new | | GET `/v2.0/api/server/info` | Version, contract versions, bind address, auth mode, config directory, relay state; feeds the DSU Server Info surface. Could stay inside `/overview` if the plan prefers. |
| new | | GET `/v2.0/api/auth/context` | The caller's principal (`local_key`, `cloud_relay`, `open`), relay flag, and what remote policy allows; used by dashboards to gate UI. |
| 40 | GET `/palettes` | GET `/v2.0/api/palettes`; GET `/v2.0/api/palettes/active` | Paged list (natural ids); active palette split out. |
| 41 | PUT `/palettes/active` | PUT `/v2.0/api/palettes/active` `{ id }` | camelCase. |
| 42 | PUT `/palettes` `{Palette, Activate}` | POST `/v2.0/api/palettes`; PUT `/v2.0/api/palettes/{id}` | Per-record writes; `activate` becomes a separate call. |
| 43 | DELETE `/palettes?id=` | DELETE `/v2.0/api/palettes/{id}` | Path id; 409 for built-ins (`code: protected_record`). |
| 44 | GET `/mcp-servers` | GET `/v2.0/api/mcp-servers` | Paged; ids `mcp_`. |
| 45 | PUT `/mcp-servers` (whole list) | POST `/v2.0/api/mcp-servers`; PUT `/v2.0/api/mcp-servers/{id}` | Per-record writes. |
| 46 | DELETE `/mcp-servers?name=` | DELETE `/v2.0/api/mcp-servers/{id}` | Path id; 404. |
| 47 | POST `/mcp-servers/validate` `{Name\|Server}` | POST `/v2.0/api/mcp-servers/{id}/validate`; POST `/v2.0/api/mcp-servers/validate` `{ server }` | Saved vs unsaved split. |
| 48 | GET `/prompts` | GET `/v2.0/api/prompts` | Paged; ids `prm_`. |
| 49 | PUT `/prompts` (whole list) | POST, PUT `/{id}`, DELETE `/{id}` under `/v2.0/api/prompts` | Per-record CRUD. |
| 50 | GET `/subagents` | GET `/v2.0/api/subagents` | Paged; ids `sub_`. |
| 51 | PUT `/subagents` (whole list) | POST, PUT `/{id}`, DELETE `/{id}` under `/v2.0/api/subagents` | Per-record CRUD. |
| 52 | GET `/hooks` (`{Hooks, Commands}`) | GET `/v2.0/api/hooks`; GET `/v2.0/api/commands` | Split into two paged collections; ids `hk_`, `cmd_`. |
| 53 | PUT `/hooks` (both lists) | POST, PUT `/{id}`, DELETE `/{id}` under `/v2.0/api/hooks` and `/v2.0/api/commands` | Per-record CRUD. |
| 54 | GET `/keybindings` | GET `/v2.0/api/keybindings` | Paged; natural id `commandId`. |
| 55 | GET `/keybindings/commands` | GET `/v2.0/api/keybindings/commands` | Paged. |
| 56 | PUT `/keybindings` (whole list) | PUT `/v2.0/api/keybindings/{commandId}`; DELETE `/v2.0/api/keybindings/{commandId}` (reset to default) | Per-binding writes. |
| 57 | GET `/prompts/catalog` | GET `/v2.0/api/prompt-catalog` | Paged; natural id `key`. Moves out from under `/prompts` so it does not collide with prompt profile ids. |
| 58 | PUT `/prompts/catalog` `{Key, Content}` | PUT `/v2.0/api/prompt-catalog/{key}`; DELETE `/v2.0/api/prompt-catalog/{key}` (reset override) | Path key; reset made explicit. |
| 59 | POST `/context/file` | POST `/v2.0/api/context/file` | camelCase. |
| 60 | GET `/context/instructions` | GET `/v2.0/api/context/instructions` | camelCase. |
| 61 | GET `/files/complete` | GET `/v2.0/api/files/complete` | camelCase; documented capped completion (exempt from paging). |
| 62 | GET `/memory?workingDirectory=&query=&name=` | GET `/v2.0/api/memories`; GET `/v2.0/api/memories/{id}` | Paged with `scope`, `workingDirectory`, `q`; ids `mem_`; drops the custom `MemoryListDto` envelope (project metadata moves to `GET /v2.0/api/memories/settings`). |
| 63 | POST `/memory` | POST `/v2.0/api/memories`; PUT `/v2.0/api/memories/{id}` | Update added. |
| 64 | DELETE `/memory?name=&scope=&workingDirectory=` | DELETE `/v2.0/api/memories/{id}` | Path id. |
| 65 | GET `/worktrees?workingDirectory=` | GET `/v2.0/api/worktrees?workingDirectory=` | Paged; response DTO instead of Core `WorktreeInfo`. |
| 66 | POST `/worktrees/prune` | POST `/v2.0/api/worktrees/prune?workingDirectory=` | Typed `{ pruned, count }` instead of `ListResponse<string>`. |
| 67 | DELETE `/worktrees?name=&...` | DELETE `/v2.0/api/worktrees/{name}?workingDirectory=&force=&keepBranch=` | Natural key in path. |
| 68 | GET `/skills/packs` | GET `/v2.0/api/skill-packs` | Paged; natural id. |
| 69 | GET `/skills/packs/{id}` | GET `/v2.0/api/skill-packs/{id}` | camelCase. |
| 70 | POST `/skills/packs/install` | POST `/v2.0/api/skill-packs/{id}/install` `{ skill?, force }` | Path id. |
| 71 | POST `/skills/packs/remove` | POST `/v2.0/api/skill-packs/{id}/uninstall` `{ skill? }` | Path id. |
| 72 | GET `/skills` | GET `/v2.0/api/skills` | Paged; filters `category`, `enabled`, `q`; natural id (folder). |
| 73 | GET `/skills/detail?id=` | GET `/v2.0/api/skills/{id}` | Path id. |
| 74 | POST `/skills/expand` | POST `/v2.0/api/skills/expand` | camelCase. |
| 75 | PUT `/skills/enabled` `{Id, Enabled}` | PUT `/v2.0/api/skills/{id}/enabled` `{ enabled }` | Path id; returns the skill, not the whole list. |
| 76 | PUT `/skills/category` | PUT `/v2.0/api/skills/{id}/category` `{ category }` | Path id. |
| 77 | GET `/skills/categories` (`{Items, Count, Known}`) | GET `/v2.0/api/skill-categories` | Paged; `known` becomes a field per item. |
| 78 | DELETE `/skills?id=` | DELETE `/v2.0/api/skills/{id}` | Path id; returns the deleted skill. |
| 79 | POST `/skills` (200, whole list) | POST `/v2.0/api/skills` | 201 with the created skill. |
| 80 | PUT `/skills/body` `{Id\|Name, Body}` | PUT `/v2.0/api/skills/{id}` `{ body }` | Path id. |
| 81 | GET `/usage/summary?from=&to=` (ms) | GET `/v2.0/api/usage/summary?fromUtc=&toUtc=` | ISO UTC filters; camelCase. Aggregate, not paged. |
| 82 | GET `/usage/timeseries` | GET `/v2.0/api/usage/timeseries` | `bucketStartUtc`/`bucketEndUtc`; every bucket emitted. |
| 83 | GET `/usage/timeseries/split` | GET `/v2.0/api/usage/timeseries/split` | Same as 82. |
| 84 | GET `/usage/heatmap` | GET `/v2.0/api/usage/heatmap` | Same as 82. |
| 85 | GET `/usage/errors` | GET `/v2.0/api/usage/errors` | camelCase aggregate. |
| 86 | GET `/usage/breakdown` | GET `/v2.0/api/usage/breakdown` | camelCase aggregate. |
| 87 | GET `/usage/events?page=&pageSize=` | GET `/v2.0/api/usage/events?pageNumber=&pageSize=` | Query renamed; `totalPages` added; string ids `use_` (new column in `usage.db`, migration). |
| 88 | DELETE `/usage/events?id=` | DELETE `/v2.0/api/usage/events/{id}`; DELETE `/v2.0/api/usage/events?fromUtc=&toUtc=&...` | Path id; bulk delete by filter returns `{ deletedCount }`; when usage history is off, return empty results (BA opt-out rule) rather than an error body with 200. |
| 89 | GET `/usage/filters` | GET `/v2.0/api/usage/filters` | camelCase. |
| 90 | GET `/usage/pricing` (`PricingTable` dictionary) | GET `/v2.0/api/pricing/models` | Typed paged list of `{ modelId, inputPerMillion, ... }` instead of a dictionary. |
| 91 | PUT `/usage/pricing` (whole table) | PUT `/v2.0/api/pricing/models/{modelId}`; DELETE `/v2.0/api/pricing/models/{modelId}` | Per-model writes. |
| 92 | GET `/runs` | GET `/v2.0/api/runs` | Paged; `status` filter; ids `run_`. |
| 93 | GET `/runs/{runId}` | GET `/v2.0/api/runs/{runId}` | camelCase. |
| 94 | POST `/runs/{runId}/cancel` | POST `/v2.0/api/runs/{runId}/cancel` | camelCase. |
| new | | GET `/v2.0/api/request-history`, GET `/{id}`, GET `/summary`, DELETE `/{id}`, DELETE (by filter) | BA Request History surface. |
| new | | GET `/v2.0/api/audit`, GET `/{id}`, DELETE `/{id}`, DELETE (by filter or `olderThanUtc`) | AUTH audit store API (single-user subset). |
| new | | POST `/v2.0/api/ws-tickets` | Single-use, 60-second ticket for browser WebSocket auth. |
| n/a | GET `/openapi.json`, `/swagger` | unchanged paths | Document v2 only; v1 adapter routes tagged deprecated. Anonymous. |
| n/a | GET `/`, `/dashboard`, `/dashboard/*` | unchanged paths | Serves the built SPA and its assets with **no key injected**; the SPA signs in (AUTH-1). Relayed requests keep the base-path rewrite. |
| n/a | default 404 | unchanged | `ErrorResponse { code: "not_found", ... }`. |
| n/a | OPTIONS any | unchanged | CORS headers only for configured `allowedOrigins`. |
| WS | `/v1.0/ws` | `/v2.0/ws` | Ticket or Bearer auth, no `?apiKey=`; close 1008 on failure; event names normalized to snake_case (`server.connected` becomes `server_connected`); `error` frames use `ErrorResponse`; adds `config_changed` (endpoints, settings) per analysis section 4. |

Routes that do **not** change shape beyond casing and the path prefix: 1, 16, 18, 22, 24, 27, 28, 32, 34, 35, 36, 37,
59, 60, 61, 69, 74, 85, 86, 89, 93, 94. Every other route changes shape, path, verb, or status codes as listed.

---

## 5. AUTHENTICATION.md (single-user subset)

Mux has three principals: the local API key holder (dashboard, VS Code, CLI hub clients), the Mux Cloud relay (the
tunnel forwarder strips `Authorization`, `Cookie`, `X-Api-Key`, `X-Forwarded-For` and sets `X-Mux-Relay: cloud`,
`Core/Cloud/CloudRelayForwarder.cs:28, 160`), and "open" when no key is configured. AUTH's tenant, role, credential,
and session machinery is not applicable (section 1). What remains applicable is the security hygiene.

| # | Requirement [AUTH section] | Applies | Status | Evidence | Remediation | Breaking | Effort |
|---|---|---|---|---|---|---|---|
| AUTH-1 | Never return raw secrets; redact secret-bearing fields [Password Security; Security Best Practices #1, #3] | Mux.Server, dashboard | **Gap (S1)** | The anonymous dashboard page embeds the API key (`MuxServer.cs:380`, `DashboardPage.cs:42`, `DashboardTemplate.cs:856`). Endpoint and settings DTOs mask correctly (`apiKeySet`, `machineSecretSet`). | Stop injecting the key. The SPA shows a sign-in screen that accepts the key (FA login pattern) and stores it in `sessionStorage`; tray, desktop, and `mux serve --open` launch the browser with a single-use bootstrap code in the URL fragment that the SPA exchanges for the key via `POST /v2.0/api/auth/bootstrap` (code valid 60 s, loopback only). Relayed loads keep needing no key. | REST (dashboard bootstrap), CLI (`--open` behavior) | M (W1) |
| AUTH-2 | Constant-time comparison of shared-secret keys [Password Security; #14] | Mux.Server | Gap | `string.Equals(..., Ordinal)` in `Routes/ApiAuth.cs:29` and `Runs/WebSocketBridge.cs:345, 352`. The MCP server already does it right (`McpServer/MuxMcpServerHost.cs:150` `CryptographicOperations.FixedTimeEquals`). | Share one `SecretComparer.Equal` used by REST, WS, and MCP. | No | S (W1) |
| AUTH-3 | Browser-facing origin restrictions; reject requests where the principal cannot be determined [Header-Based Authentication; #4 by analogy] | Mux.Server | Gap | CORS `*` default (`RestServerSettings.cs:19`); no `Host` header validation (DNS rebinding); the server runs fully open when no key is set (`ApiAuth.cs:20`), and `mux serve --no-auth` exists (`Cli/Commands/ServeCommand.cs:51`). | Default `allowedOrigins` empty; validate `Host` against the bind address, `127.0.0.1`, `localhost`, and configured names; validate `Origin` on state-changing requests and on the WS upgrade; remove `--no-auth` or allow it only with an explicit `--insecure-no-auth` that also forces loopback and logs a warning every start. | CLI flags, `settings.json`, Default | M (W1) |
| AUTH-4 | Secrets not on command lines or in URLs | Mux.Cli, `/v1.0/ws` | Gap | `mux serve --api-key <value>` (`ServeCommand.cs:48`) exposes the key in process listings and shell history; WS accepts `?apiKey=` (`WebSocketBridge.cs:351`), which lands in proxy and request logs. | Accept `--api-key-file` and `MUX_REST_APIKEY`; deprecate the value form with a warning in 3.0 and remove in 4.0; WS tickets (BA-19). | CLI flags, WS | S |
| AUTH-5 | Key generation strength and format [Credential Key Generation] | Hosts | Compliant in strength, partial in format | Hosts mint `"mux_" + Guid.NewGuid().ToString("N")` (`ServeCommand.cs:82`; `Agent/AgentHost.cs:141-152`; `Desktop.Core/Services/EmbeddedServerService.cs:182-194`): 122 random bits but not a CSPRNG contract. | Generate with `RandomNumberGenerator` (32+ alphanumerics, `mux_` prefix kept). Show once in CLI output; dashboard shows last 4 characters only. | No | S |
| AUTH-6 | Rate limiting on authentication routes; 429 [Password Security; #15; Response Codes] | Mux.Server | Gap | No rate limiting anywhere in `Mux.Server` (grep `429`, `RateLimit`: none outside provider retry handling). `POST /cloud/login` forwards a password to Mux Cloud with no local throttle. | Token bucket per source address for failed key attempts (REST and WS) and for `/cloud/login`; 429 with `Retry-After`. | No (new 429) | S |
| AUTH-7 | One authentication scheme per request; mismatched duplicates rejected [Authentication] | Mux.Server | Partial | REST accepts only `Authorization: Bearer` (good). WS accepts header or query without a mismatch check. | Reject when both are present and differ; tickets replace the query. | No | S |
| AUTH-8 | Accounting: durable audit of auth failures, denials, privileged control-plane events [Accounting And Audit; #9, #13] | Mux.Server, Mux.Core | Gap | No audit stream. Security-relevant events today: 401s (logged as a line only), relay-policy 403 on approve (`ChatRoutes.cs:170`), settings changes, cloud login/logout/sign-out, remote tool approvals, API key rotation. | SQLite `audit` table in `requests.db` with the AUTH field subset that applies (record id `aud_`, created UTC, event type, request/correlation/trace id, principal, `isRelayed`, method, path, source address, result, reason, status). Persist denials and control-plane changes unconditionally; permitted data-plane traffic goes to request history. Routes in section 4.3. | No (additive) | M (W4) |
| AUTH-9 | Authorization failure body (`reason`, `requiredPermission`, `requestType`) [Authorization Failure Response] | Relay policy | Gap | 403 on remote approval returns `ApiError("Forbidden", ...)`. | Use the AUTH body for the relay policy denials. | REST, WS | S |
| AUTH-10 | Static operation mapping per request type [Operation Scope Mapping] | Relay policy | Partial | `Core/Cloud/CloudRoutePolicy.cs` decides interactive-tool behavior for relayed calls, but there is no single table classifying every route as Read, Write, Execute, Admin. | A `RouteOperationMap` built from the v2 route registration (each route declares its operation). It feeds audit, request history labels, OpenAPI, and the remote-approval policy, and keeps the parity rule visible: the relay may not mask or rewrite, only `cloud.allowRemoteToolApproval` restricts. | No | S |
| AUTH-11 | Request ID, correlation ID, trace ID in logs and audit [#10; HTTP Headers `x-request`] | Mux.Server | Partial | Logs carry the trace id via a stand-in Activity (`MuxServer.cs:282-292`); no request id header. | Echo or mint `x-request-id` per request, include it in `ErrorResponse.requestId`, logs, audit, and request history. | No (additive header) | S |
| AUTH-12 | Auth metrics (`auth_requests_total`, `authz_denials_total`) [Observability] | Mux.Server | Gap | None in `MuxTelemetry`; Watson's `watson.auth.requests` stays empty because Mux does not use the `AuthenticateRequest` hook. | Moving to the hook lights up Watson's counters; add `mux_auth_requests_total{scheme, result}` and `mux_authz_denials_total{reason}` (bounded labels). | No | S |
| AUTH-13 | Server re-enforces every check; client-side gating is UI only [#16] | All clients | Compliant | Approve gating is enforced server-side (`ChatRoutes.cs:170, 555`, `WebSocketBridge.cs:194`) as well as hidden in the dashboard. | Keep; add `GET /v2.0/api/auth/context` so UIs do not reimplement the policy. | No | n/a |
| AUTH-14 | Password-equivalent material only over TLS, only on approved routes [Header-Based Authentication] | `/cloud/login` | Partial | The Mux Cloud account password crosses loopback HTTP to the local hub, then HTTPS to Mux Cloud (`Core/Cloud/CloudAccountService.cs:50-80`); never stored. Loopback plaintext is acceptable; a non-loopback bind is not. | Refuse `/cloud/login` when the request did not arrive on a loopback interface and TLS is off. | No | S |
| AUTH-15 | Session tokens, revocation, tenants, roles, RBAC, effective permissions, admin bypass, account hierarchy, signed requests | | N/A | Single principal (section 1) | Document in `docs/REST_API.md` "Security model". | | |

---

## 6. BACKEND_TEST_ARCHITECTURE.md

| # | Requirement [BTA section] | Applies | Status | Evidence | Remediation | Breaking | Effort |
|---|---|---|---|---|---|---|---|
| BTA-1 | `Test.Shared` (Touchstone.Core only) and `Test.Automated` (Touchstone.Cli) [Project Structure, NuGet Packages] | Tests | Compliant | `src/Test.Shared/Test.Shared.csproj:10` Touchstone.Core 1.1.0; `src/Test.Automated/Test.Automated.csproj:12` Touchstone.Cli 1.1.0 (1.x is additive over the 1.0.0 baseline). Test.Shared references Mux projects only, no third-party test packages. | | | |
| BTA-2 | Test.Shared targets `net8.0;net10.0`, `ImplicitUsings` disabled, `Nullable` enabled [Test.Shared.csproj] | Test.Shared | Gap (small) | Inherits `ImplicitUsings enable` from `src/Directory.Build.props:5`; Test.Automated, Test.Xunit, Test.Nunit set `disable`. | Set `disable` in Test.Shared (or globally, CS-1). | No | S |
| BTA-3 | `ITestSuiteProvider` suites class with a static `All` returning fresh descriptors including every suite [Defining Test Suites] | Test.Shared | Compliant | `src/Test.Shared/MuxSuites.cs` (193 `Create()` entries across 194 suite files). | Add a test that every suite file is registered (one file can be missed today). | No | S |
| BTA-4 | No console output in Test.Shared [Testing Philosophy #3] | Test.Shared | Gap (small) | 6 `Console.Write*` occurrences (grep). | Remove or route through the case's output. | No | S |
| BTA-5 | Assertions throw specific exceptions [Key Rules] | Test.Shared | Gap (small) | 1 `throw new Exception(` (grep). | Replace. | No | S |
| BTA-6 | Skips only via `skipReason` naming a tracking issue in CI [Key Rules; CI Rules #3] | Test.Shared | Partial | 60 skip sites; most are environmental (`pwsh is not on PATH`, `BackgroundProcessSuite.cs:401`), but permanent placeholders exist without an issue: `MultiEditSuite.cs:31` ("Integration placeholder"), `McpIntegrationSuite.cs:31` ("Requires a live MCP server"). | Delete placeholders or point them at issues; make CI install `pwsh` and Python so environmental skips do not hide cases on hosted runners. | No | S |
| BTA-7 | In-process servers bind and target `127.0.0.1` [Testing Philosophy #6] | Tests | Partial | 74 `localhost` lines in Test.Shared. | Replace. | No | S |
| BTA-8 | Framework hosts: Test.Xunit3 for new projects; Test.Xunit2 only when stuck on v2, named so [Project Structure] | Test.Xunit | Gap | `src/Test.Xunit/Test.Xunit.csproj:23-24`: Touchstone.Xunit2Adapter with xunit 2.9.3, project named `Test.Xunit`. | Migrate to xUnit v3 and rename `Test.Xunit3` (Mux Cloud already did). | No | M |
| BTA-9 | Suite and case identities [Run Semantics > Identities] | Test.Shared | Compliant (sampled) | PascalCase case ids (`I18nCatalogsSuite.cs:42, 49`). | | | |
| BTA-10 | CI triggers: `push` with no branch filter, plus `pull_request` [CI Rules #1] | CI | Gap | `ci.yml:8-10` pushes on `main` and `feature/**` only, no `pull_request`; `vscode-extension.yml:8-13` path-filtered and push on `main` only. | `on: [push, pull_request]` with no filters for both workflows. | No | S |
| BTA-11 | Every test project in CI: Test.Automated per TFM, every host, Test.Aot, every SDK harness [CI Rules #2] | CI | Partial | Console runner per TFM and xUnit/NUnit hosts run (`ci.yml:55, 96, 100`). Missing: `sdk/python/tests`, VS Code tests on non-`main` branches, any dashboard frontend tests (none exist). | Add jobs for the Python harness and, after W6, the dashboard (vitest, i18n checks, Playwright). | No | S |
| BTA-12 | No hidden exclusions (`--suite`, `--tag`, filters) [CI Rules #3] | CI | Gap | The Docker job runs `--suite DockerServices --docker` on `main` only (`ci.yml:107, 121`); the regular runner does not run those cases (they need `--docker`). | Run the Docker suite on every push and PR on `ubuntu-latest` as its own required job (no `if: main`). The `--suite` split is allowed for splitting work when the full set still runs on every commit; state that in the workflow. | No | S |
| BTA-13 | Fail on any failure; required checks on `main` [CI Rules #4, What a Passing Commit Shows] | CI | Not verifiable | Branch protection settings are outside the repository. | Owner confirms required checks per job and OS after W9. | No | S |
| BTA-14 | Upload JSON results with `if: always()` per OS and job [CI Rules #5] | CI | Partial | Console runner and Docker jobs upload (`ci.yml:65-71, 127-133`); the xUnit/NUnit adapter job uploads nothing. | Add TRX or JSON uploads for the adapters. | No | S |
| BTA-15 | Three-OS matrix (required for AOT projects; "should" for projects that ship to Windows and macOS) [CI Rules #6] | CI | Gap | Matrix is `ubuntu-latest, windows-latest` (`ci.yml:27, 79`). Mux ships macOS installers, tray, and desktop (`release.yml:80, 175, 305`). | Add `macos-latest` to both test matrices. | No | S |
| BTA-16 | AOT decision recorded; Test.Aot when supported [Test.Aot > When a Project Is AOT Capable] | Repo | Gap | No `IsAotCompatible`, `PublishAot`, or `IsTrimmable` in any project; no README heading. Mux.Core uses reflection JSON, Playwright, and Avalonia (desktop), so "Not supported" is the honest answer for 3.0. | README `AOT support: Not supported` with reasons; Test.Aot not required. | No | S |
| BTA-17 | Exit codes 0/1/2/3 [Exit Codes] | Test.Automated | Compliant | Touchstone ConsoleRunner | | | |
| BTA-18 | Every route covered by route tests [BA > Required Test Layers; SUT regression rule] | Tests | Partial | No coverage of `PUT`/`DELETE /endpoints`; no per-route ledger. | See BA-34. | No | L |
| BTA-19 | Frontend tests in CI on every push and PR [FA > Testing requirements; I18N > Testing, CI] | Dashboard, VS Code | Gap (dashboard), partial (VS Code) | Dashboard: none. VS Code: lint, i18n check, unit, integration in its workflow (`vscode-extension.yml:33-41`), path-filtered. | W6 adds vitest, i18n checks, Playwright; W9 removes path filters. | No | inside W6/W9 |

---

## 7. FRONTEND_ARCHITECTURE.md

Applies fully to the web dashboard. Applies partially to the VS Code webviews (chat and usage panel live inside
VS Code's webview sandbox; React is optional there, but the API client, i18n, and formatter rules apply). Not
applicable to the Avalonia desktop app or the TUI.

| # | Requirement [FA section] | Applies | Status | Evidence | Remediation | Breaking | Effort |
|---|---|---|---|---|---|---|---|
| FA-1 | React 19, Vite 6, React Router 7, `fetch` behind one `ApiClient`, no axios, no chart library [Technology Stack] | Dashboard | Gap | Vanilla JavaScript in a C# raw string (`DashboardTemplate.cs:548-3381`); single `api()` helper (`:1177-1180`) plus a raw `fetch` for SSE (`:1667`, acceptable for streaming). Charts are hand-rolled SVG (compliant). | Rewrite as `dashboard/` (TypeScript, matching Mux Cloud) with the FA stack (section 7.1). | No (UI only; consumes v2 REST) | XL (W6) |
| FA-2 | Project structure `dashboard/src/{views,components,context,hooks,utils,i18n}` [Project Structure] | Dashboard | Gap | Single file. | As above. | No | inside W6 |
| FA-3 | Login, `AuthContext`, protected routes, logout [State Management, Login Component, Protected Route Pattern] | Dashboard | Gap | No login; the key arrives in the HTML; no logout. | Sign-in with API key or bootstrap code (AUTH-1); logout clears `sessionStorage`. | No | inside W6 |
| FA-4 | Feature pages: Home with activity chart, Request History with modal, API Explorer driven by `/openapi.json` [Dashboard Feature Pages] | Dashboard | Partial | Home exists with KPIs and the External services card; no Request History (no backend), no API Explorer (Swagger UI at `/swagger` is not the dashboard explorer). | Build both on the v2 routes. | No | inside W6 |
| FA-5 | i18n foundation: `src/i18n/index.js`, `localeRegistry.js`, `resources.js`, `formatters.js`, `LanguageSelector`, `lang`/`dir`, persistence [Internationalization > Required runtime foundation] | Dashboard | Partial | Custom runtime: inline packs (`:859-1137`), `t()` (`:1139`), `setLocale` with `localStorage` `mux.lang` (`:1137, 1165`), `lang`/`dir` set (`:1162`), selector in topbar (`:590`). No i18next, no registry with fallback metadata, no formatter layer (17 `toLocale*` calls, 1 `Intl` use, hand-built relative time at `:2067`). | i18next with the Mux Cloud catalog layout (section 7.1). | No | inside W6/W7 |
| FA-6 | Styling with CSS variables, light and dark [Styling] | Dashboard | Compliant | Token sets and `[data-theme="dark"]` (`:35, 247, 480`), palettes shared with terminal and desktop (`:3171`). | Port tokens and palettes. | No | inside W6 |
| FA-7 | Vite config and package scripts (dev, lint, test, build) [Build Configuration] | Dashboard | Gap | None. | Add; embed the build into `Mux.Server` as resources (FA Docker/nginx is N/A). | No | inside W6 |
| FA-8 | Error handling and normalized API errors [Error Handling] | Dashboard | Partial | `api()` throws on non-2xx; toasts show messages. | `ApiError` normalized from `ErrorResponse` with `requestId`. | No | inside W6 |
| FA-9 | Testing: locale persistence, `lang`/`dir`, formatters with explicit locale, pseudo-locale smoke over nav, tables, modals, charts, API Explorer [Internationalization > Testing requirements] | Dashboard | Gap | No frontend tests. `I18nCatalogsSuite` only checks the generated C# catalogs. | vitest plus Playwright; runs in CI (BTA-19). | No | inside W6 |
| FA-10 | Responsive evaluation at 1280, 768, 390 [Responsive layout and control evaluation] | Dashboard | Partial | Breakpoints at 1180, 900, 820, 480 (`:115-119, 243-244, 464, 523-541`); no recorded verification. | Playwright screenshots in CI. | No | inside W6 |
| FA-11 | VS Code webviews use the shared client and i18n rules | VS Code | Partial | `src/Mux.VSCode/src/api/ApiClient.ts` is a separate client; `UsagePanel.ts` embeds about 660 lines of webview JavaScript in a template string (analysis 7.1 item 11). | Consume `sdk/typescript`; move webview script to static assets. | No | M |

### 7.1 Dashboard rewrite assessment and sharing with Mux Cloud

**What exists.** 14 views (home, chat, endpoints, MCP servers, prompts, subagents, hooks, commands, keybindings,
skills, usage, pricing, sessions, settings) plus a setup wizard, palette editor, Mux Cloud panel, streaming chat with
approvals, ask-user, attachments and task plans, and a usage analytics page with SVG charts and a heatmap (about 600
lines). The shared grid (`gridState`, `gridBar`, `wireTable`, `DashboardTemplate.cs:1993-2064, 3326-3337`) already
gives above-table pagination, page sizes 10/25/50/100, column picker, sortable headers with `aria-sort`, row menus
(Edit, Duplicate, View JSON, Delete), row-click-to-edit, and a custom `confirmModal` (`:1946`). No `alert`, `confirm`,
or `prompt` calls exist. The rewrite therefore ports proven behavior rather than inventing it.

**What a compliant rewrite involves.**

1. Foundation: `dashboard/` with React 19, Vite, React Router 7, TypeScript, ESLint/Prettier; shell (grouped sidebar,
   topbar with server URL, auth mode, relay state, health, theme, language, GitHub link, logout); sign-in; `ApiClient`
   over `sdk/typescript`; i18n runtime; tokens and palettes. Vite `base: './'` plus a runtime base path read from a
   `<meta>` tag so the relayed iframe under `/m/{machineId}/dashboard` keeps working (today `__MUX_BASE_PATH__`,
   `DashboardPage.cs:43`).
2. Shared components (DataTable, Pager, ActionMenu with portal, Modal, ConfirmModal, JsonViewerModal, CopyButton,
   Badges, Kpi, ActivityChart, CodeBlock, PasswordInput, LanguageSelector, ThemeToggle, Toasts, ErrorBanner).
3. Pages: the 14 existing views on v2 routes with server paging; new Request History, API Explorer (OpenAPI-driven),
   Audit, Runs, Processes, Worktrees, Memory, Skill packs, Server Info; Settings with field metadata and Restart.
4. Chat: SSE client for the v2 event stream, approvals, ask-user, task plans, attachments, slash completion (today
   injected as `__SLASH_COMPLETION_JS__`, `DashboardPage.cs:48`).
5. Usage analytics port (charts, heatmap, drill-down) as SVG components.
6. Build integration: Node build before `Mux.Server` packs the output as embedded resources; a static file handler
   with content types and cache headers; CI and `Mux.Publisher` gain a Node step. Remove `DashboardTemplate.cs`,
   `DashboardPage.cs`, and `tools/i18n/dashboard-keys.js` coupling; desktop catalog generation reads the new
   catalog source instead.
7. Tests: vitest and Testing Library (routing, sign-in, tables, empty and error states, locale persistence,
   formatters), Playwright visual QA at 1280/768/390 in light and dark, pseudo-locale smoke; route inventory and
   handoff per DSU.

Estimate: XL, about 6 to 10 engineer-weeks without reuse; reuse from Mux Cloud saves roughly a quarter.

**What can be shared with `~/Code/MuxCloud/src/MuxCloud.Dashboard`.** That dashboard is TypeScript React 19.3,
Vite, `react-router` 7.18, i18next 27 with `react-i18next` and the browser language detector, vitest, Playwright, and
already has most of the component list above (`src/components/`: `ActionMenu`, `ActivityChart`, `Badges`,
`CodeBlock`, `ConfirmModal`, `CopyButton`, `DataTable`, `JsonViewerModal`, `Kpi`, `LanguageSelector`, `Modal`,
`Pager`, `PasswordInput`, `Shell`, `ThemeToggle`, about 1,900 lines), hooks (`usePaged`, `useDebounced`,
`usePersistentState`), and an i18n catalog in TypeScript modules with 12 locales including `ja` plus `pseudo.ts`
(`src/i18n/catalog/`). Its `sharing.config.cjs` already defines host-agnostic shared folders for the mobile app.

- **API client: share, and move ownership to Mux.** Four TypeScript clients for the mux API exist today (dashboard
  `api()`, VS Code `ApiClient.ts`, Mux Cloud mobile `relay/muxApi.ts` with hand-written PascalCase types in
  `types/mux.ts`, Mux Cloud dashboard `api/relay.ts`). Put one host-agnostic client and its types in the Mux repo as
  `sdk/typescript` (satisfies RR-7), generated or checked against `/openapi.json`, published as an npm package. The
  mux dashboard, the VS Code extension, and both Mux Cloud clients consume it. This is the single biggest risk
  reducer for the v2 contract change.
- **Components: copy first, extract later.** The two repos release independently, so a shared UI package adds
  publish friction. Copy the Mux Cloud components into `dashboard/src/components` at the start of W6 with a header
  naming the source, and extract a `@latticeai/ui` package only if drift becomes a maintenance cost.
- **i18n catalogs: share the format and runtime, keep separate namespaces.** Adopt Mux Cloud's catalog module
  format, locale registry, and pseudo-locale generator. Mux owns the `mux` namespace; Mux Cloud's mobile app can
  import the `mux` namespace for screens that render relayed mux data, which removes duplicate translations.
- **Do not merge the dashboards.** The mux dashboard must run with no cloud and inside the relay iframe; the Mux
  Cloud dashboard keeps embedding it.

---

## 8. DASHBOARD_STYLE_AND_USABILITY.md

Applies to the web dashboard. Accessibility, confirm-before-destroy, theme, and empty/error-state rules also apply
partially to the desktop app and VS Code webviews (rows DSU-15 and DSU-16).

| # | Requirement [DSU section] | Status | Evidence | Remediation | Breaking | Effort |
|---|---|---|---|---|---|---|
| DSU-1 | Route inventory before coding; handoff with references, gaps, QA [Route Inventory, Handoff Requirements] | Gap | None recorded. | Write the inventory as the first W6 deliverable (rows for every page in 7.1). | No | S |
| DSU-2 | Shell: grouped sidebar, topbar with server/identity/health/repo/theme/language/logout [Shell Layout, Header Requirements] | Partial | Nav groups Home, Configuration, Observability, System with `aria-label` (`DashboardTemplate.cs:553-573`); topbar has hamburger, language, GitHub, Discord, palette (`:581-609`). No logout, no auth/principal chip, no relay indicator in the shell. | Add auth-mode and relay chips, health dot, logout. | No | inside W6 |
| DSU-3 | Home: 4 to 8 KPIs, health, activity chart with range, recent failures, CTAs, External services card low on the page [Home and Overview Pages; Observability] | Partial | `GET /overview` drives counts, notices, recent sessions, External services card (`TELEMETRY.md:347` notes it exists on the web dashboard). Activity chart and failure list are on the Usage page rather than Home. | Add a usage activity chart and recent failures to Home. | No | inside W6 |
| DSU-4 | Reusable table: sorting, column filters, Select Columns with pinned columns, above-table pagination with total, range, page size, first/prev/jump/next/last, refresh; backend paging/filtering when available [Data Tables] | Partial | Grid has all controls client-side (`:1993-2052`), "Showing {a}-{b} of {n}". Paging and filtering are local because the API returns full lists (BA-31); local filtering is not labeled as such. | Server paging, sorting, and filters on v2. | No | inside W6 |
| DSU-5 | Row actions: View, Edit, View JSON, Duplicate, Delete; row click opens edit; menus portal above overflow [Row Actions] | Partial | Menus have Edit, Duplicate, View JSON, Delete (`:3326-3337`) and row click edits; no separate "View" for most resources; endpoint Duplicate loses secrets (analysis 1.3). | Add View; duplicate via the server route. | No | inside W6 |
| DSU-6 | Bulk actions with selection bar and confirm [Bulk Actions] | Partial | "Delete selected" exists for sessions (`label:"Delete selected"`); other tables lack selection. | Bulk delete where the v2 API offers it. | No | inside W6 |
| DSU-7 | Purpose-built modals, custom confirm, ESC/backdrop close, focus trap, size variants, password reveal [Forms, Modals] | Partial | Custom `openModal`/`confirmModal` (`:1936-1946`), ESC closes (`:3291`), password reveal (`:1150`). No focus trap found. | Focus trap and size variants in the shared Modal. | No | inside W6 |
| DSU-8 | Copy-to-clipboard component used consistently [Copy-to-Clipboard Controls] | Partial | `copyText` (`:2062`) and `copyMsg` (`:1318`) are two patterns. | One CopyButton. | No | inside W6 |
| DSU-9 | Setup wizard, relaunchable, persisted dismissal [Setup, Onboarding] | Compliant | `maybeStartWizard`, `wizStepEndpoint` (`:2156-2219`). Guided tour absent. | Port; add an optional tour. | No | inside W6 |
| DSU-10 | Settings page: form, sections, masked secrets, restart-required badges, Restart Server with confirm, env-overridden read-only, permission gating [Settings Page] | Partial | Form-based settings with restart-required badges and masked secrets (`:1816-1904`). No restart action, no env-overridden indicators, no per-field server errors. | Needs BA-26. | No | inside W4/W6 |
| DSU-11 | Request History page with KPIs, chart, filters, table, inspector modal [Request History Page Requirements] | Gap | No backend (BA-27). | Build on W4 routes. | No | inside W6 |
| DSU-12 | API Explorer driven by `/openapi.json` [API Explorer Requirements] | Gap | Swagger UI exists at `/swagger` outside the dashboard. | Dashboard API Explorer (Mux Cloud has none to copy; Armada, Hydra per EX). | No | M |
| DSU-13 | Auth and session UX: branded login, local default credentials shown, logout [Authentication and Session UX] | Gap | No login. | AUTH-1 and FA-3. | No | inside W6 |
| DSU-14 | Responsive at 1280/768/390, no body-level horizontal scroll; mandatory visual QA with Playwright in light and dark [Responsive Behavior, Mandatory Visual QA] | Gap (verification) | Breakpoints exist; nothing recorded. | Playwright suite (FA-9). | No | M |
| DSU-15 | Accessibility: landmarks, `aria-label` on icon buttons, focus, table header scopes, color plus text, reduced motion [Accessibility] | Partial (dashboard), gap (desktop) | Dashboard: `<nav aria-label>`, `<main>`, `<header>` (`:553-581`), `th scope="col"` with `aria-sort` (`:2031`), reduced motion (`:353`). Desktop: only 5 `AutomationProperties` uses in `Mux.Desktop` (grep), so most controls have no accessible names. | Keep in the rewrite; add AutomationProperties names across desktop windows. | No | M (desktop) |
| DSU-16 | Loading, empty (product-specific), error-with-retry states; partial failure on Home [Error, Empty, and Loading States] | Partial | Grids support an empty message; page-level error-with-retry is inconsistent. | Shared state components. | No | inside W6 |
| DSU-17 | Auto-refresh paused while modals are open; WebSocket updates with polling fallback [Observability and Diagnostics] | Partial | Cloud panel polls every 5 s (`:1874`); sessions use `sessions_changed` over WS; endpoints and settings have no change event (analysis section 4). | `config_changed` WS event (W5). | No | inside W5/W6 |
| DSU-18 | i18n: language selector, translatable copy, pseudo-locale testing [Internationalization and Copy] | Partial | Selector present; about 220 hard-coded English strings (100 `label`/`tip`/`h` literals and 123 `title` attributes by grep, e.g. `:1755` "Auto-approve in", `:2291` "Keep these placeholders"). | W7. | No | inside W7 |
| DSU-19 | Docker image rebuilt when dashboard changes [Acceptance Criteria] | N/A | No dashboard container; the equivalent is rebuilding `Mux.Server` with the embedded assets. | | | |

---

## 9. I18N.md

| # | Requirement [I18N section] | Surface | Status | Evidence | Remediation | Breaking | Effort |
|---|---|---|---|---|---|---|---|
| I18N-1 | Every user-visible and accessibility string through the i18n layer [Best Practices; Functional Requirements] | Dashboard | Partial | 321 `t()` keys and 91 `data-i18n` attributes, but about 220 hard-coded literals (DSU-18). | Extract during W6; CI check for new literals. | No | inside W6/W7 |
| I18N-2 | Same | Desktop | Mostly compliant | 691 `Localizer.T` calls; a few literals (`Desktop/Views/AskUserDialog.cs:55, 58`, `PlanReviewDialog.cs:35, 40`). | Extract. | No | S |
| I18N-3 | Same | VS Code | Partial | `vscode.l10n.t('Base URL')` style (`src/manage/actions.ts:143`): VS Code's convention uses English source strings as keys, which conflicts with "stable keys, not English sentences". | Document the VS Code convention as an accepted exception (the platform's bundle format requires it) and keep the completeness check. | No | S |
| I18N-4 | Same | TUI | Gap | English literals throughout `Mux.Cli/App/*.cs` (7,726-line `MuxTuiApp.cs` and the modals). | Move `Localizer`, `LocaleRegistry`, and `LocaleFormatters` from `Mux.Desktop.Core/I18n` into Mux.Core (or a new `Mux.Localization` library) so the TUI can use the same catalogs; extract TUI strings into a `tui` namespace; respect `LANG`/`LC_ALL` and a `settings.json` `locale` value. | `settings.json` (additive `locale`) | L |
| I18N-5 | Same | CLI | Gap (documentation) | Help and command output are English; `mux print --output-format jsonl` is a machine contract. | Document the CLI as an intentional exception (I18N > 8 Documentation And Governance): machine outputs, flags, and exit codes stay English; human help may localize later. | No | S |
| I18N-6 | Locale baseline of 12 including `ja`, plus expansion and RTL pseudo-locales [Recommended Target Languages; Locale Policy] | Dashboard, desktop | Gap | Dashboard and desktop ship 11 (no `ja`): `Desktop.Core/I18n/LocaleRegistry.cs:28-38`, `DashboardTemplate.cs:859`. VS Code ships `ja` in `l10n/bundle.l10n.ja.json` and `package.nls.ja.json`, and `qps-ploc` only for `package.nls`. Mux Cloud ships 12 plus `pseudo.ts`. | Add `ja` everywhere; add expansion and RTL pseudo-locales generated from English. | No | M |
| I18N-7 | Real i18n framework (i18next for React); non-React surfaces consume the same catalogs [Technical Requirements] | All | Partial | Dashboard: custom runtime. Desktop: catalogs generated from the dashboard packs by `tools/i18n/gen.js` (good, one source). VS Code: separate bundles. TUI: none. | One catalog source in the Mux repo (`dashboard/src/i18n/catalog`), generators for desktop C#, TUI resources, and VS Code `bundle.l10n` keys where strings overlap. | No | L |
| I18N-8 | Locale resolution order: explicit, persisted, profile, browser, fallback [Locale Policy] | Dashboard | Partial | Persisted `mux.lang` else `en` (`:1137`); browser preference skipped. | i18next detector order. | No | inside W6 |
| I18N-9 | Server-authored text: stable codes localized by the client; no raw enums as display text; persist semantic payloads [Technical Requirements; 4 Dynamic Data] | Mux.Server, Mux.Core | Gap | Error codes are ad hoc PascalCase with English messages (BA-23); overview `Notices` are English sentences; `Core/Cloud/CloudStatusText.cs` renders status text in the library; WS uses different codes. Strategy undocumented. | Stable snake_case codes plus params in `ErrorResponse`, notices, cloud status, and SSE/WS errors; clients localize by code; English `message` kept as a fallback for scripts; document the strategy in `docs/REST_API.md`. | REST, WS | M |
| I18N-10 | Shared locale-aware formatters with explicit locale; `Intl.ListFormat`; no hand-built relative time or units [Formatting Requirements; 5 Formatting Migration] | Dashboard, desktop, TUI | Partial | Desktop compliant (`Desktop.Core/I18n/LocaleFormatters.cs:26-178`: numbers, dates, percent, bytes, duration, relative time with `CultureInfo`). Dashboard: 17 `toLocale*`, 1 `Intl`, `fmtWhen` builds "m ago" (`:2067`), `join(", ")` lists (`:2291, 2302, 2429`), "Auto-approve in ...s" (`:1755`). TUI: English formatting. | `formatters.ts` in the dashboard; reuse `LocaleFormatters` in the TUI. | No | inside W6/W7 |
| I18N-11 | `lang`/`dir` sync; layout survives expansion, CJK, RTL [UX, Accessibility, And Layout; 6 Styling] | Dashboard, desktop | Partial | Dashboard sets `lang`/`dir` (`:1162`); desktop supports RTL for `ar`. No pseudo-locale validation recorded. | Playwright pseudo-locale smoke. | No | inside W6 |
| I18N-12 | CI: missing keys, orphaned keys, new hard-coded strings, pseudo-locale coverage, smoke across en, Romance, CJK, RTL [Testing, CI, And Workflow] | All | Partial | `I18nCatalogsSuite` runs `gen.js --check` (generator drift, `Test.Shared/Suites/I18nCatalogsSuite.cs:42, 49`); VS Code `scripts/i18n-check.mjs` checks manifest keys and locale drift. No hard-coded-string detection anywhere; no pseudo-locale runs. | Add a literal detector for TSX and C# UI files, orphan checks for every catalog, and pseudo-locale runs to CI. | No | M |
| I18N-13 | Glossary, key naming conventions, translator notes, how to add a locale [8 Documentation And Governance] | Docs | Gap | No glossary or i18n guide found (grep "glossary" in docs, tools, CONTRIBUTING: none). | `docs/I18N.md` with glossary, key conventions, exceptions (product names, CLI), and the add-a-locale steps. | No | S |
| I18N-14 | Translation files UTF-8 with corruption checks; no em-dashes in authored source | Catalogs | Partial | `DesktopStrings.cs` carries 115 em-dashes and 11 `http://localhost` strings from `tools/i18n/desktop-i18n.js`. | Fix the source, regenerate, add the em-dash CI gate (CS-33). | No | S |

---

## 10. TELEMETRY_REQUIREMENTS.md

| # | Requirement [TEL section] | Applies | Status | Evidence | Remediation | Breaking | Effort |
|---|---|---|---|---|---|---|---|
| TEL-1 | Watson 7.1+ telemetry enabled and a collector subscribed to `Watson` [Principles #1; Enabling and collecting] | Mux.Server, hosts | Compliant | `MuxServer.cs:165-168`; `ObservabilityShared/MuxObservabilityHost.cs:248-249` subscribes `Watson` and `Mux` through Radiant; export off by default with documented reasons (`TELEMETRY.md:36-38`). | | | |
| TEL-2 | App meter and spans on every major path, service operation, pipeline stage, outbound integration [Application-Level Instrumentation; What Must Be Instrumented] | Mux.Core | Partial | Instrumented: agent runs and stages, tools, approvals, subagents, LLM, integrations (llm, mcp, web_search, git, hook), jobs, write lease, usage pipeline, sessions, runs, checkpoints, config gauges (`Core/Observability/MuxTelemetry.cs`; call sites in 14 files). **Not instrumented:** the whole `Core/Cloud` tunnel (`CloudTunnelClient`, `CloudRelayForwarder`, `CloudWsChannel`, `CloudEnrollmentClient`, `CloudAccountService`): no connection-state gauge, reconnect counter by reason, relayed request counter and latency, or WS channel gauge. Also missing: `mux mcp serve` inbound tool calls (`MuxMcpServerHost`), settings and config writes, memory store, skill-pack install. | Add `mux.cloud.tunnel.state` (gauge), `mux.cloud.tunnel.connects{outcome, reason}`, `mux.cloud.relay.requests{outcome}` and `.duration`, `mux.cloud.ws_channels.active`, `mux.mcp_server.calls{tool, outcome}` (tool names are a fixed set of 8), `mux.config.writes{file, outcome}`; spans for each. | No | M (W11) |
| TEL-3 | Metric names prefixed with the product; low-cardinality labels; no ids or secrets [Metric and Trace Conventions; Production and Security Notes] | Mux.Core | Compliant | All families `mux_*` (`TELEMETRY.md:153-221`); labels bounded (built-in tool names, adapter enum, git subcommand, hook event); PostRouting logs path without query to avoid ids and tokens (`MuxServer.cs:294`). | Keep the rule for the new families (no machine ids or reason free text). | No | n/a |
| TEL-4 | Span naming and explicit status on caught failures | Mux.Core | Compliant | `TELEMETRY.md:231-260` spans catalog. | | | |
| TEL-5 | Instrumentation is best-effort | Mux.Core, Mux.Server | Compliant | Best-effort catches around logging and telemetry (`MuxServer.cs:297`). | | | |
| TEL-6 | Observability stack in `compose.yaml` (Prometheus, Tempo, Grafana, Loki), pinned images, healthchecks | docker/ | Compliant (healthcheck caveat in RR-11) | `docker/compose.yaml:26-126`, pinned versions (`tempo:2.6.1`, `loki:3.2.1`, `prometheus:v3.5.4`, `grafana-oss:13.0.2`, collector `0.109.0`). | | | |
| TEL-7 | Grafana as code, split by domain in a product folder, JSON in `assets/grafana` [Grafana Provisioning] | assets/grafana | Compliant (one domain missing) | `mux-overview`, `mux-http`, `mux-agent`, `mux-llm`, `mux-integrations`, `mux-jobs` JSON; provisioning in `docker/grafana/provisioning`. | Add `mux-cloud.json` for TEL-2; an auth panel on HTTP after AUTH-12. | No | S |
| TEL-8 | External services card on the dashboard home with URLs and default credentials [The External Services Card] | Dashboard | Compliant (web), gap (desktop, VS Code) | Web dashboard card; `TELEMETRY.md:347` lists desktop and VS Code as known gaps. | Port to the React Home; desktop optional (the desktop is not an operator console). | No | S |
| TEL-9 | Logs to Loki for background work, trace-correlated | Hosts | Partial | Hosts export logs with trace ids; the desktop's in-process logs are not exported (`TELEMETRY.md` Known gaps). | Export desktop logs through the same host. | No | S |
| TEL-10 | Telemetry knobs default to `127.0.0.1` | Settings | Compliant | `Core/Models/ObservabilitySettings.cs:26, 99` `http://127.0.0.1:4317`. | | | |
| TEL-11 | Auth metrics [AUTH > Observability] | Mux.Server | Gap | See AUTH-12. | | No | S |

---

## 11. INSTALLERS.md

INS largely documents Mux's own release machinery, so most rows comply.

| # | Requirement [INS section] | Status | Evidence | Remediation | Breaking | Effort |
|---|---|---|---|---|---|---|
| INS-1 | Six RIDs, Windows exe and zip, macOS pkg and dmg, Linux deb, rpm, AppImage, tar.gz, one `SHA256SUMS` [The asset matrix] | Compliant | `publisher.json:25` RIDs; `release.yml:113-121, 214-257, 281`. INS's remark that "Mux ships only a .dmg" (INS line 85) is stale: `release.yml:214-217` builds and installs `mux-$V-osx-arm64.pkg`. | Tell the owner the INS text is stale (requirements change is the owner's). | No | S |
| INS-2 | Publisher app inside a CI matrix, build scripts, `installers/` output layout [Required architecture; Build scripts] | Compliant | `src/Mux.Publisher`, `build-installers.sh/.bat`, `installers/<version>/` (ignored). | | | |
| INS-3 | Release page: title `<App> <version>`, Installing section first, checksums, Latest badge [What a finished release looks like; Writing the release page] | Compliant | `.github/release-install-notes.md`, `release.yml:13-20`. | | | |
| INS-4 | Unsigned-build prompts documented everywhere users look [Unsigned builds] | Compliant (sampled) | `INSTALL.md`, release notes template. | | | |
| INS-5 | Releasing steps: [HUMAN] version choice, changelog `## [x.y.z]`, dry run, tag `v` + version [Releasing a version] | Compliant | `CHANGELOG.md:6-8`, `release.yml:16` dry run. | v3.0.0 is the owner's call (VER). | | |
| INS-6 | VS Code listing: README, CHANGELOG, LICENSE, icon, `displayName`, `description`, `categories`, `keywords`, `homepage`, `bugs`, `repository.directory` [The listing] | Partial | `src/Mux.VSCode/package.json`: `homepage` and `bugs` absent (node check printed `undefined undefined`); `description` contains an em-dash. | Add both fields; fix the description. | No | S |
| INS-7 | VS Code versions: one written scheme per extension [Versions] | Partial | Extension is `2.0.0` while the product is `2.1.0`; INS says Mux versions the extension independently, but the scheme should be written in the repository. | State the scheme in `PUBLISH_VSCODE.md` (owner decides whether v3 aligns). | No | S |
| INS-8 | Publishing workflow to Marketplace and Open VSX with `VSCE_PAT`/`OVSX_PAT` [Publishing workflow] | Compliant | `.github/workflows/vscode-extension.yml:56-75`. | | | |
| INS-9 | Installer smoke tests in the release workflow | Compliant | `release.yml:214-257` installs pkg, dmg, deb, rpm, AppImage and runs `mux --version`. | Add a `mux serve` health probe on `127.0.0.1` to the smoke step so v2 contract regressions surface at release. | No | S |
| INS-10 | Mobile, App Store, Play sections | N/A | No Mux mobile app. | | | |

---

## 12. SIMULATED_USER_TESTING.md

Applies in full: Mux has every surface SUT names (installers, CLI, TUI, dashboard, REST, MCP server, SDK, desktop,
VS Code, configuration files). Nothing exists yet.

| # | Requirement [SUT section] | Status | Evidence | Remediation | Breaking | Effort |
|---|---|---|---|---|---|---|
| SUT-1 | Run a session after a feature is complete and before release [When to Run a Session] | Gap | No `user-testing/` directory; no reports. | Schedule two sessions for v3: one after W2+W5 (API contract and the v1 adapter, with Postman and the Mux Cloud mobile app against a 3.0 machine), one before release over every surface. | No | L each |
| SUT-2 | Clean isolated instance from docs, `<product>-usertest`, `127.0.0.1` [Stand Up the Instance] | Gap | | `MUX_CONFIG_DIR` gives isolation; document a `mux-usertest` profile with its own port. | No | S |
| SUT-3 | Coverage matrix of every surface [Inventory the Surface] | Gap | | Matrix from `docs/REST_API.md`, `MCP_API.md`, `WEBSOCKETS_API.md`, Postman, dashboard route inventory, CLI `--help` tree, TUI slash commands, desktop windows, VS Code commands, settings keys. | No | M |
| SUT-4 | Journeys including cross-surface (TUI edit seen by dashboard, phone through relay) and permission journeys (relayed caller without remote approval) [Exercise the Product] | Gap | | Cross-surface endpoint edits are exactly where analysis section 0 found data loss. | No | inside SUT-1 |
| SUT-5 | Findings at `user-testing/<date>-<label>.md`, evidence git-ignored, severities, owner decides fixes [Recording Findings; Surfacing Findings] | Gap | `.gitignore` has no `user-testing/evidence` entry. | Add the directory and ignore rule. | No | S |
| SUT-6 | Every approved fix gets a regression test and a changelog entry [Fixing and Verifying] | Process | | Follow during v3. | | |

---

## 13. BENCHMARKING.md

Applies partially. Mux is an agent client rather than a retrieval, proxy, or storage platform, but it has public
surfaces a harness can drive black-box (REST and SSE, `mux print --output-format jsonl`, MCP, and the Mux Cloud
relay), and its performance claims (time to first token overhead, tool loop latency, compaction behavior) are
currently unmeasured.

| # | Requirement [BEN section] | Status | Evidence | Remediation | Breaking | Effort |
|---|---|---|---|---|---|---|
| BEN-1 | `benchmarks/` layout, root `BENCHMARKING.md` plan and `IMPROVEMENTS.md` [Repository Layout] | Gap | None of these exist. | Create the layout with `benchmarks/.gitignore` entries. | No | S |
| BEN-2 | Harness `src/Mux.Benchmark` (not a test project, no project references to Mux, typed client, `127.0.0.1`, one pooled client) [The Harness Project] | Gap | | Harness drives the v2 REST/SSE API and the CLI JSONL contract through `sdk`-style clients of its own. | No | L |
| BEN-3 | Isolated stack, seeded and reproducible, stubs and reference arms, floors [The Isolated Stack; Stubs, Reference Arms, and Floors] | Gap | `postman/mocks/ollama` and `xai` and `Test.Shared` `MockHttpServer` show stub patterns already exist. | Deterministic stub LLM (scripted tool calls, fixed latency) as the floor; a direct-to-provider arm as the reference for overhead; optional live-model arm. | No | M |
| BEN-4 | What to measure: correctness and latency per stage [What to Measure] | Gap | | Server overhead (TTFT and stream latency vs direct), tool-loop throughput, compaction retention on a needle corpus, session store operations, relay round-trip (with Mux Cloud). Reuse `mux_agent_stage_duration_seconds` for stage attribution. | No | M |
| BEN-5 | Reports with provenance, paired comparison, regression gate in CI with committed baselines [Reports and Provenance; Comparison; Scripts and CI] | Gap | | `ci-gate.sh` running the deterministic stub subset on every push. | No | M |
| BEN-6 | Product hooks for measurement are public API, documented and tested [Product Hooks for Measurement] | N/A until needed | | Any diagnostic route goes into `REST_API.md` and route tests. | | |

Total: XL.

---

## 14. VERSIONING.md, WRITING_DOCUMENTS.md, EXAMPLE_APPLICATIONS.md

| # | Requirement | Status | Evidence | Remediation | Breaking | Effort |
|---|---|---|---|---|---|---|
| VER-1 | SemVer; MAJOR for breaking changes [VER 1] | Compliant in intent | The v3.0.0 framing matches: every section 15 item is a breaking API change. | Owner approves 3.0.0 explicitly; agents never bump (VER 4). Also note that a 2.x patch for AUTH-1 needs its own approved version. | | |
| VER-2 | Agents never change versions [VER 4] | Process | Versions today: Mux.Core, Mux.Server, Mux.Search `2.1.0`; VS Code `2.0.0`; `Test.Shared` `0.5.0` (`Test.Shared.csproj:4`); dependency `MuxCloud.Protocol 2.0.0` (`Mux.Core.csproj:62`). | Leave all as they are until the owner says otherwise. The REST `contractVersion` (`docs/REST_API.md:96`) is a protocol number, not a package version, but changing it is still the owner's call. | | |
| WD-1 | No em-dashes in any text [WD > Never Use Em-Dashes] | Gap | CS-33 counts; docs alone carry 1,404 lines. | CS-33. | No | M |
| WD-2 | Human-voice review (humanizer, structure, openings, no formulaic conclusions) for published prose [WD > Review for Human Voice and following] | Partial | README, TELEMETRY.md, and INSTALL.md read as owned prose; `docs/REST_API.md` and `README.md` feature list are dense lists. WD excludes API references from the voice rules. | Apply WD review to README, migration guide, and release notes for v3. | No | S |
| EX-1 | Use reference applications; requirement documents win on conflict [EX intro] | Process | Relevant references for v3: Armada (Watson route registrars, dashboard), Tempo (tables), Hydra (request history, API Explorer), Pneuma (telemetry), and Mux Cloud (same-owner React dashboard, i18n catalog, ws tickets). | Name the references in the W6 handoff (DSU). | | |

### Requirement conflicts the plan should acknowledge

1. BA API Rules #1 says `/api/v1/...`; every BA example and Mux use `/v1.0/api/...`. The plan keeps the `/vN.0/api`
   form.
2. RR #8 says `LICENSE.md`; BA Repository Housekeeping says `LICENSE`. RR is the specific rule; Mux complies with it.
3. AUTH's response code table has no 204 or 502; Mux needs 502 for upstream provider failures. The plan uses 200 on
   delete and documents 502.
4. I18N wants stable keys; VS Code's l10n bundles key by English source string. Documented exception.
5. CS allows using declarations; BA requires classic blocks. BA wins.
6. INS says Mux ships only a `.dmg`; the release workflow builds a `.pkg` too. INS text is stale.
7. FA examples use `localhost`; RR, BA, and BTA require `127.0.0.1`. The latter wins.

---

## 15. Breaking changes for v3.0.0

Grouped by the contract they break. Each item names its source rows.

### REST (`/v1.0/api` to `/v2.0/api`)

1. New path prefix `/v2.0/api` for every route; `/v1.0/api` kept as a frozen adapter for all of 3.x, removed in 4.0
   (section 4.3 conventions). Clients that do not migrate keep working through 3.x.
2. camelCase JSON on every response, including SSE payloads; nulls omitted; ISO UTC timestamps (BA-6, BA-30).
3. `ErrorResponse { code, message, requestId, errors? }` replaces `ApiError { Error, Message }`; snake_case stable
   codes; the default 404 body follows it (BA-23, I18N-9).
4. Paged envelope `{ items, pageNumber, pageSize, totalCount, totalPages }` replaces `{ Items, Count }` on every
   collection; `page` becomes `pageNumber` on usage events (BA-31).
5. Path ids replace `?id=` and `?name=` on 12 routes, and PrettyId replaces names and GUIDs for Mux-minted records;
   old GUID session ids remain valid (BA-7).
6. Whole-collection `PUT` removed for endpoints, MCP servers, prompts, subagents, hooks and commands, keybindings,
   and pricing; per-record create, replace, delete instead (section 4.3 rows 5, 45, 49, 51, 53, 56, 91).
7. Resource splits and renames: `/hooks` into `/hooks` and `/commands`; `/search` into `/search/settings` and
   `/search/providers`; `/prompts/catalog` to `/prompt-catalog`; `/skills/packs` to `/skill-packs`;
   `/skills/categories` to `/skill-categories`; `/memory` to `/memories`; `/usage/pricing` to `/pricing/models`;
   `/chat/answer` and `/chat/approve` under `/runs/{runId}/...`; `/model/load` to `/endpoints/{id}/load`.
8. Status codes: 201 on create, 404 on missing ids for delete, 409 on conflicts, 400 with field errors,
   429 on repeated auth failures, AUTH-shaped 403 for relay-policy denials (BA-24, AUTH-6, AUTH-9).
9. Typed bodies replace anonymous objects (`{ ok }`, `{ Stopped }`, `{ Removed }`), Core models on the wire
   (`BackgroundProcessInfo`, `WorktreeInfo`, `CloudStatus` gets a DTO), the `JsonNode` settings merge, and the
   `PricingTable` dictionary (BA-6).
10. Session export returns the file itself rather than a JSON wrapper (row 13).
11. Usage routes take `fromUtc`/`toUtc` ISO filters instead of Unix-millisecond `from`/`to` and return
    `bucketStartUtc` (BA-30).
12. The dashboard no longer receives the API key in its HTML; browser clients sign in or use a bootstrap code
    (AUTH-1). Any tool that scraped the key from `/dashboard` stops working.
13. CORS no longer defaults to `*`; cross-origin browser callers must be listed in `rest.allowedOrigins` (AUTH-3).

### WebSocket and SSE events

14. Path `/v2.0/ws`; `?apiKey=` removed in favor of tickets or Bearer; failures close with 1008 (BA-19, AUTH-4).
15. Event names normalized to snake_case (`server.connected` becomes `server_connected`); `error` frames use the
    REST `ErrorResponse` codes instead of separate `unauthorized`/`not_found`/`forbidden` and the duplicated
    `code`/`errorCode` pair (BA-23).
16. SSE event names and payloads aligned with the WS run envelopes and camelCase (row 17).
17. New `config_changed` frame (additive, listed for completeness; analysis section 4).

### CLI flags

18. `mux serve --no-auth` removed, or replaced by `--insecure-no-auth` that forces loopback (AUTH-3).
19. `mux serve --api-key <value>` deprecated in favor of `--api-key-file` and `MUX_REST_APIKEY`; removal in 4.0
    (AUTH-4).
20. `mux mcp serve --http` binds `127.0.0.1` by default instead of `localhost` (CS-34; behavior change, not syntax).

### `settings.json`

21. `rest.corsAllowOrigin` (string, default `*`) becomes `rest.allowedOrigins` (array, default empty); the loader
    migrates a non-`*` value into the array and drops `*` with a logged warning (AUTH-3).
22. Additive: `requestHistory` block (enabled, retention days, body capture size, excluded routes), `audit` block
    (retention), `locale` (I18N-4). Not breaking for readers that ignore unknown keys, but older mux binaries strip
    them on save (no `[JsonExtensionData]`, analysis 1.9).

### `endpoints.json` and the other config files

23. Additive `id` (PrettyId) on endpoints, MCP servers, prompts, subagents, hooks, commands, and search providers,
    minted on first save. Older mux binaries drop the field on save, so downgrading after an edit re-mints ids;
    document that downgrade is unsupported once 3.0 has written the files.
24. Seed endpoint default base URL `http://127.0.0.1:11434` instead of `http://localhost:11434` for new installs;
    existing seeds still recognized (CS-34).

### Downstream impact outside the Mux repository

- Mux Cloud mobile (`MuxCloud.Mobile/src/relay/muxApi.ts`, `chatStream.ts`, `types/mux.ts`) and the Mux Cloud
  dashboard (`api/relay.ts`, `ConversationsPage`) must detect the machine's contract (from `health` or the
  `machine.status` Mux version) and speak v1 or v2. The `/v1.0` adapter makes this a gradual migration rather than a
  flag day, which matters because the mobile app is in store review.
- The VS Code extension's `ApiClient.ts`, `types.ts`, and every consumer move to v2 in the same release.
- `sdk/python` wraps the CLI JSONL contract and is unaffected unless the JSONL `contractVersion` changes.
- NuGet consumers of Mux.Core and Mux.Server see public API changes (tuple removals, new token parameters, store
  split, DTO namespaces). That is acceptable in a MAJOR release but belongs in the migration guide.

---

## 16. Workstreams

Each workstream is a coherent unit that can be planned, reviewed, and merged on its own. Effort uses the scale at the
top. Dependencies are listed so the plan can sequence them.

| Id | Workstream | Contents (rows) | Depends on | Effort |
|---|---|---|---|---|
| W1 | **Local server security hardening** | Stop key injection and add sign-in and bootstrap codes (AUTH-1); constant-time compare (AUTH-2); default-closed CORS, Host and Origin validation, `--no-auth` removal (AUTH-3, BA-17); key off the command line and out of WS URLs (AUTH-4); CSPRNG key generation (AUTH-5); rate limiting (AUTH-6); scheme mismatch (AUTH-7); request ids (AUTH-11); loopback-only `/cloud/login` (AUTH-14). The key-leak part should ship before v3 if the owner approves a patch version. | None (the dashboard sign-in can land in the current dashboard first) | M |
| W2 | **REST v2 contract** | Watson route tables and handler methods (BA-12, BA-13); `AuthenticateRequest` and `RequestContext` (BA-14); `Requests/` and `Responses/` DTOs, no `JsonNode` or anonymous types (BA-6, BA-11, BA-15); camelCase serializer; `ErrorResponse` and `ErrorCodes` (BA-23); status codes (BA-24); paging (BA-31); ISO UTC usage filters (BA-30); route table in section 4.3; `/v1.0` frozen adapter; `ApiDoc` split and regeneration (BA-20); `RouteOperationMap` (AUTH-10); relay 403 body (AUTH-9). | W3 for ids | XL |
| W3 | **Identity and config stores** | PrettyId, `Constants.cs`, `IdGenerator` (BA-7); ids in every config file; `SettingsLoader` split into instance stores with async variants (BA-4, CS-17); atomic `settings.json` writes (BA-25); `EndpointMutations` and the clone bugs from analysis section 0 and 7.1 item 5; `usage.db` string ids. Shares work with the endpoint sync plan. | None | L |
| W4 | **Request history, audit, settings administration** | `requests.db` with migrations (BA-27, BA-29); five request-history routes; audit store and routes (AUTH-8); settings metadata, per-field errors, restart route, change auditing (BA-26). | W2 (RequestContext, PostRouting) | L |
| W5 | **WebSocket and SSE v2** | `/v2.0/ws`, tickets, 1008 closes (BA-19); snake_case event names and `ErrorResponse` frames; SSE alignment with run envelopes; `config_changed` event and file watchers (analysis section 4). | W2 (error codes) | M |
| W6 | **Dashboard rewrite** | `dashboard/` React 19, Vite, Router 7, TypeScript; `sdk/typescript` shared client (RR-7); components copied from Mux Cloud; all pages in section 7.1 including Request History, API Explorer, Audit, Settings with restart; sign-in; embedded build in `Mux.Server`; vitest and Playwright visual QA at 1280/768/390 light and dark; route inventory and handoff (FA-1 to FA-10, DSU-1 to DSU-18). | W1, W2, W4, W5; W7 runtime | XL |
| W7 | **Internationalization unification** | One catalog source; `ja` and pseudo-locales (I18N-6); TUI localization through a shared localization library (I18N-4); CLI exception documented (I18N-5); stable server codes (I18N-9); formatters (I18N-10); CI literal, orphan, pseudo checks (I18N-12); glossary and guide (I18N-13); desktop literals (I18N-2); VS Code exception note (I18N-3); catalog source cleanup (I18N-14). | W2 (codes), W6 (dashboard runtime) | L to XL (TUI extraction is most of it) |
| W8 | **Code style and decomposition** | God-file splits from analysis 7.1 (MuxTuiApp, MainWindow, ApiDoc, SettingsLoader, AgentLoop, LlmClient, ChatRoutes, PrintCommand, UsageDashboardWindow, UsagePanel, generated catalogs); tuples, `var`, multi-type files, regions, ImplicitUsings off, using blocks, ConfigureAwait, CancellationToken, private docs, catch narrowing, `_PascalCase`, warnings as errors (CS-1 to CS-31, BA-8, BA-35); em-dash purge and CI gate (CS-33, WD-1); loopback defaults (CS-34). | Best done alongside W2/W3 for the files they rewrite anyway | XL |
| W9 | **Test architecture and CI** | Triggers on every push and PR, macOS, no `if: main` Docker job, adapter result uploads, Python SDK and VS Code in every run (BTA-10 to BTA-15); xUnit v3 and `Test.Xunit3` (BTA-8); Test.Shared hygiene (BTA-2, BTA-4 to BTA-7); AOT decision in README (BTA-16); per-route contract tests generated from the route table (BA-34, BTA-18); suite registration check (BTA-3). | W2 for the route ledger | L |
| W10 | **API documentation and Postman** | `REST_API.md` rewritten for v2 with every route (RR-13); `WEBSOCKETS_API.md` v2; `MCP_API.md` (RR-14); Postman v2 collection covering every route with folder descriptions; a test that OpenAPI, REST_API.md, and Postman list the same operations; v1-to-v2 migration guide; README `AOT support`; corrected "Conformance" and "Security model" sections listing the N/A requirements (section 1); `docs/examples/settings.json` (BA-37); `docker/factory/reset` (RR-10) and healthcheck notes (RR-11). | W2, W5 | L |
| W11 | **Telemetry gaps** | Cloud tunnel and relay instruments and spans, MCP server inbound calls, config writes (TEL-2); auth metrics (AUTH-12, TEL-11); `mux-cloud.json` Grafana dashboard (TEL-7); desktop log export (TEL-9); card in the React Home (TEL-8). | W1/W2 for auth metrics | M |
| W12 | **Benchmark suite** | `benchmarks/`, `src/Mux.Benchmark`, stub LLM floor, direct-provider reference arm, overhead and tool-loop and compaction measurements, CI gate with committed baselines, `BENCHMARKING.md` and `IMPROVEMENTS.md` (BEN-1 to BEN-5). | W2 (measures v2) | XL |
| W13 | **Simulated user testing** | Two sessions (after W2+W5, and before release) with coverage matrix, cross-surface and relay journeys, findings files, regression tests for approved fixes (SUT-1 to SUT-6). | W2, W5, W6 | L |
| W14 | **Mux Cloud coordination** (in the MuxCloud repository) | Mobile and dashboard relay clients detect contract version and support v1 and v2; adopt `sdk/typescript`; share the `mux` i18n namespace. | W2, W6 (`sdk/typescript`) | L |
| W15 | **Packaging and listing fixes** | NuGet `PackageLicenseFile` (BA-38); VS Code `homepage`, `bugs`, description (INS-6) and written version scheme (INS-7); release smoke probe of `mux serve` health (INS-9); `.gitignore` additions (RR-1). | None | S |

Suggested order: W1 first (security, partly shippable in 2.x), then W3 and W2 together with the matching W8 file
splits, W5, W4, W9 alongside, then W6 and W7, W10 and W11 as the contract settles, W12 and W13 last before the
release, with W14 tracking W2 in the Mux Cloud repository. Rough total: about 5 to 7 months of single-engineer effort
with agents, dominated by W2, W6, W7, W8, and W12. If the plan needs to cut scope, W12 (benchmarks) and the TUI half
of W7 are the items whose requirement applicability is weakest for a local developer tool, and both can be scheduled
after 3.0.0 with a written deviation.
