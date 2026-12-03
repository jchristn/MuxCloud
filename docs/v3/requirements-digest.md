# Requirements digest for ENDPOINT_SYNC_PLAN.md

Source folder: `~/Code/Agents/requirements`. Every file listed in the brief was read in full except BENCHMARKING.md and
INSTALLERS.md, which were skimmed (principles, hooks, CI, hygiene, release steps, and the full mobile/Expo/App Store/Play
sections of INSTALLERS.md). Format per rule: the rule, then `[FILE > Section]`, then a short quote where useful.

Abbreviations: CS = CODE_STYLE.md, RR = REPOSITORY_REQUIREMENTS.md, VER = VERSIONING.md, WD = WRITING_DOCUMENTS.md,
BA = BACKEND_ARCHITECTURE.md, BTA = BACKEND_TEST_ARCHITECTURE.md, FA = FRONTEND_ARCHITECTURE.md,
DSU = DASHBOARD_STYLE_AND_USABILITY.md, I18N = I18N.md, TEL = TELEMETRY_REQUIREMENTS.md, AUTH = AUTHENTICATION.md,
SUT = SIMULATED_USER_TESTING.md, BEN = BENCHMARKING.md, EX = EXAMPLE_APPLICATIONS.md, INS = INSTALLERS.md.

---

## 1. File and class size, god files, one class per file, partial classes, decomposition

**Headline finding: there is NO numeric file-length, class-length, or method-length limit anywhere in the requirements.**
The words "god file", "god class", and any "max N lines" / "max N members" rule do not appear (grep confirmed). The
only number tied to file length is the 500-line threshold for regions. If the plan wants a size budget, it has to be
stated as a plan decision, not cited as a requirement.

- Regions (`Public-Members`, `Private-Members`, `Constructors-and-Factories`, `Public-Methods`, `Private-Methods`) are
  NOT required for files under 500 lines. [CS] "Regions ... are NOT required for small files under 500 lines". Implies
  files over 500 lines must use them.
- Do not add empty regions unless the project already uses them everywhere. [BA > Code Standards > Regions]
- Exactly one class or exactly one enum per file; no nesting multiple classes/enums in one file. [CS] "Limit each file
  to containing exactly one class or exactly one enum."
