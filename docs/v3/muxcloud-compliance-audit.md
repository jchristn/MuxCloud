# MuxCloud compliance audit against ~/Code/Agents/requirements

Repository: `~/Code/MuxCloud`, branch `main` at `5cea03f`, version 2.0.0. Audit date 2026-12-03. Read-only: nothing in
the repository was changed. This audit feeds a v3.0.0 plan whose goal is full compliance on every MuxCloud surface,
with breaking API changes allowed.

Inputs: `CLAUDE.md`, `PLAN.md` (section 9 decisions), `REST_API.md`, `WEBSOCKETS_API.md`, every document in
`~/Code/Agents/requirements`, the requirements digest at
`docs/v3/requirements-digest.md`, and the architecture analysis at
`docs/v3/muxcloud-architecture-analysis.md` (cited as `muxcloud-architecture-analysis.md` with its
section numbers). The Mux client on `~/Code/Mux` (`main`) was read only to establish what deployed machines depend on.

## How to read the matrices

Each requirements document gets one matrix. Row IDs are stable (`BA-17`, `AUTH-13`) so the v3.0.0 plan can cite them.

| Column | Meaning |
| --- | --- |
| Requirement | One line, with the requirement document's section in parentheses where the row ID does not make it obvious |
| Applies | Surfaces the row touches: server (Core, Server, Email), protocol (`MuxCloud.Protocol`), dashboard, mobile, docker, docs, tests |
| Status | compliant, partial, gap, approved departure (recorded in PLAN.md section 9 or an equivalent project decision), not applicable |
| Evidence | `file:line` or a command result. Paths are repo-relative unless they start with `~` |
| Remediation | The concrete change for v3.0.0 |
| Breaking | Whether the remediation breaks an API client of the cloud REST API, `/v1.0/events`, the tunnel protocol, or relay behavior. "additive" means new optional fields or routes only |
| Effort | S (hours to a day), M (days), L (one to two weeks), XL (more) |

Approved departures already on record and treated as compliant by decision: email unique across the service and no
`x-tenant-guid` at login (PLAN.md 9.1, against AUTHENTICATION > Tenant Resolution and > User); PBKDF2-SHA256 at
600,000 iterations instead of SHA-256 (PLAN.md 9.2); App Store and Google Play distribution with paid accounts
(PLAN.md 9.5, against INSTALLERS > Unsigned builds); TypeScript instead of `.jsx` (PLAN.md 5.3); relay request bodies
never captured in request history (CLAUDE.md "The cloud never stores conversation content", narrower than BA >
Request Capture and History, which allows opting out).

## Overall picture

MuxCloud is unusually clean at the code level: zero `var`, zero tuples, zero multi-type files, warnings as errors,
four real database providers with a CI matrix, three test runners over one Touchstone suite list, a strict cookie and
Origin model, and a tunnel protocol that is already forward compatible. The distance to full compliance is
concentrated in six areas, and most of it is additive:

1. **Authorization and accounting (AUTHENTICATION).** No RBAC, no operation scope map, no credentials (API keys), no
   denial auditing, a thin audit schema and audit API, no MFA. This is the largest block and needs owner decisions.
2. **Telemetry (TELEMETRY_REQUIREMENTS).** Watson telemetry is on but nothing collects it; five app instruments, zero
   spans, no observability stack, no Grafana dashboards.
3. **The list surface (BACKEND_ARCHITECTURE, DASHBOARD_STYLE_AND_USABILITY).** Four list routes return bare arrays,
   one pages in memory, one returns wrong totals, and no route sorts. Server-paged dashboard tables cannot sort.
4. **Runtime settings management (BACKEND_ARCHITECTURE, DASHBOARD_STYLE_AND_USABILITY).** Read-only today; no update,
   restart, or restart-required metadata.
5. **Verification work that was planned and never run (SIMULATED_USER_TESTING, BENCHMARKING, BACKEND_TEST_ARCHITECTURE).**
   No user-testing report, no benchmark harness, no `Test.Aot` for the AOT-capable protocol package, 23 of 58 routes
   without a REST-level test.
6. **Release engineering (INSTALLERS, REPOSITORY_REQUIREMENTS).** No tags, no release workflow, a mutable `v2.0.0`
   Docker tag, a CHANGELOG without `[Unreleased]`, healthcheck timings off, no OTA in the shipped mobile binary.

Status counts across the 232 scored rows below: 81 compliant, 92 partial, 49 gap, 6 approved departure, 4 not
applicable. Most partials are close to done; the gaps cluster in the six areas above.

## CODE_STYLE.md

Scope: every C# project (Core, Server, Email, Protocol, Test.*) and, where the rule is language neutral (em-dashes, one
type per file, no hard-coded configurables), the TypeScript in the dashboard and mobile app. Baseline counts come from
the scripted scan in `muxcloud-architecture-analysis.md` section 7.5; the rows below add what that scan did not measure.

| # | Requirement | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| CS-1 | Namespace first, usings inside, System/Microsoft first then alphabetical | server, protocol, tests | compliant | scan: 0 violations; `src/MuxCloud.Server/Http/Api.cs:1-11` | none | no | - |
| CS-2 | XML docs on every public member; none on private | server, protocol, tests | compliant | `src/Directory.Build.props:8-9` (`GenerateDocumentationFile`, `TreatWarningsAsErrors`) | none | no | - |
| CS-3 | Docs state defaults, min/max, nullability, thread safety, `<exception>` tags | server, protocol | partial | 92 of 263 class files mention thread safety; 141 `<exception>` tags total; settings docs cite defaults in 52 places | Doc pass: every public class gets a "Thread safety:" line, every public method that throws gets `<exception>`, every clamped setting names default/min/max | no | M |
| CS-4 | Validating public properties use backing fields with null checks and `Math.Clamp` | server | partial | `PageRequest.cs:15-27`, `AuthSettings.cs:26-38` clamp; `AdminSettings`, `EmailSettings`, `ServerSettings`, `MailgunEmailSettings`, `TelemetrySettings`, `MuxCloudSettings` have 0 clamps/guards | Add null-guarded setters and clamps to every settings class and request DTO with ranges | no | S |
| CS-5 | `_PascalCase` private fields, no `var`, no tuples | all C# | compliant | scan: 0 `var`, 0 tuples, 0 naming violations; tuple avoidance via `out` params (`RelayHandler.cs:55`, `PasswordHasher.cs:44`) | Optional: replace multi-`out` with result classes | no | S |
| CS-6 | Every async method takes a `CancellationToken`; `.ConfigureAwait(false)` on every await | server, protocol, tests | partial | 5 library methods without a token: `EventHub.DisconnectUserAsync` (`EventHub.cs:76`), `ConnectionRegistry.DrainAsync` (`ConnectionRegistry.cs:108`), `RelayHandler.CancelAsync` (`RelayHandler.cs:245`), `MuxCloudServer.PublishMachineAsync` (259) and `HandleMachineStatusAsync` (279) use `CancellationToken.None`; ~20 test helpers (`FakeMachine`, `WsClient`, `TestDatabase.DropAllAsync`) | Add token parameters; use `_Stopping.Token` where the class owns one | no | S |
| CS-7 | One class or enum per file; no partial classes | all C# | partial | 0 multi-type files; 1 partial: `src/MuxCloud.Protocol/TunnelJsonContext.cs:11` (required by System.Text.Json source generation) | Record an owner-approved exception in PLAN.md section 9 and CLAUDE.md (source-generator contexts must be partial) | no | S |
| CS-8 | Specific exception types; custom domain exceptions; exception filters; `<exception>` tags | server | partial | One exception type for everything: `Core/Exceptions/ApiException.cs` (HTTP status codes live in Core); 40 `catch (Exception` blocks, mostly best-effort logging | Introduce domain exceptions (`NotFoundException`, `ConflictException`, `EntitlementExceededException`, `AuthorizationDeniedException`, `RateLimitedException`) in Core and map to HTTP in Server `Api.RunAsync`; narrow broad catches to the expected types or document why best-effort | no (wire shape unchanged) | M |
| CS-9 | Implement `IDisposable`/`IAsyncDisposable` with full pattern; classic `using` blocks | server | compliant | `DatabaseDriverBase.cs:15`; `MuxCloudServer.cs:350-366`; 0 using declarations found | none | no | - |
| CS-10 | Nullable enabled; guard clauses (`ArgumentNullException.ThrowIfNull`) | all C# | compliant | `Directory.Build.props:7`; `RouteRegistrar.cs:38,71-72` | none | no | - |
| CS-11 | IEnumerable-returning methods get async variants with a token | server | compliant | all `I*Methods` are async with `CancellationToken token = default` | none | no | - |
| CS-12 | No hard-coded values a developer may want to change; public property with default | server | partial | `MuxCloudServer.cs:374` `MaxMessageSize = 32 * 1024 * 1024`; account field limits `AccountService.cs:107-108,264` (100 chars); handshake/heartbeat values are settings (good) | Move WebSocket max message size, field length limits, request-history header caps into settings classes with clamps | no | S |
| CS-13 | No `Console.WriteLine` in library code | server, protocol | compliant | only `Bootstrapper.cs:38` (executable, before logging exists) and `Test.Automated/Program.cs` (console app) | none, or route the bootstrap error through a stderr logger | no | - |
| CS-14 | Files over 500 lines use the five regions | server, tests | compliant | `MuxCloudServer.cs` (556) 5 regions, `AccountService.cs` (724) 5, `ServerSuites.cs` (594) 3 | Splits proposed in `muxcloud-architecture-analysis.md` 7.3 and 7.4 remove the need | no | - |
| CS-15 | No em-dashes anywhere | all | partial | 2 literal U+2014 characters, both inside tests that test em-dash handling: `src/MuxCloud.Mobile/src/__tests__/chatCommands.test.ts:25`, `src/Test.Shared/Suites/EmailSuites.cs:53`; 0 in docs, Postman, production code | Replace literals with `'\u2014'` / `"\u2014"` escapes; add a repo-wide CI grep for U+2014 | no | S |
| CS-16 | README accurate | docs | partial | PLAN.md section 5 layout promises `SECURITY.md` and `assets/grafana/`, neither exists; mobile README "Store distribution" text is stale (INS-25) | Reconcile README, PLAN.md layout, and mobile README with the tree at v3.0.0 | no | S |
| CS-17 | Builds free of warnings | all C# | compliant | warnings are errors (`Directory.Build.props:9`); CI builds Release | none | no | - |

## REPOSITORY_REQUIREMENTS.md

Every numbered item, in order. "Docker" here means `docker/compose.yaml`, `docker/demo/compose.yaml`, and
`docker/server/Dockerfile`.

| # | Requirement | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| RR-1 | Reasonable `.gitignore` | repo | partial | `.gitignore` covers bin/obj, node_modules, results, `/user-testing/evidence/`, `/benchmarks/results/`, mobile native dirs, `google-services.json`; lacks `*.p8`, `*.key`, `*.local.md`, `secrets/` (INS-10) | Add the INSTALLERS secret patterns | no | S |
| RR-2 | `.dockerignore` | docker | compliant | `.dockerignore` excludes bin/obj/node_modules/.git/logs/data | none | no | - |
| RR-3 | `README.md` | docs | compliant | `README.md` (167 lines: how it works, layout, Docker, source, dashboard, mobile, config, docs, testing, AOT, security) | keep accurate (CS-16) | no | - |
| RR-4 | `DOCKERHUB_README.md` with use cases, architecture, getting started, explicit image URLs | docs | partial | Has use cases, quick start, configuration, links, explicit logo URL (`DOCKERHUB_README.md:2`); no architecture section | Add an "Architecture" section mirroring README "How it works" | no | S |
| RR-5 | `CHANGELOG.md` | docs | partial | `CHANGELOG.md:5` `## 2.0.0`; no `## [Unreleased]`, no `## [x.y.z] - date` form expected by INSTALLERS release steps | Adopt `## [Unreleased]` plus `## [3.0.0] - <date>` headings at v3.0.0 (owner chooses the version) | no | S |
| RR-6 | Source only under `src/`, `test/`, `dashboard/`, `sdk/` | repo | compliant | all code under `src/`; `scripts/` holds shell harnesses only; `archive/DESKTOP_GAP.md` is a doc | Optional: move `scripts/e2e` under `src/` or document scripts as tooling | no | - |
| RR-7 | SDKs in `sdk/{language}` with harness and README, `127.0.0.1` | sdk | not applicable today | no `sdk/` folder; the only client library is the `MuxCloud.Protocol` NuGet package (consumed by Mux) and the shared TypeScript `src/api` | If v3.0.0 publishes a REST SDK (recommended only if third parties call the cloud API), put it in `sdk/csharp` and `sdk/js` with harnesses | no | L (only if chosen) |
| RR-8 | `LICENSE.md` with MIT | repo | compliant | `LICENSE.md` | none | no | - |
| RR-9 | `.yaml` not `.yml`; build contexts or explicit images | docker | compliant | `docker/compose.yaml`, `docker/demo/compose.yaml`; image `jchristn77/muxcloud-server:v2.0.0` | none | no | - |
| RR-10 | `docker/update.bat` pull, down, up -d, ps -a; non-destructive; `factory/reset.bat` | docker | compliant | `docker/update.bat`, `docker/update.sh`, `docker/factory/reset.bat|sh` (`down -v`) | none | no | - |
| RR-11 | Every HTTP service has a cURL healthcheck, `interval: 5s`, `retries: 2`, timeout <= interval, `127.0.0.1`, curl in image | docker | gap | `docker/compose.yaml` server: `interval: 10s`, `retries: 3`; `sqlserver` has no healthcheck; demo `ollama` (HTTP on 11434) has none; `DOCKERHUB_README.md:48-52` snippet is correct (5s/2); curl installed (`docker/server/Dockerfile:30`) | Set server to `interval: 5s`, `timeout: 5s`, `retries: 2`; add a sqlcmd healthcheck to `sqlserver` and a curl healthcheck to demo `ollama` | no | S |
| RR-12 | `depends_on` long form, `service_healthy` | docker | partial | server waits on `postgres` healthy even when the `mysql` or `sqlserver` profile is used; demo `mux-demo` uses short-form `depends_on: [ollama]` | Profile-specific server services (or an override file per provider) so the server waits on the engine actually used; long form with `service_healthy` in the demo; add observability services gated the same way (TEL-6) | no | S |
| RR-13 | `REST_API.md` covers every endpoint (method, path, params, bodies, status codes, auth, examples); Postman collection documented at every level with variables, grouped by resource | docs | partial | All 58 routes appear in `REST_API.md`, but 36 of them are rows in compact tables (Account 216, Billing 415, Admin 562) without per-route status codes or examples; Postman has collection and folder descriptions, 25 variables, 10 folders, 60 requests, every request described | Expand the table-only routes to full entries (params, bodies, every status code, examples); regenerate both from the v3.0.0 route table | no | M |
| RR-14 | `MCP_API.md` for MCP servers | - | not applicable | no MCP surface | none | no | - |
| RR-15 | CI runs every test project on every push and PR; AOT-capable code gets `Test.Aot` on Linux, Windows, macOS; README `AOT support` heading | tests, protocol | gap | `.github/workflows/tests.yml` runs Test.Automated (net8, net10), Xunit3, Nunit on 3 OS, provider matrix, dashboard, mobile. `MuxCloud.Protocol.csproj:14` sets `IsAotCompatible` and README `AOT support` (`README.md:159-161`) says it is AOT compatible, which makes it AOT capable under BTA; there is no `Test.Aot` | Add `src/Test.Aot` (native AOT publish, runs the Protocol suites, or all suites if the server becomes AOT clean) on all three OS; reword README to `Supported` (Protocol) / `Not supported` (Server, with reasons) | no | M |

