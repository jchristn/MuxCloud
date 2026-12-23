# Mux 3.0.0 Plan

> **Branch note (2026-12-22):** `feature/v3.0.0` was merged to `main` in both repositories and deleted. Where this plan says to work on, push to, or check out `feature/v3.0.0`, read `main`. The rest of the plan is kept as written.

Status: approved direction, written 2026-12-03 for an executing agent. Nothing in this plan has been implemented.

Mux 3.0.0 is one major release of both products, Mux (`~/Code/Mux`) and Mux Cloud (`~/Code/MuxCloud`), built on one branch name in both repositories and shipped under one version number. It has three goals:

1. **Compliance.** Every surface of both products meets the requirements in `~/Code/Agents/requirements`, or carries a written, owner-approved departure. Two audits found 49 gaps and 92 partial rows in MuxCloud and a larger set in Mux, including a live security hole in the Mux local server.
2. **Manageability.** Two refactor passes. Pass 1 runs before feature work and splits the files the rest of the plan has to change. Pass 2 runs after feature work, splits everything that remains, and drives the size baseline to zero. Today the largest hand-written file is 7,726 lines.
3. **Endpoint sync.** Opt-in, end-to-end-encrypted, bidirectional sync of LLM endpoint configurations across a user's machines through Mux Cloud, on every surface.

Breaking changes are allowed, and 2.x compatibility is not a goal. Everything versioned moves to 3 together: the product version, both products' REST and WebSocket paths (`/v3.0/...`), and the tunnel protocol version. A 2.x machine, extension, or mobile app that reaches a 3.0 component gets a clear "upgrade required" answer and nothing more. MuxCloud also becomes fully multi-tenant: teams with members, roles, and shared machines.

The file name predates the wider scope; the owner asked for `ENDPOINT_SYNC_PLAN.md`, and it stays.

---

## Contents