- One entity per file. [BA > Project Structure > Rules] and [BA > Code Standards > General Rules #8]
- No partial classes. [BA > Code Standards > General Rules #7] "Do not use partial classes." Also repeated in [BA >
  Summary]. (Conflict to note: EX > Pneuma cites `PneumaServer.AuditAndRequestHistoryRoutes.cs`, a partial-class style
  filename, as an example of grouping routes. BA wins: EX says "If the example conflicts with a requirement document,
  the requirement document wins.")
- Decompose HTTP surface into per-feature route registrar classes, not one monolithic REST handler. [BA > Architectural
  Principles #9] "Use route registrar classes per feature instead of a single monolithic REST handler." Also [BA > API
  Layer > API Rules #7] "Prefer route registrars ... over a single monolithic `RestServiceHandler`."
- Keep `Program.cs` thin; orchestration goes in an instance-based server host / bootstrapper. [BA > Architectural
  Principles #8], [BA > Application Entry Point and Composition]
- Do not use a large static global class with mutable cross-application state unless no practical alternative. [BA >
  Application Entry Point and Composition]
- Domain-specific database method interfaces (`ITenantMethods`, `IUserMethods`, ...), not a generic CRUD repository
  (`InsertAsync<T>` etc.). [BA > Architectural Principles #4], [BA > Database Architecture]
- Interfaces only at real boundaries (database methods, auth providers, integrations, notifications, replaceable
  services). [BA > Architectural Principles #10]
- Service interfaces only where they provide a real seam; do not create an interface for every helper; avoid trivial
  pass-through wrappers and one-interface-per-class. [BA > Business and Service Layer]
- Provider code lives only in provider folders; each provider folder has `Implementations/` and `Queries/` (required);
  `Sanitizer.cs`, `Converters.cs` recommended. Handwritten SQL stored in query classes. [BA > Project Structure > Rules],
  [BA > Provider Folder Rules]
- Models in `Models/`, request DTOs in `Requests/`, response DTOs in `Responses/`. [BA > Models and DTOs]
- Frontend: helper functions inline only "if small, otherwise separate file". [FA > Code Standards > File
  Organization]. Build shared components before page-specific one-offs. [DSU > Required Agent Workflow], [DSU > First-Pass
  Delivery Standard]
- Frontend charts are hand-rolled SVG "of ~150 lines each" (descriptive, not a limit). [FA > Technology Stack > Charts]
- Test descriptors: BTA shows one `ProjectNameSuites.cs` holding all suites, but EX > Tempo recommends
  `src\Test.Shared\TempoSuites.cs` plus `src\Test.Shared\Suites` (a suites folder) for large registries. Combine with
  one-class-per-file: one suite class per file under `Test.Shared/Suites/`, registered in `MuxCloudSuites.All`.

## 2. Backend layering, SQL, migrations, IDs, timestamps, pagination, errors, audit, settings

### Hosting and routes
- Watson 7 is the only HTTP stack; no SwiftStack, no custom routing abstraction. [BA > Architectural Principles #1],
  [BA > Web Hosting with Watson 7]
- Routes registered via `server.Routes.{PreAuthentication,PostAuthentication}.{Static,Parameter}.Add(...)`; auth
  required is expressed by the table (PostAuthentication), not a flag. No `server.Get/Post` and no `ApiRequest`. [BA >
  Web Hosting with Watson 7]
- Handlers are `async Task HandlerAsync(HttpContextBase ctx)`; set `ctx.Response.StatusCode` explicitly and
  `await ctx.Response.Send(...)`; no tuple returns. [BA > Hosting Rules #5], [BA > API Rules #4-5]
- `AuthenticateRequest` hook builds a typed `RequestContext` and stores it in `ctx.Metadata`; handlers cast it back.
  [BA > Hosting Rules #3], [BA > Authentication Flow]
- Pass `ctx.Token` to all async work, services, and database methods. [BA > Hosting Rules #6], [BA > API Rules #6]
- Register both `Preflight` and `PostRouting`. [BA > Preflight and PostRouting]
- WebSockets on the same `Webserver` and port, via `Server.WebSocket(path, handler)`; authenticate inside the handler
  from upgrade headers because `AuthenticateRequest` does not apply. [BA > WebSockets]
- Every route added with `OpenApiRouteMetadata`; `Server.UseOpenApi()` mandatory so `/openapi.json` covers it. [BA > API
  Layer], [BA > Request Capture and History > API Surface]
- Loopback `127.0.0.1`, never `localhost`, for binds and outbound loopback calls. [BA > Hosting Rules #9], [RR #7, #11]
  (Note: FA's Login and vite proxy examples use `localhost`; MuxCloud CLAUDE.md and RR win.)

### API conventions
- Versioned paths. BA states `/api/v1/...` in API Rules #1 but every concrete example uses `/v1.0/api/...`
  (request history, health). MuxCloud already uses `/v1.0/api/...`; follow the existing surface. [BA > API Rules #1]
- Typed request and response DTOs; deserialize `ctx.Request.DataAsString` into a named type; never `JsonElement`,
  `JsonNode`, `JsonObject`, `JsonArray` for fixed contracts. [BA > API Rules #2], [BA > JSON Rule], [BA > Models and
  DTOs #4]
- Validate required fields early; no untyped dictionaries; `JsonElement` only for genuinely schemaless domains. [BA >
  Request Validation]
- Do not expose persistence-only fields unless the API needs them. Prefer PrettyId strings over GUIDs in public
  contracts. [BA > Models and DTOs #5-6]
- Error body pattern: `new ErrorResponse("NotFound", "Tenant not found.")` (code + message). Not-authorized reads in the
  example return 404, not 403, to avoid leaking existence. [BA > Route Registrar Example]
- Authorization-denied body: `reason`, `requiredScope`/`requiredPermission`, `requestType`, `tenantGuid`,
  `resourceGuid` when known; never list the applicable permissions. [AUTH > Authorization Failure Response]
- Status codes: 200, 201, 400, 401, 403, 404, 409, 429, 500. [AUTH > Response Codes]
- Every REST request type statically mapped to a `(ResourceType, Operation)` pair in one place. [AUTH > Operation
  Scope Mapping]
- Server-authored, operator-facing text: prefer stable codes the client localizes. [I18N > Technical Requirements],
  [FA > Backend/API considerations]

### Layering
- Routes (per-feature registrar) -> services (`I{Entity}Service` / `{Entity}Service` only where a real seam) ->
  database method interfaces (`*Methods`) on `DatabaseDriverBase` -> provider implementations. `*Methods` naming is
  reserved for database interfaces. [BA > Business and Service Layer #3-4], [BA > Base Driver Pattern]
- `DatabaseDriverBase` exposes domain interfaces as `{ get; protected set; }` properties; implements `IDisposable` and
  `IAsyncDisposable`. [BA > Base Driver Pattern], [BA > Database Disposal and Async Rules]
- Required components: `DatabaseSettings`, `DatabaseTypeEnum`, `DatabaseDriverBase`, `DatabaseDriverFactory`
  (`Create` and `CreateAndInitializeAsync`), `SchemaMigration`, `Database/Interfaces/*`, provider folders. [BA > Required
  Components], [BA > DatabaseDriverFactory is Required]
- Tenant-owned interfaces offer global, tenant, and user-scoped overloads (`ReadAsync(tenantId, id)`,
  `EnumerateAsync(tenantId, userId)`). [BA > Method Interface Pattern]
- Authorization lives in dedicated services/helpers, not copy-pasted into routes. [BA > Authorization Rules]

### SQL and providers
- Hand-written, provider-aware SQL for exactly `Sqlite`, `Mysql`, `Postgresql`, `SqlServer` (these exact spellings in
  folders and enums; not `Postgres`, `PostgreSql`, `MySql`). [BA > Database Type Naming], [CS] "If my code uses manually
  prepared strings for SQL statements, there is probably a very good reason"
- Default local dev may be SQLite, but the architecture must not become SQLite-only. [BA > Docker and Operations #4]
- SQLite needs explicit write concurrency control (`SemaphoreSlim` or documented `ReaderWriterLockSlim`). [BA > SQLite
  Concurrency]
- Structured persistence: scalars in typed columns; fixed composites in columns or child tables; collections in
  child/join tables; ownership, lifecycle, authorization, sort/filter fields as first-class indexed columns. [BA >
  Structured Persistence Rule]
- No catch-all JSON/TEXT columns (`data`, `record_json`, `state_json`, ...) for structured entities. "model
  configurations" are named explicitly as entities that must be tables and columns. [BA > Structured Persistence Rule]
  "Tenants, users, credentials, roles, clients, model configurations, routing policies ... should be represented with
  tables and columns".
- Unmanaged JSON (or opaque payload) allowed only for a named property that is genuinely schemaless or expressly
  requested, named to show it (`RawRequestJson`, `AdditionalDataJson`), with searchable/authorized/lifecycle fields in
  separate typed columns, no querying inside it, and documented why. [BA > Structured Persistence Rule]. **Relevance:**
  an E2E-encrypted ciphertext blob is the textbook case of a property the server must not interpret; the plan must name
  the column clearly (for example `CiphertextBase64`) and document the exception, while keeping owner, device,
  revision, timestamps, and size in typed columns.
- Multi-tenancy structural: tenant-owned rows carry `TenantId`; user-owned add `UserId`; composite unique indexes such
  as `(tenant_id, name)`; every query scoped by tenant; enumeration never leaks cross-tenant rows; global tables must be
  justified. [BA > Multi-Tenancy in the Database]. Also [AUTH > Tenant Data Isolation] "Always include TenantGUID in
  WHERE clauses", "Every create operation must set the tenant" from context.
- Every record: string id up to 64 chars, UTC created and last-update timestamps, and an `active` flag. [AUTH >
  Database]. Plus `isprotected` on security tables. [AUTH > Database Schema Summary]
- Cascading delete: deleting a parent deletes subordinate records. [AUTH > Cascading Delete]

### Migrations and seeding
- Versioned, tracked, idempotent migrations per provider: `SchemaMigration` with integer `Version`, `Description`,
  ordered `Statements`, tracked in `schema_migrations`. Safe to rerun, tracked in DB, additive where possible,
  provider SQL in provider query classes. [BA > Migrations]
- First-boot seeding only when records are missing, idempotent, respecting tenant/security rules. [BA > First-Boot
  Seeding]
- Log provider selection and migration version application. [BA > Docker and Operations > Health and observability]

### IDs
- PrettyId k-sortable string IDs with fixed prefixes defined centrally in `Constants.cs`, generated through
  `Helpers/IdGenerator.cs` (example length 24). Models may default their ID; create methods backfill if empty. GUIDs
  only for external interop or temp files. [BA > Identifier Strategy with PrettyId], [BA > Test Data Rules]
- Add new prefixes to `Constants.cs` and a `Generate{Entity}Id()` helper (pattern shown for `req_`). [BA > Request
  Capture and History]
- AUTH tables are written with GUID columns; BA and MuxCloud CLAUDE.md say PrettyId. Use PrettyId.

### Timestamps
- UTC everywhere; properties named `...Utc` (`CreatedUtc`, `CompletedUtc`, `LastUpdateUtc`, `ExpiresUtc`,
  `LastUsedUtc`, `RevokedUtc`); columns `createdutc`, `lastupdateutc`. [BA > RequestHistoryEntry Model], [AUTH > Database
  Schema Summary], [BA > Naming] `_CreatedUtc`.
- Filters use `FromUtc` / `ToUtc`. [BA > IRequestHistoryMethods]

### Pagination and enumeration
- Typed filter DTOs (not `Dictionary<string,string>`), with `PageNumber`, `PageSize`, `FromUtc`, `ToUtc` and domain
  filters; enumerate returns a typed page object. [BA > IRequestHistoryMethods]
- Dashboard expects normalized paged shape: `items`, `pageNumber`, `pageSize`, `totalCount`. [DSU > Backend Resource
  Consumption Standard]
- Any method returning `IEnumerable` also gets an async variant taking a `CancellationToken`. [CS]
- Server emits every time bucket, including empty ones, for summary endpoints. [BA > Summary Response Shape]

### Settings
- JSON settings file overridden by env vars; strongly typed settings classes; separate sections; validate on load;
  secrets via env vars not committed files; clamp numerics. [BA > Settings and Configuration]
- Admin settings API: read masks secrets ("set / not set"); update validates, clamps, writes the file, returns per-field
  errors, never overwrites a secret with a mask; live-apply where possible; annotate restart-required; env-overridden
  values read-only; log changes without secret values. [BA > Runtime settings management API]
- Avoid hard-coded constants a developer may want to change; use a public property with a private backing field and a
  sensible default. [CS]
- Log startup configuration without secrets. [BA > Health and observability]

### Request history and audit
- Every HTTP request captured in `PostRouting`, bodies truncated, secrets redacted from headers (`Authorization`,
  `Proxy-Authorization`, `Cookie`, `Set-Cookie`, `*api-key*`, `*token*`), fire-and-forget write, errors swallowed and
  logged. [BA > Request Capture and History > Rules], [BA > Capture Middleware]. (MuxCloud CLAUDE.md adds: relay routes
  are excluded from body capture. Sync routes carry ciphertext and key material wrappers; the plan should decide
  whether to exclude their bodies too.)
- Audit (accounting): durable stream for auth success/failure, session events, credential create/rotate/use, RBAC
  changes, denials (mandatory), and admin bypasses; fields include record ID, created UTC, event type, request /
  correlation / trace IDs, principal, tenant, resource ID, method, path, source IP, results, reasons, status code.
  Only denials and privileged control-plane events must be persisted unconditionally. [AUTH > Accounting And Audit]
- Audit store API: insert, read, filtered paginated search, delete, bulk delete, delete older than cutoff; reachable
  via service and tenant-scoped REST. [AUTH > Audit Store API]

### General code standards (backend)
- Namespace first; `using` inside namespace; System/Microsoft usings first alphabetically, then others alphabetically.
  [CS], [BA > General Rules #3]
- No `var`; no tuples; classic `using (...) { }` blocks, not using declarations. [CS], [BA > General Rules #1-2, #5],
  [BA > Disposal Rule]
- XML docs on all public classes, constructors, properties, methods, enums; none on private members. Document
  defaults, min/max, nullability, thread safety, and `<exception>` tags. [CS], [BA > General Rules #6]
- Public `LikeThis`, private `_LikeThis`. [CS], [BA > Naming]
- Public properties needing validation use backing fields, null checks, `Math.Clamp`. [CS], [BA > Property Validation
  Rule]
- Every async method takes a `CancellationToken` (unless the class owns one); every await uses
  `.ConfigureAwait(false)`; check cancellation at appropriate points. [CS], [BA > General Rules #13-14]
- Specific exception types, contextual messages, custom domain exceptions where useful, exception filters;
  `ArgumentNullException.ThrowIfNull` / guard clauses; `ArgumentException`/`ArgumentOutOfRangeException` for invalid
  values; do not swallow exceptions. [CS], [BA > Exception and Async Rule]
- Nullable reference types enabled. [CS]
- Implement `IDisposable`/`IAsyncDisposable` with the full pattern when holding disposables. [CS]
- `Interlocked` for simple atomics; `ReaderWriterLockSlim` for read-heavy. [CS]
- LINQ preferences: `.Any()` over `.Count() > 0`, `.FirstOrDefault()` with null checks, watch multiple enumeration. [CS]
- No `Console.WriteLine` in library code. [CS]
- Compile free of errors and warnings. [CS]
- Do not assume members of opaque classes; ask. [CS]

## 3. Auth, secrets, cryptography, key derivation, encryption at rest, tokens

**Headline finding: the requirements say nothing about end-to-end encryption, client-side key management, key
derivation for user-held keys, key wrapping, or multi-device key distribution.** The E2E design is unconstrained by
these docs except through the rules below. The plan must specify and justify its own primitives.

- Session tokens: AES-256 with a random IV per token, never fixed or reused; IV prepended; base64. [AUTH > Token
  Generation], [AUTH > Security Best Practices #2] "Use AES-256 with a random IV per token; never a fixed or reused IV".
  The text talks about AES-CBC; MuxCloud already uses AES-256-GCM (CHANGELOG 2.0.0), which satisfies and exceeds this.
  Apply the same discipline to any symmetric encryption in the sync design: unique random nonce per encryption.
- Tokens are opaque to clients and carry only platform-controlled internal identifiers. [AUTH > Token Structure]
- Sessions short-lived (15 to 60 min interactive), tenant-bound, server-side revocable, stop working when the session,
  credential, user, or tenant is disabled. [AUTH > Auth Session], [AUTH > Token Generation], [AUTH > Security Best
  Practices #17]
- A session/token never combines multiple tenants or principals. [AUTH > Auth Session]
- Only one auth scheme drives a request; mismatched duplicates rejected. [AUTH > Authentication]
- Never log or return plaintext passwords or raw secrets; redact secret-bearing fields in responses and logs. [AUTH >
  Password Security]
- Constant-time comparison for passwords, secrets, admin bearer tokens, shared-secret API keys. [AUTH > Password
  Security], [AUTH > Security Best Practices #14]
- Never store plaintext passwords or raw secrets in retrievable form "unless required for the chosen signature model".
  [AUTH > Security Best Practices #1]
- Raw secret keys shown once at creation, then redacted to last 4 chars. [AUTH > Credential], [AUTH > Credential Key
  Generation]
- Credential key formats: `access_` + >= 32 random alphanumerics; `secret_` + >= 32 high-entropy chars. [AUTH >
  Credential Key Generation]
- Rate limiting and replay protection on authentication routes; signed requests enforce bounded clock skew and nonce
  uniqueness. [AUTH > Password Security], [AUTH > Security Best Practices #15, #18]
- Password-equivalent headers only over TLS and only on approved routes. [AUTH > Header-Based Authentication]
- Password hashing: AUTH tables say "SHA-256 hash". MuxCloud already uses PBKDF2-SHA256 (CHANGELOG). The requirements
  give no KDF guidance for user-held encryption keys; a bare SHA-256 would be inadequate for a passphrase-derived key.
  The plan must name its KDF and parameters and say why.
- Secrets in settings come from env vars, not committed files; settings read API masks secrets; never overwrite a
  secret with a mask. [BA > Settings and Configuration], [BA > Runtime settings management API]
- Secrets never in metric labels or span attributes. [TEL > Production and Security Notes] "Keep ids and secrets out of
  metric labels and span attributes."
- Request history redacts auth headers. [BA > Request Capture and History #6]
- Tenant isolation: a resource ID alone is never sufficient; lookups always constrained by tenant (and by user for
  user-owned data). [AUTH > Multi-Tenant Authorization Model]
- Explicit deny beats permit; no match means deny. [AUTH > Permission Evaluation Order]
- Admin bypass must still be audited; admin endpoints never use unassigned-user fallbacks. [AUTH > Multi-Tenant
  Authorization Model], [AUTH > Backward Compatibility And Admin Endpoint Protection]
- Client-side checks are UI-only; the server re-enforces authorization on every request. [AUTH > Security Best
  Practices #16], [DSU > Backend Resource Consumption Standard]
- No federation of external identities. [AUTH > Identity Boundary]
- Mobile: `ios.config.usesNonExemptEncryption: false` is set because the app uses "standard HTTPS only". [INS > Apple
  App Store > Setup for a new app #3]. **If the mobile app gains client-side E2E encryption, the export-compliance
  answer must be revisited.** App Privacy / Data safety answers must match what the binary collects. [INS > What review
  needs from every app], [INS > The listing]
- Mobile signing credentials managed by EAS; nothing with a password committed; secrets files git-ignored (`*.p8`,
  `*.key`, `*.local.md`). [INS > Credentials and secrets]
- Test/bench credentials must be obviously fake (`<product>-usertest-key-not-for-production`). [SUT > Hygiene and
  Safety], [BEN > Hygiene and Security]

## 4. Testing

### Structure and framework
- Touchstone 1.0.0 descriptors; `Test.Shared` (Touchstone.Core only, no third-party deps) and `Test.Automated`
  (Touchstone.Cli) are required; add one framework host per framework used (`Test.Xunit3` recommended; MuxCloud also
  has `Test.Nunit`). [BTA > Project Structure], [BTA > NuGet Packages]
- Targets `net8.0;net10.0`, `ImplicitUsings` disabled, `Nullable` enabled. [BTA > Test.Shared.csproj]
- Suites class implements `ITestSuiteProvider` with public parameterless constructor; static `All` returns fresh
  descriptors on every access and includes every suite. [BTA > Defining Test Suites], [BTA > Key Rules for Test.Shared]
- Test logic as `TestCaseDescriptor` with async delegates, or `ScenarioBuilder<TContext>` Given/When/Then scenarios.
  [BTA > Key Rules for Test.Shared]
- No `Console.Write*` in Test.Shared. [BTA > Testing Philosophy #3], [BTA > Key Rules]
- Assertions by throwing specific exceptions (for example `InvalidOperationException`), never `Exception`. [BTA > Key
  Rules]
- Pass the case's `CancellationToken` to every async call. [BTA > Key Rules]
- Skips only via non-null, non-blank `skipReason` (naming a tracking issue in CI). [BTA > Key Rules], [BTA > CI Rules
  #3]
- Tags for filtering (`fast`, `slow`, `smoke`). Descriptors immutable; use `WithTags`, `WithSkip`, etc. [BTA > Key Rules]
- Suite hooks run only in console runner and run-all bases; keep per-case setup inside the case. [BTA > Key Rules]
- Tests are self-contained: create their own data and clean up. [BTA > Testing Philosophy #4]
- In-process servers bind and target `127.0.0.1`. [BTA > Testing Philosophy #6]
- Test data: generate entity IDs with PrettyId helpers; GUIDs only for temp files/dirs. [BA > Test Data Rules]

### Naming
- Suite identity: letters, digits, `_`, `-`. Case identity: also `.`. Test identity `SuiteId.CaseId`. Display names
  non-blank. Duplicates throw `DuplicateTestIdException`. [BTA > Run Semantics > Identities]. (MuxCloud CLAUDE.md is
  stricter: suite and case IDs use letters, digits, `_`, `-` only, so no `.` in case IDs.)

### What must be covered
- Required test layers: model, service, shared database contract, provider matrix integration, route and
  authentication. [BA > Testing Strategy > Required Test Layers]
- Every provider runs the same shared suites for migrations, first-boot init, CRUD, tenant-scoped enumeration,
  authorization-sensitive reads, and concurrency-sensitive writes. [BA > Provider Matrix Rules]
- Prove tenant scoping with tests, not just implement it (Armada `MultiTenantScopingTests.cs`). [EX > Armada]
- Every approved defect fix from user testing gets an automated regression test. [SUT > Fixing and Verifying]
- Any measurement hook / diagnostic endpoint is tested in the product's own suite. [BEN > Product Hooks for Measurement]

### CI
- Full suite on every push to every branch and every PR: Test.Automated per target framework, every framework host,
  Test.Aot if AOT capable, every SDK harness, provider matrix. Adding a test project means adding it to the workflow in
  the same change. [BTA > Continuous Integration > Rules #1-2], [RR #15]
- No hidden exclusions: no `--tag`, `--exclude-tag`, `--suite`, `--test`, `--skip omit`, `--filter`, or
  `continue-on-error`. [BTA > CI Rules #3]
- Any non-zero exit fails; required status checks on `main`. Upload JSON results `if: always()`. [BTA > CI Rules #4-5]
- AOT-capable code: `Test.Aot` runs every suite in `All` as a native binary on Linux, Windows, macOS; trim/AOT warnings
  are errors. README `AOT support` heading records Supported / Not supported. (`MuxCloud.Protocol` uses source-generated
  JSON for AOT; any new protocol models must stay AOT clean.) [BTA > Test.Aot], [RR #15]
- Provider containers (MySQL, PostgreSQL, SQL Server) on `ubuntu-latest`; Windows/macOS run full suite on SQLite.
  `--provider` must be stripped from args before `ConsoleRunner.RunMainAsync`; unknown/missing returns
  `ExitInvalidArguments`, never falls back to SQLite. [BTA > CI Rules #7], [BTA > GitHub Actions Workflow]
- Exit codes: 0 pass/skip, 1 fail/not run/hook failure, 2 canceled, 3 invalid args. [BTA > Exit Codes]

### Frontend tests
- i18n: locale persistence startup tests, `lang`/`dir` sync tests, formatter tests with explicit locale, pseudo-locale
  smoke over navigation, tables, modals, charts, API Explorer; English, German (long), a CJK, an RTL, and an expansion
  pseudo-locale. All in CI on every push and PR. [FA > Internationalization > Testing requirements], [I18N > Testing,
  CI, And Workflow Requirements]
- CI checks for missing keys, orphaned keys, and new hard-coded UI strings. [I18N > Testing, CI, And Workflow]
- Tests cover routing, login, primary pages, table behavior, empty/error states. [DSU > Acceptance Criteria]
- Mandatory visual QA with Playwright (or equivalent) at 1280, 768, 390 px, light and dark, loading/empty/error/populated
  states. [DSU > Mandatory Visual QA], [FA > Responsive layout and control evaluation]
- Mobile: CI typechecks, lints, runs tests, runs `expo export` on every push. [INS > Building and submitting]

### Simulated user testing (SUT)
- Run a full session after a feature is declared complete and before release. [SUT > When to Run a Session]
- Stand up a clean isolated instance from docs, project name `<product>-usertest`, `127.0.0.1` everywhere. [SUT > Stand
  Up the Instance]
- Coverage matrix of every surface (README, REST_API.md, Postman, WEBSOCKETS_API.md-type docs, dashboard routes, SDKs,
  settings). [SUT > Inventory the Surface]
- Journeys to run for sync: core, full lifecycle per entity, cross-surface (dashboard vs API vs machine), permission
  journeys (restricted user, other tenant's IDs), operational (restart, update, dependency down), documentation
  (every example and full Postman run). [SUT > Exercise the Product]
- Behaviors to probe: persistence across restart, repetition/idempotency (double submit), concurrency (edit from two
  places at once, "never lose one side's work without saying so"), navigation, degraded dependencies, time and
  expiry. [SUT > Behaviors]. Directly relevant to bidirectional sync conflict handling.
- Input classes including stale/wrong references, other-tenant IDs, bad credentials, large payloads, Unicode. [SUT >
  Inputs]
- Findings report at `user-testing/<yyyy-mm-dd>-<label>.md`, evidence under `user-testing/evidence/<id>/` (git-ignored);
  severity S1 to S4; user decides fixes; nothing fixed without approval. [SUT > Recording Findings], [SUT > Surfacing
  Findings]
- Never test against production; obviously fake data; scrub tokens from evidence. [SUT > Hygiene and Safety]

## 5. Frontend (dashboard and mobile)

### Architecture
- React 19, Vite 6, React Router 7, browser `fetch` behind one hand-rolled `ApiClient` class; no axios; no charting
  library. [FA > Technology Stack]
- Layout: `views/`, `components/`, `context/`, `hooks/`, `utils/api.js`, `src/i18n/`. [FA > Project Structure]
- Endpoint methods live in the shared API client or a small domain API module using it; views call named methods
  (for example `listSyncedEndpoints`), never build raw URLs. [DSU > Backend Resource Consumption Standard]
- Base URL, token/session, tenant context in app/auth context; pages do not parse or store credentials. [DSU > Backend
  Resource Consumption Standard]
- Shared query builders for pagination, sort, filters, date range; normalized paged shape and normalized error shape
  (status, message, request ID, retry guidance). [DSU > Backend Resource Consumption Standard]
- Raw `fetch`/`Response` handling only in the shared client and API Explorer. [DSU > Backend Resource Consumption
  Standard]
- Naming: PascalCase components, camelCase functions, UPPER_SNAKE constants; import ordering per FA. [FA > Code
  Standards]

### Pages and components
- Navigation grouped by workflow; product work first; icons; role-aware; flat lists no longer than 8 to 10 items. [DSU
  > Required Navigation Model]
- Record pages: `+ Add`, view, edit, delete, View JSON, Duplicate where sensible; row action menu with `View`, `Edit`,
  `View JSON`; row click opens edit (or view if not editable); menus portal above overflow. [DSU > Row Actions]
- Tables: reusable component, above-table pagination bar (total, range, page size, first/prev/jump/next/last, refresh),
  sortable headers, column filters, "Select Columns" with pinned columns persisted per table, IDs never wrap, monospace
  IDs, human-readable labels. [DSU > Required Table Behavior], [FA > Component Architecture]
- Backend filtering/sorting when available; frontend filtering only as documented fallback. [DSU > Backend Filtering and
  Sorting]
- Purpose-built create/edit modals, never raw JSON as the primary editor; password inputs with reveal controls; inline
  validation. [DSU > Forms, Modals, Drawers, and Workflows]
- Custom confirm modals for destructive actions; never `alert`, `confirm`, `prompt`. [DSU > Rejection Criteria], [DSU >
  Forms, Modals]
- Modals close on ESC and backdrop, lock scroll, trap focus. [FA > RequestDetailsModal]
- Copy-to-clipboard component used consistently (checkmark success, no layout shift). [DSU > Copy-to-Clipboard Controls]
- Secrets never displayed in plaintext by default; "set / not set". [DSU > Settings Page]
- Loading, empty (product-specific, says what to do next), error (with retry) states on every page; partial failure
  handling. [DSU > Error, Empty, and Loading States]
- Pause auto-refresh while modals are open; websocket updates where available, polling fallback. [DSU > Observability
  and Diagnostics]. Relevant to live sync status.
- Status shown with text/icon, not color alone. [DSU > Accessibility]
- Missing backend capability: keep the route, show an explicit empty/error state, list the gap in the handoff. [DSU >
  Non-Negotiable First Pass]
- Settings page: form-based, restart-required badges, env-overridden read-only, admin gated. [DSU > Settings Page]. A
  sync opt-in toggle that lives in server settings follows this.

### Accessibility and responsive
- Semantic landmarks, `aria-label` on icon buttons, visible focus, real buttons/links, table header scopes, reduced
  motion. [DSU > Accessibility]
- Verified at 1280, 768, 390 px with no horizontal page scroll, tap targets adequate, no hover-only interactions. [DSU >
  Responsive Behavior], [FA > Responsive layout and control evaluation]
- Light and dark themes verified. [DSU > Mandatory Visual QA]
- Docker image rebuilt and container restarted whenever dashboard code changes. [DSU > Acceptance Criteria]

### Mobile (only INS covers it)
- Expo/EAS React Native; bundle ID `ai.usemux.app`; versions never change without owner approval; build number must
  rise per upload. [INS > Mobile apps: Expo and EAS]
- OTA updates may fix bugs and adjust content; "anything that changes what the app does, as reviewed, goes through the
  store." A new sync feature on mobile is a store release, not an OTA. [INS > Over-the-air updates]
- Export compliance and privacy answers must be revisited if crypto or data collection changes. [INS > Apple App Store]

## 6. i18n

- Every user-visible and accessibility string through the i18n layer (i18next + react-i18next, ICU). Stable keys,
  not English sentences. [I18N > Best Practices], [FA > Internationalization]
- Required runtime files: `src/i18n/index.js`, `localeRegistry.js`, `resources.js`, `formatters.js`, shared
  `LanguageSelector`. [FA > Required runtime foundation]
- Recommended locale baseline (12): `en` (source/fallback), `es`, `pt`, `fr`, `it`, `de`, `zh`, `ar` (RTL), `ru`, `ms`,
  `hi`, `ja`, plus expansion and RTL pseudo-locales. [I18N > Recommended Target Languages]. New sync strings need keys
  in every shipped catalog; missing keys are blocked in CI.
- Explicit-locale formatters for dates, times, relative time, durations, numbers, percents, bytes, lists ("Last synced
  5 minutes ago" must use `formatRelativeTime`, not a hand-built string). [I18N > Formatting Requirements], [I18N > 5.
  Formatting Migration]
- Interpolation and pluralization, never concatenation. [I18N > Best Practices]
- Server-authored text: preferred pattern is stable codes localized in the client. Do not use raw enums as display
  text. Persist semantic payloads, not rendered strings (relevant to sync conflict notifications). [I18N > Technical
  Requirements]
- Out of scope for translation: API paths, JSON property names, wire enum values, identifiers. [I18N > Scope]
- Locale selection persists across reload, logout/login, deep links; updates `lang` and `dir`. [I18N > Functional
  Requirements]
- Layout survives 30 to 50 percent expansion, CJK, RTL. [I18N > 6. Styling And Resilience]
- Maintain a glossary and key naming conventions. [I18N > 8. Documentation And Governance]

## 7. Telemetry

- Watson 7.1 built-in telemetry on (`Settings.Telemetry.Enable`), collector subscribed to `Watson` meter and activity
  source, exporting to Prometheus and Tempo. [TEL > Principles], [TEL > Enabling and collecting]
- Every major code path, service operation, pipeline stage, and outbound integration gets an app-level meter and a
  span. "Instrumentation is part of writing the code path, not a follow-up task." [TEL > Principles #3], [TEL > What
  Must Be Instrumented]. A sync push/pull/merge/conflict path needs an outcome counter, a latency histogram, and spans.
- App metric families prefixed with the product name (for example `muxcloud_sync_...`); low-cardinality labels only:
  no IDs, no free-form input, no unbounded strings. [TEL > Metric and Trace Conventions]
- Span names group usefully (`stage:<Name>`, `<service> <operation>`), status set explicitly on caught failures. [TEL >
  Metric and Trace Conventions]
- Instrumentation is best-effort: a failed metric or span never affects request handling. [TEL > Application-Level
  Instrumentation]
- No ids or secrets in metric labels or span attributes. [TEL > Production and Security Notes]. Combined with the cloud
  no-content rule, sync telemetry must carry no endpoint names, URLs, keys, or ciphertext sizes per user as labels.
- Domain-split Grafana dashboards in a product folder, JSON under `assets/grafana/`. A sync domain may warrant its own
  dashboard. [TEL > Grafana Provisioning and Dashboard Organization]
- Auth metrics suggested: `auth_requests_total`, `session_events_total`, `rbac_mutations_total`,
  `authz_requests_total`, `authz_denials_total`. [AUTH > Observability]
- Telemetry knobs default loopback to `127.0.0.1`. [TEL > Application-Level Instrumentation]
- No explicit event-naming scheme beyond the above; nothing about product analytics or user tracking (mobile declares
  no tracking: [INS > What review needs from every app]).

## 8. Docs, Postman, CHANGELOG, README, and writing rules for the plan

### Repository docs that must stay in sync
- `REST_API.md`: every endpoint with method, path, path/query params, request and response bodies, status codes, auth
  requirements, examples. Keep in sync. [RR #13]
- Postman collection under `assets/postman/` (MuxCloud: `assets/postman/MuxCloud.postman_collection.json`): extensively
  documented at collection, folder, and request level; variables for base URL, ports, credentials/tokens; folders by
  resource or function; in sync with the API. No em-dashes in descriptions. [RR #13], [CS] em-dash rule, [WD > Never Use
  Em-Dashes]
- WebSocket protocol doc: MuxCloud keeps `WEBSOCKETS_API.md` (project CLAUDE.md). Any new tunnel message types for sync
  are documented there. (RR names only REST_API.md and MCP_API.md; MCP_API.md applies only if an MCP surface is added.)
- Any diagnostic or measurement hook is public API: documented in `REST_API.md`, tested, secured. [BEN > Product Hooks
  for Measurement]
- `README.md` present and accurate; analyze and correct it when touching code. [RR #3], [CS] "If a README exists,
  analyze it and ensure it is accurate"
- `DOCKERHUB_README.md` mirrors README key points with explicit image URLs. [RR #4]
- `CHANGELOG.md` present. [RR #5]. Release steps expect `## [Unreleased]` moved to `## [x.y.z] - <date>` with an exact
  `## [x.y.z]` heading prefix. [INS > Releasing a version #2]. (MuxCloud's CHANGELOG uses `## 2.0.0` with no brackets
  and no Unreleased section; follow the repo's existing style or raise the conflict.) Each user-visible fix from user
  testing gets a changelog entry. [SUT > Fixing and Verifying]
- README `AOT support` heading. [RR #15], [BTA > When a Project Is AOT Capable]
- Source code only under `src/`, `test/`, `dashboard/`, or `sdk/`. [RR #6]
- SDK changes: `sdk/{language}` with a test harness and README, using `127.0.0.1`. [RR #7]
- Docker: `.yaml` not `.yml`; healthchecks `interval: 5s`, `retries: 2`, cURL to `127.0.0.1`; `depends_on` with
  `service_healthy`; `restart: unless-stopped`. [RR #9-12], [BA > Docker and Operations]
- Dashboard handoff must include route inventory, references used and why, missing backend capabilities, visual QA
  summary, tests run. [DSU > Handoff Requirements]. A route inventory row for any new sync page is required before
  coding. [DSU > Route Inventory]

### Writing rules that apply to ENDPOINT_SYNC_PLAN.md
- **Em-dash ban, absolute, everywhere**: docs, README, Postman, code comments, XML docs, commit messages, API
  references. Rewrite with a period, comma, colon, parentheses, or two sentences. [WD > Never Use Em-Dashes], [CS] last
  bullet, MuxCloud CLAUDE.md
- Scope note: WD's voice/humanizer rules target "publication, distribution, or human readership" prose and say they do
  not replace rules for "API references, inline code documentation, generated schemas, or repository maintenance
  files". A plan read by the owner sits between the two; the em-dash ban applies regardless. The rules below are the
  ones most worth applying to a plan. [WD intro]
- No section made of only one intro sentence plus a list; each substantive section needs real prose; when a list is
  present, a paragraph before or after interprets it. [WD > Structure and Paragraph Depth]
- Vary section shapes; do not template every section identically. [WD > Structure and Paragraph Depth]
- Avoid paragraph openings like "This is important because", "This ensures", "This allows", "This approach", "This
  section", "These requirements", "It is important to note", "When it comes to", "Ultimately,", "Overall,",
  "Additionally,", "Furthermore,", "Moreover,", "In conclusion,". Start with the real subject. [WD > Avoid AI-Sounding
  Paragraph Openings]
- Avoid stock phrases: robust framework, comprehensive approach, seamless experience, powerful tool, critical
  component, meaningful impact, wide range of, various stakeholders, key considerations, best practices, leverage,
  utilize, drive value, unlock potential, foster innovation, navigate complexity. [WD > Use Specific, Owned Language]
- Make choices; preserve a point of view rather than balancing every option. [WD > Preserve Point of View]
- Vary sentence and paragraph length. [WD > Vary Sentence Rhythm]
- No mechanical transitions; delete any that can go without changing meaning. [WD > Make Transitions Earn Their Place]
- Do not over-explain or restate headings. [WD > Avoid Over-Explaining]
- Concrete examples (time, constraint, tradeoff, consequence). [WD > Use Examples That Feel Real]
- Lists only when items are genuinely parallel; no filler items. [WD > Control Lists]
- No generic closing recap ("In conclusion"). End on the strongest useful thought or next step. [WD > Remove Formulaic
  Conclusions]
- Required review: run through the `humanizer` skill without adding or dropping facts, then manually check against
  Wikipedia "Signs of AI writing" (reread the live page each project). [WD > Review for Human Voice], [WD > Final
  Revision Checklist]
- BEN suggests a useful plan pattern: a section "Where the implementation departs from this plan", kept current, plus
  written hypotheses and a status checklist. [BEN > Documentation]

## 9. Versioning and git

- SemVer 2.0.0; 0.x releases may break; label 0.x as alpha unless told otherwise. [VER sections 1-3]
- **Agents never change a version number** (project files, manifests, tags, changelogs, anywhere) unless the user
  explicitly asked for that specific change; may propose and wait; silence is not approval. [VER section 4]
- Test sessions, benchmark work, and fixes never move versions. [SUT > Hygiene and Safety], [BEN > Hygiene and Security]
- Mobile marketing version and `extra.releaseVersion` follow the product release and never change without owner
  approval; build numbers must increase per upload. [INS > Versions and build numbers]
- A version is released once; never reuse a number; tag is `v` + exact version. [INS > Releasing a version #1, #7]
- Choosing a version is a [HUMAN] step. [INS > Releasing a version #1]
- Commit messages: no em-dashes. [WD], [CS]
- CI required checks on `main`; renaming jobs requires updating branch protection in the same change. [BTA > What a
  Passing Commit Shows]
- Benchmark baseline updates are reviewed commits with a stated reason. [BEN > Scripts and Continuous Integration]
- Project-level (MuxCloud CLAUDE.md, not the requirements folder): commit and push at each green milestone on MuxCloud
  `main`; Mux changes only on Mux branch `feature/v2.0.0` until validated end to end.

---

## Conflicts and gaps worth calling out in the plan

1. No numeric size limits exist. Any file, class, or method budget is the plan's own decision.
2. No E2E, KDF, key-wrapping, or device-key guidance exists. AUTH only fixes AES-256 with random IV per token,
   constant-time compares, never logging secrets, show-once secrets. The plan must specify primitives (MuxCloud already
   uses AES-256-GCM and PBKDF2-SHA256).
3. BA forbids JSON blob columns and lists "model configurations" as entities needing real tables. An opaque E2E
   ciphertext column is allowed only as a named, documented unmanaged-property exception; ownership, revision, device,
   timestamps stay in typed columns.
4. BA says `/api/v1/...` but its examples and MuxCloud use `/v1.0/api/...`.
5. AUTH uses GUIDs; BA and MuxCloud use PrettyId. PrettyId wins.
6. AUTH says SHA-256 password hashes; MuxCloud uses PBKDF2. Stronger wins.
7. FA examples use `localhost`; RR, BA, BTA, and MuxCloud require `127.0.0.1`.
8. EX cites a partial-class-style filename (Pneuma); BA bans partial classes and EX defers to requirements.
9. BTA allows `.` in case IDs; MuxCloud CLAUDE.md does not.
10. INS release steps expect `## [x.y.z]` changelog headings and `## [Unreleased]`; MuxCloud's CHANGELOG does not use
    them.
11. iOS `usesNonExemptEncryption: false` assumes HTTPS-only crypto; client-side E2E on mobile changes that answer.
12. Request history captures bodies by default; MuxCloud excludes relay routes. The plan should state whether sync
    routes are excluded too, since they carry ciphertext and wrapped keys.