## BACKEND_ARCHITECTURE.md

The backend is close to the reference in shape and diverges in four places that matter for v3.0.0: the authentication
gate lives in handlers rather than in the routing table, the list surface is not uniformly paged, the settings
management API is read-only, and the "every record" columns are incomplete. The route registrar question deserves a
direct answer first.

**Is `RouteRegistrar.Add` compliant in substance?** Yes, with one real gap. BA > Web Hosting with Watson 7 says
"Per-feature registrar classes that call `server.Routes.*.Add(...)` internally are a recommended project convention",
and that is exactly what `src/MuxCloud.Server/Routes/RouteRegistrar.cs:66-79` does: it picks
`app.Routes.PostAuthentication` or `app.Routes.PreAuthentication`, picks the `Parameter` or `Static` table from the
template, passes a `Func<HttpContextBase, Task>`, and attaches `OpenApiRouteMetadata.Create(summary, tag)` with security
schemes. It is not a custom routing abstraction; it is a 15-line helper over the real tables. The gap is what the table
choice means: BA says "Authentication required is expressed by which table you register into ... not by an `auth:`
flag", but `MuxCloudServer.cs:380` wires `AuthenticateRequest` to `RequestContextFactory.GetAsync`, which never rejects
(`RequestContextFactory.cs:12` "An invalid credential leaves the request anonymous; routes that need a caller return
401"). So a PostAuthentication route is gated only because its handler calls `Api.RequireUser`/`RequireAdmin`. A new
handler that forgets the call is silently anonymous. The `authenticated` flag is effectively documentation
(`RouteRegistrar.cs:63`). The handler signature `(HttpContextBase, RequestContext)` is a closure inside a real Watson
handler, which is fine in substance.

| # | Requirement | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| BA-1 | Watson 7 only HTTP stack; no SwiftStack, no custom routing | server | compliant | `MuxCloud.Server.csproj:11` Watson 7.3.2 | none | no | - |
| BA-2 | Routes via per-feature registrars calling `server.Routes.{Pre,Post}Authentication.{Static,Parameter}.Add` with `OpenApiRouteMetadata` | server | compliant (in substance) | `RouteRegistrar.cs:66-79`; 9 registrars in `Routes/`; `MuxCloudServer.cs:385-393` | Optionally make `Add` overloads explicit (`AddAnonymous`, `AddAuthenticated`, `AddAdmin`) so intent is in the name | no | S |
| BA-3 | Authentication is enforced by the PostAuthentication table via the `AuthenticateRequest` hook | server | partial | hook never rejects (`MuxCloudServer.cs:380`, `RequestContextFactory.cs:25-62`); enforcement in 50+ `Api.RequireUser`/`RequireAdmin` calls | Make the hook send `401 Unauthorized` (and audit it) when no principal is resolved for a PostAuthentication route. Care: `DefaultRouteAsync` (SPA files and the `/m/{id}/...` relay catch-all, `MuxCloudServer.cs:423-448`) runs after the hook, so the hook must pass through non-`/v1.0/api/` paths, or the relay and SPA must move to explicit routes. Keep `RequireUser` as defense in depth plus a test that enumerates every PostAuthentication route anonymously and expects 401 | no (401 already returned, now earlier) | M |
| BA-4 | Handlers `async Task HandlerAsync(HttpContextBase ctx)`; explicit status; `ctx.Response.Send`; `ctx.Token` passed through | server | compliant | `Api.SendJsonAsync` (`Api.cs:83-92`) sets status, content type, sends with `ctx.Token`; handlers pass `ctx.Token` to services | none | no | - |
| BA-5 | Path parameters via `ctx.Request.Url.Parameters` | server | partial | `Api.PathValue` re-parses the raw URL with `PathParameters.Extract(template, ...)` (`Api.cs:219-223`) | Read `ctx.Request.Url.Parameters[name]` and delete `Http/PathParameters.cs` | no | S |
| BA-6 | `RequestContext` with `TenantId`, `UserId`, `IsAdmin`, `IsTenantAdmin`, `IsAuthenticated` (optional `Scopes`, `CorrelationId`) in `ctx.Metadata` | server | partial | `Http/RequestContext.cs:18-78` has `RequestId`, `SourceIp`, `Principal`, `AuthScheme`, `IsRelay`, capture fields; tenant/admin flags only reachable through `Principal.User` | Add first-class `TenantId`, `UserId`, `IsAdmin`, `IsTenantAdmin`, `IsAuthenticated`, `CorrelationId`, `TraceId`, plus the AUTH request-type and authorization result (AUTH-9) | no | S |
| BA-7 | `Preflight` and `PostRouting` registered; CORS headers; end-time log | server | compliant | `MuxCloudServer.cs:381-382,450-477`; CORS through `ApplyCors` with an origin list | none | no | - |
| BA-8 | WebSockets on the same server/port, authenticated inside the handler | server | compliant | `MuxCloudServer.cs:395-397`; events: cookie plus Origin or single-use ticket (`EventsEndpoint`), tunnel: HMAC hello (`TunnelEndpoint.cs:60-150`) | none | no | - |
| BA-9 | `Program.cs` thin; instance-based host; no large static mutable globals | server | partial | `Program.cs` delegates to `Bootstrapper.RunAsync`; `MuxCloudTelemetry` is static with static gauge callbacks (`MuxCloudTelemetry.cs:25-58`) | Make telemetry an instance service owned by `MuxCloudServer` (also needed for TEL-3) | no | S |
| BA-10 | Settings: typed, sectioned, validated on load, env overrides for secrets, clamped | server | partial | 11 typed sections in `MuxCloudSettings.cs:22-112`; `MUXCLOUD_*` overrides in `SettingsLoader.cs:108-166` with `EnvironmentOverrides`; several sections unclamped (CS-4) | Clamp everything; fail fast on invalid combinations at load | no | S |
| BA-11 | Runtime settings API: admin read with masked secrets ("set / not set") | server | compliant | `GET /v1.0/api/admin/settings`, `AdminHandler.cs:302-313`, `Mask` returns `(set)`/`(not set)` (366-369), `environmentOverrides` list | none | no | - |
| BA-12 | Runtime settings API: admin update (validate, clamp, write file, per-field errors, never overwrite secret with mask), live apply, restart-required metadata, admin restart endpoint, env-overridden read-only, audited | server, docker | gap | no `PUT /v1.0/api/admin/settings`, no restart route, no live/restart metadata; settings file is mounted read-only (`docker/compose.yaml` `./muxcloud.json:/app/muxcloud.json:ro`) | Add `PUT /v1.0/api/admin/settings` (typed per-section DTOs, per-field `errors[]`, secrets only when a new value is supplied), `GET` adds `meta: { field: { live|restart, envOverridden, secret } }`, `POST /v1.0/api/admin/restart` (drain, exit non-zero so `restart: unless-stopped` relaunches); make live-safe sections (RequestHistory, Push, Email, Auth limits, Tunnel timings) hot-reloadable; mount the settings file read-write; audit `admin.settings.update` and `admin.restart` | additive (GET gains fields) | L |
| BA-13 | `/v1.0/api/...` versioned routes, typed request/response DTOs, no `JsonElement` for fixed contracts | server | compliant | every route under `/v1.0/api/` (`routes_list`); DTOs in `Core/Requests` (19) and `Core/Responses` (24); `JsonElement` only in relay/history code paths that are schemaless | none (BA rule 1 `/api/v1` conflicts with its own examples; `/v1.0/api` is correct) | no | - |
| BA-14 | Error body `ErrorResponse(code, message)` | server, protocol docs | compliant | `Core/Responses/ErrorResponse.cs:16-23` `{ error, message }`; `Api.RunAsync` maps every exception (`Api.cs:45-62`); other-account resources return 404 (`REST_API.md` status table) | Additive in v3.0.0: `requestId` on every error, plus AUTH-12 denial fields on 403 and DSU retry guidance (`retryAfterSeconds`). Keep `error` and `message` names: Mux enrollment parses them (`~/Code/Mux/src/Mux.Core/Cloud/CloudEnrollmentClient.cs:100-101`) | additive | S |
| BA-15 | Status codes set explicitly; 200/201/400/401/403/404/409/429/500 | server | compliant | `REST_API.md:17-36`; also 202, 204, 402, 413, 501, 503, 504 (superset) | none | no | - |
| BA-16 | JSON casing consistent (camelCase), nulls omitted | server | compliant | `Http/ServerJson.cs:21-24` | none | no | - |
| BA-17 | Every enumeration route returns the paged shape `items, pageNumber, pageSize, totalCount` from server-side paging | server, dashboard, mobile | gap | plain arrays: `GET /v1.0/api/devices` (`DeviceHandler.cs:64`), `GET /v1.0/api/billing/plans` (`BillingHandler.cs:50`), `GET /v1.0/api/admin/plans` (`AdminHandler.cs:181`), `GET /v1.0/api/admin/accounts/{id}/overrides` (`AdminHandler.cs:234`); `GET /v1.0/api/billing/entitlements` returns an object (fine). In-memory paging: `GET /v1.0/api/machines` loads all, filters, sorts, then `Skip/Take` (`MachineHandler.cs:81-97`). Wrong totals: `GET /v1.0/api/admin/machines` applies `online` after SQL paging, so `items` shrink and `totalCount` is wrong (`AdminHandler.cs:164-167`). Paged correctly: sessions, admin users, admin audit, connections, request history | Every list route returns `PagedResult<T>`; push `online` into SQL by passing the online ID set from `ConnectionRegistry` as a filter (or page in memory over the registry for the small per-user case but compute `totalCount` after filtering); interfaces return `PagedResult` instead of `List` (`IDeviceMethods.ListForUserAsync`, `IPlanMethods.EnumerateAsync`, `IEntitlementOverrideMethods.EnumerateForAccountAsync`, `IMachineMethods.ListForUserAsync`) | **yes** for devices, billing/plans, admin/plans, admin overrides (array becomes object); machines already paged | M |
| BA-18 | Typed filter DTOs with `PageNumber`, `PageSize`, `FromUtc`, `ToUtc`, domain filters; sorting | server | partial | `MachineFilter`, `AuditFilter`, `RequestHistoryFilter` exist; no route accepts a sort parameter (grep: no `sort`/`order` query handling); devices/plans/overrides have no filter at all; user search is `email` only | One `ListQuery` convention: `pageNumber`, `pageSize`, `sortBy` (whitelisted per resource), `sortDirection`, `fromUtc`, `toUtc`, plus typed domain filters per route; document in REST_API.md conventions | additive | M |
| BA-19 | Domain `I*Methods` interfaces on `DatabaseDriverBase`; `DatabaseDriverFactory` (`Create`, `CreateAndInitializeAsync`); `DatabaseSettings`, `DatabaseTypeEnum`, `SchemaMigration`; provider folders `Sqlite`, `Mysql`, `Postgresql`, `SqlServer` each with `Implementations/` and `Queries/` | server | compliant | `Core/Database/*`; 13 interfaces; provider folders with dialect and schema queries (`muxcloud-architecture-analysis.md` 1.3) | none | no | - |
| BA-20 | Tenant-owned interfaces offer global, tenant, and user-scoped overloads; queries always scope by tenant | server | partial | tenant/user overloads on machines, devices, sessions, users; global-only reads on `IRequestHistoryMethods.ReadAsync(id)`, `IAuditMethods` (no read by id), `IUserMethods.EnumerateAsync` (no tenant overload), `IMachineMethods.ReadAsync(id)`; plans and overrides are account/global | Add tenant-scoped overloads (`ReadAsync(tenantId, id)`, `EnumerateAsync(tenantId, filter, page)`) for request history and audit (needed by BA-25 and AUTH-14); mark global reads as control-plane only | no | M |
| BA-21 | Structured persistence; no JSON blob columns | server | compliant | all entities are typed columns; `request_history.request_headers/response_headers/request_body/response_body` are diagnostic captures, the documented exception | Name the unmanaged columns per the rule (`request_headers_text`, `request_body_raw`) only if a migration touches them anyway | no | - |
| BA-22 | Multi-tenancy structural: `tenant_id` on tenant-owned rows, `user_id` on user-owned, composite unique indexes | server | partial (approved departure on email) | `ux_users_email ON users (email_normalized)` is global: approved departure, PLAN.md 9.1. `entitlement_overrides`, `subscriptions` key on `account_id` (accounts sit above tenants, justified); `plans`, `plan_features` global catalog (justified); `audit_records`, `request_history` have `tenant_id` | Document the justification for every global table in a schema doc | no | S |
| BA-23 | Versioned, tracked, idempotent migrations per provider | server | partial | `schema_migrations` plus `SchemaMigration` lists per provider; Mysql DDL is non-transactional and unguarded `CREATE INDEX` makes a half-applied migration fail on rerun (`muxcloud-architecture-analysis.md` 1.3) | Guard every Mysql `CREATE INDEX` with an `information_schema.statistics` check, or record per-statement progress | no | S |
| BA-24 | First-boot seeding idempotent; SQLite write serialization; drivers disposable; tokens everywhere | server | compliant | `DatabaseSeeder.cs:24-31`; `DatabaseExecutor.cs:27,245-250` `SemaphoreSlim`; `DatabaseDriverBase` implements both disposables; `FirstBootIdempotent` test | Seeding gap for new feature keys on existing plans (`muxcloud-architecture-analysis.md` 1.4) if v3 adds keys | no | S |
| BA-25 | Request history: capture in PostRouting, truncation, tenant-aware, retention, header redaction; routes list/get/summary/delete/bulk delete, tenant-scoped with admin widening; summary emits every bucket; OpenAPI | server, dashboard | partial | capture `MuxCloudServer.cs:471`, fire-and-forget `RequestHistoryService.cs:94`; redaction covers `Authorization`, `Proxy-Authorization`, `Cookie`, `Set-Cookie`, `*api-key*`, `*token*`, `*secret*` (`RequestHistoryService.cs:25,173`); relay rows carry template only (parity with CLAUDE.md); every bucket emitted (`RequestHistoryService.cs:134-145`). Gaps: all five routes are admin-only (`RequestHistoryHandler.cs:45,65,83,98,112`) instead of tenant-scoped; summary ignores filters and loads every row in range into memory (`ListRangeAsync`, 124); model lacks `PrincipalName`, `Url`, `CompletedUtc`; no `Settings.RequestHistory.Enabled=false` empty-result test | Tenant-scope the routes from `RequestContext` (users see their own tenant, admins may pass `tenantId`); push summary aggregation into SQL per provider (`GROUP BY` bucket); accept list filters on summary; add missing fields | additive (non-admins gain access) | M |
| BA-26 | Every route has `OpenApiRouteMetadata`; `UseOpenApi`; `/openapi.json` usable by the API Explorer | server, dashboard | partial | every route gets `OpenApiRouteMetadata.Create(summary, tag)` (`RouteRegistrar.cs:75`), `/openapi.json` and `/swagger` (`MuxCloudServer.cs:401-421`); no parameters, request bodies, or response schemas are declared, so the explorer cannot build requests | Declare path/query parameters, request body type, and response types per route (Watson OpenAPI metadata supports them) | no | M |
| BA-27 | Models in `Models/`, requests in `Requests/`, responses in `Responses/`; no persistence-only fields exposed; PrettyId in contracts | server | compliant | `Core/Models` (29), `Core/Requests` (19), `Core/Responses` (24); `DtoMapper.cs` strips secrets | Split `DtoMapper.cs` per domain when it grows | no | - |
| BA-28 | Services: interfaces only at real seams; `*Methods` reserved for DB | server | compliant | `Core/Services/Interfaces`: `IAccountNotifier`, `IBillingProvider`, `IPushSender` only | none | no | - |
| BA-29 | Authorization in dedicated services/helpers, not copy-pasted into routes | server | partial | `Api.RequireUser`/`RequireAdmin` helpers plus per-handler ownership checks (`MachineService` reads by tenant and user) | Central `AuthorizationService.AuthorizeAsync(rc, requestType, resourceId)` driven by the AUTH operation map (AUTH-8) | no | M |
| BA-30 | Testing layers: model, service, shared DB contract, provider matrix, route and auth | tests | partial | see BTA-9/BTA-10 | see BTA | no | - |
| BA-31 | Docker: small explicit images, mounted settings, provider profiles, healthchecks, `depends_on`, `restart: unless-stopped`, observability stack in compose | docker | partial | profiles `mysql`/`sqlserver`, `restart: unless-stopped` everywhere; healthcheck and depends_on gaps (RR-11, RR-12); no Prometheus/Tempo/Grafana (TEL-6) | see RR-11, RR-12, TEL-6 | no | M |
| BA-32 | Log startup configuration without secrets, provider selection, migration versions | server | compliant | Bootstrapper and `ApplyMigrationsAsync` logging (spot-checked) | none | no | - |
| BA-33 | NuGet: symbols (`snupkg`), README, icon, license file packed | protocol | partial | `MuxCloud.Protocol.csproj:9-21` sets `IncludeSymbols`, `snupkg`, `PackageReadmeFile` (PACKAGE.md), `PackageIcon`; packs `LICENSE.md` but metadata uses `PackageLicenseExpression` from `Directory.Build.props:17`, not `PackageLicenseFile` | Set `<PackageLicenseFile>LICENSE.md</PackageLicenseFile>` on the package project (and clear the expression there) | no | S |
| BA-34 | Every record has string id (<=64), created and last-update UTC, `active` flag (AUTH > Database); cascading deletes (AUTH > Cascading Delete) | server | gap | Missing `last_update_utc`: `auth_sessions`, `one_time_tokens`, `machine_connections`, `entitlement_overrides`, `audit_records`, `request_history`, `plan_features` (also no `created_utc`). Missing `active`: `auth_sessions`, `one_time_tokens`, `machines`, `machine_connections`, `plan_features`, `subscriptions`, `entitlement_overrides`, `audit_records`, `request_history`, `devices` (Postgres schema `PostgresqlSchemaQueries.cs:35-247`). Cascades are service-level and non-transactional (`AccountService.cs:483-506`); no FKs (`SqliteDialect.cs:45` `foreign_keys = OFF`) | Migration 3 (all four providers): add `created_utc`/`last_update_utc`/`active` where missing, backfilled (`active = NOT revoked` for sessions and machines); decide per append-only log whether `active` is meaningful (record the exception for `audit_records`/`request_history` in PLAN.md if the owner agrees). Wrap `DeleteUserAsync` in one transaction or make each step idempotent and resumable; add a cascade test per parent (user, account, tenant, machine, plan) | additive (DTOs may gain `active`, `lastUpdateUtc`) | M |

## BACKEND_TEST_ARCHITECTURE.md

| # | Requirement | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| BTA-1 | Touchstone; `Test.Shared` (descriptors only) plus `Test.Automated`; one host per framework | tests | compliant | `src/Test.Shared` (Touchstone.Core 1.1.0), `Test.Automated` (Touchstone.Cli), `Test.Xunit3`, `Test.Nunit` | none | no | - |
| BTA-2 | `net8.0;net10.0`, `ImplicitUsings` off, `Nullable` on | tests | compliant | `src/Directory.Build.props:4-7` | none | no | - |
| BTA-3 | Suites provider with parameterless ctor; `All` returns fresh descriptors and includes every suite | tests | compliant | `MuxCloudSuites.cs` `All` builds a new list of 10 suites each access; `MuxCloudSuiteProvider.cs` | Move to one suite class per file under `Suites/` as suites grow (EX > Tempo) | no | - |
| BTA-4 | Suite/case IDs: letters, digits, `_`, `-` (MuxCloud forbids `.` in case IDs) | tests | compliant | all 58 case IDs PascalCase (`RegisterListDelete`, `HandshakeFailures`) | none | no | - |
| BTA-5 | No `Console.Write*` in Test.Shared; assertions throw specific exceptions; pass the case token | tests | compliant | 0 `Console.` in `Test.Shared`; `TestAssertionException.cs`; 0 `throw new Exception(` | Test helpers lacking tokens (CS-6) | no | S |
| BTA-6 | Self-contained tests binding `127.0.0.1`; PrettyId test data | tests | compliant | `ServerFixture`, `TestDatabase` (cleanup in `Program.cs` `finally`); 0 `localhost` | none | no | - |
| BTA-7 | `--provider` stripped before `ConsoleRunner.RunMainAsync`; unknown provider exits 3; no SQLite fallback | tests | compliant | `Test.Automated/Program.cs` (returns 3 on bad provider) | none | no | - |
| BTA-8 | CI: every project, every push/PR, no filters, `fail-fast: false`, upload results `if: always()`, provider containers on Linux, SQLite on Windows/macOS | tests | compliant | `.github/workflows/tests.yml` jobs `test` (3 OS), `providers` (3 engines), `dashboard`, `mobile`; no `--tag`/`--filter`/`continue-on-error` | Add a SQL Server container healthcheck instead of the TCP wait loop; required status checks on `main` must be confirmed in GitHub settings (not visible in repo) | no | S |
| BTA-9 | `Test.Aot` for AOT-capable code on 3 OS, native publish | tests, protocol | gap | none; Protocol is AOT capable (RR-15) | Add `src/Test.Aot` and an `aot` CI job (linux-x64, win-x64, osx-arm64) | no | M |
| BTA-10 | Provider matrix covers migrations, first-boot, tenant CRUD, user CRUD, credential CRUD, tenant-scoped enumeration, authorization-sensitive reads, concurrent writes | tests | partial | `DatabaseSuites`: `MigrationsIdempotent`, `FirstBootIdempotent`, `UserCrud`, `MachineTenantIsolation`, `SessionLookups`, `PlanFeaturesReplace`, `RequestHistoryFilters`, `DeviceCrud`, `ConcurrentWrites`. No tenant/account CRUD, no audit CRUD, no subscription/override/one-time-token/machine-connection CRUD per provider; no credential table exists (AUTH-4) | One contract case per `I*Methods` interface, including every tenant-scoped overload with a cross-tenant negative; add credential/role tables' cases with AUTH work | no | M |
| BTA-11 | Every route covered by route and auth tests | tests | gap | 23 of 58 routes have no REST-level test: `GET /v1.0/api/health`, `POST /v1.0/api/auth/verify/resend`, `POST /v1.0/api/account/password`, `DELETE /v1.0/api/account/sessions/{id}`, `GET /v1.0/api/machines/{id}/connections`, all 6 billing routes, `GET /v1.0/api/admin/machines`, `GET/POST /v1.0/api/admin/plans`, `PUT /v1.0/api/admin/plans/{id}`, the 3 override routes (only service-level), `POST /v1.0/api/admin/email/test`, `PUT /v1.0/api/admin/users/{id}/password` partially; the admin machines `online` bug (BA-17) is untested | Add a route-coverage test that walks the OpenAPI document and fails when a route has no case tagged with its template; add anonymous-401, non-admin-403, other-tenant-404 cases per route | no | M |
| BTA-12 | Model tests and service tests as distinct layers | tests | partial | services tested through `CoreFixture` (`AccountSuites`, `DeviceSuites`); no model/DTO validation tests (clamps, defaults, mapper redaction) | Add a `Models` suite (settings clamps, `PageRequest`, `DtoMapper` never leaks secrets) | no | S |
| BTA-13 | Exit codes 0/1/2/3 | tests | compliant | Touchstone runner plus `Program.cs` returns 3 | none | no | - |
| BTA-14 | Every approved user-testing fix gets a regression test; measurement hooks tested | tests | partial | no SUT report or benchmark hooks exist to test (see SUT, BEN) | Follows SUT/BEN work | no | - |

## FRONTEND_ARCHITECTURE.md

Dashboard evidence paths are relative to `src/MuxCloud.Dashboard/src/` unless they start with `src/` or `.github/`.
Read-only checks run: `node scripts/check-i18n.mjs` (passes, 575 keys, 11 translated locales) and `npx eslint .`
(exit 0). Mobile applicability is covered in the "Mobile against the frontend documents" section further down.

| # | Requirement (section) | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| FA-1 | React 19, Vite 6, React Router 7 (Technology Stack) | dashboard | partial | `package.json`: react 19.3.1, react-router 7.18.5, vite 8.3.8 | Record Vite 8 as an approved departure in PLAN.md 9 (newer major, same model) | no | S |
| FA-2 | Browser `fetch` behind one hand-rolled ApiClient; no axios (Technology Stack) | dashboard, mobile | compliant | only `fetch(` in `api/client.ts:183`; no axios | none | no | - |
| FA-3 | No chart library; hand-rolled SVG charts (Charts) | dashboard | compliant | `components/ActivityChart.tsx` SVG with portal tooltip (154) | Move the "label: value" tooltip text into the catalog (163-172) | no | S |
| FA-4 | `.jsx` (Optional Additions) | dashboard, mobile | approved departure | TypeScript chosen so api/types are shared with mobile, PLAN.md 5.3 (line 266) | none | no | - |
| FA-5 | Layout `views/ components/ context/ hooks/ utils/api.js` (Project Structure) | dashboard | partial | uses `pages/`, `lib/`, `api/` plus `apiClient.ts`; `components/`, `context/`, `hooks/` match; the `api/lib/types/i18n/catalog` split is forced by mobile sharing (`sharing.config.cjs`) | Record the mapping as an approved departure (pages = views, api = utils/api) | no | S |
| FA-6 | i18n runtime files `index`, `localeRegistry`, `resources`, `formatters`, shared `LanguageSelector` (Required runtime foundation) | dashboard | partial (equivalent) | `i18n/runtime.ts`, `i18n/catalog/locales.ts`, `i18n/catalog/index.ts`, `lib/format.ts` (outside `i18n/`), `components/LanguageSelector.tsx` | Add `i18n/formatters.ts` re-exporting `lib/format`, or document the mapping | no | S |
| FA-7 | API Explorer driven by `/openapi.json` (ApiExplorerView) | dashboard, server | partial | `pages/admin/ExplorerPage.tsx`: tags, search, params, headers, body validation, destructive confirm (`lib/openapi.ts:88`), Stop, snippets, history; no streaming (`api/client.ts:166` reads the whole body), no retry when the spec fails (`ExplorerPage.tsx:129`); server spec has no parameter or schema metadata (BA-26), so the explorer has little to build from | Stream reader in `raw()`; retry; server OpenAPI parameters and schemas (BA-26) | no | M |
| FA-8 | Request details modal: ESC, backdrop, scroll lock, focus trap (RequestDetailsModal) | dashboard | compliant | `components/Modal.tsx:30-71`; `pages/admin/RequestDetailsModal.tsx` | none | no | - |
| FA-9 | Formatter rules: explicit locale for every date, number, duration, byte, relative time (Formatter rules) | dashboard | compliant (minor) | `lib/format.ts` covers 9 helpers plus currency; no stray `toLocale*`; `formatDuration` joins units with `' '` (92, 96) | Use `Intl.ListFormat` with `type: 'unit'` | no | S |
| FA-10 | Backend/API considerations: stable codes, `Accept-Language` | dashboard, server | partial | `Accept-Language` sent (`api/client.ts:192-193`); error codes localized client-side (`lib/errors.ts`, `en.ts:603-627`); 28 `ApiException.BadRequest` and 15 `NotFound` carry English-only detail under one code, and `components/ErrorBanner.tsx:16` hides that detail | Additive `field`, `detailCode`, `args` on `ErrorResponse`; catalog `errors.detail.*` | additive | M |
| FA-11 | Testing requirements: locale persistence on startup, `lang`/`dir` sync, formatter tests with explicit locale, pseudo-locale smoke over navigation, tables, modals, charts, API Explorer; English, German, a CJK, an RTL, and an expansion pseudo-locale | dashboard | partial | `lang`/`dir` tested (`tests/functional.spec.ts:167-179`); `lib/format.test.ts` covers en, de, fr only; pseudo smoke is `qps-ploc` on `/machines` only (`tests/visual.spec.ts:91`); no `qps-rtl`, zh, or ja run; only reload persistence tested | Locale by route matrix (en, de, ja or zh, ar, qps-ploc, qps-rtl) over nav, one table, one modal, the chart, Explorer; formatter tests for ar and ja; logout and `?lang=` persistence tests | no | M |
| FA-12 | Responsive layout and control evaluation at 1280, 768, 390 (Responsive layout) | dashboard | partial | see DSU-20 | see DSU-20 | no | M |
| FA-13 | All frontend tests and lint in CI on every push and PR (Testing) | dashboard | partial | `.github/workflows/tests.yml:158-188` runs `npm test` (i18n check plus Vitest), build, Playwright; the job is named "lint" but never runs `npm run lint`, so `eslint.shared.cjs` (browser-global ban in shared dirs) is unenforced in CI | Add `npm run lint` and `format:check` steps | no | S |
| FA-14 | Docker: dashboard built and served with the backend (Docker) | dashboard, docker | compliant | `docker/server/Dockerfile:6-11` builds the SPA into the server image (single origin required by cookies and the relay, PLAN.md 3.1) | none | no | - |

## DASHBOARD_STYLE_AND_USABILITY.md

| # | Requirement (section) | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| DSU-1 | Endpoint methods live in the shared client; views never build URLs; raw fetch only in client and Explorer (Backend Resource Consumption) | dashboard, mobile | compliant | `apiClient.ts`, `api/*.ts` named functions; Explorer uses `api.raw`; events via `lib/eventsSocket.ts` | none | no | - |
| DSU-2 | Shared query builders for paging, sort, filters, date range (Backend Resource Consumption) | dashboard | partial | `api/query.ts` `buildQuery` is generic; no sort builder (server has no sort); pages convert dates by hand (`AuditPage.tsx:30-31`, `RequestHistoryPage.tsx:34-56`, `OverridesPage.tsx:46`) | `lib/listQuery.ts` (page, size, sortBy, sortDir, from/to) used by every list | no (pairs with BA-18) | S |
| DSU-3 | Normalized paged shape `items, pageNumber, pageSize, totalCount` (Backend Resource Consumption) | server, dashboard | partial | `Page<T>` in `types/models.ts:6`; `admin/plans`, `billing/plans`, admin overrides are bare arrays paged in the client (`PlansPage.tsx:250,267-274`, `OverridesPage.tsx:148`, `BillingPage.tsx:41`) | Server returns `Page<T>` from every list route (BA-17) | **yes** | M |
| DSU-4 | Normalized error shape with status, message, request ID, retry guidance (Backend Resource Consumption) | server, dashboard | partial | `api/ApiError.ts` has status, code, message, `retryAfterSeconds`, body; no request ID because the server only embeds `rc.RequestId` in the 500 message (`Api.cs:61`) | Server: `requestId` in every `ErrorResponse` plus `X-Request-Id` header; client shows it in `ErrorBanner` | additive | S |
| DSU-5 | Navigation grouped by workflow, icons, role-aware, <= 8-10 flat items (Required Navigation Model) | dashboard | compliant | `components/Shell.tsx:30-66` 4 groups, 13 items, icons, admin groups filtered (105) | Drive role-awareness from effective permissions once AUTH-10 exists | no | - |
| DSU-6 | Header: live status, identity, role, theme, language, logout, environment (Header Requirements) | dashboard | partial | `Shell.tsx:178-251` has all but a server/environment chip | Environment chip | no | S |
| DSU-7 | Home with KPIs and activity chart; Request History and Explorer reachable (Home, Navigation) | dashboard | partial (product-justified) | non-admins land on `/machines` (KPIs only); chart is admin-only at `/admin`; Machines KPIs are computed from the current page only (`MachinesPage.tsx:122`), wrong past one page | Server summary counts on `GET /v1.0/api/machines` (`summary` object or `/machines/summary`); per-user request history once BA-25 tenant-scopes it | additive | S |
| DSU-8 | Reusable table component (Required Table Behavior) | dashboard | compliant | `components/DataTable.tsx` used by 10 tables | none | no | - |
| DSU-9 | Pagination bar above the table: total, range, page size, first/prev/jump/next/last, refresh (Required Table Behavior) | dashboard | partial | `components/Pager.tsx` has every control but `needsPaging` hides the bar on single-page lists (`Pager.tsx:19-21`, `DataTable.tsx:133,166`), enforced by a test (`tests/functional.spec.ts:222`); phones get prev/next only | Always render total, range, page size; disable nav buttons instead of hiding | no | S |
| DSU-10 | Sortable headers; backend sorting when available (Required Table Behavior; Backend Filtering and Sorting) | server, dashboard | gap | `DataTable.tsx:278` disables sorting on every server-paged table (Machines, Users, Admin Machines, Audit, Requests, Sessions, Connections); server accepts no sort params (`Api.cs:168-169`) | `sortBy`/`sortDir` with per-resource allow-lists on every list route; `DataTable` passes sort through `ServerPaging` | additive (stable default order) | L |
| DSU-11 | Column filters (Required Table Behavior) | dashboard | partial | filter bar above the table on Machines, Users, Admin Machines, Audit, Requests, Conversations; none on Plans (ROUTES.md claims a client filter that does not exist), Overrides, Sessions, Connections; audit `eventType` is free text | Add filters; event-type select backed by a server enum list | additive | S |
| DSU-12 | Select Columns with pinned columns persisted per table; IDs monospace, never wrap (Required Table Behavior; FA Component Architecture) | dashboard | partial | persisted under `muxcloud.table.v2.<id>.hidden` (`DataTable.tsx:98-101,139-145`), pinned supported, hidden on phones (169); IDs `id-cell` nowrap (`index.css:1063-1065`) | Expose column selection in the phone card layout | no | S |
| DSU-13 | Bulk select and bulk actions, cleared on page change (Bulk Actions) | dashboard, server | gap | `DataTable` supports `selectable`; no page uses it | Enable on Machines (revoke, remove), Users (delete), Requests (delete); server bulk routes or client fan-out | additive | M |
| DSU-14 | Filters persisted in the URL (Required Table Behavior) | dashboard | partial | only Requests (`fromUtc`, `toUtc`) and Overrides (`accountId`) | Search-param state for every table | no | S |
| DSU-15 | Row actions: View, Edit, View JSON, Duplicate, delete; row click opens edit else view; menus portaled (Row Actions) | dashboard | partial | View JSON everywhere; Duplicate on Plans only; Users lack "View"; Overrides lack Edit (no API) and Duplicate; Machines row opens the relayed dashboard (deliberate); `ActionMenu.tsx:124` portals | Add View, Duplicate on Overrides; record the Machines row-click exception in ROUTES.md | no | S |
| DSU-16 | Purpose-built modals, password reveal, inline validation; no `alert`/`confirm`/`prompt`; custom confirm for destructive actions (Forms, Modals; Rejection Criteria) | dashboard | partial | `ConfirmModal` everywhere, no browser dialogs (grep); `PasswordInput` on auth, Users, Account; no field-level validation on Plans, Overrides, Rename modals | Inline validation on those modals, keyed to server `field` (FA-10) | no | S |
| DSU-17 | Copy-to-clipboard component used consistently (Copy-to-Clipboard Controls) | dashboard | compliant | `components/CopyButton.tsx` is the only clipboard path | none | no | - |
| DSU-18 | Loading, empty, error with retry on every page; partial-failure handling (Error, Empty, and Loading States) | dashboard | partial | `DataTable` covers all three; `AdminOverviewPage.tsx:40-56` swallows summary and failure errors; Explorer spec failure has no retry; Account profile and password errors have no retry; `ErrorBanner` not dismissible | Per-panel warnings with retry; dismissible banners | no | S |
| DSU-19 | Live updates over WebSocket with polling fallback; pause refresh while modals open (Observability and Diagnostics) | dashboard | partial | `context/EventsContext.tsx` and `lib/eventsSocket.ts` reconnect; no polling while the socket is offline; no timers to pause | Poll the visible list while the socket is closed | no | S |
| DSU-20 | Mandatory visual QA at 1280, 768, 390 in light and dark, covering loading, empty, error, populated, modals, menus (Mandatory Visual QA) | dashboard | partial | `tests/visual.spec.ts`: 3 viewports by 2 themes for auth plus 11 app routes; missing `/admin/machines`, `/admin/plans`, `/admin/overrides`, `/admin/audit`, two legal routes; no loading or error captures, no modal or menu shots; only horizontal overflow asserted, no baseline comparison | Add routes, delayed and 500 fixtures, modal and menu shots, `toHaveScreenshot` baselines | no | M |
| DSU-21 | Accessibility: landmarks, `aria-label` on icon buttons, focus visible, `th scope`, reduced motion, status not by color alone (Accessibility) | dashboard | partial | landmarks, skip link, labelled icon buttons (tested `functional.spec.ts:259`), `:focus-visible` (`index.css:140`), text on pills; no `scope="col"` (`DataTable.tsx:280`); no `prefers-reduced-motion` (spinner `index.css:916`) | Add both | no | S |
| DSU-22 | Theming tokens, light and dark, persisted (Tokens) | dashboard | compliant | `index.css` tokens, `[data-theme='dark']`, `public/theme-init.js` | none | no | - |
| DSU-23 | Settings page: form, masked secrets, restart-required badges, env-overridden read-only, save, restart, admin gated (Settings Page) | dashboard, server | gap | `pages/admin/SettingsPage.tsx` is read-only (`admin.settingsReadOnly`); masks come from server sentinels; env pill shown; labels are English from `humanize()` (16-22) | Needs BA-12 routes plus a field metadata route; form with catalog labels keyed by setting path | additive | L |
| DSU-24 | Request History page with KPIs, chart, filters, inspector, delete (Request History) | dashboard | compliant (minor) | `pages/admin/RequestHistoryPage.tsx`, `RequestDetailsModal.tsx`; overview "recent failures" filtered client-side (`AdminOverviewPage.tsx:52-53`) | Server filters: `statusMin`, `failed`, duration range, request id | additive | M |
| DSU-25 | Audit viewer with display labels (Admin pages) | dashboard | partial | `pages/admin/AuditPage.tsx` server-paged and filtered; raw `eventType` and `result` shown (57, 64) | Label layer (also I18N-12) | no | S |
| DSU-26 | Route inventory before building; handoff lists missing backend capabilities (Route Inventory; Handoff Requirements) | dashboard, docs | compliant (minor) | `ROUTES.md` covers all 20 `App.tsx` paths; Plans "Client filter" row is wrong; no missing-backend list (user create, plan delete, override edit, credentials, settings save) | Fix rows; add a "Backend gaps" table | no | S |
| DSU-27 | Tests cover routing, login, primary pages, table behavior, empty and error states (Acceptance Criteria) | dashboard | partial | 21 functional tests, 9 Vitest files; `tests/mockServer.ts:62` ignores `pageNumber`/`pageSize`, so paging is never exercised; no sort, filter, or table error tests; `@testing-library/react` unused | Mock honors paging, sort, filter; table error, sort, filter specs; component tests | no | M |
| DSU-28 | External services card (Grafana, Prometheus, Tempo) on home (TELEMETRY > External Services Card, via DSU Observability) | dashboard | gap | no reference to Grafana or Prometheus in `src/` | Admin-only card fed by settings (TEL-8) | no | S |
| DSU-29 | Missing record pages implied by the backend model: credentials (API keys), tenants/accounts, roles | dashboard | gap | no pages (no backend) | Arrive with AUTH-4 and AUTH-9 | additive | L |

### Cloud REST routes the dashboard pages, sorts, or filters on the client

This is the input the v3.0.0 paging work needs. Every row is a place where the client compensates for the server.

| Route | Client-side behavior | Evidence | v3.0.0 change | Breaking |
| --- | --- | --- | --- | --- |
| `GET /v1.0/api/admin/plans` | array, sorted and paged in the client | `PlansPage.tsx:250,267-274` | `Page<Plan>` plus sort and filter | yes |
| `GET /v1.0/api/admin/accounts/{id}/overrides` | array, paged in the client | `OverridesPage.tsx:148` | `Page<Override>` | yes |
| `GET /v1.0/api/billing/plans` | array rendered as cards | `BillingPage.tsx:41` | `Page<Plan>` (or a documented catalog exception) | yes if changed |
| `GET /v1.0/api/machines?pageSize=1000` | "fetch everything" for the Conversations fan-out and machine switcher; silently truncates past 1000 | `ConversationsPage.tsx:46`, `MachineDetailPage.tsx:40` | keep paging and add a light `GET /v1.0/api/machines/summary` or an `online=true` page loop | additive |
| `GET /v1.0/api/machines` (KPIs) | online, active-run, awaiting counts from the current page only | `MachinesPage.tsx:122` | server summary counts | additive |
| `GET /v1.0/api/request-history?pageSize=100` | recent failures filtered client-side | `AdminOverviewPage.tsx:52-53` | `statusMin` or `failed=true` filter | additive |
| `GET /v1.0/api/admin/machines?online=` | server filters after paging: short pages, wrong `totalCount` | `AdminHandler.cs:164-167` | filter before paging | no (bug fix) |
| every paged route | no sort parameters | `Api.cs:168-169` | `sortBy`, `sortDir` | additive |
| relayed `GET /m/{id}/v1.0/api/sessions` (mux API) | merged across machines and paged in the client | `ConversationsPage.tsx:52`, `lib/conversations.ts` | out of scope under the parity rule; document as client-side | no |

## I18N.md

| # | Requirement (section) | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| I18N-1 | 12-locale baseline `en es pt fr it de zh ar ru ms hi ja` (Recommended Target Languages) | dashboard, mobile | compliant | `i18n/catalog/locales.ts`: en plus 11 (ja included); mobile merges the same set (`src/MuxCloud.Mobile/src/i18n/mobile/`); README says translations are machine-drafted | Native-speaker review before GA | no | M |
| I18N-2 | Regional variants chosen and documented (Recommended Target Languages) | dashboard, mobile | partial | `zh` and `pt` undocumented; `pt-br` and `pt-pt` both alias to `pt` (`locales.ts:39-46`) | Document `zh-Hans` and the chosen `pt` variant | no | S |
| I18N-3 | Pseudo-locales for expansion and RTL (Locale Policy) | dashboard | compliant | `qps-ploc`, `qps-rtl` (`i18n/catalog/index.ts:18-19`, `pseudo.ts`) | none | no | - |
| I18N-4 | Deterministic locale resolution: explicit, persisted, profile, browser, default (Locale Policy) | dashboard, server | partial | detector order querystring, localStorage, navigator (`i18n/runtime.ts:30-36`); no stored profile preference because `users` has no locale column | Add `users.locale` (`PUT /v1.0/api/account` gains `locale`), used for emails too (I18N-14) | additive | S |
| I18N-5 | Lazy-load locales (Best Practices) | dashboard | gap | all 13 bundles eager (`i18n/catalog/index.ts:15-20`) | Dynamic import per locale; English eager | no | S |
| I18N-6 | Explicit-locale formatters (Formatting Requirements) | dashboard | compliant (minor) | FA-9 | FA-9 | no | S |
| I18N-7 | Interpolation and plurals; no concatenation (Best Practices; 5. Formatting Migration) | dashboard, mobile | gap | no `_one`/`_other` keys; examples `en.ts:150` "{{count}} waiting", `:490` "Delete {{count}} requests?"; concatenation at `RequestHistoryPage.tsx:120-125`, `hooks/useDocumentTitle.ts:8`; `join(', ')` at `SettingsPage.tsx:49`, `ExplorerPage.tsx:314` | Plural keys in all 12 catalogs; teach `check-i18n.mjs` plural suffixes; message keys for summaries; `Intl.ListFormat` | no | M |
| I18N-8 | `lang` and `dir` sync; persistence across reload, logout, deep link (Functional Requirements) | dashboard | compliant (partly untested) | `runtime.ts:38-47`; tested in `functional.spec.ts:167-179`; logout keeps the locale; only reload tested | Tests for logout/login and `?lang=` | no | S |
| I18N-9 | Language selector on login, header, settings (Language Selection) | dashboard | partial | on `AuthLayout`, Shell topbar and drawer, `LegalPage`; not on Account or Settings | Add to `AccountPage` | no | S |
| I18N-10 | CI checks for missing keys, orphaned keys, hard-coded strings (Testing, CI, And Workflow) | dashboard, mobile | partial | `scripts/check-i18n.mjs` covers missing, orphaned, placeholders, empty; hard-coded scan (93-106) only catches single-line `>text</` and misses attributes, multi-line JSX, TS literals (`SettingsPage` `humanize()`) | AST lint (`eslint-plugin-i18next` `no-literal-string`) on JSX text and attributes | no | S |
| I18N-11 | Glossary, key naming conventions, translator notes, how to add a locale (8. Documentation And Governance) | docs | gap | only a README "Locales" paragraph | `docs/I18N.md` with glossary (machine, relay, tunnel, entitlement), key naming, plural rules, add-a-locale steps, documented untranslated terms | no | S |
| I18N-12 | Display labels for enums, never raw wire values (Technical Requirements; 4. Dynamic Data) | dashboard | partial | audit `eventType`/`result` raw; settings keys humanized in English | Catalog maps for audit event types, results, settings paths | no | S |
| I18N-13 | Server-authored text: stable codes localized by the client, or localized server text via `Accept-Language`; document the strategy (Technical Requirements; 4. Dynamic Data) | server, dashboard, mobile | partial | strategy is codes (`REST_API.md:14` "`error` is a stable code clients can localize"); 43 English-only detail messages under coarse codes; push notifications are content-free; event payloads are semantic | Additive `detailCode`/`field`/`args` (FA-10); document the strategy and the remaining untranslated server text in `docs/I18N.md` | additive | M |
| I18N-14 | All user-facing text in scope, including server-authored text the user reads (Scope) | server (email) | gap | every email template is English only (`src/MuxCloud.Email` templates; `EmailSuites`); no user locale stored | Per-locale email catalogs selected by `users.locale` (I18N-4), English fallback; test that every template renders in every shipped locale | no | M |
| I18N-15 | i18n CI on every push and PR (Testing, CI) | dashboard, mobile | compliant | `npm test` runs `check-i18n.mjs` in the dashboard job; mobile `npm run verify` includes i18n | none | no | - |

## Mobile against the frontend documents

FRONTEND_ARCHITECTURE and DASHBOARD_STYLE_AND_USABILITY are written for the browser dashboard. The rows below apply
the parts that carry over to a React Native app: the i18n layer, formatting, state coverage, destructive-action
confirmation, accessibility, theming, secret handling, client centralization, and tests. Paths are relative to
`src/MuxCloud.Mobile/src/` unless stated.

| # | Requirement (source) | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- |
| MOB-1 | i18n layer through i18next (I18N Best Practices) | compliant | `i18n/runtime.ts:1-42` | none | no | - |
| MOB-2 | 12 locales including ja, plus `qps-ploc` and `qps-rtl` (I18N Locale Policy) | compliant | `i18n/mobile/index.ts:21-35`; pseudo-locales only under `__DEV__` (`app/(app)/account/settings.tsx:62`) | none | no | - |
| MOB-3 | Missing, orphaned, interpolation key checks in CI (I18N Testing) | compliant | `__tests__/i18n.test.ts:28-58` | none | no | - |
| MOB-4 | CI blocks new hard-coded strings (I18N Testing) | partial | no literal-string lint; only brand and format literals found (`AuthFrame.tsx:62` "Mux", `SessionActions.tsx:101`, `skills.tsx:219`) | literal-string lint rule with an allow-list for brand names | no | S |
| MOB-5 | Explicit-locale formatters; list formatting; no concatenation (I18N Formatting) | partial | dates and numbers pass `i18n.language` with Intl polyfills; 12+ lists joined with `' · '` (`new.tsx:43`, `usage.tsx:274`); `TurnView.tsx:164` concatenates an a11y label | `formatList` and interpolation | no | S |
| MOB-6 | No raw codes as display text (I18N 4. Dynamic Data) | partial | `app/(app)/account/index.tsx:68` shows `planCode`; some mux enum fields raw (check parity with the mux dashboard first) | localized plan name | no | S |
| MOB-7 | RTL and persisted locale (I18N Functional) | compliant | `app.config.ts:85`; `runtime.ts:53-61`; `prefs.ts:7` | none | no | - |
| MOB-8 | Loading, empty, error-with-retry states (DSU Error, Empty, and Loading States) | partial | `components/ui.tsx:457-501` used on most screens; catalog, keybindings, palettes, pricing, settings, skills have no empty state | add empty states | no | S |
| MOB-9 | Destructive actions confirm first (DSU Forms, Modals) | partial | native `Alert.alert` with destructive style at 13 sites (the RN norm; DSU's ban targets browser `alert`/`confirm`, so no custom modal is required); unconfirmed: prune worktrees (`worktrees.tsx:25`), stop and clear processes (`processes.tsx:66,95`), remove skill pack (`skills.tsx:152`), revoke session (`account/index.tsx:124`) | add confirms after checking mux dashboard parity | no | S |
| MOB-10 | Accessibility labels and roles (DSU Accessibility) | compliant (minor) | 39 `accessibilityLabel`s; primitives in `ui.tsx` set role and state | fix the concatenated label (MOB-5) | no | S |
| MOB-11 | Light and dark (DSU Tokens) | compliant | `theme/ThemeContext.tsx:11`; `app.config.ts:48` | none | no | - |
| MOB-12 | Secrets hidden by default; tokens in secure storage (DSU Settings Page; AUTH Password Security) | compliant | `components/ObjectForm.tsx:126`; reveal toggle `ui.tsx:211-264`; `storage/secure.ts` | none | no | - |
| MOB-13 | Centralized API client; no raw fetch in screens (DSU Backend Resource Consumption) | compliant | shared `ApiClient`; `relay/muxApi.ts`; `push/devicesApi.ts`; raw network only in the SSE transport and socket factory | optionally move `devicesApi` into shared `src/api` | no | S |
| MOB-14 | Normalized error shape (DSU) | compliant | shared `ApiError.ts`, `lib/errors.ts` | consume `requestId` and `detailCode` when the server adds them | no | S |
| MOB-15 | Component, pseudo-locale smoke, and visual tests (FA Testing; DSU Mandatory Visual QA) | gap | logic tests only; `@testing-library/react-native` installed but unused; store screenshots are the only visual check | RN render tests; Maestro or Detox smoke in light, dark, `qps-ploc`, `qps-rtl` | no | M |
| MOB-16 | Small, decomposed components (FA File Organization) | gap | `components/ConversationView.tsx` 1343 lines; `types/mux.ts` 573; `components/ui.tsx` 543; `manage/usage.tsx` 527 | split per `muxcloud-architecture-analysis.md` 7.2 and 7.4 | no | M |
| MOB-17 | Client identifies its version so the server can enforce compatibility (no requirement text; needed for any breaking v3.0.0 change) | gap | 2.0.0 sends only `Authorization`, `Accept`, `Accept-Language`; no minimum-version or upgrade-required handling; no OTA | next binary sends `X-Mux-Client: mobile/<version>` and handles `426 ClientUpgradeRequired` with an upgrade screen | no (additive) | S |

## TELEMETRY_REQUIREMENTS.md

Watson's built-in telemetry is switched on, and that is where compliance stops. Nothing subscribes to the `Watson`
meter or activity source, nothing exports, the application meter has five instruments, and no span is ever started.

| # | Requirement | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| TEL-1 | Watson built-in telemetry enabled (`Settings.Telemetry.Enable`, metrics, traces, propagation) | server | compliant | `MuxCloudServer.cs:375-378`; defaults true in `TelemetrySettings.cs:13-28` | none | no | - |
| TEL-2 | A collector subscribes to `Watson` plus the app meter/source and exports to Prometheus and Tempo (or in-process `/metrics` for a single process) | server, docker | gap | no `MeterListener`, OpenTelemetry, Radiant, or Prometheus endpoint in the server (grep empty); package list is Watson plus SyslogLogging only (`MuxCloud.Server.csproj:10-11`) | Add a collector (Radiant, or OpenTelemetry SDK with OTLP exporter) subscribed to `Watson` and `MuxCloud`; settings `Telemetry.OtlpEndpoint` (default `http://127.0.0.1:4317`), `ServiceName`, `Prometheus.Enable/Path`; never expose `/metrics` publicly (bind or gate it behind the reverse proxy) | no | M |
| TEL-3 | Every major code path, service operation, and outbound integration has an app meter and a span | server | gap | app meter: `muxcloud_tunnel_handshakes_total`, `muxcloud_relay_requests_total`, `muxcloud_relay_duration_ms`, gauges `muxcloud_tunnels_online`, `muxcloud_event_subscribers` (`MuxCloudTelemetry.cs:36-58`); `ActivitySource` declared (25) but 0 `StartActivity` calls | Instrument: auth (login/refresh/signup/verify/reset outcomes and latency), sessions, machine enrollment and revoke, tunnel lifecycle (connect, disconnect by close code, heartbeat eviction, frames/bytes in and out), relay (per kind: REST, SSE, WS; time to first byte; cancel; timeout), events hub (publish, fan-out, drops), push (Expo send outcome and latency), email (Mailgun outcome and latency), database (per-operation latency by `I*Methods` method, not by id), maintenance loop (prune counts), request-history writes and drops. Spans: `relay <kind>`, `tunnel handshake`, `push send`, `email send`, `db <Interface>.<Method>`, `maintenance <task>` | no | L |
| TEL-4 | Metric names prefixed with the product; low-cardinality labels; histograms in seconds | server | partial | prefix `muxcloud_` used; labels are `result`, status class (`MuxCloudTelemetry.cs:40`); `muxcloud_relay_duration_ms` uses milliseconds while the convention (and Watson) uses seconds | Rename to `muxcloud_relay_duration_seconds`; label review in code review checklist | no (no dashboards consume it yet) | S |
| TEL-5 | Instrumentation best-effort; span status set on caught failures; no ids or secrets in labels/attributes | server | partial | best-effort today because nothing records; must hold when TEL-3 lands (machine ids, user ids never as labels; content never as attributes, per CLAUDE.md no-content rule) | Nullable-span helper like Pneuma's; tests that assert no machine/user id appears in metric tags | no | S |
| TEL-6 | Observability stack in `compose.yaml` (Prometheus, Tempo, Grafana; Loki if background work), pinned images, healthchecks, Grafana gated on datasources | docker | gap | `docker/compose.yaml` has postgres, mysql, sqlserver, init, server only | Add `prometheus`, `tempo`, `grafana` (and `loki`: the server runs a maintenance loop and push dispatch) under an `observability` profile in `docker/compose.yaml` and the factory profile; configs under `docker/observability/` | no | M |
| TEL-7 | Grafana provisioned as code, product folder, domain dashboards, JSON under `assets/grafana/` | docker, docs | gap | no `assets/grafana/` (PLAN.md section 5 promised it) | Folder "Mux Cloud" with Overview, HTTP, Tunnel and relay, Auth and sessions, Events and push, Database, Integrations (email, Expo) | no | M |
| TEL-8 | External services card on the dashboard home page linking Grafana, Prometheus, Tempo with credentials | dashboard | gap | no such card (dashboard agent to confirm); also only meaningful for admins in a hosted product | Admin-only card on the admin home, fed by settings (`Telemetry.ExternalServices[]`), hidden when unset; never show production credentials | no | S |
| TEL-9 | Production notes: Grafana credentials changed, Prometheus/Tempo/`/metrics` not public, forwarded-header trust explicit | docker | partial | `TrustForwardedHeaders` setting exists (`MUXCLOUD_TRUST_FORWARDED_HEADERS`); Watson telemetry `TrustForwardedHeaders`/`TrustedProxies` not wired | Wire Watson's telemetry proxy trust to the same setting with an explicit proxy list | no | S |

## AUTHENTICATION.md

MuxCloud implements authentication well and authorization minimally. Two recorded decisions cover part of the
distance: PLAN.md 9.1 (personal tenant per signup, email unique across the service, no `x-tenant-guid` at login) and
9.2 (PBKDF2-SHA256 at 600,000 iterations instead of SHA-256). Those are compliant by decision. Everything RBAC-shaped
is absent, credentials (API keys) are deferred (PLAN.md 5.1 "Deferred: 2.0.0 ships bearer access tokens and machine
secrets only"), and the audit trail misses the one event class AUTH says is mandatory: authorization denials.

| # | Requirement | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| AUTH-1 | Tenant resolution: exactly one tenant per request; conflicting hints rejected; email unique per tenant; `x-tenant-guid` | server | approved departure | PLAN.md 9.1; tenant comes from the session (`AccessTokenPayload`) | Keep; when team tenants arrive, add tenant selection at login and reject conflicting hints | no | - |
| AUTH-2 | Password storage (SHA-256 per AUTH) | server | approved departure | PLAN.md 9.2; `Security/PasswordHasher.cs` PBKDF2-SHA256 600k, per-user salt, algorithm and iterations stored, rehash on login (`AccountService.cs:235`) | none | no | - |
| AUTH-3 | Every record: string id, created/last-update UTC, `active`, `isprotected` on security tables | server | gap | see BA-34; `is_protected` on accounts, tenants, users only | see BA-34 | additive | M |
| AUTH-4 | Credentials (access/secret keys, `access_` and `secret_` prefixes, show-once, last-4 redaction, auth modes, last-used, expiry) | server, dashboard, mobile, docs | gap (deferred in PLAN.md 5.1) | no credentials table, routes, or UI | Add `credentials` table (`crd_`), `POST/GET/DELETE /v1.0/api/account/credentials[/{id}]` plus admin routes, `x-access-key`/`x-secret-key` direct auth (TLS only, not on browser origin) and optionally signed requests (`x-date`, `x-nonce`, `x-signature` with skew and nonce replay cache; `ReplayCache.cs` already exists for the tunnel); show-once secret, last-4 thereafter; dashboard and mobile pages. Owner decision: whether v3.0.0 includes API keys at all, or records a departure | additive | L |
| AUTH-5 | Auth sessions: short-lived (15-60 min), tenant-bound, server-revocable, row with principal type, scheme, issued/expires/last-used/revoked/reason, active, protected | server | partial | access token 60 min (`AuthSettings.cs:26-29`, clamp 5-1440 allows >60), refresh 30 days rotating with reuse detection (`AccountService.cs:277-313`); `auth_sessions` lacks `principal_type`, `auth_scheme`, `active`, `is_protected`, `last_update_utc`, access `expires_utc`; no tighter window for admin sessions | Clamp access-token minutes to 15-60; add the missing columns; shorter admin sessions (for example 15 min) | additive | S |
| AUTH-6 | Session validation stops when session, user, tenant, or account is disabled | server | partial | checks session revoked, user active (`AccountService.cs:319-323,344-346`); tenant and account `active` are never checked | Load tenant and account (cached) and reject inactive ones; cache invalidation on admin update | no | S |
| AUTH-7 | Only one auth scheme per request; `Authorization` and `x-token` must match; mismatched duplicates rejected | server | partial | bearer wins over cookie silently (`RequestContextFactory.cs:37-60`); an invalid bearer plus a valid cookie yields anonymous rather than an error; no `x-token` support | Reject requests that carry both a bearer and a session cookie with different tokens (400 `AmbiguousCredentials`); accept `x-token` as an alias that must match `Authorization` | potentially (a client sending both today would get 400): the dashboard sends cookie only, mobile sends bearer only, so no shipped client breaks | S |
| AUTH-8 | Operation scope mapping: every request type statically mapped to `(ResourceType, Operation)` in one place | server | gap | no request-type enum or map; authorization is `RequireUser`/`RequireAdmin` per handler | `RequestTypeEnum` plus one static `OperationScopeMap` keyed by route template and method (also covers tunnel and events message types); registrar requires a request type on every `Add`, so a new route cannot skip the decision | no | M |
| AUTH-9 | RBAC: roles, permissions, role-permission maps, scoped user role assignments, built-in roles (TenantAdmin, SecurityAdmin, Auditor, Editor, Viewer, TenantMember) seeded and protected, explicit deny beats permit, implicit deny | server, dashboard | gap | only `users.is_admin` and `users.is_tenant_admin` flags; personal tenants make tenant RBAC moot today | Implement the AUTH table set (`userroles`, `permissions`, `rolepermissionmaps`, `userroleassignments`, optional `credentialscopeassignments`) with normalized permission rows (no JSON arrays), seeded built-ins, an `AuthorizationService` evaluator with per-principal cache and version counter, admin/tenant-admin bypass audited. Pairs with team tenants (PLAN.md 9.1 "team sharing of machines comes later"). Owner decision: build full RBAC in v3.0.0 or record a departure while tenants stay single-user | additive | XL |
| AUTH-10 | Effective permissions inspection endpoints | server, dashboard | gap | none | `GET /v1.0/api/tenants/{tenantId}/users/{userId}/permissions` (and credentials) returning grants and `hasPermission` helpers; dashboard uses it for role-aware navigation (DSU) | additive | M |
| AUTH-11 | Admin bypass documented and audited; admin endpoints never use unassigned-user fallback | server | partial | admin routes gated by `RequireAdmin` (no fallback, good); admin bypass is not audited as `AuthorizationBypass`; some admin mutations are audited (`admin.user.*`, `admin.override.create`) but not `admin.plan.create/update`, `admin.override.delete`, `admin.email.test` | Audit every admin mutation and every admin read of another tenant's data as a bypass event | no | S |
| AUTH-12 | Authorization failure body: `reason`, `requiredScope`/`requiredPermission`, `requestType`, `tenantGuid`, `resourceGuid`; never the applicable permission list | server, dashboard, mobile | gap | 403 bodies are `{ error, message }` only (`Api.cs:156`, `ApiException.Forbidden`) | Add the fields to `ErrorResponse` (nullable, omitted when unknown); keep `error`/`message` | additive | S |
| AUTH-13 | Accounting: auth success/failure, session issue/refresh/expire/revoke/logout, credential events, RBAC changes, **authorization denials (mandatory)**, bypasses; fields include request/correlation/trace IDs, scheme, principal type, session id, request type, method, path, authn and authz results, required permission, status code | server | partial | 26 event types written via `AuditService.WriteAsync` (`auth.login`, `auth.refresh` reuse `denied`, `machine.*`, `admin.user.*`, `tunnel.handshake`); not audited: 401/403/404-for-other-tenant denials, `OriginNotAllowed`, logout and session revoke (only some), entitlement denials. `audit_records` columns lack correlation id, trace id, auth scheme, principal type, session id, method, path, request type, authn/authz result, required permission, status code (`PostgresqlSchemaQueries.cs:195-209`) | Migration adds the columns; `Api.RunAsync` writes an `AuthorizationDenied` audit for every 401/403 and for tenant-mismatch 404s on protected resources (rate-limited per source to avoid write floods); audit logout, session revoke, all admin mutations | additive | M |
| AUTH-14 | Audit store API: insert, read by id, filtered paginated search, delete by id, bulk delete by filter, delete older than cutoff; service handle and tenant-scoped REST | server, dashboard | partial | `IAuditMethods`: `CreateAsync`, `EnumerateAsync`, `DeleteOlderThanAsync` only; REST: `GET /v1.0/api/admin/audit` (admin only, paged, filtered) | Add `ReadAsync(tenantId?, id)`, `DeleteAsync`, `DeleteByFilterAsync`; routes `GET /v1.0/api/audit` (tenant-scoped; admin may pass `tenantId`), `GET /v1.0/api/audit/{id}`, `DELETE /v1.0/api/audit/{id}`, `DELETE /v1.0/api/audit` (filter, `deletedCount`); keep `/admin/audit` as an alias for one release or remove (breaking for the dashboard only, which ships with the server) | additive (or alias) | M |
| AUTH-15 | Constant-time comparisons | server | compliant | handshake proof and secrets (`MuxCloud.Protocol` proof verify, `SecretHash`), PLAN.md 7 | none | no | - |
| AUTH-16 | Token: opaque, AES-256 with random IV per token, platform identifiers only | server | compliant | `Security/TokenProtector.cs` AES-256-GCM, random nonce | none | no | - |
| AUTH-17 | Rate limiting and replay protection on every auth route | server | partial | login lockout per email only (`AccountService.cs:223-232`, 10 failures / 15 min); anonymous per-IP budget for forgot/resend/verify (`AccountService.cs:692`); tunnel handshake per IP and machine with nonce replay cache; no per-IP login limit (PLAN.md 3.1 and 7 promise per IP and per account), no limit on `POST /v1.0/api/auth/refresh` or `POST /v1.0/api/machines/enroll` per IP beyond the email lockout | Add a per-IP limiter on login, signup, refresh, enroll, sign-out; emit `429` with `Retry-After` and an audit row | no | S |
| AUTH-18 | Token endpoints (`POST/GET/DELETE /v1.0/token`, `/token/refresh`, `/token/details`) | server | partial | equivalent functionality under `/v1.0/api/auth/login|refresh|logout|me` | Keep the existing names (document as the project's token endpoints) or add `GET /v1.0/api/auth/token` (validate) and `/details`; owner call | additive | S |
| AUTH-19 | Password-equivalent headers only over TLS and only on approved routes; never return secrets | server | compliant | login uses a JSON body; machine secret shown once (`EnrollResponse`), last 4 stored in clear; request history skips bodies on credential routes (`skipBodyCapture` on signup, login, refresh, reset, enroll, sign-out, devices, tickets) | none | no | - |
| AUTH-20 | Identity boundary: no external identity federation | server | compliant | none present | none | no | - |
| AUTH-21 | Observability: `auth_requests_total`, `session_events_total`, `rbac_mutations_total`, `authz_requests_total`, `authz_denials_total` | server | gap | none of these meters exist (`MuxCloudTelemetry.cs:36-58`) | Add as `muxcloud_auth_requests_total{scheme,result}` etc. with low-cardinality labels | no | S |
| AUTH-22 | MFA | server, dashboard, mobile | gap (deferred by decision) | PLAN.md 9.9 "TOTP comes after version 1"; PLAN.md 7 "MFA, as the first post-version-1 item". AUTH.md itself does not mandate MFA, so this is a PLAN commitment rather than a requirement | Recommended in v3.0.0: TOTP enrollment, recovery codes, step-up for machine enrollment; login returns `202 MfaRequired` with a challenge id (new state, additive for clients that never enable MFA) | additive for accounts without MFA; an MFA-enabled account cannot sign in from the 2.0.0 mobile app | L |

## INSTALLERS.md

MuxCloud ships no binary that end users install on a desktop: the server is a Docker image, `MuxCloud.Protocol` is a
NuGet library, and the mux CLI and desktop app are packaged in the Mux repo. The desktop parts of INSTALLERS (asset
matrix, Publisher, `publisher.json`, unsigned-build prompts, per-OS packaging, package-manager channels, VS Code
Marketplace) therefore do not apply. The release mechanics (tags, CHANGELOG, a release workflow, one version source,
`.gitattributes`) apply to the Docker, NuGet, and mobile releases, and every mobile section applies in full.

| # | Requirement (section) | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| INS-1 | Desktop asset matrix, Publisher, installers, unsigned prompts, package managers, VS Code Marketplace | no desktop binary | not applicable | `build-*.sh` only build Docker images | none | no | - |
| INS-2 | No paid certificates (Unsigned builds) | mobile | approved departure | PLAN.md 9.5 | none | no | - |
| INS-3 | Identifier `ai.latticetech.<app>`; a listed app keeps its ID (Identifiers) | mobile | approved departure (listed ID) | `app.config.ts:14` `ai.usemux.app` | never change it; changing would orphan 2.0.0 installs | yes if changed | - |
| INS-4 | Expo owner and project ID with env overrides; `*_LOCAL_TEAM_ID` appends `.dev` (Accounts and identity) | mobile | compliant | `app.config.ts:16,23-29,41` | none | no | - |
| INS-5 | Numeric store version; alpha label in `extra.releaseVersion` (Versions and build numbers) | mobile | compliant | `app.config.ts:32-33,44,98` | none | no | - |
| INS-6 | Build number rises per upload; prefer `appVersionSource: remote` with `autoIncrement` (Versions; Apple build numbers) | mobile | partial | `eas.json:4` `local`, `:31` `autoIncrement: false`; `app.config.ts:53` `buildNumber '1'`, `:65` `versionCode 1`, both already consumed | switch to remote plus autoIncrement (owner approval; marketing version unchanged) | no | S |
| INS-7 | One version source (Versions) | all | partial | 2.0.0 hard-coded in 7 places: `Directory.Build.props:10`, `Constants.cs:21`, `app.config.ts:32-33`, both `package.json:4`, `docker/compose.yaml:84`, `DOCKERHUB_README.md` | test asserting all match (or generate from one file) | no | S |
| INS-8 | Profiles development, preview, production; `APP_VARIANT` read by config; EAS `environment` per profile (Build profiles) | mobile | partial | `eas.json:7-38` three profiles; `APP_VARIANT` set (17, 26, 36) but never read by `app.config.ts`; no `environment`; no device profile | read `APP_VARIANT`; add `environment` and a `development-device` profile | no | S |
| INS-9 | EAS manages signing; nothing secret committed (Credentials) | mobile | compliant | `APP_STORE_SUBMISSION.md:9-27` | none | no | - |
| INS-10 | `*.p8`, `*.key`, `*.local.md`, `secrets/` git-ignored; private store details only in `store-private.local.md` (Credentials and secrets) | repo, mobile | gap | `.gitignore:1-31` has none of these patterns (no secret files are tracked today); reviewer email committed at `APP_STORE_SUBMISSION.md:133,216`, demo machine ID and host layout at `:217-218` | add the patterns; move private details to the ignored file | no | S |
| INS-11 | CI typechecks, lints, tests, runs `expo export` on every push; CI never builds binaries (Building and submitting) | mobile | partial | `.github/workflows/tests.yml:198-225` runs typecheck, lint, `test:ci`; `export:check` (`package.json:20`) and `audit:check` exist but are not in CI; no EAS build in CI (good) | add `npm run export:check` and `npm run audit:check` (or the whole `npm run verify`) | no | S |
| INS-12 | OTA: EAS Update, one channel per profile, `fingerprint` runtime version, signed updates (Over-the-air updates) | mobile | gap | `expo-updates` not installed; no `updates`, `runtimeVersion`, or channels | add to the next store binary; code-signing certificate committed, key outside the repo | no, but the 2.0.0 binary can never receive an OTA fix | M |
| INS-13 | Review readiness: real content on first launch, reviewer account, in-app account deletion with web URL, support contact (What review needs) | mobile | compliant | `APP_STORE_SUBMISSION.md:24,47-48,190-193,210-224`; `app/(app)/account/delete.tsx:26` | none | no | - |
| INS-14 | No outside purchase paths, enforced by a policy test (What review needs) | mobile | partial | code is clean (mobile never calls `billingApi`; outbound links are docs, issues, legal only, `settings.tsx:16-17`); no policy test | port the My Morning News `policy.test` and ban `billingApi.checkout/portal` imports in mobile | no | S |
| INS-15 | Privacy and Data safety answers match the binary; merged manifest checked; AD_ID absent; privacy manifest checked (The listing; Apple and Play specifics) | mobile | partial | answers at `APP_STORE_SUBMISSION.md:157-188`; the device name is sent but not declared (`push/PushRegistrar.tsx:87`, login `deviceName`); no record of a merged-manifest or privacy-manifest check | declare the device name (or stop sending it); inspect a production AAB manifest and the iOS privacy manifest; record both | no | S |
| INS-16 | `ascAppId`, `appleTeamId`, `usesNonExemptEncryption: false` (Apple setup step 3) | mobile | compliant | `eas.json:42-55`; `app.config.ts:54` | revisit export compliance if client-side E2EE (ENDPOINT_SYNC_PLAN) ships in the app | no | - |
| INS-17 | Build and submission URLs in a private `EXPO.md` (Apple setup step 6) | ops | gap | not present in the private ops folder | owner creates it | no | S |
| INS-18 | Listing assets and declarations: screenshots, icon, feature graphic, 18+, EU DSA (The listing) | mobile | compliant | `store/ios-6.9`, `store/ipad-13`, `store/play-icon-512.png`, `feature-graphic.png`, `android-phone/`, `android-tablet/`; `APP_STORE_SUBMISSION.md:16-18,146-152` | none | no | - |
| INS-19 | Play production track `draft` preferred (Google Play) | mobile | partial | `eas.json:57-58` production `completed` | change to `draft` | no | S |
| INS-20 | Tag `v<version>` per release; a version is released once (Releasing a version 1, 7) | Docker, NuGet, mobile | gap | `git tag -l` returns nothing; no GitHub Releases; Docker Hub `v2.0.0` re-pushed 2026-11-21 after 12 unrecorded product commits; `build-server.sh` re-pushes the version tag every run (mutable) | tag releases; immutable image tags pushed only from CI; record digests | no | S |
| INS-21 | CHANGELOG `## [Unreleased]` and `## [x.y.z] - date` (Releasing a version 2) | docs | gap | `CHANGELOG.md:5` `## 2.0.0`; post-release commits unrecorded | reformat; add Unreleased and backfill | no | S |
| INS-22 | Tag-triggered release workflow verifying tag, version, and changelog (Releasing a version) | Docker, NuGet | gap | only `tests.yml`; images pushed from a laptop with a hard-coded buildx builder (`build-server.sh:18`); NuGet pushed by hand | `release.yml` on `v*`: verify tag equals version and changelog entry, build and push multi-arch images, `dotnet pack` and push the Protocol package with symbols, create the GitHub Release | no | M |
| INS-23 | NuGet metadata (Credentials: NuGet) | protocol | partial | 0.1.0-alpha and 2.0.0 on nuget.org; copyright "(c)2026 Joel Christner" (`Directory.Build.props:13`) while the operator is Lattice AI, LLC | align copyright (owner call); push from CI | no | S |
| INS-24 | `.gitattributes` keeps `*.sh` LF | repo | gap | no `.gitattributes` | add `*.sh text eol=lf`, `*.bat text eol=crlf` | no | S |
| INS-25 | Docs current | docs | partial | mobile README "Store distribution" still says enrollment is in progress and device routes are "not in REST_API.md yet"; `APP_STORE_SUBMISSION.md:28` unchecked while `:19` says Play is in review | update | no | S |

## SIMULATED_USER_TESTING.md

No simulated user session has been run. PLAN.md section 8 made "Simulated user test report with no S1 or S2 findings
open" the phase 4 exit criterion (PLAN.md line 395) and repeats it for phase 6 (line 397); both shipped without one.

| # | Requirement (section) | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| SUT-1 | Full session when a feature is complete and before release (When to Run a Session) | all surfaces | gap | no `user-testing/` folder, no SUT commits | run one against v2.0.0 now (baseline) and one before v3.0.0 | no | L |
| SUT-2 | Clean isolated `muxcloud-usertest` instance on `127.0.0.1`, from the docs, every install path, timed (Stand Up the Instance) | server, docker | partial | `docs/LOCAL_TESTING.md` and `scripts/e2e-real.sh` (12 scripted Playwright scenarios) are the author's path, not a SUT | follow README literally, then compose, then from source; record times and friction | no | M |
| SUT-3 | Coverage matrix of every surface (Inventory the Surface) | all | gap | none | rows for README, REST_API.md, WEBSOCKETS_API.md, Postman, every dashboard route, every mobile screen (seed from `parity.json`), Docker and source installs, the NuGet package, settings | no | M |
| SUT-4 | Journeys: core, lifecycle per entity, cross-surface, permission (restricted user, other tenant's IDs), operational (restart, update, dependency down), documentation (every example, full Postman run) (Exercise the Product) | all | gap | none | as listed; include two machines, relay through dashboard and mobile, revocation, entitlement caps | no | L |
| SUT-5 | Findings report `user-testing/<yyyy-mm-dd>-<label>.md`, S1-S4, oracle, repro, evidence; user decides fixes; regression test per approved fix (Recording and Surfacing Findings) | docs, tests | gap | `.gitignore:22` already ignores `/user-testing/evidence/` | write the report; owner triages; BTA-14 regression tests | no | S |
| SUT-6 | Never test production; fake data; scrub tokens (Hygiene and Safety) | ops | not yet applicable | the store reviewer demo machine runs against production (`APP_STORE_SUBMISSION.md:218`); a SUT must not reuse it | use `muxcloud-usertest` only | no | - |
| SUT-7 | Mobile surface covered | mobile | gap | only TestFlight owner testing (`APP_STORE_SUBMISSION.md:15`) | simulator journeys per `parity.json` | no | M |

## BENCHMARKING.md

PLAN.md phase 6 calls for "benchmark harness for relay throughput and latency". None exists. The relay is the product's
hot path, so this is the one benchmark that matters.

| # | Requirement (section) | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| BEN-1 | Root `BENCHMARKING.md` plan with hypotheses, metrics, and a "where the implementation departs" section (Documentation) | docs | gap | absent | metrics: relay req/s and p50 to p99 by concurrency, SSE time to first byte, WS frame round trip, payload checksum integrity, reconnect and heartbeat eviction time, envelope overhead bytes, memory per tunnel | no | M |
| BEN-2 | `benchmarks/` layout and its own `.gitignore` (Repository Layout) | repo | gap | only `/benchmarks/results/` in the root `.gitignore:24` | add the folder with `.run/`, `data/`, `results/*` ignored | no | S |
| BEN-3 | `src/Test.Benchmark` black-box harness, process name `MuxCloud.Benchmark` (Harness) | tests | gap | none | typed REST and WebSocket client; a stub machine built on the public `MuxCloud.Protocol` package (decide and document whether that counts as black box) | no | L |
| BEN-4 | Isolated `muxcloud-bench` compose on non-default loopback ports, shipped image versions, digests recorded (Isolated Stack) | docker | gap | none | `benchmarks/compose.yaml` | no | M |
| BEN-5 | Commands `validate`, `quality`, `e2e`, `load`, `resilience`, `compare`, `history` with exit codes 0/1/2/3/130 (Scripts) | tests | gap | none | as specified, with `.sh`/`.bat` pairs | no | L |
| BEN-6 | Stubs and a floor arm (direct to mux) | tests | partial seed | `scripts/e2e/fake-llm.py` exists; no stub machine for load; no direct-to-mux floor | stub machine plus a direct-to-mux arm to isolate relay overhead | no | M |
| BEN-7 | Product measurement hooks documented in REST_API.md, secured, tested (Product Hooks for Measurement) | server, docs | partial | relay meters exist (`MuxCloudTelemetry.cs:36-38`) but nothing exports them; `/v1.0/api/admin/stats` gauges exist but are undocumented as a measurement hook | expose via TEL-2 (scrape endpoint on an internal interface) or an admin-only metrics route; document and test it | additive | M |
| BEN-8 | Paired JSON and Markdown reports with provenance; `compare`; baseline updates are reviewed commits; `ci-gate` on every push; RESULTS.md, IMPROVEMENTS.md (Scripts and Continuous Integration) | tests, CI | gap | none | as specified | no | L |

## VERSIONING.md

| # | Requirement | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| VER-1 | SemVer 2.0.0 | all | compliant | 2.0.0 everywhere (`Directory.Build.props:10`, `Constants.cs:21`, mobile `app.json`) | A v3.0.0 with breaking REST changes is a correct MAJOR bump | - | - |
| VER-2 | Agents never change versions without explicit approval | all | compliant | no unrequested changes in history (CHANGELOG has only 2.0.0) | The v3.0.0 plan must list every version string to move (server, `Constants.Version`, Protocol package, dashboard and mobile `package.json`, `app.json`, Docker tag) as an owner step | - | - |
| VER-3 | 0.x labeled alpha | - | not applicable | product is >= 1.0 | none | - | - |
| VER-4 | Protocol package version independent decision | protocol | note | `MuxCloud.Protocol` 2.0.0 moves with the product today; if the wire protocol does not change in v3.0.0 (recommended, see breaking changes), bumping the package to 3.0.0 would signal a break that does not exist to Mux | Owner decision: keep the Protocol package on its own SemVer line (2.x minor for additive capabilities) or keep lockstep and say in PACKAGE.md that 3.0.0 is wire compatible with protocol version 1 | - | S |

## WRITING_DOCUMENTS.md

| # | Requirement | Applies | Status | Evidence | Remediation | Breaking | Effort |
| --- | --- | --- | --- | --- | --- | --- | --- |
| WD-1 | No em-dashes in any doc, Postman description, or commit message | docs | compliant | 0 U+2014 in `*.md`, Postman JSON, YAML; two test literals (CS-15) | CI grep (CS-15) | no | S |
| WD-2 | No AI-sounding openers or stock phrases | docs | compliant | scripted scan of README, DOCKERHUB_README, REST_API, WEBSOCKETS_API, EMAIL, CHANGELOG, LOCAL_TESTING, PLAN, PACKAGE: 0 hits for the listed openers and stock phrases | Run the `humanizer` review on every new v3.0.0 doc | no | - |
| WD-3 | Section depth: prose that interprets lists; varied section shapes | docs | partial | REST_API.md is mostly tables by design (reference doc, outside WD's scope per WD intro); PLAN.md and README read as prose | Apply WD only to prose docs (README, PLAN, SECURITY, design notes); keep API references tabular | no | - |
| WD-4 | Humanizer review plus manual "Signs of AI writing" check | docs | partial | no record of the review | Add a docs checklist step to the release process | no | S |

## EXAMPLE_APPLICATIONS.md

This document is a pointer to reference implementations; it carries no requirements of its own and defers to the
other documents. The audit uses it to pick models for v3.0.0 work rather than to score MuxCloud.

| Use | Reference to follow | Relevant gap |
| --- | --- | --- |
| Tenant scoping proven by tests | Armada `MultiTenantScopingTests.cs` | BTA-10, BTA-11 |
| Request history service, settings, dashboard view, API Explorer | Lattice `RequestHistoryService.cs`, `views/ApiExplorer.jsx`, `views/RequestHistory.jsx` | BA-25, BA-26, FA API Explorer |
| Credentials, tenants, request history pages; SDK layout | Verbex dashboard and `sdk/` | AUTH-4, RR-7 |
| Test architecture with many runners | Conductor `Test.Shared/Touchstone/SharedTestSuites.cs` | BTA-3 |
| Large suite registries split into `Suites/` | Tempo `TempoSuites.cs` plus `Suites/` | BTA-3 |
| Telemetry metrics registry, spans, Grafana folder, compose stack | Pneuma `PneumaMetrics`, `TelemetryService`, `assets/grafana` | TEL-2 to TEL-7 |
| Tunnel and relay patterns | Armada.Proxy (already followed, PLAN.md 2.1) | none |

## Breaking changes for v3.0.0

Full compliance needs surprisingly few breaking changes. Almost every gap closes with new routes, new optional
fields, or server-internal work. The breaking set below is small, and two facts make it cheaper than it looks: the
dashboard ships inside the server image (`docker/server/Dockerfile:6-11`), so it always matches the server it talks
to; and the 2.0.0 mobile app calls a narrow, known set of routes (listed under "Constraints from shipped clients").

### Who can break

| Client | Ships with the server? | Can be forced to upgrade? | What it depends on |
| --- | --- | --- | --- |
| Cloud dashboard | yes (same image, same origin) | always current | everything; changes land together |
| Mobile app 2.0.0 (iOS 2.0.0 and Android 1 in review) | no | no: no OTA (`expo-updates` absent), no version header, no upgrade-required handling | the routes and fields listed below |
| Mux 2.0.x and 2.1.x machines | no | no: users upgrade mux on their own schedule | `POST /v1.0/api/machines/enroll`, `POST /v1.0/api/machines/sign-out` (paths from `TunnelProtocol.EnrollPath`/`SignOutPath`), the error body `{ error, message }` and status codes 400/401/403/404/409/429 (`~/Code/Mux/src/Mux.Core/Cloud/CloudEnrollmentClient.cs:100-101,184-190`), enroll response `machineId`, `machineSecret`, `machineName`, and the whole tunnel protocol version 1 |
| Third-party REST callers (scripts, Postman users) | no | no | the documented REST_API.md contract; no API keys exist yet, so in practice only cookie or bearer scripts |

### Constraints from shipped clients (do not break)

From the mobile audit of shared `src/api` and mobile code:

- `GET /v1.0/api/health` must keep a `product` field matching `/mux/i` (server picker, `app/(auth)/server.tsx:27`).
- `POST /v1.0/api/auth/login` and `/refresh` must keep `accessToken`, `accessTokenExpiresUtc`, `refreshToken`,
  `refreshTokenExpiresUtc`, `sessionId`, `user` for `client: "mobile"`; a missing token throws `MissingTokens`.
- `GET /v1.0/api/auth/me` keeps `user` and `entitlements.planCode`.
- `GET /v1.0/api/account/sessions` keeps the paged shape and `id`, `deviceName`, `userAgent`, `client`, `sourceIp`,
  `lastUsedUtc`, `current`; `DELETE /v1.0/api/account/sessions/{id}`; `PUT /v1.0/api/account`;
  `POST /v1.0/api/account/password`; `DELETE /v1.0/api/account` with a JSON body `{ password }`.
- `GET /v1.0/api/machines?pageSize=1000` must keep clamping oversize page sizes (not 400) and keep `items[]` with `id`,
  `name` (non-null), `hostname`, `os`, `muxVersion`, `online`, `lastSeenUtc`, `activeRuns`, `awaitingApproval`,
  `remoteToolApproval`, `revoked`.
- `POST /v1.0/api/ws-tickets` keeps `ticket`, accepted as `?ticket=` on `/v1.0/events` and `/m/{id}/v1.0/ws`.
- `POST /v1.0/api/devices` (`{ expoPushToken, platform, name }`, reads `id`) and `DELETE /v1.0/api/devices/{id}`.
- Error body keys `error` and `message`; `Retry-After` in integer seconds; the `EmailNotVerified` code (drives the
  verify flow); 401 triggers one refresh and retry; 404/405 mean "route unsupported".
- `/v1.0/events`: existing type names and the `machine` object; `ping` answered with `pong`; close `4401` signs out.
  Unknown types are ignored, so new event types are safe.
- Relay: the `/m/{machineId}` prefix and verbatim pass-through (parity rule).

### Proposed breaking changes (cloud REST)

| Change | Rows | Who breaks | Mitigation |
| --- | --- | --- | --- |
| `GET /v1.0/api/devices` returns `Page<Device>` instead of an array | BA-17 | nobody shipped (mobile 2.0.0 never calls it; dashboard has no devices page); documented contract and Postman change | none needed beyond docs |
| `GET /v1.0/api/billing/plans` returns `Page<Plan>` | BA-17, DSU-3 | dashboard (ships together) | none |
| `GET /v1.0/api/admin/plans` and `GET /v1.0/api/admin/accounts/{id}/overrides` return `Page<T>` | BA-17, DSU-3 | dashboard (ships together) | none |
| Audit API moves to tenant-scoped `/v1.0/api/audit` (list, read, delete, bulk delete); `/v1.0/api/admin/audit` removed or aliased | AUTH-14 | dashboard (ships together); admin scripts | keep `/admin/audit` as an alias through 3.x |
| Requests carrying both a bearer token and a session cookie with different values are rejected (`400 AmbiguousCredentials`); `x-token` must equal `Authorization` | AUTH-7 | nobody shipped (dashboard sends cookie only, mobile bearer only) | none |
| Access-token lifetime clamp narrows from 5-1440 to 15-60 minutes; admin sessions shorter | AUTH-5 | deployments with a configured value outside the range (settings change, not a client break) | log the clamp at startup |
| Unauthenticated calls to PostAuthentication routes rejected in the `AuthenticateRequest` hook | BA-3 | nobody (same 401 today, from the handler) | exempt SPA and relay paths |
| MFA: an account with TOTP enabled gets `202 MfaRequired` instead of tokens | AUTH-22 | a 2.0.0 mobile user who turns MFA on cannot sign in on 2.0.0 | MFA opt-in only; the next binary supports it; the dashboard explains which app version is needed |

Everything else in the matrices (sorting, filters, `requestId`, denial fields, `detailCode`, settings update and
restart routes, credentials, RBAC tables, effective-permission endpoints, per-user request history, summary counts,
new audit columns, `active`/`lastUpdateUtc` on DTOs) is additive.

### Events (`/v1.0/events`)

No breaking change is needed. Additive candidates: `subscription.updated` and `machine.*` keep their shapes; new types
are safe because both clients only act on the types they know (mobile `state/accountEvents.ts`; dashboard
`lib/machines.ts:5` switch and `context/EventsContext.tsx:28`). If RBAC lands, a `permissions.updated` event lets the dashboard refresh role-aware navigation.

### Tunnel protocol

**Keep `protocolVersion` at 1 and `MinimumSupportedVersion` at 1.** No requirement forces a wire change. Every tunnel
item in this audit is server-internal: telemetry around the handshake and relay (TEL-3), auditing handshake outcomes
(AUTH-13), rate limits (AUTH-17), and treating machines as a credential-like principal in the AUTH model (AUTH-4 and
AUTH-9 can model a machine as principal type `Machine` without touching the hello or proof). Raising the minimum would
disconnect every Mux 2.0.x and 2.1.x machine with close code `4426`, and those users upgrade on their own schedule.

If a v3.0.0 feature needs new tunnel traffic (for example trace propagation, or the endpoint sync design), add it the
way `muxcloud-architecture-analysis.md` 2.4 describes: a new capability in `TunnelCapabilities.All`, new message types, new
optional envelope properties, and server sends gated on the negotiated capability. That stays protocol version 1. Fix
the known trap first: Mux advertises `TunnelCapabilities.All` wholesale (`~/Code/Mux/src/Mux.Core/Cloud/CloudTunnelClient.cs:262`),
so a Mux rebuilt against a newer package would claim capabilities it does not implement. Ship a
`TunnelCapabilities.Base` list in the package and have Mux build its list explicitly.

Two related owner decisions: whether the `MuxCloud.Protocol` NuGet package moves to 3.0.0 in lockstep with the server
(it would signal a break that does not exist) or stays on its own line at 2.x (VER-4); and the enroll and sign-out
REST routes, which are part of the machine contract even though they are REST, must keep their paths, request
fields, response fields, and error keys for the whole 3.x line.

### Making future breaks possible

The 2.0.0 mobile binary can never be told to upgrade. The next binary should send `X-Mux-Client: mobile/<version>`
(and the dashboard `web/<version>`), handle `426 ClientUpgradeRequired`, and adopt EAS Update with a fingerprint
runtime version (MOB-17, INS-12). The server treats a missing header as the 2.0.0 contract. With that in place, 4.0.0
can retire 2.0.0-era shapes on a schedule instead of never.

## Workstreams

Each workstream is a coherent unit that one engineer (or agent) can own, with the row IDs it closes. Efforts assume
the existing code quality and test harness. Sequencing notes follow the table.

| # | Workstream | Closes rows | Breaking | Effort |
| --- | --- | --- | --- | --- |
| W1 | **List surface and query conventions.** `Page<T>` on every list route; SQL paging for machines with online filtering before paging; fix admin machines totals; `ListQuery` (`sortBy`, `sortDir`, `fromUtc`, `toUtc`, typed filters) with per-resource allow-lists; machines summary counts; request-history `statusMin`/`failed`/duration filters; `PagedResult` from every `I*Methods` list; dashboard `listQuery` builder and server sort/filter passthrough in `DataTable`; Postman and REST_API.md | BA-17, BA-18, DSU-2, DSU-3, DSU-7, DSU-10, DSU-11, DSU-14, DSU-24 | yes (4 array routes) | L |
| W2 | **Request pipeline and error contract.** Hook-level 401 with SPA and relay exemptions; `RequestContext` first-class fields plus correlation and trace IDs; `ctx.Request.Url.Parameters`; `ErrorResponse` gains `requestId`, `field`, `detailCode`, `args`, denial fields; `X-Request-Id` header; domain exceptions in Core mapped in Server; single-scheme enforcement and `x-token`; route test that every PostAuthentication route rejects anonymous callers | BA-3, BA-5, BA-6, BA-14, AUTH-7, AUTH-12, CS-8, DSU-4, FA-10, I18N-13 | additive (AUTH-7 edge only) | M |
| W3 | **Authorization model.** `RequestTypeEnum` and one operation scope map (REST routes, events, tunnel messages); `AuthorizationService`; RBAC tables with normalized permissions, seeded protected built-in roles, deny-first evaluation, cached effective permissions; effective-permissions endpoints; admin bypass auditing; dashboard role-aware nav from permissions. Owner decision first: full RBAC now, or a recorded departure while tenants are single-user | AUTH-8, AUTH-9, AUTH-10, AUTH-11, BA-29, DSU-5, DSU-29 | additive | XL |
| W4 | **Credentials and MFA.** `credentials` table (`crd_`), show-once `access_`/`secret_` keys, last-4 redaction, direct-header and signed-request auth with skew and nonce replay, account and admin routes, dashboard and mobile pages; TOTP with recovery codes and step-up for enrollment. Owner decisions: API keys in v3.0.0 at all, and MFA timing (PLAN.md 9.9) | AUTH-4, AUTH-22 | additive (MFA opt-in) | L (each) |
| W5 | **Accounting, audit, sessions, rate limits.** Audit columns (correlation, trace, scheme, principal type, session, method, path, request type, authn/authz result, required permission, status); denial auditing from `Api.RunAsync` with flood control; audit store API and tenant-scoped audit routes; tenant-scoped request history and SQL summary; session columns, tenant/account active checks, shorter admin sessions; per-IP limits on login, signup, refresh, enroll, sign-out | AUTH-5, AUTH-6, AUTH-13, AUTH-14, AUTH-17, AUTH-18, BA-20, BA-25 | yes (audit route move, aliasable) | M |
| W6 | **Schema hygiene (migration 3 on all four providers).** `created_utc`/`last_update_utc`/`active`/`is_protected` where missing, backfilled; recorded exceptions for append-only logs if the owner agrees; Mysql index guards; transactional or resumable cascades with a test per parent; schema doc justifying global tables; seeding of new feature keys into existing plans | BA-22, BA-23, BA-24, BA-34, AUTH-3 | additive | M |
| W7 | **Runtime settings management.** `PUT /v1.0/api/admin/settings` with per-field errors and secret-preserving writes; field metadata (live or restart, env-overridden, secret); `POST /v1.0/api/admin/restart`; live reload for safe sections; writable settings mount; audit; settings clamps everywhere; dashboard form with localized labels | BA-10, BA-12, CS-4, DSU-23, I18N-12 (settings part) | additive | L |
| W8 | **Telemetry and observability.** Collector subscribed to `Watson` and `MuxCloud` with OTLP and optional internal `/metrics`; instance telemetry service; meters and spans for auth, sessions, enrollment, tunnel lifecycle, relay by kind, events, push, email, database, maintenance; `_seconds` histograms; auth metrics; Prometheus, Tempo, Grafana, Loki in compose under a profile; `assets/grafana/` folder with domain dashboards; admin external-services card; proxy trust wiring; documented measurement hooks | TEL-2 to TEL-9, AUTH-21, BA-9, BA-31 (observability part), DSU-28, BEN-7 | no | L |
| W9 | **Test architecture.** `src/Test.Aot` plus a 3-OS AOT job; provider contract case per `I*Methods` interface with cross-tenant negatives; OpenAPI-driven route coverage gate plus anonymous/non-admin/other-tenant cases per route; model suite; tokens on test helpers; SQL Server healthcheck in CI | BTA-9 to BTA-12, BTA-8, RR-15, CS-6 | no | L |
| W10 | **Dashboard completion and frontend QA.** Always-visible pager, phone column chooser, bulk actions, URL filter state, View and Duplicate actions, inline validation, per-panel errors with retry, polling fallback, `th scope`, reduced motion, environment chip, Explorer streaming and retry, OpenAPI parameters and schemas from the server, ROUTES.md fixes and backend-gap table; Playwright mock that honors paging/sort/filter, table and error specs, full route list in visual QA with loading/error/modal/menu states and screenshot baselines; `npm run lint` in CI | DSU-6, DSU-9, DSU-12, DSU-13, DSU-15, DSU-16, DSU-18 to DSU-21, DSU-25 to DSU-27, FA-7, FA-12, FA-13, BA-26 | no | L |
| W11 | **Internationalization.** Plural keys and no concatenation across 12 catalogs; lazy locale loading; AST hard-coded-string lint (dashboard and mobile); display-label maps for enums; regional variant decisions; `users.locale` and localized emails; `docs/I18N.md` glossary and conventions; i18n test matrix (en, de, ja or zh, ar, qps-ploc, qps-rtl) on web and mobile; native-speaker review | I18N-1, I18N-2, I18N-4, I18N-5, I18N-7 to I18N-12, I18N-14, FA-11, MOB-4 to MOB-6 | additive (`locale` field) | L |
| W12 | **Mobile next binary.** Client version header and upgrade-required screen; EAS Update with fingerprint runtime and signed updates; remote build numbers; `APP_VARIANT` and EAS environments; missing confirms and empty states; RN render and Maestro or Detox smoke tests; `ConversationView.tsx` and other 500+ line splits; purchase-path policy test; privacy declaration of device name; CI `export:check` and `audit:check`. Store release, not OTA (INSTALLERS > Over-the-air updates) | MOB-8, MOB-9, MOB-15 to MOB-17, INS-6, INS-8, INS-11, INS-12, INS-14, INS-15, INS-19 | no | L |
| W13 | **Repository, docs, release engineering.** Healthchecks and `depends_on` per profile; DOCKERHUB architecture section; CHANGELOG `[Unreleased]` and dated headings; `release.yml` (tag check, multi-arch images, NuGet with symbols and license file, GitHub Release); immutable image tags; `.gitattributes`; secret ignore patterns and private store details out of git; one version source test; REST_API.md full entries for table-only routes; em-dash CI grep; README/PLAN reconciliation; humanizer review step; partial-class and Vite 8 departures recorded | RR-1, RR-4, RR-5, RR-11 to RR-13, BA-33, CS-7, CS-15, CS-16, FA-1, FA-5, INS-7, INS-10, INS-17, INS-20 to INS-25, VER-4, WD-4 | no | M |
| W14 | **Code-level cleanup.** Thread-safety and exception docs; configurable constants; `AccountService` and `MuxCloudServer` splits (`muxcloud-architecture-analysis.md` 7.3, 7.4); `ServerSuites` split | CS-3, CS-12, CS-14 | no | M |
| W15 | **Benchmarking.** `BENCHMARKING.md` plan with hypotheses, `benchmarks/` layout, `src/Test.Benchmark` with a stub machine and a direct-to-mux floor arm, isolated `muxcloud-bench` stack, commands and reports, CI gate | BEN-1 to BEN-8 | no | L |
| W16 | **Simulated user testing.** Baseline session on 2.0.0 now; second session on the v3.0.0 release candidate covering dashboard, mobile, REST, Postman, WebSockets, both install paths; findings triaged by the owner; regression test per approved fix | SUT-1 to SUT-7, BTA-14 | no | L (per session) |

Sequencing. W6 (migration 3) and W2 (request pipeline) go first because W3, W4, and W5 build on the new columns,
the request-type map, and the error contract. W1 can run in parallel with them and should land before W10, which
consumes server sorting. W8 and W9 are independent and can start on day one; W9's route-coverage gate is worth having
before the breaking W1 changes land. W3 and W4 wait on the two owner decisions (RBAC depth, API keys and MFA timing).
W12 must ship to the stores before any v3.0.0 server change that would need a client upgrade, which with the
breaking set above is only MFA. W15 and W16 run last against a release candidate, with a W16 baseline session on
2.0.0 early so its findings can be folded into the plan.

Rough total: two XL-equivalents of authorization work (W3, W4), eight L workstreams, and five M workstreams. Without
W3 and W4 the remainder is roughly two to three months for one engineer; with them, add another one to two months.

### Owner decisions the plan needs

1. RBAC depth in v3.0.0 (full AUTH model, or a recorded departure while tenants stay single-user). Rows AUTH-8 to AUTH-10.
2. Credentials (API keys) in v3.0.0, or a recorded departure. Row AUTH-4.
3. MFA timing. PLAN.md 9.9 and 7 call it the first post-1.0 item. Row AUTH-22.
4. Whether append-only logs (`audit_records`, `request_history`, `machine_connections`) get `active` and
   `last_update_utc`, or a recorded exception. Rows BA-34, AUTH-3.
5. Protocol package versioning (lockstep 3.0.0 or its own 2.x line). Row VER-4.
6. Departures to record in PLAN.md 9: Vite 8, dashboard folder naming, source-generated JSON partial class,
   `/v1.0/api/auth/*` as the token endpoints, dashboard served from the server image.
7. Every version string that moves for v3.0.0 (VERSIONING section 4: agents propose, the owner approves).