- [0. Read this first (executing agent)](#0-read-this-first-executing-agent)
- [1. Decisions](#1-decisions)
- [2. Versions and compatibility](#2-versions-and-compatibility)
- [3. Phase 0: branch, version, guardrails](#3-phase-0-branch-version-guardrails)
- [4. Phase 1: security hardening](#4-phase-1-security-hardening)
- [5. Phase 2: manageability pass 1 and endpoint data integrity](#5-phase-2-manageability-pass-1-and-endpoint-data-integrity)
- [6. Phase 3: backend contracts](#6-phase-3-backend-contracts)
- [7. Phase 4: frontends and internationalization](#7-phase-4-frontends-and-internationalization)
- [8. Phase 5: observability, tests, docs (parallel track)](#8-phase-5-observability-tests-docs-parallel-track)
- [9. Phase 6: endpoint sync](#9-phase-6-endpoint-sync)
- [10. Phase 7: manageability pass 2](#10-phase-7-manageability-pass-2)
- [11. Phase 8: verification and release](#11-phase-8-verification-and-release)
- [12. Test catalog](#12-test-catalog)
- [13. Risks and later work](#13-risks-and-later-work)
- [Appendices](#appendices)

---

## 0. Read this first (executing agent)

### 0.1 Reading order

1. This plan, top to bottom.
2. `~/Code/MuxCloud/CLAUDE.md`, `~/Code/MuxCloud/PLAN.md` (architecture and the decisions in its section 9).
3. The requirements in `~/Code/Agents/requirements`. `docs/v3/requirements-digest.md` indexes every rule with its source section, but the documents themselves are authoritative.
4. The appendix for the repository and phase you are working in. Each task below cites audit rows (for example `BA-12`, `AUTH-3`) from the two compliance audits. The row gives the evidence (`file:line`) and the remediation detail this plan does not repeat.

### 0.2 Rules that apply to every task

- **Branch.** All work goes on `feature/v3.0.0` in both repositories. Never commit to `main`, never merge to `main`, never force-push. Commit and push to `feature/v3.0.0` at each green milestone, meaning every task whose "Done when" is met with all suites passing.
- **Versions.** Phase 0 sets 3.0.0 everywhere, once. Change no other version number. Do not publish anything (NuGet, Docker Hub, VS Code Marketplace, App Store, Play Store, GitHub releases) without the owner's explicit go-ahead.
- **One version number for everything:** product 3.0.0, API paths `/v3.0` in both products, tunnel protocol 3 (D25, D26).
- **No em-dashes anywhere**: code, comments, docs, Postman, commit messages, UI strings. Phase 0 adds a CI gate.
- **Loopback is `127.0.0.1`**, never `localhost`, in binds, clients, tests, SDKs, defaults, and health probes.
- **Code style** per `CODE_STYLE.md` and `BACKEND_ARCHITECTURE.md`. Namespace first, then `using` directives inside the namespace, System first, alphabetical. XML docs on every public member, none on private ones. `_PascalCase` private fields. No `var`, no tuples, one type per file, no partial classes except the recorded exception (decision D14). A `CancellationToken` on every async method, `.ConfigureAwait(false)` on every await in library code. Specific exception types. Hand-written SQL per provider. PrettyId ids.
- **Parity rule (MuxCloud CLAUDE.md).** A Mux Cloud user interacts with a remote machine exactly as if at the machine. The relay never blocks, masks, or rewrites what the machine returns. Remote-specific behavior lives in Mux, applies to every caller equally, or is the `cloud.allowRemoteToolApproval` switch.
- **The cloud never stores conversation content.** Sync stores ciphertext only (section 9).
- **Tests come with the change.** Each task lists the suites it adds or extends. A task that changes behavior without a test is not done.
- **Size budget.** No file you touch may cross 800 lines, and no file on the baseline list may grow (section 3, task P0.5).

### 0.3 Stop and ask the owner when

- A task needs a version change other than the phase 0 change to 3.0.0, or any publish or release step.
- A requirement cannot be met as written and no departure in section 1 covers it. Propose the departure in writing and wait.
- An audit row turns out to be wrong in a way that changes scope, for example a gap that is much larger than its effort grade.
- A decision is listed in section 1.3 as open.
- Anything would delete user data, rewrite history, or touch production (`app.usemux.ai`).

### 0.4 Build and test commands

| Repository | Command |
| --- | --- |
| Mux | `dotnet build src/Mux.sln` (zero warnings) |
| Mux | `dotnet run --project src/Test.Automated/Test.Automated.csproj --framework net10.0` (net10.0 only, D31) |
| Mux | `dotnet test src/Test.Xunit3/Test.Xunit3.csproj`, `dotnet test src/Test.Nunit/Test.Nunit.csproj` (Test.Xunit became Test.Xunit3 in P5.3) |
| Mux | VS Code extension: `npm ci && npm test` in `src/Mux.VSCode`; dashboard (after P4.1): `npm ci && npm test && npm run test:e2e` in `dashboard/` |
| MuxCloud | `dotnet build src/MuxCloud.sln` |
| MuxCloud | `dotnet run --project src/Test.Automated --framework net10.0`, `dotnet test src/Test.Xunit3`, `dotnet test src/Test.Nunit` |
| MuxCloud | Dashboard (`src/MuxCloud.Dashboard`, which has no `verify` script): `npm test && npm run build && npm run lint && npx playwright test`. Mobile: `npm run verify` in `src/MuxCloud.Mobile` (its `audit:check` step depends on the live npm advisory database; see the phase 0 notes) |
| Both | `scripts/check-source.sh` (or `.bat`): size, em-dash, and `localhost` guardrails (P0.5) |

Suites live in each repository's `src/Test.Shared` and are registered in `MuxSuites.All` and `MuxCloudSuites.All`. Suite and case ids use letters, digits, `_`, and `-`.

### 0.5 Definition of done for the release

Section 11.3 lists the release gates. Every task in phases 0 through 8 is done or explicitly deferred by the owner, both CI pipelines are green on `feature/v3.0.0` across every runner, OS, framework, and database provider, and the owner has approved the merge.

---

## 1. Decisions

### 1.1 Owner decisions (2026-12-03)

| Id | Decision |
| --- | --- |
| D1 | One release, 3.0.0, across every artifact of both products, on `feature/v3.0.0` in both repositories. |
| D2 | Scope: full compliance with `~/Code/Agents/requirements`, two manageability passes, and endpoint sync. |
| D3 | Endpoint secrets are end-to-end encrypted. The cloud stores ciphertext only. |
| D4 | Sync opt-in is per machine and all or nothing, with a per-endpoint "This machine only" exclude. Off by default. |
| D5 | Conflicts merge by field. When two devices change the same field, the change the cloud ordered last wins, the losing value goes to the changelog, and the user gets a notice with one-click restore. |
| D6 | The cloud web dashboard and mobile app can edit the synced set directly, even with every machine offline. |
| D7 | The whole-endpoints-list route survives only as a download of the whole `endpoints.json`. Every write is per endpoint. |
| D8 | Mux's local web dashboard is rewritten in React (FRONTEND_ARCHITECTURE.md), sharing what fits with the MuxCloud dashboard. |
| D9 | 3.0 clients (mobile, cloud dashboard, VS Code) require Mux 3.0 machines, and 3.0 machines require a 3.0 cloud. 2.x compatibility is not a goal (D27). |
| D10 | Every user-visible string on every surface goes through i18n, including the TUI and CLI. Machine-readable output (`--json`, JSONL, logs, wire values) stays untranslated. |
| D11 | Mux's local server gets the parts of AUTHENTICATION.md that fit a single-user local server (section 6.1). Tenancy and RBAC are not applicable to Mux and are recorded as such. MuxCloud gets the full AUTHENTICATION.md model: multi-tenancy (D24), RBAC, API key credentials, and TOTP MFA. |
| D24 | MuxCloud is multi-tenant. A tenant has members with roles, machines belong to a tenant, and one user can belong to several tenants (P3.8). |
| D25 | API path versions track the product major version in both products: Mux `/v3.0/api` and `/v3.0/ws`; MuxCloud `/v3.0/api`, `/v3.0/events`, and `/v3.0/tunnel`. The relay prefix `/m/{machineId}` is unchanged and carries the machine's `/v3.0` paths. |
| D26 | Tunnel `protocolVersion` and `MinimumSupportedVersion` become 3. A 2.x machine's tunnel is closed with 4426 and a message telling the user to update mux. |
| D27 | No 2.x releases. The phase 1 security fix ships in 3.0.0 only. Every `/v1.0/*` request to a 3.0 component (REST, events, WebSocket, enroll) returns `426 ClientUpgradeRequired` in the 2.x error shape, so old clients show a readable message. |
| D28 | Benchmarks (P8.3) are built in 3.0.0 but do not block the release. |
| D29 | Endpoint export masks secrets by default, and a separate audited route exports them unmasked (D21). |
| D31 | .NET 8 is dropped from both products end to end (owner, 2026-12-03): every project, test runner, CI leg, script, installer, package, and doc targets .NET 10 only, and only net10.0 tests run. |
| D32 | MuxCloud consumes `@mux/sdk` as a vendored copy of Mux's `sdk/typescript` (owner, 2026-12-04), refreshed by a script that reads `${MuxRoot:-../Mux}` and checked against the Mux checkout when one is present. | The MuxCloud Docker image and Expo EAS cloud builds cannot see a sibling Mux checkout, and nothing is published to npm before release. |

### 1.2 Defaults this plan adopts

The executing agent follows these unless the owner overrides them:

| Id | Default | Reason |
| --- | --- | --- |
| D12 | No `/v1.0` compatibility adapters in either product. The 2.x error shapes are used only for the `426` answer (D27): `{ "Error", "Message" }` from Mux and `{ "error", "message" }` from MuxCloud, the shapes 2.x clients already display. | One contract per product keeps code and tests on a single path. |
| D13 | Global user identity with tenant memberships. Email stays unique across the service (PLAN.md decision 1). A user picks a tenant after signing in (automatically when there is only one), and every session and token is bound to exactly one tenant. Switching tenants issues a new session. | AUTHENTICATION.md requires tenant-bound sessions, which this gives, without one login per team. Recorded as a departure from its "email unique per tenant, tenant id at login" model. |
| D14 | Recorded departures: the source-generated `TunnelJsonContext` partial class; Vite 8 in place of Vite 6; the MuxCloud dashboard folder naming; `/v3.0/api/auth/*` as the token endpoints; the dashboard served from the server image; append-only logs (`audit_records`, `request_history`, `machine_connections`, `sync_operations`) carry no `active` or `last_update_utc` columns. | Each is either forced by tooling or meaningless for its table. |
| D15 | Sync opt-in is capability-gated inside protocol 3: a machine advertises `endpoints.sync` only while sync is on. | The capability carries the opt-in state. |
| D16 | All endpoint field values are encrypted, not just secrets. | URLs and model names reveal internal hosts and usage. |
| D17 | `AutoApproveTools`, `ToolAutoApproveSeconds`, `MaxAgentIterations`, and `IsDefault` never sync. | Tool policy belongs to the machine whose files and shell are at stake. |
| D18 | No passphrase crosses the network. Clients hand machines the sync key wrapped to the machine's own public key. | Keeps parity (remote unlock works) without the relay ever carrying a usable secret. |
| D19 | The cloud assigns order with a per-space sequence. Wall clocks never decide anything. | Clock skew between machines cannot change an outcome. |
| D20 | Source size budget: over 500 lines warns, over 800 lines fails CI unless baselined, baselined files cannot grow. Methods over 100 lines need a reason in review. Generated files are exempt. | The requirements set no size limit. |
| D21 | `GET /v3.0/api/endpoints/export` returns the whole `endpoints.json` with secret values masked as `"set"` or `"not set"`. `POST /v3.0/api/endpoints/export/unmasked` returns it with raw secrets. That route is audited, sends `Cache-Control: no-store`, is never captured in request history, and is rate limited. It is a recorded departure from AUTHENTICATION.md's "never return raw secrets", at the owner's request. Through the relay, raw values pass through Mux Cloud's memory without being stored, and `REST_API.md` says so. | Masked by default, unmasked only on purpose. |
| D22 | `sdk/typescript` in the Mux repository becomes the one TypeScript client for the Mux API, used by the Mux dashboard, VS Code, the MuxCloud dashboard, and the mobile app. | Four hand-written clients exist today. The v2 break is the moment to stop maintaining four. |
| D23 | Sync is not gated on a billing plan feature. | `DatabaseSeeder` only creates missing plans, so a new feature key would need a data migration. If a gate is added later, the migration ships with it. |
| D30 | One sync space per user per tenant. A user's machines in a tenant share it; teammates do not. | Endpoints and provider keys are personal. A team-shared space would mean a shared passphrase and shared keys, which is later work if wanted. |

### 1.3 Open decisions

None. The 2.x security patch question was settled by D27 and the benchmark gate question by D28.

---

## 2. Versions and compatibility

### 2.1 One version

Every artifact moves to 3.0.0 in phase 0 (task P0.2):

| Artifact | Where the number lives | Today |
| --- | --- | --- |
| Mux .NET projects | `<Version>` in eight `.csproj` files (`Mux.Core`, `Mux.Cli`, `Mux.Server`, `Mux.Desktop`, `Mux.Desktop.Core`, `Mux.Agent`, `Mux.Search`, `Mux.Publisher`) and `Defaults.ProductVersion` in `Mux.Core/Settings/Defaults.cs` | 2.1.0 |
| Mux VS Code extension | `src/Mux.VSCode/package.json` | 2.0.0 (already behind) |
| Mux installers and publisher manifests | Whatever carries a literal version; find them with `grep -rn "2\.1\.0"` | 2.1.0 |
| `MuxCloud.Protocol` NuGet package | `src/Directory.Build.props` | 2.0.0 |
| MuxCloud server | `src/Directory.Build.props`, `Constants.Version` | 2.0.0 |
| MuxCloud dashboard | `src/MuxCloud.Dashboard/package.json` | 2.0.0 |
| MuxCloud mobile app | `src/MuxCloud.Mobile/package.json`, `STORE_VERSION` in `app.config.ts` (store version 3.0.0; the build number and Android `versionCode` rise as usual) | 2.0.0 |
| Docker image tags | Build scripts | 2.0.0 |
| Mux dashboard (new) | Its `package.json` | n/a |
| Mux SDKs `sdk/typescript` (`@mux/sdk`) and `sdk/python` | `package.json`, `pyproject.toml` | 1.5.0, an independent line. Both exist today and drive the CLI's JSONL contract; they are not the REST client of D22. Owner decision 2026-12-03: both move to the single 3.0.0 version (done with P1.1's first commit in Mux). |
| API path version, both products (D25) | Route registrations, clients, SDKs, docs, Postman | `/v1.0` |
| Tunnel protocol version (D26) | `TunnelProtocol.CurrentVersion` and `MinimumSupportedVersion` in `MuxCloud.Protocol` | 1 |

Mux moves the eight `<Version>` elements into one `<Version>` in `src/Directory.Build.props`, as MuxCloud already does, and `Defaults.ProductVersion` reads the assembly's informational version. A `VersionConsistencySuite` in each repository reads every location above and fails if any differ.

`VersionConsistencySuite` also checks that both products' API path versions and the tunnel protocol version equal the product major version, 3.

### 2.2 Who talks to whom

| Client | Server | Result in 3.0 |
| --- | --- | --- |
| Mux 3.0 machine | MuxCloud 3.0 | Full function |
| Any 3.0 client | Mux 3.0 machine, directly or through the relay | `/v3.0` contract through `sdk/typescript` (TypeScript clients) or Mux's own .NET code |
| Mux 2.x machine | MuxCloud 3.0 | Tunnel closed with 4426 and "Update mux to 3.0 to reconnect". Enroll and sign-out on `/v1.0` get `426`. |
| Mobile 2.0.0 | MuxCloud 3.0 | Every `/v1.0` call gets `426 ClientUpgradeRequired` with a message to update the app; the `/v1.0/events` socket closes with the same message. |
| VS Code extension 2.x | Mux 3.0 | `426`. The Marketplace updates extensions automatically. |
| Scripts on `/v1.0` | Either product | `426` with a pointer to the migration guides (P5.4) |

### 2.3 Breaking changes, complete list

**Mux** (detail and row ids in `mux-compliance-audit.md` section 15, route-by-route table in section 4.3):

1. `/v1.0/api` becomes `/v3.0/api`, and `/v1.0/ws` becomes `/v3.0/ws` (D25). No adapter (D12).
2. camelCase JSON on every response, SSE payload, and WebSocket frame.
3. `ErrorResponse { code, message, requestId, errors? }` with stable PascalCase codes (shared with Mux Cloud, P3.5) replaces `ApiError { Error, Message }`.
4. Every collection is paged: `{ items, pageNumber, pageSize, totalCount, totalPages }`.
5. Path ids (PrettyId) replace `?id=` and `?name=`. Old GUID session ids stay readable.
6. Whole-collection `PUT` is removed for endpoints, MCP servers, prompts, subagents, hooks and commands, keybindings, and pricing. Per-record create, replace, and delete replace it, and `GET .../export` covers whole-file downloads where useful (D7, D21).
7. Resource splits and renames per the audit table (`/memory` to `/memories`, `/skills/packs` to `/skill-packs`, `/chat/approve` and `/chat/answer` under `/runs/{runId}/`, and so on).
8. Status codes: 201 on create, 404 on missing ids, 409 on conflicts, 400 with field errors, 429 on repeated auth failures.
9. Typed bodies replace anonymous objects and the `JsonNode` settings merge.
10. Usage routes take `fromUtc` and `toUtc` instead of Unix milliseconds.
11. The dashboard page no longer embeds the API key (P1.1).
12. CORS is closed by default: `rest.corsAllowOrigin` (string, default `*`) becomes `rest.allowedOrigins` (array, default empty). The loader migrates a non-`*` value and drops `*` with a logged warning.
13. `/v3.0/ws` authenticates with short-lived tickets or a bearer header. `?apiKey=` is removed. Event names are snake_case, and error frames use `ErrorResponse` codes.
14. CLI: `mux serve --no-auth` is removed. `--api-key <value>` is deprecated in favor of `--api-key-file` and `MUX_REST_APIKEY`. `mux mcp serve --http` binds `127.0.0.1`.
15. Config files gain ids (`id` on endpoints, MCP servers, prompts, subagents, hooks, commands, search providers). Downgrading after 3.0 writes them is unsupported, and the migration guide says so.
16. Public .NET API changes in `Mux.Core` and `Mux.Server` (tuples removed, token parameters added, store split), listed in the migration guide.

**MuxCloud** (detail in `muxcloud-compliance-audit.md`, "Proposed breaking changes"; its constraints from 2.0.0 clients no longer apply under D27):

1. `/v1.0/api`, `/v1.0/events`, and `/v1.0/tunnel` become `/v3.0/api`, `/v3.0/events`, and `/v3.0/tunnel` (D25). Enroll and sign-out move with them.
2. Tunnel protocol version 3 (D26). The welcome carries tenant context (P3.13).
3. Multi-tenancy (D24, P3.8). Sessions and tokens are tenant-bound. Login returns the user's tenants, and the client selects one. Machines are tenant-owned. List routes are tenant-scoped. New routes cover tenants, memberships, invitations, and roles.
4. One error contract with Mux: `ErrorResponse { code, message, requestId, errors? }` plus the AUTHENTICATION.md denial fields, replacing `{ error, message }`.
5. `GET /v3.0/api/devices`, `/billing/plans`, `/admin/plans`, and `/admin/accounts/{id}/overrides` return `Page<T>` instead of arrays.
6. Audit moves to tenant-scoped `/v3.0/api/audit`. `/admin/audit` is removed.
7. A request carrying both a bearer token and a session cookie with different credentials gets `400 AmbiguousCredentials`.
8. The access-token lifetime clamp narrows to 15 to 60 minutes.
9. Accounts with MFA on get `202 MfaRequired` at login. MFA is opt-in.

Nothing from the 2.x contracts survives except the `426` answer (D27).

---

## 3. Phase 0: branch, version, guardrails

Both repositories. Nothing else starts until phase 0 is done.

**P0.1 Create the branch.** First step of the whole plan:

```
cd ~/Code/Mux      && git checkout main && git pull && git checkout -b feature/v3.0.0 && git push -u origin feature/v3.0.0
cd ~/Code/MuxCloud && git checkout main && git pull && git checkout -b feature/v3.0.0 && git push -u origin feature/v3.0.0
```

Done when: both branches exist on origin.

**P0.2 Set 3.0.0 everywhere.** Section 2.1, including the single Mux `<Version>`, and `VersionConsistencySuite` in both repositories. Done when: every artifact builds and reports 3.0.0, and the suite passes.

As built (2026-12-03):
- **Mux version source.** The one `<Version>` is in `src/Directory.Build.props`. Every reader moved with it: `release.yml`, the installer and launcher scripts (`scripts/*/build-installers.*`, `scripts/common/linux-apps.sh`, `scripts/macos/app-bundle.sh`, `scripts/windows/mux-apps.ps1`), and the three script harnesses in `scripts/tests`. `Defaults.ProductVersion` reads the assembly's informational version. `CloudMachineInfo.MuxVersion()` and the desktop app's embedded server now use it instead of their own readers (the desktop one reported the `+commit` suffix). The six `Test.*` projects keep their own `0.5.0`; they do not ship.
- **Protocol package.** Mux's tunnel path, enroll path, and protocol version come from `MuxCloud.Protocol`, and 3.0.0 is unpublished. Mux.Core references the MuxCloud checkout at `MuxCloudRoot` (default `../MuxCloud`) when present, else the `MuxCloud.Protocol` 3.0.0 package, the same switch 2.0 development used (PLAN.md decision 6). `release.yml` does not check MuxCloud out, so a Mux release build needs the 3.0.0 package published first. Remove the switch when it is.
- **Paths and protocol.** `/v1.0` became `/v3.0` in both products: routes, clients, tests, docs, Postman, the mobile app, and the dashboards. The tunnel protocol is 3. Until P3.12 and P3.13, a `/v1.0` request to Mux Cloud gets a JSON 404 (never the SPA shell), and a protocol-1 hello is closed with 4426 and the existing message.
- **Suites.** `VersionConsistency` in both repositories: every version site, the protocol version and paths, a scan of source, docs, and Postman for `/vN.0/(api|ws|events|tunnel)` paths on another version, and (MuxCloud) the health route and a 4426 close for a protocol-1 hello.

**P0.3 Agent instructions in both repositories.**
- MuxCloud `CLAUDE.md`: the Git rule changes to "all work on `feature/v3.0.0` in both repositories until the owner approves the merge", and the plan is listed beside `PLAN.md`.
- Mux has no `CLAUDE.md`. Add one with the same rules (section 0.2), the build commands, and a pointer to this plan.
- `PLAN.md` gets a pointer here and a section 9 entry for each decision in section 1. Its decision 1 is updated for multi-tenancy (D13, D24).

**P0.4 CI on the branch.** Both repositories' workflows run on every push and pull request to `feature/v3.0.0`. MuxCloud CI checks out Mux `feature/v3.0.0` (and the reverse) for the cross-repository suites in section 12.3. Done when: both pipelines are green on the branch.

As built: Mux `ci.yml` checks MuxCloud `feature/v3.0.0` out into `.muxcloud` in every job and sets `MuxCloudRoot`, and gains a `pull_request` trigger; `vscode-extension.yml` also runs on pushes to the branch. MuxCloud `tests.yml` (already on every push and pull request) gains a `mux` job that builds Mux `feature/v3.0.0` against the pushed protocol, sets `MUX_REPO` for section 12.3, and runs Mux's `VersionConsistency`, `CloudTunnel`, `CloudHost`, and `CloudGroundwork` suites. Both guardrail scripts run in CI (P0.5).

**P0.5 Guardrail scripts.** Each repository gets `scripts/check-source.sh` and `scripts/check-source.bat`, run in CI and by the local verify scripts. They check:
- **Size** (D20): `.cs`, `.ts`, `.tsx`, `.js` over 800 lines fail unless listed in `source-size-baseline.json` with their current count. A listed file fails if it grows. Over 500 lines warns. Files with an `<auto-generated>` header are skipped.
- **Em-dash:** U+2014 anywhere in tracked text files fails. Start with a baseline count per file (Mux has 2,108 lines in 258 files) that may only fall. Phase 7 drives it to zero.
- **`localhost`** in non-doc source fails, with the same falling baseline.

Done when: both scripts run in CI with committed baselines, and a deliberately oversized test file fails them.

As built: one implementation, `scripts/check-source.cs` (a .NET 10 file-based app, identical in both repositories), behind `check-source.sh` and `check-source.bat`. Baselines are `scripts/source-size-baseline.json`, `scripts/em-dash-baseline.json`, and `scripts/localhost-baseline.json`; `--ratchet` lowers them and never raises one. A line that also says `check-source: allow-localhost` is not counted, for tests that must name the host. `SourceGuardrails` in both repositories runs the check on the repository and proves each rule on a throwaway repository (`OversizedFileFails` and seven more). Starting baselines: Mux has 31 baselined oversized files, 2,106 em-dash lines in 257 files, and 169 `localhost` lines in 83 files (tests 72, third-party skill content 20, localization catalogs 22, product source the rest). MuxCloud has one oversized file (`ConversationView.tsx`, P4.4) and no em-dash or `localhost` lines; its two em-dash test literals became `\u2014` escapes.

**P0.6 Appendices.** The analysis behind this plan is already in `docs/v3/` (see Appendices). Keep it as reference. Update the audits only if a fix invalidates a row, and add a dated note when you do.

**Phase 0 notes for the owner (2026-12-03).**
- **SDK versions and D22.** `sdk/typescript` is not new: it is `@mux/sdk` 1.5.0, a driver for the CLI's JSONL contract, beside `sdk/python` 1.5.0 (audit row RR-7 now carries a dated note). Two questions: whether the two SDKs join the single 3.0.0 version, and where the D22 REST client lives (a module in `@mux/sdk`, or a new package such as `sdk/typescript-api`). Owner decisions 2026-12-03: both SDKs move to 3.0.0, and the D22 REST client is a module of `@mux/sdk` itself (`sdk/typescript`), not a new package. Mobile audit:check: the owner approved upgrading or allowlisting the new advisories (done early in phase 1).
- **Mobile `audit:check`.** `npm run verify` in `src/MuxCloud.Mobile` fails at `audit:check` on `main` as well as on the branch: five advisories published since the allowlist was last reviewed (cross-spawn, glob, minimatch, node-forge, terser) and one allowlist entry no longer reported. CI does not run this step. Triage is a security call for the owner.

---

## 4. Phase 1: security hardening

Mux. Audit rows `AUTH-1` to `AUTH-7`, `AUTH-11`, `AUTH-14`, `BA-17` in `mux-compliance-audit.md` section 5.

**P1.1 Stop leaking the API key.** Today `/` and `/dashboard` are served without authentication, the page embeds the API key (`MuxServer.cs:372-383`, `DashboardPage.cs:42`), CORS defaults to `*` (`RestServerSettings.cs:19`), and the server never checks `Host`. Any web page can fetch the dashboard, read the key, and drive the API.
- Remove the key from the page.
- The dashboard signs in through a one-time bootstrap code. `mux serve`, the tray, and the desktop app open the dashboard with a short-lived code in the URL fragment, which the page exchanges for a session cookie (`HttpOnly`, `SameSite=Strict`) at `POST /v3.0/api/session`. A typed sign-in with the API key is the fallback.
- Validate `Host` against `127.0.0.1:<port>` and the configured bind, which blocks DNS rebinding.
- Default `allowedOrigins` to empty.

Relayed requests keep working because the tunnel forwarder authenticates them, as today. This task lands in the current dashboard first, since the React rewrite comes later. It ships in 3.0.0 only (D27).

**P1.2 Key handling.**
- Compare keys in constant time.
- Generate keys from a cryptographic random source.
- Accept the key from `--api-key-file`, `MUX_REST_APIKEY`, or the settings file, not the command line (where it shows in process lists). `--api-key` stays, deprecated, with a warning.
- Remove the key from WebSocket URLs and use tickets instead (P3.2).
- Remove `--no-auth`.

**P1.3 Rate limiting and request ids.** Per-source limits on failed authentication, returning `429` with `Retry-After`. An `X-Request-Id` on every response, echoed into error bodies and logs. `/v3.0/api/cloud/login` (signing the machine in to Mux Cloud) accepts only direct loopback callers, because it takes the user's cloud password. This is the one remote-specific restriction, and it is justified because the parity rule covers using mux, not handing a password through the relay.

Tests: `LocalServerSecuritySuite` with cases `DashboardHasNoKey`, `BootstrapCodeSingleUse`, `BootstrapCodeExpires`, `HostHeaderRebindingRejected`, `CorsClosedByDefault`, `ConstantTimeCompare`, `KeyNotOnCommandLine`, `FailedAuthRateLimited`, `RequestIdEchoed`, `CloudLoginLoopbackOnly`, and `RelayedRequestsStillWork`. Done when: the suite passes and the dashboard works locally and through the relay.

Phase 1 notes (as built, 2026-12-03):
- The dashboard HTML is still served without authentication, but it carries no secret, and every data call requires the session cookie or the bearer key.
- A server started without a configured key generates one for the life of the process. There is no unauthenticated mode.
- `Host` accepts `127.0.0.1`, `[::1]`, and the configured bind name; `localhost` only when it is the configured bind name; any IP literal on a wildcard bind.
- `/openapi.json` still sends `Access-Control-Allow-Origin: *` (set by Watson's OpenAPI handler; the document holds no secrets). The sign-in screen is English only until P4.2.
- `LocalServerSecuritySuite` also has `WebSocketTicketsReplaceKeyInUrl`; `POST /v3.0/api/ws-tickets` landed here rather than in P3.2.

---

## 5. Phase 2: manageability pass 1 and endpoint data integrity

Pass 1 splits the files the later phases must change, so new code lands in small files. Every split is behavior-preserving: same tests green before and after, no public API change except where noted, and composition rather than partial classes. Detail and line ranges are in `mux-endpoint-analysis.md` section 7.1 and `muxcloud-architecture-analysis.md` section 7.

### 5.1 Mux splits

| Task | File (lines) | Split |
| --- | --- | --- |
| P2.1 | `Mux.Core/Settings/SettingsLoader.cs` (1,939) | Thin static facade over instance stores, each with async variants: `ConfigDirectory`, `AtomicFile` (also makes `settings.json` writes atomic), `ConfigSeeder`, `EndpointStore`, `EndpointsFile`, `EndpointResolver`, `SettingsStore`, `SettingsNormalizer`, `SettingsEnvironmentOverrides`, `PromptStore`, `McpServerStore`, `KeybindingStore`, `SubagentStore`, `PricingStore`, `SkillIndexStore`, `EnvironmentReferenceExpander`. The seven nested wrapper types get their own files. |
| P2.2 | `Mux.Cli/App/MuxTuiApp.cs` (7,726) | Collaborators behind a narrow `ITuiShell` interface (notices, modals, sidebar and footer refresh, the sync context): `TuiEndpointController`, `TuiModelSettingsController`, `TuiFirstRunWizard`, `TuiThemeController`, `TuiSessionController`, `TuiSessionMetadataCommands`, `TuiSessionBrowser`, `TuiTurnRunner`, `TuiThinkingIndicator`, `TuiComposerController`, `TuiCompletionController`, `TuiMemoryCommands`, `TuiPluginHooks`, `TuiMcpController`, `TuiSkillsController`, `TuiSkillPacksController`, `TuiLoopsController`, `TuiProcessesController`, `TuiCloudCommands`, `TuiUsageView`, `TuiCommandCatalogBuilder`, with shared state in `TuiContext`, cross-calls through `TuiControllers`, and layout constants in `TuiLayoutMetrics`. `MuxTuiApp` keeps construction, layout, the render loop, and the shell. |
| P2.3 | `Mux.Desktop/Shell/MainWindow.cs` (4,738) | `MainWindowLayoutBuilder`, `ConversationTabsController`, `ModelPickerController`, `DesktopSlashCommandRouter`, `TranscriptRenderer`, `ThreadPersistenceController`, `ThemeLocaleController`, `NativeMenuBuilder`, `OverviewPanel`, `WindowLauncher`, plus `ComposerController` and `TurnController` (needed to bring `MainWindow` under 800 lines) |
| P2.4 | `Mux.Server/Documentation/ApiDoc.cs` (2,347) | `ApiDocTags`, `ApiDocConfiguration`, `OpenApiBuilders`, and one route class plus one schema registrar per tag, with `ApiDoc` kept as a one-method `Configure` facade. Phase 3 rewrites the content for `/v3.0`, so this split is the frame it lands in. |
| P2.5 | DTO files with many types: `Models/ConfigDtos.cs` (15 types), `ChatDtos.cs` (14), `ServerDtos.cs` (12), `RunDtos.cs`, `SettingsDto.cs`, `UsageDtos.cs`, extra types in `Routes/EndpointRoutes.cs` and `Cli/Commands/EndpointCommand.cs` (7) | One type per file, into `Requests/` and `Responses/` folders ready for P3.1 |
| P2.6 | `Mux.Server/Routes/ChatRoutes.cs` (1,161) | `ChatRoutes` (registration), `ChatStreamHandler`, `ChatApprovalRoutes`, `ModelLoadRoutes`, `ChatTurnPersister`, `ChatEventMapper`, `BrowserInteractionBroker`. Split now because P3.1 rewrites every route. |
| P2.7 | `Mux.Desktop.Core/I18n/DesktopStrings.cs` (10,826, generated) and `DashboardStrings.cs` (2,478) | `tools/i18n/gen.js` emits one class per locale (desktop locales in two parts to stay under 800 lines). P4.2 replaces the source of truth, so keep this split mechanical. |

`DashboardTemplate.cs` (3,387) is not split. Phase 4 replaces it with the React dashboard and deletes it.

### 5.2 MuxCloud splits

| Task | File (lines) | Split |
| --- | --- | --- |
| P2.8 | `MuxCloud.Core/Services/AccountService.cs` (724) | `SignupService`, `SessionService`, `PasswordService`, `OneTimeTokenService`, `Helpers/AccountInput.cs`, and a smaller `AccountService` (profile, deletion, admin updates). P3.6 and P3.8 build on these. |
| P2.9 | `MuxCloud.Server/MuxCloudServer.cs` (556) | `Events/MachineEventFanout.cs`, `Services/MaintenanceLoop.cs` |
| P2.10 | `Test.Shared/Suites/ServerSuites.cs` (594) | One suite per feature area |

### 5.3 Endpoint data integrity (Mux)

Each of these is a bug in 2.1.0, found during analysis (`mux-endpoint-analysis.md` section 0). They come before any new endpoint code because sync would copy them to every machine.

**P2.11 Regression tests first.** `EndpointDataLossRegressionSuite` has a failing case per bug:
- `SavePreservesAuthPlacement`, `SavePreservesAuthParameterName`: `SettingsLoader.CloneEndpoint` (`:1850`) drops both on every save.
- `CloneCopiesEveryProperty` (reflection over `EndpointConfig`).
- `WholeListSaveKeepsConcurrentAdds`: the dashboard `PUT` and the desktop Endpoints window save stale full lists.
- `VsCodeRenameKeepsApiKey`, `DashboardDuplicateKeepsApiKey`.
- `DesktopImportKeepsHeadersRegionProject`.
- `ParseErrorNeverOverwritesFile`: the TUI's `LoadEndpointsSafe` returns an empty list.
- `AgentSidecarCloneKeepsApiKey` (`AgentLoop.cs:1451`; confirm first, then fix).

**P2.12 `EndpointStore` and `EndpointMutations`** in `Mux.Core/Endpoints/`. `EndpointStore` handles load, normalize, and save. It:
- mints a missing `id` (PrettyId, prefix `ep_`);
- re-mints a duplicated id;
- takes a cross-process lock file (`~/.mux/endpoints.lock`) around every load-modify-save;
- clones with `EndpointConfig.Clone()`;
- refuses to save after a parse error.

`EndpointMutations` is the only way to change endpoints. Its operations are add, patch (named fields), rename, delete, duplicate, import, set default, set effort, set thinking, and set exclude. Each takes the lock, applies one change against the current file, and returns an `EndpointChangeSet` (ids, field keys, before and after hashes, origin `local`, `rest`, `relay`, `sync`, or `file`). The same pattern (an id, a store, and a mutations service) applies to MCP servers, prompts, subagents, hooks and commands, keybindings, pricing, and search providers, because P3.1 removes their whole-list `PUT` routes too.

**P2.13 Every writer on the new path.** The TUI and desktop call `EndpointMutations` directly. REST callers reach it through the P3.1 routes. Done when: nothing outside the stores calls a whole-list save for any config type (the TUI, the desktop windows, and the CLI change one record per action through the mutations services, `ConfigRecordEditor`, or keyed `ApplyEdits`), except the transitional REST routes P3.1 removes and the whole-settings `SaveSettings`, whose search-provider list P3.1 preserves from disk; and the P2.11, `ConfigRecordEditor`, and `TuiConfigWriters` suites pass.

**P2.14 File watcher and change events.** `EndpointsFileWatcher` (modeled on `SessionStoreWatcher`, with its debounce and poll fallback) and a general `ConfigFileWatcher` raise `endpoints_changed` and `config_changed` for any change to the files, including hand edits and other processes. Every surface subscribes and reloads: the desktop model picker and Endpoints window, the TUI endpoint controller (through `ConfigChangeSubscription`, wired after the MuxTuiApp split), the dashboard, and VS Code. Tests: `EndpointStoreSuite`, `EndpointMutationsSuite`, `EndpointsWatcherSuite` (section 12.2).

Phase 2 notes (as built, 2026-12-03):
- Until P3.1 removes it, the whole-list `PUT /v3.0/api/endpoints` is an upsert matched by id, then name. Endpoints not sent are kept; deleting goes only through `DELETE`.
- `EndpointStore` keeps an id index by name (`endpoints.ids.json`) so ids that an older version dropped are restored. The lock is `endpoints.lock` in the active config directory (not a fixed `~/.mux`), so overrides and tests stay isolated.
- REST mutations record origin `rest` for every caller until P3 adds a relay marker to the request.
- P2.10 keeps the two existing suites (`HttpApi`, `TunnelRelay`) in their own files rather than splitting further, so case ids and result history are unchanged.
- P2.7 removed the em-dashes and `localhost` from the authored desktop strings rather than carrying them into the generated per-locale files.
- P2.2: `MuxTuiApp` went from 7,726 to 1,399 lines (still above 800, so it stays on the size baseline for pass 2 in section 13); every new collaborator is under 800. Effort and thinking display live in `TuiModelSettingsController`, not the endpoint controller.
- P2.13: the TUI and every desktop config window (prompts, subagents, MCP servers, plugins, search providers, pricing, keybindings) write one record per action; desktop windows also reload when their file changes (`ConfigWatchController.Track`). The TUI reloads through `TuiConfigWatch`. Adding an endpoint or MCP server with a name in use is refused rather than overwriting. An added active prompt profile or default search provider demotes the others. `SkillManager.SaveSkillIndex` still writes whole; skills are not a P2.12 config type.
- P2.14: the watchers live in `Mux.Core` (`EndpointsFileWatcher`, `ConfigFileWatcher`, `ConfigChangeSubscription`); the local server forwards their events on `/v3.0/ws` to `all: true` subscribers. `config_changed` carries the section and file name, not item ids, until P3.2. Suppressing the sync engine's own writes is opt-in (`EndpointMutations.SuppressFileEvents`) and works only within the writing process.

Phase 3 notes, Mux (as built):
- P3.1: until the React dashboard (phase 4), the old dashboard and VS Code reach v3 through client adapters (`Assets/dashboard-api.js`, `src/api/wire.ts`, `src/api/recordSync.ts`). Routes not converted to per-record writes (sessions, processes, memories, skills, worktrees, usage events, prompt-catalog keys) keep their 2.x paths under `/v3.0` with v3 casing, errors, and paging until P4.1; endpoints use `PATCH`, not `PUT`. A series route returns all buckets unless `pageSize` is given. Generic lists sort only where a route registers sort fields. The endpoint `DELETE ?scope=` is validated but acts only once sync lands. `SettingsStore.Save` keeps `externalSearch.providers` from disk. The unmasked endpoint export writes the `endpoints.export_unmasked` audit event.
- P3.2: `server.connected` is `server_connected` and the `notify-transcript` action is `notify_transcript`. A refused WebSocket upgrade gets one `ErrorResponse` frame, a 1008 close, and an `auth.websocket_denied` audit record. `config_changed` carries `recordIds`. Tool results in the stream carry the full result.
- P3.3: settings administration is `GET /v3.0/api/settings`, `GET /v3.0/api/settings/fields`, and `PATCH /v3.0/api/settings` (validated, per-field errors). The whole-object `PUT /v3.0/api/settings` stays for 3.0, audited, because the current dashboard and VS Code send whole objects; P4.1 moves them to `PATCH`; the owner chose (2026-12-03) to keep `PUT` through 3.0. `POST /v3.0/api/restart` restarts `mux serve`, the tray agent, and the desktop's server in process. Request-history rows have their own `rqh_` ids and keep `requestId` in a column. Only `sync.unlock` is audited automatically; phase 6 routes must call `RecordAsync` for `sync.enable`, `sync.disable`, and `sync.reset`.

Phase 5 notes, MuxCloud (as built):
- P5.4: REST_API.md has an entry for every one of the 96 routes plus the two API document routes; the `DocsParity` suite checks that OpenAPI, REST_API.md, and the Postman collection list the same operations. D20 covers source files only, so REST_API.md (about 3,800 lines) is not size-limited. `release.yml` runs only on a `v<version>` tag push (a manual run is a dry run), refuses an existing image tag or NuGet version, and moves `latest` only for stable versions. `MuxCloud.Protocol` packs `LICENSE.md` as its license file. Compose `required: false` dependencies need Docker Compose 2.20 or later. The `/v1.0` 426 answer points to `docs/MIGRATING_TO_3.0.md`. The `/machines` overflow on Linux was a truncation cap acting as a minimum column width (`cell-fluid` fixes it).

Phase 4 notes (as built):
- P4.1 wave 1: the last 2.x-shaped Mux routes are per-record: `/sessions/{id}` (POST creates `ses_` ids), `/processes/{id}` and `/processes/stop-all`, `/memories/{id}`, `/skills/{id}` with `/skill-categories` and `/skill-packs/{id}`, `/worktrees/{name}`, `/usage/events/{id}` with `fromUtc`/`toUtc` (ISO 8601, end exclusive) replacing millisecond `from`/`to`, and `/prompt-catalog/{key}`. The `@mux/sdk` REST module is generated from the server's OpenAPI document (`generate-rest --check` gates drift), so SDK generation also corrected OpenAPI schemas. Referenced nested objects are optional in SDK types until OpenApiBuilders gets a nullable-reference form (P5.4). VS Code writes one record per action and patches settings; its v2 adapters are deleted. Saved sessions keep every message field (tool calls and reasoning).
- P4.1 wave 2: the React dashboard is served at `/dashboard` by `DashboardAssets` (`/` redirects; relay base path honored). `dotnet build` runs the npm build when `dashboard/node_modules` exists; `MuxRequireDashboard=true` (CI) makes a missing build an error. Pages call the server only through the `@mux/sdk` `MuxClient` (the follow-up, merged as `v3/p4-sdkdash`); the SDK gained `MuxHttp.sendUnchecked`, `ApiError.retryAfterSeconds` from `Retry-After`, `MuxClient.socketUrl`, and `openApiDocument`. Server fixes found while moving pages, covered by `RestDashboardFixesSuite`: endpoint DTOs report the effective defaults (`EndpointConfig.DefaultMaxTokens` 8192, `DefaultContextWindow` 32768), keybinding writes validate the chord (400 on an invalid chord, so `Mux.Server` references the pinned `TUIKit` 1.14.0 that `Mux.Cli` already uses), usage queries refuse an unknown `range` with 400, and the chat turn persister now saves each turn's tool calls and tool results (not only the prompt and reply), so a resumed conversation shows its tool cards. The old dashboard is deleted. macOS visual baselines only; Linux skips the comparison until a Linux baseline run.
- P4.2 (Mux): one catalog source in `src/Mux.Localization/Catalog/<locale>/<area>.json` (about 3,100 English keys, 12 locales plus `qps-ploc` and `qps-rtl`), CLDR plural categories as suffix keys selected by `PluralRules`, and shared formatters. Locale order: `MUX_LOCALE`, the `locale` setting, `LC_ALL`/`LC_MESSAGES`/`LANG`, the OS culture, English. Desktop reads the catalog at run time through `LocalizationService`; VS Code bundles are generated by `tools/i18n/gen.js` (`--check` in CI) and looked up by English text because `vscode.l10n.t` requires it. The React dashboard keeps its own i18next catalogs. `ErrorLocalizer` localizes `message` by `Accept-Language` and never changes `code`, `detailCode`, `field`, or `requestId`. `scripts/check-i18n.sh` checks completeness, plurals, placeholders, orphans, and hard-coded C# literals against `scripts/i18n-literal-baseline.json`. `Test.Shared/Support/LocaleIsolation.cs` resets the process locale around every suite. The TUI confirm key hint ` (y/n)` stays English because the keys are literal. Known gaps: Mux.Core exception text is English, native desktop menus do not rebuild on a runtime language change, and the usage heatmap legend uses fixed columns.
- P5.1 (Mux): new instruments in `MuxCloudTelemetry`, `MuxAuthTelemetry`, `AuthTelemetry`, `MuxMcpServerTelemetry`, and `MuxConfigTelemetry`; histogram buckets in `MuxHistogramCatalog`; `TelemetryLabels` checks every instrument's tag keys against an allowlist. A relayed `traceparent` is continued. Known gaps: `mux mcp serve` calls start a new trace (the MCP host exposes no request headers) and relayed WebSocket spans are roots (`ws.open` carries no headers). Grafana dashboard JSON is exempt from D20 like other generated files. The VS Code CI job runs on Linux only.
- D31: both repositories target `net10.0` only (singular `TargetFramework` in `src/Directory.Build.props`). Scripts still accept `net10.0` as an explicit framework argument and refuse `net8.0`.
- P5.3 (Mux): `RestRouteContract` generates cases from the live route table and `/openapi.json` for all 158 `/v3.0` operations (156 called with valid input from `RouteContractFixtures`; only `restartServer` is excluded, and a stale fixture or exclusion fails): documented 2xx with the body validated strictly against its schema, 400 `ErrorResponse` for malformed bodies and ids, 404 for unknown ids. `OpenApiAccuracy` compares all 111 component schemas with their .NET types (properties, nullability, maps). Maps are served as `additionalProperties` by `OpenApiDocumentWriter`, because Watson's schema model has no such field. Bugs found and fixed: `POST /chat` never recorded usage (no session id), `DELETE /usage/events/{id}` returned 404 for a non-integer id (now 400), and three operations lacked their documented 400.
- P5.4 (Mux): `docs/REST_API.md` (kept at that path) covers all 160 operations (158 under `/v3.0/api` plus `/openapi.json` and `/swagger`) with captured responses; new `MCP_API.md` and `docs/MIGRATING_TO_3.0.md`; Postman covers every operation. `DocsParity` checks OpenAPI, REST_API.md, Postman, and the route table against each other. Mux's size rule covers `.cs`, `.ts`, `.tsx`, and `.js` only, so docs are not size-limited. The migration guide's .NET API list waits for P7.9.
- Phase 5 fixes (Mux): `mux mcp serve --http` defaults to `127.0.0.1` (it was `localhost`, which binds only `::1` on macOS), as section 2 item 14 requires; new Ollama endpoint defaults in the TUI and desktop forms use `127.0.0.1`. `POST /v3.0/api/restart` under `mux serve` rebinds its port: `MuxServer.Stop` now stops the Watson listener before cancelling its token (cancelling first left the socket open), and `mux serve` subscribes to restart requests before listening. `AgentLoopOptions.RunId` (optional) lets the hub's run id reach the loop.
- P4.4 (MuxCloud): `@mux/sdk` is vendored at `src/vendor/mux-sdk` by `scripts/vendor-mux-sdk.sh` (or `.bat`), whose README records the Mux commit; `check-source` runs `--check` when a Mux checkout is present (`MuxRoot`, default `../Mux`) and skips it otherwise, and the `VendoredMuxSdk` suite checks the copy. Vendored `.ts` files carry an `<auto-generated>` header, which exempts them from the size rule. The Dockerfile copies the vendor folder into the dashboard build. The mobile machine socket is an SDK `MuxSocket` dialing the relay's cloud-ticketed URL (the SDK's own ticket route issues a machine ticket the relay does not accept). Chat streaming keeps an XHR transport with the SDK's `SseParser`, because React Native fetch does not stream. Settings are saved as a `PATCH` of changed fields. `ConversationView.tsx` is 205 lines, with hooks in `src/state/conversation/` and components in `src/components/chat/`. `parity.json` follows the React dashboard's 23 routes with SDK operation ids; request history, audit, the API explorer, and sync are not in the phone app for 3.0 (owner, 2026-12-04; the web dashboard's embedded machine dashboard covers them, and sync screens come with phase 6). EAS Update uses a fingerprint runtime and code signing: the certificate is committed at `src/MuxCloud.Mobile/certs/certificate.pem`, and the private key is kept in the owner's private ops folder, never in the repository. The Maestro flows are written but were not run (no booted simulator or Java on the build machine).
- P4.5: `kind` is `choice` (default) or `confirm`; a `confirm` call with options (other than an empty array) or `multi_select: true` is `invalid_arguments`. `confirmed` is null when the user answered in free text. The run summary and run-state replies list `pendingQuestions` (id, question, `kind`, options, `multiSelect`). In print mode a `confirm` question gets a no-user answer telling the model to take the safer choice and state the assumption.
- P4.3: the API Explorer stays admin-only at `/admin/explorer`. Spanish uses "grupo" for team because "equipo" already means a machine. Playwright screenshot baselines exist for macOS only; Linux baselines are committed (P5.4 slice), and the CI dashboard job runs inside the Playwright Docker image matching `@playwright/test`, so the two versions move together. Backend gaps listed in the dashboard's ROUTES.md: no member search, users sort only by email and created date, no MFA QR code.
- P4.2 (dashboard): catalogs are split per area under each locale; `docs/I18N.md` holds the rules and glossary.

- P5.1 (MuxCloud): a Radiant collector on the Watson and MuxCloud sources exports OTLP (optionally traces only, for Tempo), serves an internal Prometheus listener that is never on the public port (127.0.0.1:9464 by default), and ships logs to Loki, all off until configured. Instruments are static per the .NET convention, so BA-9 is partly met. Auth latency comes from Watson's per-route histogram. Not done: TEL-8 (external-services card), TEL-9 (proxy-trust telemetry), BEN-7 docs.
- P4.2 (MuxCloud server): migration 5 adds `users.locale`, set at signup from the body or `Accept-Language` and through `PUT /v3.0/api/account`; all 9 email templates are localized in the 12 locales. The Arabic and Russian plural wording of the invitation expiry wants a native review.

Phase 3 notes (as built):
- P3.13: the capability constant is `TunnelCapabilities.EndpointSync` ("endpoints.sync"), matching P6.1. `TunnelCapabilities.Base` holds the five relay capabilities and `OptIn` the gated ones; the relay advertises `Base` plus enabled opt-ins, and Mux advertises its explicit `CloudTunnelCapabilities.Implemented` list, with endpoint sync off until phase 6. The legacy `/v1.0/tunnel` path is `TunnelEndpoint.LegacyPath`. Tenant fields in the welcome wait for P3.8.
- P3.11: suite id `SettingsAdmin` (file `SettingsAdminSuites.cs`). Field metadata covers 65 settings; a 400 carries per-field `errors` (`UnknownSetting`, `InvalidType`, `OutOfRange`, `InvalidValue`, `Required`, `EnvironmentOverridden`) through `SettingsErrorResponse` until P3.5's `ErrorResponse` replaces it. Docker mounts `muxcloud.json` read-write. Hand edits to the file are not watched.
- P3.5: the error body has no `error` key (section 2.3 item 4, D12). Denial fields on a 403 are `tenantId` and `resourceId`, matching MuxCloud id naming (AUTHENTICATION.md says `tenantGuid` and `resourceGuid`). Domain exceptions live in `MuxCloud.Core/Exceptions` and `ErrorMapper` maps them; `ApiException` is gone. BA-5 (`ctx.Request.Url.Parameters`) and AUTH-7 (AmbiguousCredentials) were not in the P3.5 bullets and remain open for the pass-2 backlog. Mux follow-up: `CloudEnrollmentClient` must read `code` instead of `error`.
- P3.7: `Page<T>` adds `totalPages` to match Mux. New `GET /v3.0/api/machines/summary` drives the dashboard Machines KPIs. Request-history entry ids equal the request's `X-Request-Id`.
- P3.12: client minimums are the live settings `clients.minimumWebVersion`, `clients.minimumMobileVersion`, and `clients.minimumUnidentifiedVersion`, all empty by default; a request without `X-Mux-Client` counts as an unidentified 2.0.0 client.
- P3.10: audit deletes are administrator-only and "own tenant" means the user's personal tenant until P3.8 adds roles and multi-user tenants. Audit retention pruning and denial auditing on the WebSockets are not done yet.
- P3.8: `tenant_memberships` holds one `role` per membership; the role tables allow several later. Permissions also include `billing.read`, `billing.manage`, `devices.own`, `credentials.own`, and `system.admin`. Only team tenants (`POST /tenants`) take members, each with its own account on the free plan; personal tenants cannot be shared, transferred, left, or deleted. Removing a member keeps their machines in the tenant, but those machines are refused with 4403 on their next connect. Every cross-tenant administrator read writes an `authz.bypass` audit record. A `/tenants/{id}` route naming another tenant answers 404. Audit deletes need `audit.delete` (owners), and an audit record's `requestType` is the operation name. Invitations are accepted by id from the inbox; the email carries no token. TenancySuite is split into `Tenancy` and `TenancyScope`; the every-route sweep is `RouteCoverage` (P5.2), which also found and fixed request history being recorded under the user's personal tenant instead of the session's tenant.
- P3.9: invitation expiry (7 days), 25 credentials per user per tenant, the 300 s signature skew, the 600 s nonce window, and 5-minute login step tokens are constants, not settings. Sign-in can answer `tenant_selection_required` or `202 MfaRequired`; the dashboard and mobile app handle these in phase 4 (their types are in place).
- P3.13 tenant part: the welcome carries `tenantId` and `tenantName`; a machine whose enrolling user left the tenant, or whose tenant is disabled, is closed with 4403. Mux's `--tenant` and tenant display remain for phase 4.
- P3.2 (MuxCloud): mobile and the dashboard's relay views parse only the Mux 3.0 machine contract (camelCase, `ErrorResponse`, paged lists, per-record writes, the 3.0 SSE names); mobile owns its own camelCase mux types. Session export on mobile offers Markdown or HTML.
- P3.4: `docs/CONFORMANCE.md` section 1.4 lists three AUTH points no decision records yet: the local key in clear text when the user binds a non-loopback address without TLS, Mux's `/v3.0/api/session` in place of `/token` routes (D14 covers only Mux Cloud), and AUTH-9 and AUTH-12, now assigned to P3.1 and P5.1.

---

## 6. Phase 3: backend contracts

### 6.1 Mux

**P3.1 REST contract `/v3.0`** (audit workstream W2, rows `BA-6`, `BA-7`, `BA-11` to `BA-15`, `BA-20`, `BA-23`, `BA-24`, `BA-30`, `BA-31`, `AUTH-9`, `AUTH-10`).
- Routes register in Watson's PreAuthentication and PostAuthentication tables with `OpenApiRouteMetadata`. The `AuthenticateRequest` hook builds a typed `RequestContext`, and handlers are `async Task HandlerAsync(HttpContextBase ctx)`.
- `Requests/` and `Responses/` DTOs only. No `JsonNode`, no anonymous objects, no Core models on the wire.
- camelCase serializer. `ErrorResponse` and a central `ErrorCodes` class. The status codes from section 2.3.
- Paging on every collection, typed filter objects, and `fromUtc`/`toUtc`.
- One `RouteOperationMap` mapping each route to its operation.
- Implement the route table in `mux-compliance-audit.md` section 4.3 exactly, reading its `/v2.0` paths as `/v3.0` (D25). Where this plan and that table disagree, this plan wins.

The endpoint routes:

| Route | Purpose |
| --- | --- |
| `GET /v3.0/api/endpoints` | Paged list |
| `GET /v3.0/api/endpoints/export` | Whole `endpoints.json`, secrets masked (D7, D21) |
| `POST /v3.0/api/endpoints/export/unmasked` | Whole `endpoints.json` with raw secrets: audited, `no-store`, never captured, rate limited (D21, D29) |
| `GET /v3.0/api/endpoints/{id}` | One |
| `POST /v3.0/api/endpoints` | Create, `201` |
| `PATCH /v3.0/api/endpoints/{id}` | Update named fields, `If-Match` on the endpoint revision, `412` on mismatch |
| `DELETE /v3.0/api/endpoints/{id}` | Delete. `?scope=everywhere` or `?scope=here` when synced (section 9.7). |
| `POST /v3.0/api/endpoints/{id}/rename` | Rename |
| `POST /v3.0/api/endpoints/{id}/default` | Make default on this machine |
| `POST /v3.0/api/endpoints/{id}/duplicate` | Duplicate with a new id |
| `POST /v3.0/api/endpoints/{id}/load` | Warm the model (was `/model/load`) |
| `GET /v3.0/api/endpoints/{id}/models` | List the provider's models |
| `POST /v3.0/api/endpoints/import` | Import models from a provider endpoint |

`GET /v3.0/api/health` returns `apiVersion: 3` and a `features` array. Clients use them for capability checks, such as `endpoint-sync`. Every `/v1.0/*` path returns `426` (D27).

**P3.2 WebSocket and SSE `/v3.0`** (W5): `/v3.0/ws` with tickets from `POST /v3.0/api/ws-tickets`, or a bearer header. Failures close with 1008. Event names are snake_case, and error frames use `ErrorResponse` codes. SSE events and payloads match the WebSocket run envelopes. A run has one id: `run_accepted`, every run envelope, approvals, questions, the run routes, and `pendingQuestions` carry the same `runId` (fixed in phase 5: the hub, the agent loop, and terminal mirroring had each minted their own). New events: `endpoints_changed` and `config_changed` (P2.14). Chat-only SSE events: `run_accepted`, `attachments_resolved`, `approval_requested`, `ask_user`, `plan_proposed`, `turn_completed`, `run_canceled`, and `error` (an `ErrorResponse`).

**P3.3 Request history, audit, settings administration** (W4, rows `BA-25` to `BA-29`, `AUTH-8`):
- **Request history:** `requests.db` (SQLite, hand-written SQL, `schema_version` migrations), captured in `PostRouting`, with headers redacted. Bodies are not captured for `/v3.0/api/endpoint-sync/*`, `/v3.0/api/session`, or `/v3.0/api/cloud/login`. Five routes: list, read, delete, delete by filter, summary.
- **Audit:** a store for security-relevant events (sign-in, failed auth, key changes, settings changes, cloud sign-in and out, sync enable, disable, unlock, and reset), with routes.
- **Settings:** settings metadata (live or restart-required, env-overridden, secret), per-field validation errors, `POST /v3.0/api/restart`, and change auditing.

**P3.4 Applicability record for AUTHENTICATION.md on Mux** (D11). Write the table in `docs/CONFORMANCE.md` (Mux) listing each AUTHENTICATION.md requirement as applied, not applicable (with the reason: single local user, no tenants, no roles), or departed. Source it from `mux-compliance-audit.md` section 5.

### 6.2 MuxCloud

Workstream and row ids refer to `muxcloud-compliance-audit.md`.

**P3.5 Request pipeline and error contract** (W2):
- The `AuthenticateRequest` hook rejects anonymous calls to PostAuthentication routes, so a handler that forgets `RequireUser` is no longer silently anonymous. SPA and relay paths are exempt.
- `RequestContext` gets correlation and trace ids.
- `ErrorResponse { code, message, requestId, errors? }` plus `field`, `detailCode`, `args`, and the AUTHENTICATION.md denial fields, the same contract as Mux.
- `X-Request-Id` on every response.
- Domain exceptions in Core are mapped to status codes in Server, replacing `ApiException` in Core.
- A test that every PostAuthentication route rejects anonymous callers.

**P3.6 Schema hygiene, migration 3** (W6), on all four providers:
- `created_utc`, `last_update_utc`, `active`, and `is_protected` where missing, backfilled, except the D14 append-only logs.
- MySQL guards so a half-applied migration reruns cleanly.
- Transactional or resumable cascades, with a test per parent.
- Seeding of new plan feature keys into existing plans.
- `DatabaseSuites` stops hard-coding the migration list.
- `SqlStatement.RequireRows` guarded statements in `DatabaseExecutor.ExecuteTransactionAsync`, which roll back when a guarded statement affects fewer rows. Sync's sequence counter needs this (section 9.6).

**P3.7 List surface and query conventions** (W1):
- `Page<T>` on every list route.
- SQL paging for machines, with online filtering before paging.
- Correct admin machine totals.
- `ListQuery` (`sortBy`, `sortDir`, `fromUtc`, `toUtc`, typed filters) with per-resource allow-lists.
- Machine summary counts.
- Request-history filters.

**P3.8 Tenancy and authorization** (D11, D13, D24; audit W3 and the tenancy rows), migration 4. Today each signup gets a personal tenant and nobody can share one. 3.0 makes tenancy real.

- **Model.** Users are global identities. A `tenant_memberships` table (prefix `tmb_`) holds `tenant_id`, `user_id`, roles, `active`, and timestamps. Machines, sync spaces, devices, request history, audit, and billing belong to a tenant. A machine also records `enrolled_by_user_id`. The migration makes every existing user the owner of their personal tenant.
- **Sessions.** Every session and token is bound to one tenant (D13). `POST /v3.0/api/auth/login` returns the user's tenants and either a session (one tenant) or a short-lived tenant-selection token. `POST /v3.0/api/auth/tenant` selects or switches the tenant and issues a new session. The events socket and the relay act within the session's tenant.
- **Tenant lifecycle.** Create a team tenant, rename it, transfer ownership, delete it (owner only, password confirmed, cascading), and leave it (anyone except the last owner).
- **Members and invitations.** Invitations (prefix `inv_`) by email with a role: single-use, expiring, delivered by Mailgun, accepted from the web or mobile app. Members can be listed, have their roles changed, and be removed. Removing a member revokes their sessions in that tenant.
- **RBAC.**
  - `RequestTypeEnum` and one operation-scope map covering every REST route, event, and tunnel message.
  - `AuthorizationService` with deny-first evaluation and cached effective permissions.
  - Role and permission tables with seeded, protected built-in roles: `owner`, `admin`, `member`, `viewer`, plus an operator `system` role that is outside tenants.
  - Effective-permission routes and admin bypass auditing.
  - Role-aware navigation in the dashboard and mobile app.
- **Machine permissions.** Remote access to a machine means access to its files and shell through tools, so the defaults are conservative:
  - `machines.read` (see the machine and its status) is granted to every role.
  - `machines.relay.own` (use machines you enrolled) is granted to `member` and up.
  - `machines.relay.any` (use any machine in the tenant) is granted to `admin` and `owner`.
  - `machines.manage` (rename, revoke, delete) is granted to `admin` and `owner`, and to members for their own machines.
  - Each machine's `cloud.allowRemoteToolApproval` still applies on top.
- **Push notifications** go to members who can relay to the machine.
- **Isolation tests.** Every route, event, tunnel message, and query gets a cross-tenant negative test (P5.2).
- **Mux side.** `mux cloud login` lists the user's tenants and asks which one to enroll the machine in (`--tenant <id-or-name>` for scripts). The machine credential is tenant-bound. Every Mux surface that shows cloud status also shows the tenant name.
- **Dashboards.** The cloud dashboard and mobile app get a tenant switcher, a Members page (invite, change role, remove), an Invitations inbox, a Roles view, and tenant settings.

**P3.9 Credentials and MFA** (W4, D11), migration 4:
- **Credentials:** a `credentials` table (prefix `crd_`), show-once `access_` and `secret_` keys, last-4 redaction, direct-header and signed-request authentication with clock-skew limits and nonce replay protection, account and admin routes, and dashboard and mobile pages.
- **MFA:** TOTP with recovery codes and step-up for enrollment, and `202 MfaRequired` at login. MFA is opt-in.
- **Mobile:** the 3.0 app (P4.4) supports MFA before the server enables it for any account.

**P3.10 Audit, sessions, rate limits** (W5):
- Audit columns and denial auditing with flood control.
- The audit store API and tenant-scoped `/v3.0/api/audit`. `/admin/audit` is removed.
- Tenant-scoped request history with an SQL summary.
- Session columns and tenant and account `active` checks.
- Shorter admin sessions.
- Per-IP limits on login, signup, refresh, enroll, and sign-out.

**P3.11 Runtime settings** (W7):
- `PUT /v3.0/api/admin/settings` with per-field errors and secret-preserving writes.
- Field metadata.
- `POST /v3.0/api/admin/restart` (drains, exits 75 so the supervisor restarts it).
- Live reload for safe sections.
- A writable settings mount in Docker.
- Clamps everywhere.
- A form-based dashboard settings page.

**P3.12 Client version and upgrade path.** Every cloud client sends `X-Mux-Client: web/<version>` or `mobile/<version>`, and the server can answer `426 ClientUpgradeRequired` when a future release needs to retire a client. Any `/v1.0/*` request gets `426` (D27). The check covers `/v3.0/api` REST routes; WebSockets are exempt (browsers cannot set headers on them), and `/v1.0/tunnel` is left to P3.13's 4426 close.

**P3.13 Tunnel protocol 3** (D25, D26).

- **Version and path.** `TunnelProtocol.CurrentVersion` and `MinimumSupportedVersion` become 3, and the tunnel path becomes `/v3.0/tunnel`. A version-1 or version-2 hello is closed with 4426 and the reason "Update mux to 3.0 to reconnect to Mux Cloud", which Mux 2.x already shows. A WebSocket connection to `/v1.0/tunnel` is accepted only to be closed with 4426 and the same reason.
- **Tenant context.** The machine credential is tenant-bound (P3.8). The welcome carries `tenantId` and `tenantName`.
- **Capabilities.**
  - `TunnelCapabilities.Base` lists the relay capabilities.
  - `MachineTunnel.Supports(capability)` consults the negotiated set, which nothing reads today.
  - Mux builds its list explicitly instead of advertising `TunnelCapabilities.All` (`CloudTunnelClient.cs:262`), and reads the welcome's capabilities.
  - Capabilities now carry opt-in state, such as `endpoints.sync` (D15), rather than version differences.
- **Wire format.** Everything else stays as it is: JSON text frames and the same envelope. Protocol 3 changes only the version, the path, the tenant fields, and the sync messages.

---

## 7. Phase 4: frontends and internationalization

**P4.1 Mux React dashboard and `sdk/typescript`** (D8, D22, Mux W6):
- **Layout:** `dashboard/` at the Mux repository root, using React 19, Vite, React Router 7, TypeScript, and i18next.
- **Build:** the built output is embedded in `Mux.Server` as resources and served by a `DashboardAssets` class.
- **SDK:** `sdk/typescript` (`@mux/sdk`, owner decision 2026-12-03) gains the typed `/v3.0` REST client as a module beside its JSONL driver, consumed through a `file:../sdk/typescript` dependency (Mux has no npm workspace root). The dashboard, VS Code, the MuxCloud dashboard, and mobile consume it.
- **Shared components:** copy `DataTable`, `Pager`, `ActionMenu`, `ConfirmModal`, `JsonViewerModal`, `CopyButton`, and the form controls from the MuxCloud dashboard. Do not extract a shared package unless the copies drift.
- **Pages:** every current view (chat, sessions, endpoints, MCP, prompts, subagents, hooks, commands, keybindings, skills and packs, memory, worktrees, processes, usage, pricing, palettes, settings with the Mux Cloud panel, setup wizard), plus sign-in, Request History, Audit, API Explorer, and endpoint sync (section 9.10).
- **Standards:** tables per DASHBOARD_STYLE_AND_USABILITY.md (pagination bar, sorting, filters, column chooser, row actions with View, Edit, View JSON, Duplicate), confirm modals, and loading, empty, and error states.
- **Verification:** Vitest, plus Playwright at 1280, 768, and 390 pixels in light and dark themes.
- **Retire the old dashboard:** delete `DashboardTemplate.cs`, `DashboardPage.cs`'s template code, and the tests that read the old HTML.

Mux Cloud keeps embedding the machine's dashboard through the relay. Detail: `mux-compliance-audit.md` sections 7 and 8.

**P4.2 Internationalization on every surface** (D10, Mux W7, MuxCloud W11):
- One catalog source per product, with stable keys, 12 locales including `ja`, and `qps-ploc` and `qps-rtl` pseudo-locales.
- Plurals by CLDR category (i18next suffix keys checked against `Intl.PluralRules`; ICU message syntax where a surface uses it) and no concatenation.
- Shared formatters for dates, relative time, numbers, and bytes.
- Server error codes localized in clients.
- **TUI and CLI:** localized through a shared `Mux.Localization` library. `--json`, JSONL, and logs are excluded.
- **Generated catalogs:** desktop and VS Code catalogs are generated from the source.
- **MuxCloud:** stores the user's locale and localizes emails.
- **CI checks:** missing keys, orphans, hard-coded literals (an AST lint for TypeScript, a Roslyn analyzer or scripted scan for C#), and pseudo-locale render tests.
- **Docs:** a glossary in `docs/I18N.md` in each repository.

**P4.3 MuxCloud dashboard completion** (MuxCloud W10):
- An always-visible pager, a column chooser on phones, bulk actions, and filter state in the URL.
- View and Duplicate actions, inline validation, and per-panel errors with retry.
- A polling fallback, `th scope`, and reduced motion.
- API Explorer streaming, fed by an OpenAPI document that includes parameters and schemas.
- Server sort and filter passthrough in `DataTable`.
- The new RBAC, credentials, MFA, audit, and settings pages.
- Visual QA with screenshot baselines.
- `npm run lint` in CI.

**P4.4 Mobile 3.0 binary** (MuxCloud W12):
- `sdk/typescript` for machine calls, replacing `relay/muxApi.ts`.
- The D9 update notice.
- `X-Mux-Client` and the `426` screen.
- MFA and credentials screens.
- EAS Update with a fingerprint runtime and signed updates, so future fixes can ship without a store review.
- Missing confirms and empty states.
- React Native render tests and a Maestro smoke flow.
- The `ConversationView.tsx` split (1,343 lines) into hooks under `src/state/conversation/` and components under `src/components/chat/`.
- `parity.json` updated for the React dashboard's views.

The binary ships through the stores, not as an over-the-air update.

**P4.5 `ask_user` on every surface, with a yes/no kind** (owner request 2026-12-03):
- **Contract.** The `ask_user` tool gains `kind`: `choice` (the default, today's 2 to 4 options with `multi_select`) or `confirm` (a yes/no question: the model sends no options; the server supplies the options `Yes` and `No`, and `multi_select` must be false or the call fails with `invalid_arguments`). The `ask_user` WebSocket frame and SSE event, the run-state reply, and OpenAPI carry `kind`. The answer route is unchanged: clients send the label `Yes` or `No` (wire values, never localized; clients display localized text), free text under "Other", or a dismissal. For `confirm` the tool result adds `confirmed: true|false` beside `answers`. True/false questions use `confirm`.
- **Surfaces.** TUI, desktop, the React dashboard, VS Code (new: today it cannot answer `ask_user` at all; it uses a quick pick, single or multi-select, with an "Other" entry and a cancel that dismisses), the mobile app, and `@mux/sdk` types. Each surface renders `confirm` as a yes/no prompt.
- **Tests.** Tool-schema and validation cases for both kinds (including `confirm` with `multi_select`), the result shape, the frame and event payloads, each client's rendering and answer path, and a VS Code test that a run asking a question is answered from the extension.

---

## 8. Phase 5: observability, tests, docs (parallel track)

Phase 5 tasks have no dependency on phases 2 to 4 beyond what each names. Run them alongside.

**P5.1 Telemetry** (MuxCloud W8, Mux W11):
- **MuxCloud:** a collector on the `Watson` and `MuxCloud` meters and activity sources, exporting OTLP with an optional internal `/metrics`. Meters and spans on auth, sessions, enrollment, tunnel lifecycle, relay by kind, events, push, email, database, and maintenance. Histograms in `_seconds`. Prometheus, Tempo, Grafana, and Loki in docker compose under a profile, with domain dashboards in `assets/grafana/`.
- **Mux:** add the missing instruments for the cloud tunnel and relay, MCP inbound calls, config writes, and auth (`AUTH-12`: `mux_auth_requests_total{scheme, result}` and `mux_authz_denials_total{reason}`), plus a `mux-cloud.json` Grafana dashboard.
- **Labels:** low cardinality, with no ids, names, URLs, or secrets.

**P5.2 Test architecture, MuxCloud** (W9):
- `src/Test.Aot` (the MuxCloud.Protocol suites in `Test.Shared.Protocol`; the server is not AOT compatible, see README "AOT support") and a three-OS AOT job.
- A provider contract case per `I*Methods` interface, with cross-tenant negatives.
- An OpenAPI-driven route coverage gate: every route has anonymous, wrong-tenant, and non-admin cases.
- Tokens on test helpers.
- A SQL Server healthcheck in CI.

**P5.3 Test architecture, Mux** (W9):
- CI on every push and pull request, adding macOS.
- The Docker job on every run.
- Python SDK and VS Code tests in every run.
- xUnit v3 (`Test.Xunit3`).
- `Test.Shared` hygiene.
- An AOT decision in the README.
- Per-route contract tests generated from the `/v3.0` route table.
- A check that every suite is registered.

**P5.4 Docs and Postman** (Mux W10, MuxCloud W13):
- **Mux:** `REST_API.md` rewritten for `/v3.0` with every route's request, response, codes, and examples; `WEBSOCKETS_API.md` for `/v3.0`; a new `MCP_API.md` for `mux mcp serve`; the Postman collection (`assets/postman/mux.postman_collection.json`) rewritten for `/v3.0` and covering every route; a 2.x-to-3.0 migration guide in each repository.
- **MuxCloud:** full `REST_API.md` entries for the table-only routes (recounted while doing it: 71 operations, not 36).
- **Both:** a test that OpenAPI, `REST_API.md`, and Postman list the same operations; CHANGELOG `[Unreleased]` and dated headings.
- **Release engineering (MuxCloud):** `release.yml` (tag check, multi-arch images, NuGet with symbols and license, GitHub release); immutable image tags; `.gitattributes`; secret ignore patterns (`*.p8`, `*.key`, `*.local.md`); healthchecks and `depends_on` per compose profile.

**P5.5 Packaging fixes** (Mux W15):
- NuGet `PackageLicenseFile`.
- VS Code `homepage` and `bugs`.
- A release smoke probe of `mux serve` health.
- `.gitignore` additions.
- Update INSTALLERS.md: it says Mux ships only a `.dmg`, but the release builds a `.pkg` too. Fix the requirement text (in `~/Code/Agents`) only with the owner's approval. Done 2026-12-03 with approval: it now says Armor and Mux ship both and recommend the `.pkg`, and that Mux's release workflow uses the fan-in, tag-push shape (left uncommitted in `~/Code/Agents` beside the owner's own edits there).

---

## 9. Phase 6: endpoint sync

Built on the phase 3 contracts and the phase 4 frontends. Endpoint sync keeps endpoints the same on every machine a user signs in to Mux Cloud with. Create one on machine A and it appears on B. Edit it on B and A picks up the change.

### 9.1 How the pieces connect

| Link | Transport | What sync adds |
| --- | --- | --- |
| Machine (hub) to Mux Cloud | The existing persistent outbound WebSocket tunnel (`/v3.0/tunnel`) | `sync.*` messages behind the `endpoints.sync` capability. No new connection, no inbound port. |
| Web dashboard and mobile to Mux Cloud | HTTPS REST, plus the per-user events WebSocket (`/v3.0/events`) | `/v3.0/api/sync/*` routes, and `sync.changed` and `sync.conflict` events |
| Web and mobile to a machine | The relay (`/m/{machineId}/...`) down that machine's tunnel | The machine's `/v3.0/api/endpoint-sync/*` routes, for remote turn-on and unlock |
| Local surfaces to the hub | HTTP on `127.0.0.1` and `/v3.0/ws` | Local sync routes and three events. The TUI and desktop edit endpoints in process through `EndpointMutations`. |

Web and mobile write over REST rather than the events socket. Each push gets a result per operation, retries are safe through `clientOpId`, and the events socket stays a notification channel.

The sync engine runs in whichever hub process holds the tunnel lock (`mux serve`, the tray agent, or the desktop app), inside `CloudTunnelHost`. A TUI-only session with no hub edits the file normally. The hub catches up from the shadow (section 9.8) when it next starts.

### 9.2 Identity and fields

Every endpoint has a stable `id` (P2.12). The cloud record uses the same id, so an endpoint created offline has its identity before it ever syncs, and a rename is a field change.

Names stay unique per sync space among live records, compared case-insensitively. The server enforces this without reading names, through a blind index: `nameIndex = HMAC-SHA256(nameKey, lowercase(name))`.

| Field | Syncs | Notes |
| --- | --- | --- |
| `name` | Yes | Blind-indexed |
| `adapterType`, `baseUrl`, `model` | Yes | A `127.0.0.1` URL syncs as written and means "this machine's own service" everywhere. The UI says so. |
| `maxTokens`, `temperature`, `contextWindow`, `contextWindowSource`, `timeoutMs` | Yes | |
| `quirks`, `reasoningEffort`, `showThinking` | Yes | Quick toggles are endpoint edits |
| `apiKey` | Yes | Secret. `${VAR}` references sync as written, and a machine without the variable shows "needs `VAR`". |
| `headers` | Yes | Secret, merged as a whole map |
| `region`, `project`, `apiVersion`, `authPlacement`, `authParameterName` | Yes | |
| `isDefault` | No | Per machine (D17) |
| `autoApproveTools`, `toolAutoApproveSeconds`, `maxAgentIterations` | No | Machine tool policy (D17) |
| `syncExclude` | No | The "This machine only" switch |

The field list lives once per language: `SyncFieldKeys` in `MuxCloud.Protocol` (C#) and `sdk/typescript/src/sync/fieldKeys.ts`. A test in each fails if `EndpointConfig` gains a property that is not classified. Field values travel as canonical JSON: sorted keys, no insignificant whitespace, numbers in shortest round-trip form.

### 9.3 Encryption

The primitives (AES-256-GCM, PBKDF2-HMAC-SHA256, HKDF-SHA256, HMAC-SHA256, ECDH P-256) are the set available in .NET's base library, WebCrypto, and React Native, where Hermes has no `crypto.subtle`, so mobile uses `react-native-quick-crypto`.

| Key | Definition | Lives |
| --- | --- | --- |
| Sync passphrase | User-chosen, at least 12 characters, checked against a common-password list | Never stored or sent |
| KEK | PBKDF2-HMAC-SHA256(passphrase, 16-byte random salt, 600,000 iterations), 256 bits | Memory, briefly |
| Sync key (SK) | 256 random bits per sync space, versioned by `keyVersion` | `~/.mux/sync/sync.key` on unlocked machines; memory in the browser; optionally the phone's secure store behind biometrics |
| Field key | HKDF-SHA256(SK, info `mux-sync-field-v1`) | Derived |
| Name key | HKDF-SHA256(SK, info `mux-sync-name-v1`) | Derived |
| Machine key pair | ECDH P-256, per machine | `~/.mux/sync/machine.key` |

Key files are written with mode 0600 on macOS and Linux and protected with DPAPI on Windows. The cloud stores a key envelope per key version: KDF name, iteration count, salt, and SK wrapped with AES-256-GCM under the KEK. After a rotation it also stores the new SK wrapped under the previous SK.

**Field encryption.** Each field value is encrypted separately: AES-256-GCM under the field key, a fresh random 96-bit nonce every time, and associated data `mux-sync-v1|{spaceId}|{recordId}|{fieldKey}|{keyVersion}`. A ciphertext moved to another field or record fails to decrypt.

**What the server sees.** Which accounts sync, record counts, field names, revisions, times, and the origin of each change. Never a value. Limits, documented in `REST_API.md` and the privacy page: this protects against database leaks and passive operator access. It does not protect against an actively malicious cloud serving altered dashboard code, substituting a machine key during remote unlock (mitigated by the fingerprint below), or withholding operations.

**Getting the key to a machine** (D18). No REST route anywhere accepts a passphrase. A client fetches the machine's public key (`GET /v3.0/api/endpoint-sync/machine-key`, locally or through the relay) and obtains SK, either by unwrapping the envelope with the passphrase it just asked for or from memory. It then makes an ephemeral P-256 key pair, runs ECDH, derives a wrap key with HKDF (info `mux-sync-machine-wrap-v1`), and posts `{ ephemeralPublicKey, nonce, wrappedKey, keyVersion }` to `POST /v3.0/api/endpoint-sync/unlock` (associated data `{machineId}|{keyVersion}`). The TUI, CLI, and desktop use the same path through the hub's local API. Both ends show a six-digit fingerprint of the machine key that a careful user can compare. The comparison is optional.

**Passphrase change.** Rewraps the same SK. No data is re-encrypted.

**Key rotation.** An unlocked device makes a new SK, re-encrypts every live field in one `rekey` batch, uploads a passphrase envelope, and uploads the new SK wrapped under the old one, so machines holding the old key follow automatically. Revoked machines cannot, because only enrolled machines and signed-in users get envelopes. Removing a machine prompts a rotation.

**Lost passphrase.** Change it on any device that still holds SK. If none does, reset sync from the cloud dashboard (password confirmation). The reset deletes the cloud copy, and machines keep their endpoints and fall back to off. The setup screen says up front that the passphrase cannot be recovered.

**Shared implementation.**
- **.NET:** `MuxCloud.Protocol` (`SyncCrypto`, `SyncKeyEnvelope`, `SyncFieldKeys`, `SyncCanonicalJson`, `SyncCryptoException`), dependency-free.
- **TypeScript:** `sdk/typescript/src/sync/`, with injected primitives: WebCrypto in browsers, VS Code, and Node; `react-native-quick-crypto` on mobile; `@noble/hashes` and `@noble/ciphers` under Jest.
- **Test vectors:** one file, `MuxCloud/docs/sync/crypto-vectors.json`, holds fixed inputs and outputs for every operation and canonical JSON. Every implementation runs it.

### 9.4 Ordering and conflicts

Each sync space (one per user per tenant, D30) holds `last_seq`. Every accepted operation takes the next value inside its transaction. A record's `revision` and each field's `revision` are the `seq` of their last change.

A writer sends `baseRevision` per field. A higher stored revision means someone else changed that field since the writer last saw it. Every operation carries a client-minted `clientOpId`, unique per space, so retries return the stored result. One machine's pushes apply in order through a per-tunnel queue. `clientUtc` is stored for display only (D19).

The server applies each operation in one transaction:
1. Return the stored result for a repeated `clientOpId`.
2. Check the id format and the name index on create.
3. Per field, mark a conflict if the stored revision is greater than `baseRevision`, and record `supersededOperationId`. The incoming value still wins.
4. Take `seq = last_seq + 1` with a guarded compare-and-set (P3.6).
5. Write the fields, the revision, and the operation.
6. After commit, raise `SyncService.Changed`.

| Situation | Result | Notice |
| --- | --- | --- |
| Different fields changed concurrently | Both apply | None |
| Same field changed by two devices | Later-ordered wins | "Your change to Model on qwen-c was replaced by MacBook's change. Restore." |
| Delete, then a later-ordered edit | Endpoint comes back with the edit | "qwen-c was kept because MacBook edited it after you deleted it." |
| Edit, then a later-ordered delete | Deleted | "qwen-c was deleted on MacBook. Restore." |
| Same name created on two devices offline | First keeps the name. The second links if identical, otherwise is renamed `{name} ({machine name})`. | "Renamed your endpoint qwen to qwen (Workstation) because MacBook already syncs one with that name." |
| Push against a rotated key | `stale_key_version`; the machine fetches the envelope, re-encrypts, and pushes again | None unless it fails |

Restore writes a new operation that sets the value back, reading the replaced value from the earlier operation (kept for the retention window). Restores can themselves be undone.

On the machine, remote values apply only to fields with no pending local change. A field this machine also changed is left alone, because its own push will be ordered later and win. The server records the conflict, and both sides log it. Remote changes go through `EndpointMutations` with origin `sync`, and the shadow updates under the same lock, so they are never echoed back.

### 9.5 Joining, excluding, deleting, turning off

**Joining.** A machine that turns sync on with an existing space first shows a preview. Matching is by id, then by name:

| Case | Default | Choices |
| --- | --- | --- |
| Same name, same synced fields | Link | |
| Same name, different fields | Keep both, renaming this machine's copy | Use cloud, use this machine's, keep both |
| Only on this machine | Upload | Upload, or mark "This machine only" |
| Only in the cloud | Download | |
| Marked "This machine only" | Skip | |

Non-interactive use takes `--on-conflict keep-both|cloud|local`. The first machine in a space uploads everything not excluded. The same matching runs after a downgrade drops ids and after a resync.

**"This machine only"** detaches one endpoint on one machine and leaves the cloud record and other machines alone. Clearing the flag runs the join preview for that endpoint.

**Deleting a synced endpoint** deletes it everywhere. The confirm dialog says "Delete qwen-c from all 3 synced machines?" and offers "Only stop syncing it here".

**Turning sync off** keeps the machine's endpoints, stops the engine, and leaves the participant list. The confirm dialog offers a second option that also deletes `sync.key`.

**Resetting sync** happens from the cloud dashboard only, with password confirmation. It deletes the space, records, operations, and envelopes. Every machine falls back to off with its endpoints intact.

### 9.6 MuxCloud tasks

**P6.1 Protocol.** All in `MuxCloud.Protocol`:
- `TunnelCapabilities.EndpointSync = "endpoints.sync"`.
- Message types `sync.space`, `sync.pull`, `sync.batch`, `sync.push`, `sync.ack`, `sync.changed`.
- Payloads (`SyncPullPayload`, `SyncBatchPayload`, `SyncPushPayload`, `SyncAckPayload`, `SyncChangedPayload`, `SyncSpacePayload`, `SyncOperationPayload`, `SyncFieldChangePayload`, `SyncOperationResultPayload`, `SyncKeyEnvelopePayload`).
- `SyncOperationTypes`, and `SyncErrorCodes` (`stale_key_version`, `name_taken`, `duplicate`, `too_large`, `quota`, `disabled`, `not_found`, `invalid`).
- New nullable `TunnelEnvelope` properties.
- Factories in `TunnelSyncMessages`, not `TunnelProtocol.cs`.
- The crypto classes from 9.3, and the vector file.

| Message | Direction | Payload |
| --- | --- | --- |
| `sync.space` | Machine to cloud | Create the space with its first envelope, replace the envelope, or leave; answered by `sync.ack` |
| `sync.pull` | Machine to cloud | `{ afterSeq, includeEnvelope, snapshot }` |
| `sync.batch` | Cloud to machine, same `id` | `{ operations[], lastSeq, hasMore, resyncRequired, envelope? }` |
| `sync.push` | Machine to cloud | `{ operations[] }`, at most 100 |
| `sync.ack` | Cloud to machine, same `id` | `{ results[], lastSeq }` |
| `sync.changed` | Cloud to machine | `{ lastSeq }`, a hint; the machine pulls |

**P6.2 Schema, migration 6** (migration 5 became `users.locale` in P4.2), on all four providers:

| Table | Typed columns |
| --- | --- |
| `sync_spaces` | `id` (`ssp_`), `tenant_id`, `account_id`, `user_id`, `last_seq`, `key_version`, `active`, `created_utc`, `last_update_utc` |
| `sync_key_envelopes` | `id` (`skv_`), `space_id`, `tenant_id`, `key_version`, `wrapped_by`, `kdf_algorithm`, `kdf_iterations`, `kdf_salt_base64`, `nonce_base64`, `wrapped_key_ciphertext_base64`, `active`, `created_utc`, `last_update_utc` |
| `sync_records` | `id` (client-minted `ep_`), `space_id`, `tenant_id`, `name_index`, `revision`, `deleted`, `active`, `created_utc`, `last_update_utc`, `deleted_utc` |
| `sync_record_fields` | `record_id`, `tenant_id`, `field_key`, `revision`, `key_version`, `nonce_base64`, `value_ciphertext_base64`, `origin_kind`, `origin_machine_id`, `created_utc`, `last_update_utc` |
| `sync_operations` (append-only, D14) | `id` (`sop_`), `space_id`, `tenant_id`, `seq`, `client_op_id`, `record_id`, `op_type`, `origin_kind`, `origin_machine_id`, `origin_session_id`, `client_utc`, `applied_utc`, `result`, `conflict_count`; unique (`space_id`, `seq`) and (`space_id`, `client_op_id`) |
| `sync_operation_fields` (append-only) | `operation_id`, `tenant_id`, `field_key`, `base_revision`, `key_version`, `nonce_base64`, `value_ciphertext_base64`, `conflict`, `superseded_operation_id` |
| `sync_machines` | `machine_id`, `space_id`, `tenant_id`, `cursor_seq`, `key_version`, `last_pull_utc`, `last_push_utc`, `active`, `created_utc`, `last_update_utc` |

The `*_ciphertext_base64` columns are the structured-persistence exception that BACKEND_ARCHITECTURE.md allows for data the server must not read. The names say so, and `REST_API.md` lists them. Ownership, revisions, sequence, origin, and timestamps are typed and indexed. Name uniqueness among live records is enforced in the service with a guarded statement and backed by an index. ID prefixes (`ssp_`, `skv_`, `sop_`, and `ep_` accepted as client-minted) go in `Constants.cs`.

**P6.3 Service.**
- `Settings/SyncSettings.cs` holds the defaults: `Enabled` (`MUXCLOUD_SYNC_ENABLED`, true, kept as a kill switch), `MaxRecordsPerSpace` 500, `MaxFieldCiphertextBytes` 65,536, `MaxOperationsPerPush` 100, `PullPageSize` 200, `OperationRetentionDays` 90.
- `SyncSpaceService`, `SyncPushService`, and `SyncQueryService` handle the space lifecycle and envelopes, apply operations (section 9.4), and serve pulls, snapshots, records, and history.
- `SyncDtoMapper`.
- `DeleteForUserAsync` in the account deletion cascade.
- Audit records for create, reset, envelope replace, and rotate, with no content.
- Rate limits on the envelope and operation routes.
- Every operation that assigns a `seq` goes through `SyncPushService.ApplyAsync`, retrying the guarded compare-and-set up to five times.

**P6.4 Tunnel handling.** `Tunnel/TunnelSyncHandler.cs` processes `sync.space`, `sync.pull`, and `sync.push` only for tunnels whose negotiated capabilities include `endpoints.sync`. It uses a per-tunnel `Channel` so one machine's messages apply in order, off the receive loop. `TunnelEndpoint.Dispatch` gains one `case` group that delegates to it.

**P6.5 Fan-out and events.** `Sync/SyncFanout.cs` subscribes to `Changed`. It sends `sync.changed` to the capable tunnels of the space owner's machines in that tenant, skipping the origin, and publishes `sync.changed` and `sync.conflict` on `/v3.0/events`. Events carry ids and counts, never values.

**P6.6 REST.** In `Routes/SyncRoutes.cs` and `Handlers/SyncHandler.cs`, permission-mapped in the P3.8 scope map, every route `skipBodyCapture: true`:

| Route | Purpose |
| --- | --- |
| `GET /v3.0/api/sync` | Space state and participating machines |
| `POST /v3.0/api/sync` | Create the space with the first envelope |
| `DELETE /v3.0/api/sync` | Reset, with password |
| `GET /v3.0/api/sync/envelope` | Current envelope, plus the rotation chain on request |
| `PUT /v3.0/api/sync/envelope` | Replace after a passphrase change |
| `POST /v3.0/api/sync/rotate` | New key version and its re-encrypted fields |
| `GET /v3.0/api/sync/records` | Paged current records |
| `GET /v3.0/api/sync/records/{id}` | One record |
| `POST /v3.0/api/sync/operations` | Push from web or mobile |
| `GET /v3.0/api/sync/operations` | History, cursor-paged by `afterSeq` and `limit` (a documented exception to `pageNumber` paging, since the log only grows at the end) |
| `GET /v3.0/api/sync/machines` | Participants, cursors, lag, last sync |

**P6.7 Retention.** The maintenance loop deletes operations and tombstones older than the retention window and records the oldest retained `seq`. A machine whose cursor is older gets `resyncRequired`, pulls a snapshot, and runs the three-way compare (section 9.8).

### 9.7 Mux tasks

**P6.8 Engine** in `Mux.Core/Cloud/Sync/`, hosted by `CloudTunnelHost`:

| Class | Job |
| --- | --- |
| `EndpointSyncEngine` | Lifecycle, pull and push loops, backoff, state |
| `EndpointSyncStore` | SQLite `~/.mux/endpoint-sync.db` (WAL, `busy_timeout`, write gate, `schema_version` migrations, as `SqliteUsageStore` does) |
| `EndpointShadow` | Per record and field: an HMAC of the last-synced value under a local key, and the field revision. No plaintext. |
| `EndpointSyncDiff` | Change set or file snapshot plus shadow, producing outbox operations; three-way compare for resync |
| `EndpointSyncApplier` | Remote operations to `EndpointMutations` (origin `sync`), honoring the outbox |
| `EndpointSyncOutbox` | Pending operations with `clientOpId`, base revisions, attempts |
| `EndpointSyncChangelog` | Per-machine log (9.8) |
| `EndpointSyncKeyStore` | `sync.key` and `machine.key` |
| `EndpointSyncJoin` | Preview and resolution |
| `EndpointSyncCodec` | `EndpointConfig` to canonical field values and back |
| `EndpointSyncStatus`, `EndpointSyncStateEnum` | `Off`, `Locked`, `Joining`, `Syncing`, `Idle`, `Offline`, `Error`, `ServerUnsupported` |
| `ICloudSyncReceiver` | Where `CloudTunnelClient.DispatchAsync` routes `sync.*` frames, so the client does not grow |

The engine pulls on connect, on each `sync.changed`, and every five minutes. It pushes after a change set (with a two-second debounce) and on reconnect. `CloudTunnelClient` adds `endpoints.sync` to its capabilities only when `cloud.endpointSync.enabled` is true, and toggling the setting reconnects the tunnel. Settings:

```json
{ "cloud": { "endpointSync": { "enabled": false, "changelogRetentionDays": 90, "changelogMaxEntries": 5000 } } }
```

**P6.9 Local REST and events.** In `Routes/EndpointSyncRoutes.cs`, documented in `EndpointSyncApiDoc`:

| Route | Purpose |
| --- | --- |
| `GET /v3.0/api/endpoint-sync` | State, last sync, pending count, unacknowledged conflicts, key version, machine fingerprint |
| `PUT /v3.0/api/endpoint-sync` | `{ enabled }` |
| `GET /v3.0/api/endpoint-sync/machine-key` | Public key and fingerprint |
| `GET /v3.0/api/endpoint-sync/envelope` | The space's envelope (wrapped, safe to expose) or `null` |
| `PUT /v3.0/api/endpoint-sync/envelope` | Replace after a client-side passphrase change |
| `POST /v3.0/api/endpoint-sync/setup` | First machine: `{ envelope, wrappedKey }`, both built by the client |
| `POST /v3.0/api/endpoint-sync/unlock` | `{ ephemeralPublicKey, nonce, wrappedKey, keyVersion }` |
| `POST /v3.0/api/endpoint-sync/lock` | Forget the key on this machine |
| `GET /v3.0/api/endpoint-sync/preview` | Join preview |
| `POST /v3.0/api/endpoint-sync/join` | `{ resolutions[] }` |
| `POST /v3.0/api/endpoint-sync/sync-now` | Pull and push now |
| `GET /v3.0/api/endpoint-sync/changelog` | Paged, filterable by kind and endpoint |
| `POST /v3.0/api/endpoint-sync/changelog/{id}/restore` | Restore a replaced value |
| `POST /v3.0/api/endpoint-sync/changelog/acknowledge` | Mark conflict notices seen |

Endpoint responses gain `syncExclude` and `syncStatus` (`off`, `synced`, `pending`, `excluded`, `conflict`). `/v3.0/ws` gains `endpoint_sync_status` and `endpoint_sync_conflict`. No route returns `sync.key` or accepts a passphrase.

### 9.8 The per-machine changelog and the shadow

The changelog lives in `endpoint-sync.db`. Each entry records:
- the time and direction (`local` or `remote`);
- the kind;
- the endpoint id and its name at the time;
- the changed field names (never values);
- the origin (this machine, another machine by name, the web dashboard, or the mobile app);
- the cloud `seq` once acknowledged;
- the result.

| Kind | Meaning |
| --- | --- |
| `created`, `updated`, `renamed`, `deleted`, `restored` | Ordinary changes |
| `conflict-won`, `conflict-lost` | Section 9.4; `conflict-lost` offers restore |
| `linked`, `renamed-on-clash` | Join and name clashes |
| `excluded`, `included` | "This machine only" toggled |
| `enabled`, `disabled`, `unlocked`, `locked`, `key-rotated`, `resynced` | Lifecycle |
| `rejected` | The server refused an operation, with its code |

Retention is 90 days or 5,000 entries. The log is local and never uploaded. The cloud keeps its own operation history for the web and mobile activity views.

The shadow holds the last-synced state as hashes. On start, and on every `endpoints_changed`, the engine diffs the file against the shadow to find edits made without the engine, such as a hand edit or a TUI session with no hub. After a resync, the three-way compare treats a field as follows:
- local equals the shadow: take the remote value;
- remote equals the shadow: push the local value;
- both differ: push the local value against the shadow revision, which the server records as a conflict.

### 9.9 Surfaces

The same five states appear everywhere, with a text label and an icon, never color alone:
- **Off**
- **Locked** (on, but this machine has no key yet)
- **Syncing**
- **Up to date** ("last synced 2 minutes ago", through the relative-time formatter)
- **Needs attention** (offline over a day, an error, or unacknowledged conflicts)

Endpoint lists show a sync column (`synced`, `pending`, `this machine only`, `conflict`). The endpoint form shows "Sync to my other machines", on by default when sync is on. All strings go through i18n (P4.2).

| Surface | What changes |
| --- | --- |
| TUI | `/sync` panel (state, last sync, pending, machines; turn on or off, unlock, sync now, activity, change passphrase); `/sync log` with restore; sync column and form checkbox; one-line notices for remote changes, warnings for conflicts until acknowledged; masked passphrase entry; join preview as a modal |
| CLI | `mux sync status [--json]`, `enable [--passphrase-stdin] [--on-conflict keep-both\|cloud\|local]`, `disable [--forget-key]`, `unlock [--passphrase-stdin]`, `now`, `log [--since] [--endpoint] [--json]`, `restore <entry-id>`, `passphrase`; `mux endpoint add\|edit --this-machine-only`. Each talks to the hub and says so when none is running. |
| Desktop | Endpoint sync section in the Mux Cloud window (state, toggle, unlock, sync now, fingerprint); sync column, per-endpoint switch, and two-button delete in the Endpoints window; Activity window; toasts |
| Mux dashboard (React, local and relayed) | Endpoint sync card in Settings, beside remote tool approval; sync column and switch on Endpoints; Sync Activity page; unlock, setup, and passphrase change run WebCrypto in the page |
| VS Code | Sync badge per endpoint and a sync node in the tree; commands "Mux: Turn On Endpoint Sync", "Mux: Unlock Endpoint Sync", "Mux: Sync Endpoints Now", "Mux: Show Endpoint Sync Activity"; status bar state |
| Tray | Sync state line and "Sync endpoints now" |
| Cloud dashboard | `/account/sync` (space state, machines with lag, unlock card, record table with a purpose-built editor, change passphrase, rotate key, reset) and `/account/sync/activity` (history decrypted in the browser, filters, restore). Machine pages get a sync badge, and machines last seen on 2.x show "Update mux to reconnect". They also get a "Turn on endpoint sync" flow (remote unlock and join preview through the relay). SK stays in tab memory only, dropped after 30 idle minutes, on sign-out, and on close; never in browser storage, because the relayed machine dashboard shares the origin. |
| Mobile | Account, Endpoint sync (`app/(app)/account/sync/index.tsx`, `[recordId].tsx`, `activity.tsx`) with the web page's capabilities; the editor reuses `ObjectForm`; unlock can keep the key in the secure store behind biometrics. Machine, Manage, Endpoints gets badges, the switch, the delete choices, and the turn-on flow. Store export compliance and privacy answers are revisited before submission. |

**P6.10** covers Mux's surfaces. **P6.11** covers the cloud dashboard and mobile.

### 9.10 First-time flow

1. On machine A, from any surface, the user turns on endpoint sync. There is no space yet, so A asks for a new passphrase twice, warns that it cannot be recovered, and uploads its endpoints. Its changelog shows one `created` entry per endpoint.
2. On machine B, the user turns sync on and enters the passphrase, or turns it on from the phone, which unlocks B remotely. B shows the join preview, the user accepts, and the two machines converge.
3. The user adds `qwen3.8:27b on node C` on A. Within a couple of seconds B logs "Endpoint qwen-c added from A", and the endpoint is in B's model picker.
4. The user changes the model on B. A logs the update.

---

## 10. Phase 7: manageability pass 2

Pass 2 starts once phases 3, 4, and 6 are feature-complete. It splits whatever remains on the size baseline, plus anything the feature work grew, and finishes the style backlog. Done when the baseline is empty except generated files, and the em-dash and `localhost` baselines are zero.

| Task | Files | Split (detail in `mux-endpoint-analysis.md` 7.1) |
| --- | --- | --- |
| P7.1 | `Mux.Core/Agent/AgentLoop.cs` (1,859, one 660-line method) | `AgentIteration`, `ContextCompactionCoordinator`, `ToolExecutionCoordinator`, `AgentSidecarClient`, `AgentUsageRecorder`, `AgentEventFactory` |
| P7.2 | `Mux.Core/Llm/LlmClient.cs` (1,429) | `LlmRequestMapper`, `LlmClientFactory`, `LlmAuthApplier`, `LlmRetryPolicy`, `LlmCallTelemetry`, `ModelLoader`, `LlmStreamReader`; `LlmClient` stays as the facade |
| P7.3 | `Mux.Cli/Commands/PrintCommand.cs` (1,501, one 510-line method) | `PrintSettings`, `PrintBootstrapper`, `PrintTurnExecutor`, `PrintPromptResolver`, `PrintSessionResolver`, `PrintErrorReporter`, `PrintOutputArtifacts` |
| P7.4 | `Mux.Desktop/Views/UsageDashboardWindow.cs` (1,891), `Mux.Cli/App/UsageChartsModal.cs` (1,519) | Filter bar, KPI strip, heatmap, over-time, usage-by, distribution, axes, events table, export; nested controls in their own files; tuples to named types |
| P7.5 | `Mux.VSCode/src/manage/UsagePanel.ts` (1,429), `usageCharts.ts` (896), `actions.ts` (766), `ChatViewProvider.ts` (726) | Types, host, HTML shell, and static webview assets (`media/usage/`); the others by responsibility |
| P7.6 | Mux files between 800 and 1,040 lines: `JobManager.cs`, `UsageQueryService.cs`, `SqliteUsageStore.cs`, `McpToolManager.cs`, `MuxTelemetry.cs`, `SkillRuntime.cs`, `MuxSettings.cs`, `DefaultDatabaseSkills.cs`, `Cli/Program.cs` | One split each, one reviewable commit per file |
| P7.7 | Large test suites (`UsageChartsModalSuite.cs` 1,123, `MuxServerRouteSuite.cs` 1,065, and the others over 700) | By feature |
| P7.8 | Anything P3 through P6 grew past 500 lines | Split by responsibility |
| P7.9 | Style backlog, both repositories | 53 tuples, 34 multi-type files, 135 async methods without a token, `ImplicitUsings` off everywhere, warnings as errors in every project, `using` blocks, `ConfigureAwait`, regions over 500 lines, exception narrowing, thread-safety and `<exception>` docs, clamped settings properties, configurable constants, em-dashes (2,106 lines in 257 files in Mux at the phase 0 baseline), `localhost` (169 lines in 83 files in Mux at the phase 0 baseline, counting tests, skill content, and localization catalogs; the earlier figure of 41 counted product source only. It includes the seed endpoint URL; change `IsSeedEndpoint` and setup detection together, and accept both values on read) |
| P7.10 | Dead code | Anything the phase 3 contract or the React dashboard made unreachable. Remove it with its tests. |

---

## 11. Phase 8: verification and release

**P8.1 End-to-end matrix.** Section 12.3, on CI with both branches checked out.

**P8.2 Simulated user testing.** Run per SIMULATED_USER_TESTING.md in both repositories: a baseline session early (once phase 3 lands) and a release-candidate session covering the React dashboard, cloud dashboard, mobile, TUI, desktop, VS Code, REST, Postman, WebSockets, and both install paths. Use the concurrency probe ("never lose one side's work without saying so") across web, phone, TUI, and desktop at once. Findings go to the owner for triage, and each approved fix gets a regression test.

**P8.3 Benchmarks** (built in 3.0.0, not a release gate, D28):
- **Mux:** `benchmarks/` and `src/Mux.Benchmark`, with a stub LLM floor, a direct-provider reference arm, and overhead, tool-loop, and compaction measurements.
- **MuxCloud:** relay throughput and latency through a stub machine, with a direct-to-mux floor arm, in an isolated `muxcloud-bench` stack.
- **Both:** committed baselines, a CI regression gate, and `BENCHMARKING.md` and `IMPROVEMENTS.md`.

**P8.4 Privacy and store.** Update the privacy page: encrypted endpoint configurations are stored, and the page says what the cloud can and cannot see. Revisit App Store export compliance (`usesNonExemptEncryption`) and the App Privacy answers. Prepare the store submissions, but submit only with the owner's go-ahead.

### 11.1 Merge

When the gates pass and the owner approves, merge `feature/v3.0.0` to `main` in both repositories together. MuxCloud's server deploy, Mux's release, the VS Code extension, and the mobile submissions follow in the owner's chosen order. The server must deploy before Mux 3.0 is announced, so machines find `endpoints.sync`.

### 11.2 Docs that change

| Doc | Change |
| --- | --- |
| MuxCloud `REST_API.md` | Sync, RBAC, credentials, MFA, audit, settings, list conventions, ciphertext column exception, cursor paging exception, sync threat model |
| MuxCloud `WEBSOCKETS_API.md` | Sync messages and capability, ordering, error codes, new events |
| MuxCloud `PLAN.md`, `README.md`, `DOCKERHUB_README.md`, `CHANGELOG.md` | 3.0.0 |
| MuxCloud `assets/postman/MuxCloud.postman_collection.json` | Every new route, with folder and request descriptions |
| Mux `REST_API.md`, `WEBSOCKETS_API.md`, new `MCP_API.md`, migration guide, `docs/CONFIG.md`, `docs/CONFORMANCE.md`, `README.md`, `CHANGELOG.md` | `/v3.0` contract, sync, settings changes, applicability record |
| Mux `assets/postman/mux.postman_collection.json` | Rewritten for `/v3.0` |
| Both `docs/I18N.md` | Glossary and key conventions |

### 11.3 Release gates

- Every suite in both repositories passes on every runner, framework, OS, and database provider.
- `scripts/check-source` passes with empty baselines, except generated files.
- The sync convergence test passes 50 consecutive seeds.
- Playwright passes on both dashboards at every width and theme.
- The mobile PBKDF2 timing check passes on a mid-range Android device (under 3 seconds).
- The release-candidate simulated user session finds no unexplained data loss, and every owner-approved finding is fixed.
- OpenAPI, `REST_API.md`, and Postman agree in both repositories.
- `VersionConsistencySuite` passes: every artifact reports 3.0.0.

---

## 12. Test catalog

Every suite lives in the repository's `Test.Shared` and runs in every runner. Database suites run on all four providers.

### 12.1 MuxCloud

**Compliance suites**
- `RoutePipelineSuite`: anonymous rejection for every PostAuthentication route; request ids; error shape: 3.0 `code`; the 2.x `{error, message}` shape only on the `/v1.0` 426.
- `ListConventionsSuite`: every list route paged, sort and filter allow-lists, machine totals, page-size clamping.
- `SchemaHygieneSuite`: migration 3 columns, backfill, MySQL rerun, cascade per parent.
- `AuthorizationSuite`: scope map covers every route, event, and tunnel message; built-in roles; deny-first; cached effective permissions; admin bypass audited.
- `CredentialSuite`: show-once, last-4, signed requests, clock skew, nonce replay.
- `MfaSuite`: enrollment step-up, TOTP window, recovery codes, `202 MfaRequired`.
- `AuditSuite`: every required event, denial flood control, tenant-scoped routes, alias.
- `RateLimitSuite`: per-IP and per-account on each listed route.
- `SettingsAdminSuite`: per-field errors, secrets never overwritten by masks, restart metadata, env-overridden read-only.
- `ClientVersionSuite`: `X-Mux-Client`, missing header means 2.0, `426` path.
- `LegacyClientSuite`: every `/v1.0` REST, events, and enroll path answers `426` in the 2.x shape, and a `/v1.0/tunnel` connection closes with 4426.
- `TunnelProtocolSuite`: protocol 3 handshake, tenant fields in the welcome, a version-1 hello and a `/v1.0/tunnel` connection both closed with 4426 and the update message, capability intersection, `Supports`, the explicit capability list.
- `TenancySuite`: login with one and with several tenants, tenant selection and switching, tenant-bound tokens rejected in other tenants, invitations (single use, expiry, wrong email), role changes, member removal revoking sessions, ownership transfer, last-owner protection, tenant deletion cascade, machine permissions (`relay.own` versus `relay.any`), events and relay scoped to the session's tenant, and cross-tenant negatives on every route.
- `VersionConsistencySuite`.
- `TelemetrySuite`: instruments exist, labels carry no ids.
- Provider contract suites per `I*Methods`.
- The route coverage gate.

**Sync suites**
- **`SyncProtocolSuite`**
  - `RoundTrip-<Message>` per message.
  - Old-machine behavior: `UnknownSyncTypeIgnored`.
  - Capability negotiation: `CapabilityIntersection-BothSides`, `-MachineOnly`, `-ServerOnly`.
- **`SyncCryptoSuite`**
  - `Vectors-<Operation>` for every vector, and `NonceNeverRepeats` (100,000 encryptions).
  - Associated-data binding: `AadMismatchFails-WrongField`, `-WrongRecord`, `-WrongSpace`, `-WrongKeyVersion`.
  - Tampering: `TamperedCiphertextFails`, `TamperedTagFails`.
  - Keys: `WrongPassphraseFails`, `MachineWrapRoundTrip`, `MachineWrapWrongMachineFails`, `RotationChainUnwrap`.
  - Canonical JSON: `CanonicalJsonStable-HeaderOrder`, `-Numbers`, `-Unicode`, `-Null`.
  - `FieldKeysCoverEndpointConfig`.
- **`SyncDatabaseSuite`**
  - Migrations: `MigrationFiveApplies`, `MigrationsIdempotent`, `MysqlPartialMigrationReruns`.
  - Sequencing: `GuardedStatementRollsBack`, `SeqCompareAndSet-Contention` (20 parallel writers, no gaps or duplicates).
  - Uniqueness: `ClientOpIdUnique`, `NameIndexUniqueAmongLive`, `NameIndexReusableAfterDelete`.
  - Tenant isolation: `TenantIsolation-Records`, `-Operations`, `-Envelopes`.
  - Lifecycle and paging: `CascadeOnAccountDelete`, `PagingRecords`, `CursorPagingOperations`.
- **`SyncServiceSuite`**
  - Space: `CreateSpace`, `CreateSpaceTwiceRejected`.
  - Pushes: `PushCreate`, `PushUpdateFields`, `PushDelete`, `PushRestore`, `PushIdempotent-DuplicateClientOpId`, `PushOrderPreserved`.
  - Pulls: `PullAfterSeq`, `PullPaging-HasMore`, `PullSnapshot`.
  - Keys: `EnvelopeReplace`, `RotateKeyRewritesFields`, `StaleKeyVersionRejected`.
  - Limits: `QuotaRecords`, `QuotaFieldSize`, `QuotaOpsPerPush`, `DisabledServerRejects`.
  - Side effects: `ResetDeletesEverything`, `AuditRecordedWithoutContent`, `ChangedEventRaised`.
- **`SyncConflictSuite`**
  - Merging: `DifferentFieldsMerge`, `SameFieldLaterWins`, `SameFieldConflictRecorded`, `SupersededOperationLinked`.
  - Delete versus edit: `DeleteThenEditResurrects`, `EditThenDeleteDeletes`.
  - Names: `CreateNameClash-Rejected`, `RenameNameClash-Rejected`.
  - Restore: `RestoreAfterConflict`, `RestoreAfterDelete`, `RestoreIsUndoable`.
  - `ThreeWayInterleaving`: 1,000 random operations from three origins equal a sequential replay of the log.
- **`SyncTunnelSuite`** (with `FakeMachine`)
  - Capability gating: `OldMachineNeverGetsSyncFrames`, `SyncFramesIgnoredWithoutCapability`.
  - Fan-out: `ChangedHintFansOutToOtherMachines`, `ChangedHintSkipsOrigin`.
  - Ordering and reconnects: `PerTunnelOrdering`, `PushDuringReconnect-NoLoss`, `ReplacedTunnelDropsQueue`.
  - Scale and retention: `ResyncRequiredAfterRetention`, `BatchSizeBounded`, `LargeAccountPaging` (500 records).
- **`SyncRestSuite`**
  - Every route: authorization and permission mapping, tenant scoping, error shape, paging.
  - `SkipBodyCaptureOnAllSyncRoutes`, `RateLimitedEnvelopeRoutes`, `ResetRequiresPassword`, `OpenApiListsSyncRoutes`.
- **`SyncEventsSuite`**
  - `EventsCarryNoValues`, `ConflictEventToOwnerOnly`, `MachineSyncBadgeEvents`.
- **`SyncSecuritySuite`**
  - `NoPlaintextAtRest`: canary values in every field, scanning every table on every provider and the logs.
  - Passphrases: `NoPassphraseRouteExists` (scans OpenAPI).
  - Envelope access: `EnvelopeOnlyToOwner`, `RevokedMachineGetsNoEnvelope`, `CrossTenantRecordIdRejected`.
- **`SyncRetentionSuite`**
  - `PruneOldOperations`, `PruneTombstones`, `OldestRetainedSeqTracked`.

**Dashboard (Vitest and Playwright)**
- API modules with `listQuery`; `DataTable` with server sort and filter.
- Tenant switcher, members, invitations, and roles pages; RBAC navigation; credentials and MFA pages; settings form.
- Sync: crypto vectors, codec, field-key coverage, the unlock state machine, the idle lock, and a check that nothing reaches `localStorage`, `sessionStorage`, or IndexedDB.
- Every page in all 12 locales plus the pseudo-locales.
- Playwright flows for each new page at three widths and two themes.

**Mobile (Jest, React Native render tests, Maestro)**
- `sdk/typescript` against a fake machine.
- Tenant switcher, members, invitations, the `426` screen, MFA, and credentials.
- Sync: vectors under `@noble` and quick-crypto, screens, the secure-store opt-in, the parity manifest, and Manage Endpoints badges.

### 12.2 Mux

**Compliance suites**
- `LocalServerSecuritySuite` (P1).
- `RestV3ContractSuite`, generated from the route table: method, path, auth, status codes, camelCase, `ErrorResponse`, paging per route.
- `V1UpgradeRequiredSuite`: every `/v1.0` path answers `426` in the 2.x shape.
- `WebSocketV3Suite`: tickets, 1008, snake_case names, error frames, SSE alignment.
- `RequestHistorySuite`: capture, redaction, excluded bodies, five routes.
- `AuditSuite`, `SettingsAdminSuite`, `RouteOperationMapSuite`.
- `ConfigStoresSuite`: ids on every config type, per-record CRUD, export masking.
- `LocalizationSuite`: every surface's catalog complete in 12 locales, no hard-coded literals, pseudo-locale render, TUI and CLI strings localized, JSON output untranslated.
- `TelemetrySuite`, `VersionConsistencySuite`, `CapabilityAdvertisementSuite` (explicit list, no overclaim with a newer package).
- `SourceGuardrailsSuite` (wraps `check-source`).
- React dashboard: Vitest and Playwright at three widths and two themes. `sdk/typescript` unit tests.

**Endpoint integrity and sync suites**
- **`EndpointDataLossRegressionSuite`** (P2.11).
- **`EndpointStoreSuite`**
  - Ids: `MintsMissingIds`, `ReMintsDuplicatedId`, `IdsSurviveRename`.
  - Concurrency: `CrossProcessLock` (two processes, 200 interleaved writes, none lost).
  - Robustness: `AtomicWriteSurvivesKill`, `UnknownPropertiesTolerated`, `DowngradeDroppedIdsRelinkByName`.
- **`EndpointMutationsSuite`**
  - One case per mutation.
  - `ChangeSetFieldsExact`, `OriginRecorded`, `ConcurrentPatchesDifferentFields`, `IfMatchMismatch412`.
- **`EndpointsWatcherSuite`**
  - `HandEditRaisesEvent`, `OtherProcessWriteRaisesEvent`, `DebounceCoalesces`, `PollFallback`, `OwnWriteSuppressedForSync`.
- **`EndpointRoutesSuite`**
  - Every endpoint route.
  - `ExportMasksSecrets`, `RelayedCallsBehaveIdentically`, `HealthAdvertisesFeatures`.
- **`EndpointSyncCodecSuite`**
  - Field coverage: `RoundTripEveryField`, `PolicyFieldsNeverEncoded`, `IsDefaultNeverEncoded`.
  - Values: `CanonicalHashStable`, `EnvReferencesPreserved`, `MissingEnvVarReported`.
- **`EndpointSyncEngineSuite`** (with `FakeCloudServer` extended for sync frames)
  - Lifecycle and gating: `OffByDefault`, `CapabilityOnlyWhenEnabled`, `ServerWithoutCapabilityShowsUnsupported`.
  - First run: `FirstMachineUploadsAll`, `ExcludedNeverUploaded`.
  - Applying remote changes: `PullAppliesRemote`, `RemoteApplyDoesNotEcho`, `PendingLocalFieldNotOverwritten`.
  - Pushing: `PushDebouncesBurst`, `RetryAfterLostAck-NoDuplicate`.
  - Resync and keys: `ResyncThreeWay`, `KeyRotationPickedUp`, `StaleKeyVersionReencrypts`.
  - Lock and status: `LockForgetsKey`, `TunnelDropMidPushResumes`, `StatusTransitions`.
- **`EndpointSyncJoinSuite`**
  - Linking: `IdenticalLinks`, `SeedEndpointLinks`.
  - Resolutions: `DifferentKeepBothRenames`, `UseCloud`, `UseLocal`.
  - One-sided endpoints: `LocalOnlyUploads`, `CloudOnlyDownloads`.
  - Rules and suffixes: `NonInteractiveRules`, `RenameSuffixCollisions`.
- **`EndpointSyncChangelogSuite`**
  - Recording: `EveryKindRecorded`, `NoValuesStored`.
  - Retention: `RetentionByAge`, `RetentionByCount`.
  - Actions: `RestoreFromEntry`, `AcknowledgeClearsNotice`.
- **`EndpointSyncKeySuite`**
  - File protection: `KeyFile0600`, `WindowsDpapiRoundTrip`.
  - REST exposure: `KeyNeverReturnedByRest`, `UnlockAcceptsOnlyWrappedKey`, `NoRouteAcceptsPassphrase`.
  - `FingerprintMatchesVectors`.
- **`EndpointSyncRoutesSuite`**
  - Every sync route, local and relayed.
  - `ChangelogPaging`, `ApiDocCoversRoutes`.
- **Surface suites:**
  - `TuiEndpointSyncSuite`: sync column, form checkbox, `/sync` panel, notices, join modal.
  - `DesktopEndpointSyncSuite` (Desktop.Core view models): sync section, window reload, delete confirm.
  - `CliSyncCommandsSuite`: every command, `--json` output, and the no-hub message.
  - The React dashboard sync pages under Vitest and Playwright.
  - VS Code unit tests: badges, commands, status bar.

### 12.3 Both repositories together

`EndpointSyncEndToEndSuite` lives in MuxCloud's `Test.Shared`. It starts an in-process MuxCloud server and three real Mux hubs from a `MUX_REPO` checkout of `feature/v3.0.0`, each with its own config directory. It is skipped with a clear message when no checkout is present, and CI always provides one.

| Case | Checks |
| --- | --- |
| `CreateOnAAppearsOnB` | The motivating scenario, under 5 seconds |
| `EditOnBReflectedOnA` | Reverse direction |
| `DeleteOnAReachesBAndC` | Tombstones |
| `RenameKeepsIdentity` | No delete plus create |
| `ConcurrentDifferentFields` | Field merge |
| `ConcurrentSameField` | Later wins, `conflict-lost` logged, restore works |
| `OfflineMachineCatchesUp` | B offline for 50 changes |
| `HandEditSyncs` | Text-editor edit of `endpoints.json` |
| `TuiOnlyEditCaughtUpByHub` | Edit with no hub, then start one |
| `ExcludeStaysLocal` | "This machine only" |
| `NameClashOffline` | Both create `qwen` offline |
| `CloudEditReachesMachines` | Edits through the cloud REST routes |
| `RemoteUnlockThroughRelay` | Wrapped key only; captured tunnel frames contain no passphrase |
| `PassphraseChangeNoReencrypt`, `KeyRotationAllMachinesFollow`, `RevokedMachineCannotFollowRotation`, `ResetLeavesLocalEndpoints` | Key lifecycle |
| `LegacyClientsRejectedClearly` | A Mux 2.1 build gets 4426 with the update message; `/v1.0` REST and events calls get `426` |
| `TenantIsolationAcrossMachines` | Two tenants, each with machines and a sync space; no records, events, relay traffic, or `sync.changed` hints cross between them |
| `TeamMemberRelayPermissions` | A `member` relays only to machines they enrolled, an `admin` to any; removing a member closes their sessions and relays |
| `TenantSwitchKeepsSpacesSeparate` | One user in two tenants has two sync spaces; switching tenants never shows the other tenant's records |
| `ServerRestartMidPush` | No loss, no duplicate |
| `Convergence-Randomized` | Three machines plus a cloud editor, 2,000 random operations with random disconnects and restarts, fixed seed printed on failure. All replicas identical; every overwritten value has a `conflict-lost` entry. |
| `Performance-500x10` | 500 endpoints across 10 machines: join under 30 seconds, one change reaches all under 3 seconds |

---

## 13. Risks and later work

**Scope.** The audits estimate two to three months for MuxCloud without RBAC and credentials, plus one to two months with them, and five to seven months for Mux with agents. Multi-tenancy (D24) adds roughly another month to MuxCloud. The largest items are the Mux REST contract, the React dashboard, i18n including the TUI, tenancy and RBAC, and the style backlog. Phase 5 runs in parallel to absorb some of that. Benchmarks no longer gate the release (D28). If the timeline must shrink further, the next levers are deferring MFA behind its opt-in, then splitting TUI localization into a 3.1 release. Each needs a written departure.

**PBKDF2 on phones.** 600,000 iterations need the native crypto module. If it causes build trouble, the fallback is a lower iteration count for envelopes created on mobile, which is a security tradeoff the owner must approve.

**Passphrase fatigue.** If typing a passphrase once per machine and per browser session proves annoying, the next step is device-to-device approval using the machine key pairs this plan already creates.

**Keychain storage.** Moving `sync.key` and the machine credential into the platform keychains is worth doing once both secrets sit in the same place.

**More config types.** MCP servers, prompts, subagents, and keybindings get ids and stores in phase 2, so syncing them later means adding field keys, not building a new engine.

**Server rollback.** A malicious server could withhold recent operations. Machines detect a `lastSeq` below one they already acknowledged and enter "Needs attention", but cannot recover what was withheld. This is documented, not solved.

**2.x clients.** They get a clear upgrade message and nothing more (D27). The 2.0.0 mobile app has no over-the-air channel, so its users update from the store. The 3.0 binary adds `X-Mux-Client`, `426` handling, and EAS Update so future breaks can be handled inside the app.

---

## Appendices

All in `MuxCloud/docs/v3/`, written 2026-12-03 from Mux `main` at `37d0c6a` (2.1.0) and MuxCloud `main` at `5cea03f` (2.0.0). Line numbers in them refer to those commits.

| File | Contents |
| --- | --- |
| `requirements-digest.md` | Every rule from `~/Code/Agents/requirements` with its source section, and the conflicts between documents |
| `mux-compliance-audit.md` | Mux compliance matrix per requirements document with row ids, the applicability model, the full current and proposed REST route tables (its `/v2.0` paths are `/v3.0` under D25) (section 4.3), the dashboard rewrite assessment, breaking changes, and workstreams |
| `muxcloud-compliance-audit.md` | MuxCloud compliance matrix with row ids (232 rows), constraints from shipped clients, breaking changes, tunnel guidance, and workstreams |
| `mux-endpoint-analysis.md` | Every endpoint code path on every Mux surface, persistence, cloud integration, change notification, tests, docs, and god-file split proposals with line ranges |
| `muxcloud-architecture-analysis.md` | MuxCloud server, database layer pattern, tunnel and protocol, dashboard, mobile, tests, and split proposals |
