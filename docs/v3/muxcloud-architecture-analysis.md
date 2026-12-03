# MuxCloud analysis for end-to-end-encrypted endpoint sync

Scope: the MuxCloud repository (`~/Code/MuxCloud`, branch `main`, clean at 5cea03f). Read-only survey. All paths are
relative to the repo root unless they start with `~`. Line numbers are from the tree as of 2026-12-03.

Inputs read: `CLAUDE.md`, `PLAN.md`, `REST_API.md`, `WEBSOCKETS_API.md`, `CHANGELOG.md`,
`~/Code/Agents/requirements/CODE_STYLE.md` (whole), `~/Code/Agents/requirements/BACKEND_ARCHITECTURE.md` (database,
service, API, persistence sections), plus the Mux tunnel client on `~/Code/Mux` (`main` is at "Merge
feature/tuikit-update: Mux 2.1.0") to check how deployed machines treat new tunnel traffic.

---

## 0. Executive summary

- The database layer is **one shared portable-SQL implementation per entity plus a per-provider dialect and schema
  file**, not four copies of every repository. Adding a table set means: models, a `*Row` mapper, an `I*Methods`
  interface, one `*Methods` implementation, four `SchemaMigration(3, ...)` entries (one per provider schema file),
  and two lines in `DatabaseDriverBase`. The executor has no read-inside-transaction and no per-statement row checks,
  so a per-account monotonic sequence needs a small executor addition (guarded statements) or a careful CAS design.
- The tunnel is already forward compatible: unknown `type` values and unknown JSON properties are ignored on both
  sides (`TunnelEndpoint.cs:289`, Mux `CloudTunnelClient.cs:477-479`, test `ProtocolSuites` `UnknownFieldsIgnored`),
  and capabilities are the intersection computed by the server (`TunnelEndpoint.cs:112`). New `sync.*` messages behind
  a new `endpoints.sync` capability need **no protocol version change** (`TunnelProtocol.CurrentVersion = 1` stays).
  One trap: Mux advertises `TunnelCapabilities.All` wholesale (`~/Code/Mux/src/Mux.Core/Cloud/CloudTunnelClient.cs:262`),
  so any Mux rebuilt against a newer `MuxCloud.Protocol` would claim `endpoints.sync` whether or not it implements it.
- Dashboard and mobile share `src/api`, `src/types`, `src/lib`, `src/i18n/catalog` from the dashboard (sharing configs).
  Crypto must be split: shared, host-agnostic envelope and format code in `src/lib`, with WebCrypto (dashboard) and a
  native or pure-JS provider (mobile) injected. Neither app has any crypto dependency today.
- God files: only two code files exceed 600 lines: `src/MuxCloud.Mobile/src/components/ConversationView.tsx` (1343)
  and `src/MuxCloud.Core/Services/AccountService.cs` (724). The 12 i18n catalogs (627 to 651) are data. Split plans
  are in section 7.
- Style compliance is very good: zero `var`, zero tuples, zero multi-public-type files, one (required) partial class,
  one `Console` call in library-ish code, a handful of async methods without tokens, no `localhost`, two em-dashes
  (both inside test strings that test em-dash handling).

---

## 1. Server architecture

### 1.1 Projects

| Project | Role |
| --- | --- |
| `src/MuxCloud.Protocol` | Tunnel wire contract, NuGet package `MuxCloud.Protocol` 2.0.0, `net8.0;net10.0`, `IsAotCompatible` (`MuxCloud.Protocol.csproj`). Consumed by Mux (`~/Code/Mux/src/Mux.Core/Mux.Core.csproj:62`, `Version="2.0.0"`). |
| `src/MuxCloud.Core` | Models, enums, requests/responses (DTOs live here, not in Server), settings, database, services, security. |
| `src/MuxCloud.Email` | Email providers and templates. |
| `src/MuxCloud.Server` | Watson 7 host: `MuxCloudServer`, route registrars, handlers, relay, tunnel, events. |
| `src/Test.Shared` + 3 runners | Touchstone suites. |

### 1.2 MuxCloud.Core layout

- `Constants.cs` (175 lines): `ProductName`, `Version = "2.0.0"` (line 21), ID prefixes lines 26-126: `acct_`, `ten_`,
  `usr_`, `dev_`, `ses_`, `ott_`, `evf_`, `pwr_`, `mch_`, `mcn_`, `pln_`, `pfe_`, `sub_`, `eno_`, `aud_`, `req_`,
  `str_`, `chn_`, `wst_`, `mca_` (access token), `mcr_` (refresh token). Machine secrets use `mcs_` (Protocol side).
  Feature keys lines 131-146 and `FeatureKeys` list at line 151; `FreePlanCode` 156; cookie names 161-166.
- `Helpers/IdGenerator.cs`: `IdGenerator.NewId(prefix)` (PrettyId). Models assign `Id` in their initializer (see
  `RequestContext.cs:18` for the pattern).
- `Models/` one class per file; plain POCOs with `CreatedUtc` / `LastUpdateUtc` (`Device.cs`, `Machine.cs`).
- `Requests/` and `Responses/` DTOs; `Responses/DtoMapper.cs` (202 lines) maps models to DTOs.
- `Exceptions/ApiException.cs`: factory methods `BadRequest` (48), `Unauthorized` (58), `InvalidCredentials` (67),
  `InvalidToken` (78), `Forbidden` (88), `NotFound` (98), `Conflict(code, message)` (109), `TooManyAttempts` (119).
  `Api.RunAsync` maps them to `{ error, message }`.
- `Services/` are concrete classes, no interfaces except true seams (`Interfaces/IAccountNotifier`, `IBillingProvider`,
  `IPushSender`), matching BACKEND_ARCHITECTURE "Use service interfaces only where they provide a real seam".
  - `AccountService` (724), `MachineService` (314), `DeviceService` (226), `EntitlementService` (191),
    `AuditService` (95), `AttemptLimiter` (140), `DatabaseSeeder` (87).
  - Cross-service signalling is by .NET events: `MachineService.MachineRevoked` (28), `AccountService.UserDisconnected`
    (29), `EntitlementService.Changed` (32). `MuxCloudServer` subscribes (`MuxCloudServer.cs:215-217`) and fans out to
    the EventHub. A `SyncService.Changed` event should follow the same pattern.
- `Settings/`: one class per block (`PushSettings`, `TunnelSettings`, ...), aggregated by `MuxCloudSettings.cs`
  (properties 22-112) and loaded by `SettingsLoader.cs` with `MUXCLOUD_*` overrides (lines 108-166; each override is
  also recorded in `EnvironmentOverrides`).
- `Security/`: `PasswordHasher` (PBKDF2-SHA256, 600k default), `TokenProtector` (AES-256-GCM for access tokens and
  machine secrets), `SecretHash`.

### 1.3 Database layer (exact pattern)

Files:

| File | Role |
| --- | --- |
| `Database/DatabaseDriverBase.cs` | Holds one `I*Methods` property per entity (lines 32-95), constructs every shared implementation in the constructor (117-134), applies migrations (`ApplyMigrationsAsync`, 236-262). |
| `Database/DatabaseDriverFactory.cs` | `Create` switch on `DatabaseTypeEnum` (26-42), `CreateAndInitializeAsync` (51-64). |
| `Database/SqlDialect.cs` | Abstract: `Type`, `SerializeWrites`, `TransactionalDdl`, `CreateConnection`, `Page(orderedQuery)`, `CreateMigrationsTable`, `Migrations`, `ConnectionPragmas`. |
| `Database/DatabaseExecutor.cs` | `ExecuteAsync` (56), `ExecuteTransactionAsync(IReadOnlyList<SqlStatement>)` (82-111), `QueryAsync<T>` (123), `QueryFirstAsync<T>` (153), `ScalarAsync` (166), `QueryTableAsync` (186); SQLite writes serialized through `_WriteLock` (27, `EnterWriteAsync` 245-250). |
| `Database/SchemaMigration.cs` | `Version` (>= 1), `Description`, `Statements`. |
| `Database/SqlParameters.cs`, `SqlStatement.cs`, `Converters.cs` | Parameter bag; statement plus parameters; reader converters (`String`, `Bool`, `Int`, `Long`, `NullableLong`, `Utc` 108, `NullableUtc` 120, `ToParameter` 137 normalizes DateTime to UTC and enums to int). No byte[] converter exists. |
| `Database/Interfaces/I*Methods.cs` | One interface per entity (13 today). |
| `Database/Implementations/*Methods.cs` | **One shared portable-SQL implementation per entity** (e.g. `DeviceMethods.cs`, 97 lines). |
| `Database/Implementations/Rows/*Row.cs` | Static mapper per table: `Table`, `Columns`, `Insert`, `Update` constants, `Map(DbDataReader)`, `Parameters(model)` (e.g. `DeviceRow.cs`). |
| `Database/Implementations/Paging.cs`, `WhereBuilder.cs` | Paging helper and dynamic WHERE builder for filtered lists. |
| `Database/{Sqlite,Postgresql,Mysql,SqlServer}/{Provider}DatabaseDriver.cs` | ~36 lines each; `InitializeAsync` runs engine setup and `ApplyMigrationsAsync` (Sqlite also sets WAL: `SqliteDatabaseDriver.cs:31`). |
| `Database/{Provider}/Implementations/{Provider}Dialect.cs` | Connection string, paging clause (`LIMIT @limit OFFSET @offset` for Sqlite/Mysql/Postgresql, `OFFSET @offset ROWS FETCH NEXT @limit ROWS ONLY` for SqlServer), `TransactionalDdl` (true for Sqlite, Postgresql, SqlServer; **false for Mysql**). |
| `Database/{Provider}/Queries/{Provider}SchemaQueries.cs` | `CreateMigrationsTable()` and the full ordered `Migrations()` list for that engine (257 lines each, SqlServer 293). |

So "repositories per provider" in this codebase means **schema per provider, SQL shared**. BACKEND_ARCHITECTURE's
"Provider Folder Rules" (lines 1012-1025) want `Implementations/` and `Queries/` in every provider folder, which is
satisfied by dialect plus schema. Only add a provider-specific query when portable SQL genuinely cannot express it.

Type conventions per engine (from migration 1 and 2):

| Concept | Sqlite | Postgresql | Mysql | SqlServer |
| --- | --- | --- | --- | --- |
| ID / FK | `TEXT` | `VARCHAR(64)` | `VARCHAR(64)` | `NVARCHAR(64)` |
| Short string | `TEXT` | `VARCHAR(n)` | `VARCHAR(n)` | `NVARCHAR(n)` |
| Large text | `TEXT` | `TEXT` | `MEDIUMTEXT` (request bodies) | `NVARCHAR(MAX)` |
| Timestamp | `TEXT` (ISO round trip) | `TIMESTAMPTZ` | `DATETIME(6)` | `DATETIME2` |
| Bool | `INTEGER` | `BOOLEAN` | `TINYINT(1)` | `BIT` |
| Int / long | `INTEGER` | `INTEGER` / `BIGINT` | `INTEGER` / `BIGINT` | `INT` / `BIGINT` |
| Table suffix | none | none | `ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin` | none |
| Idempotent DDL | `CREATE TABLE/INDEX IF NOT EXISTS` | same | `CREATE TABLE IF NOT EXISTS`; `CREATE INDEX` has no guard | `IF OBJECT_ID(N'x', N'U') IS NULL CREATE TABLE ...`; `IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix')` |

Examples: Sqlite devices migration `Sqlite/Queries/SqliteSchemaQueries.cs:236-251`, Postgresql the same table at
`PostgresqlSchemaQueries.cs:236-251`, Mysql `MysqlSchemaQueries.cs:236-251`, SqlServer `SqlServerSchemaQueries.cs:268-288`.

Timestamps: always UTC, `DateTime` on models, `Converters.Utc` on read. Index naming: `ux_<table>_<what>` unique,
`ix_<table>_<what>` non-unique. Tenant scoping: every user-owned table has `tenant_id` and `user_id`, every query
filters on `tenant_id` (BACKEND_ARCHITECTURE "Multi-Tenancy in the Database", lines 1027-1038). Foreign keys are not
declared (Sqlite runs with `PRAGMA foreign_keys = OFF`, `SqliteDialect.cs:45`); cascades are done in services
(`AccountService.DeleteUserAsync`, 483-506).

Migrations: `schema_migrations(version, description, applied_utc)`; `ApplyMigrationsAsync` inserts the record in the
same transaction as the DDL where `TransactionalDdl` is true (`DatabaseDriverBase.cs:247-253`), otherwise statement by
statement (Mysql). Hazard on Mysql: a failure after `CREATE TABLE` but before the last `CREATE INDEX` leaves the
migration unrecorded and the rerun fails on "Duplicate key name". Keep each Mysql migration's index statements few,
or guard them with an `information_schema.statistics` check.

**Exact recipe to add a table set (migration 3) across all four providers:**

1. `Constants.cs`: new prefixes (proposal: `sop_` sync operation, `sep_` synced endpoint record, `skv_` sync key
   envelope, `sst_` sync state). None collide with the existing list.
2. `Models/`: `SyncState.cs`, `SyncedEndpoint.cs`, `SyncOperation.cs`, `SyncKeyEnvelope.cs`, `SyncOperationFilter.cs`.
   `Enums/`: `SyncOperationTypeEnum.cs` (Upsert = 1, Delete = 2), `SyncOriginKindEnum.cs` (Machine = 1, Web = 2,
   Mobile = 3). Enums persist as int via `Converters.ToParameter`.
3. `Database/Implementations/Rows/`: `SyncStateRow.cs`, `SyncedEndpointRow.cs`, `SyncOperationRow.cs`,
   `SyncKeyEnvelopeRow.cs` (copy `DeviceRow.cs`).
4. `Database/Interfaces/`: `ISyncStateMethods.cs`, `ISyncedEndpointMethods.cs`, `ISyncOperationMethods.cs`,
   `ISyncKeyMethods.cs` (copy `IDeviceMethods.cs`; include `DeleteForUserAsync`).
5. `Database/Implementations/`: `SyncStateMethods.cs`, `SyncedEndpointMethods.cs`, `SyncOperationMethods.cs`,
   `SyncKeyMethods.cs` (copy `DeviceMethods.cs`; list-after-seq uses `_Db.Dialect.Page(...)` or a `seq > @after ORDER
   BY seq` plus the dialect paging clause with offset 0).
6. `DatabaseDriverBase.cs`: four properties (after `Devices`, line 95) and four constructor lines (after line 133).
7. `Sqlite/Queries/SqliteSchemaQueries.cs`, `Postgresql/Queries/PostgresqlSchemaQueries.cs`,
   `Mysql/Queries/MysqlSchemaQueries.cs`, `SqlServer/Queries/SqlServerSchemaQueries.cs`: append
   `new SchemaMigration(3, "Endpoint sync", new List<string> { ... })` after migration 2, with the engine's types and
   guards from the table above.
8. `Test.Shared/Suites/DatabaseSuites.cs`: the `MigrationsIdempotent` case hard-codes `"1,2"` (line 35) and `2L`
   (line 42). Both must become `"1,2,3"` and `3L`. Add a `SyncCrud` case next to `DeviceCrud` (line 151) and run the
   provider matrix (`.github/workflows/tests.yml` job "Provider matrix", line 73).
9. `AccountService.DeleteUserAsync` (`AccountService.cs:483-506`): add `DeleteForUserAsync` calls for the four tables
   (the cloud must not keep ciphertext after account deletion; `/legal/account-deletion` should mention it).

Proposed schema (Postgresql spelling; translate per the table above):

```
sync_states      (id, tenant_id, user_id, enabled BOOLEAN, last_seq BIGINT, key_version INTEGER,
                  record_count INTEGER, created_utc, last_update_utc)
                 ux_sync_states_user (tenant_id, user_id)
sync_keys        (id, tenant_id, user_id, key_version INTEGER, kdf VARCHAR(32), kdf_iterations INTEGER,
                  kdf_salt VARCHAR(64), wrap_nonce VARCHAR(32), wrapped_key VARCHAR(256), key_check VARCHAR(128),
                  created_utc, last_update_utc)
                 ux_sync_keys_version (tenant_id, user_id, key_version)
synced_endpoints (id, tenant_id, user_id, record_key VARCHAR(64), version BIGINT, last_seq BIGINT,
                  key_version INTEGER, nonce VARCHAR(32), payload_ciphertext TEXT, deleted BOOLEAN,
                  origin_kind INTEGER, origin_machine_id VARCHAR(64) NULL, created_utc, last_update_utc)
                 ux_synced_endpoints_key (tenant_id, user_id, record_key)
sync_operations  (id, tenant_id, user_id, seq BIGINT, client_op_id VARCHAR(64), record_key VARCHAR(64),
                  op_type INTEGER, record_version BIGINT, key_version INTEGER, nonce VARCHAR(32) NULL,
                  payload_ciphertext TEXT NULL, origin_kind INTEGER, origin_machine_id VARCHAR(64) NULL, created_utc)
                 ux_sync_operations_seq (tenant_id, user_id, seq)
                 ux_sync_operations_client (tenant_id, user_id, client_op_id)
                 ix_sync_operations_record (tenant_id, user_id, record_key)
```

Structured-persistence note (BACKEND_ARCHITECTURE lines 761-779): the rule forbids opaque JSON blobs for managed
objects. Here the payload is ciphertext the server must not and cannot interpret, which is the documented exception
("genuinely schemaless and should not be interpreted by the application"). Name the column `payload_ciphertext`,
keep every field the server reasons about (owner, record key, version, sequence, op type, key version, origin,
tombstone, timestamps) as typed columns, and record the justification in REST_API.md and PLAN.md. Store base64 text,
not binary, because `Converters` has no byte-array reader and base64 behaves the same on all four engines. Cap the
size in settings (for example 64 KiB per record).

`record_key` proposal: a blind index computed by clients as `base64url(HMAC-SHA256(K_index, normalize(endpointName)))`
where `K_index` is derived from the account data key. Two machines that both have an endpoint called "ollama-local"
then converge on the same record without the cloud learning the name.

**Sequence allocation without upserts or in-transaction reads.** Nothing in the codebase uses `ON CONFLICT`, `MERGE`,
or `ON DUPLICATE KEY` (grep is empty), and `ExecuteTransactionAsync` returns one total row count and always commits.
Two workable options:

- Preferred: add an optional guard to `SqlStatement` (for example `int? RequireRows`), checked inside
  `ExecuteTransactionAsync` (`DatabaseExecutor.cs:91-99`): when a guarded statement affects fewer rows, roll back and
  throw a specific `ConcurrencyConflictException` (new file under `Exceptions/`). A push then is one transaction:
  `UPDATE sync_states SET last_seq = @next WHERE ... AND last_seq = @prev` (guard 1), `INSERT INTO sync_operations`
  (unique `(tenant_id, user_id, seq)` and `(tenant_id, user_id, client_op_id)` are the second line of defense),
  `UPDATE synced_endpoints SET ... WHERE ... AND version = @baseVersion` (guard 1) or `INSERT` for a new record. The
  service retries a seq race a few times and reports a version mismatch as a per-op `stale_version` result.
- Alternative: rely only on the unique indexes (insert op with `seq = max + 1`, catch the provider-specific duplicate
  key exception with exception filters as CODE_STYLE suggests). This needs four provider error-code filters and still
  cannot express the record version check, so it is weaker.

SQLite is already race-free because writes are serialized in process (`SqliteDialect.SerializeWrites = true`).

### 1.4 Server host and routing

- `MuxCloudServer.cs` (556 lines). Services are created in `StartAsync` (199-224; `_Devices` at 214 is the latest
  example, events wired at 215-217). Routes are registered in `BuildWebserver` (369-399): registrars 385-393,
  WebSockets 395-397 (`/v1.0/tunnel`, `/v1.0/events`, relay WS). OpenAPI in `ConfigureOpenApi` (401-421):
  `/openapi.json`, `/swagger`, security schemes `bearerAuth` and `cookieAuth`. Relay dispatch happens in
  `DefaultRouteAsync` (423-448) because `/m/{machineId}/...` is a catch-all. `PostRoutingAsync` (460-477) logs and
  calls `_RequestHistory.Capture`. `MaintenanceAsync` (488+) is the periodic loop where sync log pruning would go.
  Event fan-out helpers: `PublishMachineAsync` (259), `HandleMachineStatusAsync` (279), `OnMachineRevoked` (515),
  `OnUserDisconnected` (526), `OnEntitlementsChanged` (536).
- `Routes/RouteRegistrar.cs`: `Add(app, method, path, authenticated, tag, summary, handler, skipBodyCapture = false)`
  (line 66). It wraps the handler in `Api.RunAsync`, sets `rc.PathTemplate`, sets `rc.SkipBodyCapture` when asked,
  attaches `OpenApiRouteMetadata` with `bearerAuth`/`cookieAuth` security for authenticated routes, and picks the
  pre- or post-authentication routing group. Registrar example: `Routes/DeviceRoutes.cs` (37 lines).
- `Handlers/*Handler.cs`: one per feature, constructed with the server, methods `(HttpContextBase ctx, RequestContext
  rc)`. Pattern (`Handlers/DeviceHandler.cs:46-52`): `Api.RequireUser(rc)`, `Api.ReadJson<T>(ctx, rc)`, call the
  service with `ctx.Token`, `Api.SendJsonAsync(ctx, rc, status, dto)`. Helpers in `Http/Api.cs`: `RequireUser` (141),
  `RequireAdmin` (153), `Page` (165), `Query` (179), `QueryBool` (191), `QueryUtc` (203), `PathValue` (219).
- `Http/RequestContext.cs` fields: `RequestId`, `SourceIp`, `UserAgent`, `Origin`, `Principal`, `AuthScheme`,
  `IsRelay`, `PathTemplate`, `SkipBodyCapture`, `CapturedRequestBody`, `CapturedResponseBody`, `ResponseBytes`, `User`.
- Auth schemes (`Http/AuthSchemeEnum.cs`): `None`, `Cookie`, `Bearer`, `Ticket` (WS only).
  `Http/RequestContextFactory.cs:25-62` resolves Bearer first, then the session cookie. Origin enforcement for cookie
  writes is in `Http/OriginPolicy.cs`. **Machines have no REST auth scheme**: they authenticate only by the tunnel
  HMAC handshake (`TunnelEndpoint.ValidateAsync`) and the one-off sign-out proof route. So machine sync traffic belongs
  on the tunnel; dashboard and mobile use REST with cookie or bearer.
- Request history (`Services/RequestHistoryService.cs`): `Capture` (63+) records relay traffic with the template path
  and no headers or bodies (69-82); `ShouldCapture` (157-164) records every `/v1.0/api/*` route except health.
  Relay routes set `IsRelay`, `SkipBodyCapture`, and the template at `Relay/RelayHandler.cs:80-82`. **Every sync REST
  route must pass `skipBodyCapture: true`** so ciphertext and wrapped keys never land in `request_history`
  (metadata is still recorded, which is fine).
- Entitlements: `EntitlementService.RequireAsync(accountId, featureKey)` (102). Free plan seeding
  (`Services/DatabaseSeeder.cs:24-31`) only creates the plan when missing. **A new feature key added to
  `Constants.FeatureKeys` will not reach the existing production free plan.** Either gate sync on existing keys
  (`web.access` / `mobile.access`, or no gate in alpha) or add a seeding step that inserts missing feature rows into
  the free plan.

### 1.5 Events, push, audit

- `Events/EventHub.cs`: `Publish(userId, EventMessage)` (64) serializes once with `ServerJson` and enqueues to every
  subscriber of that user (67-68). `DisconnectUserAsync` (76).
- `Events/EventMessage.cs`: `Type`, `TimestampUtc`, `UserId`, `HeartbeatSeconds`, `Machine`, `MachineId`,
  `Entitlements`. Nulls are omitted, so adding `SyncSeq` (long?) and `OriginMachineId` is additive.
- `Events/EventsEndpoint.cs`: cookie plus Origin, or `?ticket=` from `POST /v1.0/api/ws-tickets`; `4401` on failure.
- Current event types (WEBSOCKETS_API.md 2.2): `server.connected`, `machine.online`, `machine.offline`,
  `machine.updated`, `machine.removed`, `subscription.updated`, `ping`. Add `sync.changed` (`{ seq, originMachineId }`,
  no content). Clients: dashboard `src/types/events.ts` union and `src/context/EventsContext.tsx`
  (`useAccountEvents`); mobile `src/state/AccountContext.tsx:55-56` and `src/state/accountEvents.ts`.
- Push: `DeviceService.NotifyAsync` (161) is driven by `machine.status` kinds filtered by `IsNotifiable` (149). Sync
  needs no push notification; if one is wanted later (for example "a machine could not decrypt"), keep it content free.
- Audit: `AuditService.WriteAsync(eventType, result, tenantId, userId, resourceType, resourceId, sourceIp, message)`
  (60). Proposed event types: `sync.enable`, `sync.disable`, `sync.key.rotate`, `sync.key.rewrap`, `sync.reset`.
  Do not audit each operation; the op log already is the history and audit `message` must never contain names.

### 1.6 Concrete file list for the server side of "endpoint sync"

New (Core):

```
src/MuxCloud.Core/Enums/SyncOperationTypeEnum.cs
src/MuxCloud.Core/Enums/SyncOriginKindEnum.cs
src/MuxCloud.Core/Models/SyncState.cs
src/MuxCloud.Core/Models/SyncedEndpoint.cs
src/MuxCloud.Core/Models/SyncOperation.cs
src/MuxCloud.Core/Models/SyncKeyEnvelope.cs
src/MuxCloud.Core/Models/SyncOperationFilter.cs
src/MuxCloud.Core/Models/SyncPushResult.cs
src/MuxCloud.Core/Requests/SyncEnableRequest.cs
src/MuxCloud.Core/Requests/SyncKeyRequest.cs
src/MuxCloud.Core/Requests/SyncPushRequest.cs
src/MuxCloud.Core/Requests/SyncOperationRequest.cs
src/MuxCloud.Core/Responses/SyncStateDto.cs
src/MuxCloud.Core/Responses/SyncedEndpointDto.cs
src/MuxCloud.Core/Responses/SyncOperationDto.cs
src/MuxCloud.Core/Responses/SyncKeyEnvelopeDto.cs
src/MuxCloud.Core/Responses/SyncPushResultDto.cs
src/MuxCloud.Core/Responses/SyncDtoMapper.cs              (keeps DtoMapper.cs from growing)
src/MuxCloud.Core/Exceptions/ConcurrencyConflictException.cs
src/MuxCloud.Core/Settings/SyncSettings.cs                (Enabled, MaxRecordsPerUser, MaxPayloadBytes,
                                                           MaxOpsPerPush, LogRetentionDays, PullPageSize)
src/MuxCloud.Core/Services/SyncService.cs                 (enable/disable/reset, key envelope get/rewrap/rotate,
                                                           push with seq allocation and CAS, pull after seq,
                                                           list records, list ops, prune, DeleteForUserAsync,
                                                           event Changed)
src/MuxCloud.Core/Services/SyncChangedEventArgs.cs
src/MuxCloud.Core/Database/Interfaces/ISyncStateMethods.cs
src/MuxCloud.Core/Database/Interfaces/ISyncedEndpointMethods.cs
src/MuxCloud.Core/Database/Interfaces/ISyncOperationMethods.cs
src/MuxCloud.Core/Database/Interfaces/ISyncKeyMethods.cs
src/MuxCloud.Core/Database/Implementations/SyncStateMethods.cs
src/MuxCloud.Core/Database/Implementations/SyncedEndpointMethods.cs
src/MuxCloud.Core/Database/Implementations/SyncOperationMethods.cs
src/MuxCloud.Core/Database/Implementations/SyncKeyMethods.cs
src/MuxCloud.Core/Database/Implementations/Rows/SyncStateRow.cs
src/MuxCloud.Core/Database/Implementations/Rows/SyncedEndpointRow.cs
src/MuxCloud.Core/Database/Implementations/Rows/SyncOperationRow.cs
src/MuxCloud.Core/Database/Implementations/Rows/SyncKeyEnvelopeRow.cs
```

Changed (Core): `Constants.cs` (prefixes, optional feature key), `Database/DatabaseDriverBase.cs`,
`Database/DatabaseExecutor.cs` and `Database/SqlStatement.cs` (guarded statements), the four
`*/Queries/*SchemaQueries.cs`, `Settings/MuxCloudSettings.cs`, `Settings/SettingsLoader.cs`
(`MUXCLOUD_SYNC_ENABLED`), `Services/AccountService.cs` (delete cascade), possibly `Services/DatabaseSeeder.cs`.

New (Server):

```
src/MuxCloud.Server/Routes/SyncRoutes.cs
src/MuxCloud.Server/Handlers/SyncHandler.cs
src/MuxCloud.Server/Sync/SyncFanout.cs        (subscribes to SyncService.Changed: EventHub sync.changed plus
                                                tunnel sync.changed to capable tunnels from Registry.ForUser)
src/MuxCloud.Server/Tunnel/TunnelSyncHandler.cs (sync.push and sync.pull from machines, per-tunnel ordering)
```

Changed (Server): `MuxCloudServer.cs` (Sync property, construct service and fanout, register `SyncRoutes`; keep the
new logic out of this 556-line file), `Tunnel/TunnelEndpoint.cs` (two `case` lines delegating to
`TunnelSyncHandler`), `Tunnel/MachineTunnel.cs` (`Supports(capability)` helper and a per-tunnel `SemaphoreSlim` or
`Channel` so a machine's pushes apply in order; today `machine.status` uses fire-and-forget `Task.Run` at
`TunnelEndpoint.cs:286-287`, which would reorder pushes), `Events/EventMessage.cs`, `Handlers/AdminSettingsResponse.cs`
(show Sync settings), optionally `Handlers/AdminHandler.cs` (counts only).

Proposed REST surface (all authenticated, all `skipBodyCapture: true`, tag "Sync"):

| Route | Purpose |
| --- | --- |
| `GET /v1.0/api/sync` | State: enabled, lastSeq, keyVersion, recordCount, hasKey |
| `POST /v1.0/api/sync/enable` | Enable with the first wrapped key envelope |
| `DELETE /v1.0/api/sync` | Disable and purge everything (password confirm like `DELETE /account`) |
| `GET /v1.0/api/sync/key` | Current wrapped key envelope (KDF params, salt, wrapped DEK, key check) |
| `PUT /v1.0/api/sync/key` | Re-wrap the same DEK under a new passphrase (no data re-encryption) |
| `GET /v1.0/api/sync/endpoints` | Current records (ciphertext plus metadata, tombstones excluded unless asked) |
| `GET /v1.0/api/sync/endpoints/{id}` | One record |
| `POST /v1.0/api/sync/operations` | Push ops `{ clientOpId, recordKey, opType, baseVersion, keyVersion, nonce, payloadCiphertext }[]`; per-op result |
| `GET /v1.0/api/sync/operations?afterSeq=&limit=` | Changelog, cursor paged by seq (the `pageNumber` convention is a poor fit for an append-only log; document the exception) |

Machine identity in the changelog: `origin_machine_id` joins to `machines.name` for display; a removed machine shows
as "removed machine". Web and mobile edits record `origin_kind` and the session's user agent class, never the IP.

---

## 2. Tunnel

### 2.1 Protocol package

- `TunnelEnvelope.cs` (117): `type`, `id`, `timestampUtc`, then one nullable payload property per message family
  (`hello` 41, `welcome` 47, `ping` 53, `goAway` 59, `httpRequest` 65, `httpResponseStart` 71, `httpChunk` 77,
  `wsOpen` 83, `wsFrame` 89, `wsClose` 95, `error` 101, `machineStatus` 107).
- `TunnelMessageTypes.cs` (127): 16 constants (17-92), `All` (97-103), `IsKnown` (114-125).
- `TunnelCapabilities.cs` (45): `http.relay`, `http.streaming`, `http.cancel`, `ws.relay`, `machine.status`; `All` at 41.
- `TunnelProtocol.cs` (433): `CurrentVersion = 1` (18), `MinimumSupportedVersion = 1` (23), paths, `Serialize` (94),
  `Deserialize` (117-131; throws only for empty, invalid JSON, or missing type), `Create*` factories (202-399),
  `IntersectCapabilities` (409-422; iterates the package's `TunnelCapabilities.All`, so the server only grants what
  its own package knows).
- `TunnelJsonContext.cs`: `[JsonSourceGenerationOptions(CamelCase, WhenWritingNull, PropertyNameCaseInsensitive)]`,
  `[JsonSerializable(typeof(TunnelEnvelope))]`, `[JsonSerializable(typeof(MachineSignOutRequest))]`. No
  `UnmappedMemberHandling.Disallow`, so unknown properties are ignored. New payload classes reachable from
  `TunnelEnvelope` properties are generated automatically; no new attribute is required.
- Versioning fields: `hello.protocolVersion`, `welcome.protocolVersion` (selected as `min(server, machine)`,
  `TunnelEndpoint.cs:113`), `hello.muxVersion`, `welcome.serverVersion`. A version below the minimum closes `4426`
  (`TunnelEndpoint.cs:83-87`).

### 2.2 Server side

- `Tunnel/TunnelEndpoint.cs` (362): handshake (60-150: rate limit, hello, version, clock skew, `ValidateAsync`,
  capability intersection 112, registry replace, bookkeeping, welcome), `ReceiveLoopAsync` (225-250; invalid frames
  are skipped, not fatal), `Dispatch` (252-292; `default: break;` at 289 ignores unknown types).
- `Tunnel/ConnectionRegistry.cs` (124): `Register` (50), `Unregister` (67), `Get(machineId)` (78), `IsOnline` (88),
  `ForUser(userId)` (98, the fan-out primitive sync needs), `DrainAsync` (108).
- `Tunnel/MachineTunnel.cs` (338): `Capabilities` (45) is stored but **never consulted anywhere** today (grep shows only
  the constructor). `SendAsync` (149) is serialized and linked to the tunnel lifetime.

### 2.3 Mux (deployed client) behavior

- Hello advertises `new List<string>(TunnelCapabilities.All)` from whatever package version it was compiled against
  (`~/Code/Mux/src/Mux.Core/Cloud/CloudTunnelClient.cs:262`).
- Dispatch ignores unknown types: `default: // Unknown or machine-to-cloud types: ignore for forward compatibility.`
  (`CloudTunnelClient.cs:477-479`).

### 2.4 Adding sync messages without breaking 2.0 / 2.1 machines

Proposal (all additive):

- `TunnelCapabilities.EndpointSync = "endpoints.sync"`, appended to `All` (the server must know it to grant it).
- New types: `sync.pull` (machine to cloud: `{ afterSeq, includeKey }`), `sync.batch` (cloud to machine, reply with
  the same `id`: `{ ops[], lastSeq, hasMore, enabled, keyVersion, keyEnvelope? }`), `sync.push` (machine to cloud:
  `{ ops[] }`, `id` = machine-generated batch id), `sync.ack` (cloud to machine: `{ results[], lastSeq }`),
  `sync.changed` (cloud to machine: `{ lastSeq, originMachineId }`, hint only, machine then pulls).
- New payload files in `src/MuxCloud.Protocol`: `SyncPullPayload.cs`, `SyncBatchPayload.cs`, `SyncPushPayload.cs`,
  `SyncAckPayload.cs`, `SyncChangedPayload.cs`, `SyncOperationPayload.cs`, `SyncOperationResultPayload.cs`,
  `SyncKeyEnvelopePayload.cs`, `SyncOperationTypes.cs` (string constants), `SyncErrorCodes.cs`
  (`stale_version`, `duplicate`, `too_large`, `quota`, `disabled`, `key_version`). New envelope properties
  `syncPull`, `syncBatch`, `syncPush`, `syncAck`, `syncChanged` on `TunnelEnvelope.cs`. Factories in a new
  `TunnelSyncMessages.cs` static class rather than `TunnelProtocol.cs` (433 lines, would cross 500).
- Server rules: handle `sync.push` / `sync.pull` only when `tunnel.Capabilities` contains `endpoints.sync`; send
  `sync.changed` only to such tunnels (`Registry.ForUser(userId).Where(t => t.Supports(...))`). Process a tunnel's sync
  messages in order (per-tunnel queue), off the receive loop.
- Old machine on new server: never advertises the capability, so it never receives `sync.*`; even if it did, it
  ignores unknown types. New machine on old server: the welcome capabilities lack `endpoints.sync`, so the machine
  must not send `sync.*` (and an old server would ignore them anyway, `TunnelEndpoint.cs:289`).
- **No major version, no `protocolVersion` bump.** Field additions and new types are covered by the forward
  compatibility rules already documented in WEBSOCKETS_API.md 1.1 ("Receivers ignore unknown properties and unknown
  `type` values") and tested (`ProtocolSuites` `UnknownFieldsIgnored`, `Capabilities`). The NuGet package would be a
  minor release (2.1.0 by semver), but CLAUDE.md forbids changing versions without the owner's say: flag it as an
  owner decision, along with `Constants.Version`.
- **Trap to fix on the Mux side:** because Mux advertises `TunnelCapabilities.All`, a Mux that picks up the newer
  package for any reason would claim `endpoints.sync` without implementing it. The server would then send
  `sync.changed` frames that are ignored, and the dashboard could wrongly show the machine as syncing. Fix: Mux builds
  its capability list explicitly (or the package adds a `TunnelCapabilities.Base` list of the five v1 names for
  clients to start from). Mux must only add `endpoints.sync` once the feature is enabled locally.
- Frame size: server `WebSockets.MaxMessageSize = 32 MiB` (`MuxCloudServer.cs:374`); keep batches far below by
  paging (`SyncSettings.PullPageSize`, `MaxOpsPerPush`).
- Tests to extend: `ProtocolSuites` (round-trip of each new payload, `IsKnown`, intersection keeps
  `endpoints.sync` only when both sides list it, an old-client hello without it). `FakeMachine` already accepts a
  `mutate` hook on the hello (`FakeMachine.cs:122`, capabilities set at line 134 from `All`), so "old machine" tests
  just remove the capability. `FakeMachine.Handle` (around line 260) needs cases for `sync.batch`, `sync.ack`,
  `sync.changed` and queues to assert on.

---

## 3. Dashboard (`src/MuxCloud.Dashboard`)

Stack: React 19.3, React Router 7.18, i18next 27, Vite 8, Vitest 5, Playwright 1.65, TypeScript 5.9 (`package.json`).
No crypto dependency.

- Routing: `src/App.tsx` lazy pages (21-41) and the route tree (84-142): public auth routes, legal routes, then
  `<AppLayout>` with `/machines`, `/machines/:id`, `/conversations`, `/account` (124), `/account/billing` (125), and
  `<AdminOnly>` children.
- Navigation: `src/components/Shell.tsx` group `nav.groupAccount` (39-43) with `/account` and `/account/billing`.
- API modules: `src/api/*.ts` objects of functions taking an `ApiClient` (`src/api/account.ts`), exported from
  `src/api/index.ts`. Types in `src/types/models.ts`, `events.ts`, `mux.ts`, re-exported by `src/types/index.ts`.
- Context: `AuthContext`, `EventsContext` (`useAccountEvents`, line 56+), `ThemeContext`, `ToastContext`,
  `PageTitleContext`, `TopbarSlotContext`.
- Components: `DataTable`, `Pager`, `Modal`, `ConfirmModal`, `JsonViewerModal`, `ActionMenu`, `PageHeader`, `Badges`,
  `PasswordInput`, `CopyButton`, `ErrorBanner`, `Collapsible`, etc.
- Account pages: `src/pages/account/AccountPage.tsx` (375), `BillingPage.tsx` (205).
- i18n: `src/i18n/catalog/en.ts` (646) plus 11 locales (`ar de es fr hi it ja ms pt ru zh`) and `pseudo.ts`;
  `src/i18n/runtime.ts` (dashboard only). `scripts/check-i18n.mjs` enforces identical keys, placeholders, no empty
  values, no unused English keys, and no hard-coded JSX text; it runs inside `npm test`.
- Sharing: `sharing.config.cjs` shares `api`, `types`, `lib`, `i18n/catalog` with mobile. `eslint.shared.cjs` bans
  browser globals in shared dirs (`window`, `document`, `localStorage`, `sessionStorage`, `navigator`, `location`,
  `history`, ...; lines 2-14) plus `import.meta`, react, react-dom, react-router, i18next imports. `crypto` is not on the
  list; add it so a shared module cannot reach for WebCrypto directly.
- Tests: Vitest `src/**/*.test.ts(x)` (`vite.config.ts:25-27`), currently `api/client.test.ts`,
  `i18n/catalog/catalog.test.ts`, `lib/*.test.ts`. Playwright (`playwright.config.ts`, chromium project) with
  `tests/functional.spec.ts` (316), `tests/visual.spec.ts` (119), `tests/live.spec.ts`, `tests/shots-extra.spec.ts`,
  `tests/mockServer.ts` (404; REST via `pw.route(/\/(v1\.0|m)\//...)` at 115 and the events socket via
  `routeWebSocket` at 110), and `tests/e2e-real/real.spec.ts` driven by `scripts/e2e-real.sh`.
- `ROUTES.md`: one row per route with job, role, backend resources, table needs, actions, empty/error states. New
  rows are required before building (DASHBOARD_STYLE_AND_USABILITY "route inventory first").
- CSP for dashboard HTML: `default-src 'self'; script-src 'self'; ... connect-src 'self'`
  (`src/MuxCloud.Server/Services/DashboardFiles.cs:36`). WebCrypto is unaffected. A WASM KDF (Argon2) would need
  `'wasm-unsafe-eval'`; avoid it.

Where the feature goes:

```
src/pages/account/SyncedEndpointsPage.tsx       /account/sync            list (decrypted in memory), add/edit/delete
src/pages/account/SyncChangelogPage.tsx          /account/sync/changes    op log: seq, time, origin machine, op, name
src/pages/account/SyncedEndpointModal.tsx        editor (reuse the mux endpoint field set)
src/pages/account/SyncUnlockModal.tsx            passphrase entry, enable flow, rewrap
src/context/SyncKeyContext.tsx                   unlocked key held in memory only (dashboard-only)
src/crypto/webCryptoProvider.ts                  WebCrypto implementation of the shared interface (dashboard-only dir)
src/api/sync.ts                                  shared
src/types/sync.ts                                shared, exported from types/index.ts; AccountEvent gains sync.changed
src/lib/syncEnvelope.ts                          shared: payload schema, AAD layout, base64, versioned format,
                                                 record-key derivation, all primitives injected
src/lib/syncEnvelope.test.ts                     test vectors shared with Mux (.NET) and mobile
```

Plus `App.tsx` (two routes), `Shell.tsx` (nav item), `ROUTES.md`, `en.ts` and all 11 locales, `tests/mockServer.ts`
(sync routes and a `sync.changed` event), new functional and visual specs (1280, 768, 390 px, both themes).

WebCrypto needs: `crypto.getRandomValues` (salts, 96-bit nonces, the 256-bit data key), `subtle.importKey` +
`deriveBits`/`deriveKey` with PBKDF2-SHA256 (passphrase to key-encryption key; 600,000 iterations matches the server's
password policy and .NET `Rfc2898DeriveBytes.Pbkdf2`), `subtle.encrypt`/`decrypt` AES-GCM 256 with AAD, HKDF-SHA256
for subkeys (payload key, index key), HMAC-SHA256 for `record_key`. Use non-extractable `CryptoKey`s. WebCrypto
requires a secure context: fine on `https://app.usemux.ai` and `http://127.0.0.1`, not on a LAN `http://` address.
Argon2 and XChaCha20 are not in WebCrypto or the .NET BCL, so AES-256-GCM plus PBKDF2-SHA256 (or HKDF over a
high-entropy recovery key) is the only primitive set all three of WebCrypto, .NET, and React Native share cleanly.

Security note specific to this app: the relayed machine dashboard is served **same-origin** inside a frame
(`/m/{id}/dashboard`, CSP only `frame-ancestors 'self'`, `RelayHandler.cs:237`). Code on that page can reach the
parent window and same-origin storage. Do not persist the unlocked sync key in `localStorage`, `sessionStorage`, or
IndexedDB on the cloud origin; keep it in memory (and non-extractable), or consider sandboxing the relayed frame.

---

## 4. Mobile (`src/MuxCloud.Mobile`)

Stack: Expo SDK 58 (`expo ~58.0.26`), React Native 0.88.1, expo-router 58, jest 30 with `jest-expo/ios`
(`package.json`). Native dirs `ios/` and `android/` exist (prebuild), EAS config in `eas.json`.

- Screens (`src/app`): `(auth)/` sign-in, sign-up, verify, forgot, server; `(app)/` tabs: `machines/`,
  `conversations/`, `approvals/`, `account/`. Account stack: `account/_layout.tsx` (Stack), `index.tsx` (profile,
  password, sessions, buttons to add-machine, settings, sign out, delete; lines 132-136), `add-machine.tsx`,
  `delete.tsx`, `legal.tsx`, `settings.tsx`.
- Machine Manage: `machines/[machineId]/manage/index.tsx` lists `COLLECTIONS` (line 79) and `SCREENS`;
  `manage/[resource].tsx` (335) is the generic collection editor. Endpoints are the first collection in
  `src/lib/resources.ts:36-80` (path `/v1.0/api/endpoints`, key `Name`, `deleteByName`, template and hints including
  `ApiKey: { secret: true }`, `Headers.Value: { secret: true }`). The endpoint type is `MuxEndpoint`
  (`src/types/mux.ts:157-180`, note `ApiKeySet` and the write-only `ApiKey`: the machine's own API never returns key
  plaintext, so the relay cannot be a source of secrets; sync must originate inside mux on the machine).
- Generic form: `src/components/ObjectForm.tsx` (179) and `CollectionEditor.tsx` (185). The synced-endpoint editor
  should reuse `ObjectForm` with the endpoints template and hints from `resources.ts` so field names match mux.
- Secure storage: `src/storage/secure.ts` (expo-secure-store, `AFTER_FIRST_UNLOCK_THIS_DEVICE_ONLY`, `secureKey`
  helper). `LockGate.tsx` and `expo-local-authentication` give biometric unlock already.
- State: `AuthContext`, `AccountContext` (events), `PrefsContext`, `useMachineApi`, `useAsync`.
- Parity: `parity.json` (views plus feature entries with status, screen, api); `scripts/parity.js` reads
  `~/Code/Mux/src/Mux.Server/DashboardTemplate.cs` (line 10) and `--write` adds planned entries for new views;
  checked by `src/__tests__/parity.test.ts`. Synced endpoints is a cloud feature, not a mux dashboard view, so it is
  outside `parity.json` unless Mux adds sync UI to its local dashboard (then parity will flag it).
- `MUX_API_PHASE2.md`: contract for mux hub routes the app calls through the relay (PascalCase JSON, `{ Items, Count }`
  lists). If Mux exposes a per-endpoint "synced" flag on `/v1.0/api/endpoints`, document it there.
- i18n: `src/i18n/mobile/en.ts` plus 11 locales and `parity/*.ts`, merged with the dashboard catalog
  (`src/i18n/mobile/index.ts`, `merge.ts`); `src/__tests__/i18n.test.ts`.
- Tests: `src/__tests__/*.test.ts` (auth, events, sse, parity, phase2, i18n, ...), `npm run verify` chains typecheck,
  lint (including `lint:shared` over the dashboard shared dirs), i18n, parity, `audit:check` (`scripts/check-audit.js`
  with `audit-allowlist.json`), and jest.

Where the feature goes:

```
src/app/(app)/account/synced-endpoints/index.tsx      list and enable/unlock
src/app/(app)/account/synced-endpoints/[recordId].tsx edit (ObjectForm + endpoints template)
src/app/(app)/account/synced-endpoints/changes.tsx    changelog
src/sync/cryptoProvider.ts                            native/pure-JS implementation of the shared interface
src/sync/keyStore.ts                                  unlocked key in SecureStore (optionally biometric-gated)
src/__tests__/sync.test.ts                            shared vectors
```

plus a button in `account/index.tsx` (near line 132), `mobile.sync.*` keys in `src/i18n/mobile/en.ts` and 11 locales,
and `sync.changed` handling in `AccountContext`.

Crypto in Expo: nothing is installed (`node_modules` has no crypto, noble, sodium, or quick-crypto package; the source
has no `crypto` reference). Hermes provides no `crypto.subtle`. Options:

1. `@noble/ciphers` (AES-256-GCM) plus `@noble/hashes` (PBKDF2, HKDF, HMAC, SHA-256): audited, pure TypeScript, works in
   Hermes and in the browser, needs a `getRandomValues` source (`expo-crypto` or `react-native-get-random-values`).
   Downside: PBKDF2 at 600,000 iterations in pure JS takes seconds on a phone; do it once per unlock and cache the
   derived key in SecureStore. Jest needs `@noble` added to `transformIgnorePatterns` (`jest.config.js`, ESM only).
2. `react-native-quick-crypto`: native, fast PBKDF2 and AES-GCM with a Node-style API; requires native rebuilds (fine,
   the app already ships prebuilt native projects), more surface for `audit:check`.
3. `expo-crypto`: randomness and digests for sure; check the SDK 58 docs for its AES-GCM API before relying on it,
   and it has no PBKDF2.

Recommendation: shared `src/lib/syncEnvelope.ts` defines the format and takes a `SyncCryptoProvider` interface;
dashboard implements it with WebCrypto, mobile with `@noble/*` (plus `expo-crypto` randomness), Mux with .NET
`AesGcm`/`Rfc2898DeriveBytes`/`HKDF`. One JSON file of test vectors is checked by all three test suites.

---

## 5. Tests

- Suites live in `src/Test.Shared/Suites`; `MuxCloudSuites.All` (`MuxCloudSuites.cs`) lists `ProtocolSuites.Envelope`,
  `Proof`, `Policy`, `DatabaseSuites.Database`, `AccountSuites.Accounts`, `EmailSuites.Email`, `ServerSuites.Http`,
  `ServerSuites.Tunnel`, `DeviceSuites.Devices`, `ContractSuites.Dashboard`.
- Case helpers: `Cases.Sync(suite, id, name, Action)` and `Cases.Async(suite, id, name, Func<CancellationToken, Task>)`
  (`Cases.cs`). Suite ids are PascalCase strings such as `"DevicesPush"`, `"TunnelRelay"`; case ids such as
  `"RegisterListDelete"`. CLAUDE.md: letters, digits, `_`, `-` only.
- Runners: `Test.Automated/Program.cs` (`--provider Sqlite|Mysql|Postgresql|SqlServer`, Touchstone `ConsoleRunner`),
  `Test.Xunit3/TouchstoneXunit3Tests.cs` (`TouchstoneXunit3Cases.From<MuxCloudSuiteProvider>()`),
  `Test.Nunit/TouchstoneNunitTests.cs`. All three read `MuxCloudSuites.All`, so registering a suite there is the only
  wiring step.
- Fixtures to reuse:
  - `CoreFixture` (database plus services without HTTP) for `SyncService` unit-level cases.
  - `ServerFixture` (`StartAsync`, `BrowserClient` with Origin and cookies, `BearerClient`, `MobileLoginAsync`,
    `CreateVerifiedUserAsync`, `EnrollAsync`, `Json`, `ReadAsync<T>`).
  - `FakeMachine` (real tunnel client over WebSocket with `mutate` for the hello, queues for requests, cancels,
    frames; extend with sync queues and `PushSyncAsync`/`PullSyncAsync`).
  - `WsClient` for the events socket (`WaitForAsync("sync.changed")`).
  - `TestDatabase` for the provider matrix and cleanup.
- Proposed `SyncSuites.cs` (suite `"EndpointSync"`): `EnableAndKeyEnvelope`, `PushPullRoundTrip`,
  `StaleVersionRejected`, `IdempotentClientOpId`, `SeqMonotonicUnderConcurrency` (50 concurrent pushes, like
  `DatabaseSuites` `ConcurrentWrites`), `TenantIsolation`, `ChangedFanOutToCapableMachinesOnly`,
  `OldMachineGetsNoSyncFrames`, `EventsSocketSyncChanged`, `NoBodiesInRequestHistory` (mirror
  `RelayHistoryHasNoBodies`), `AccountDeletionPurgesSync`, `DisablePurges`, `PayloadSizeLimit`. Plus `DatabaseSuites`
  `SyncCrud` and the migration count change.

---

## 6. Docs and ops

- `REST_API.md` (672 lines): Conventions, Status codes, Authentication, then one `##` per area (Health, Auth, Account,
  Machines, Billing, WebSocket tickets, Relay, Devices with Push notifications, Admin with Request history). Add
  `## Endpoint sync` after Devices; add the new prefixes to the IDs row (line 12) and document the seq-cursor paging
  exception.
- `WEBSOCKETS_API.md` (301): section 1 tunnel (1.2 envelope field list needs the new payload properties; 1.6 messages;
  1.7 capabilities table; 1.12 checklist), section 2 events (2.2 table gains `sync.changed`), section 3 relayed WS.
- `PLAN.md`: add a section with the E2EE design and record decisions in section 9; update 7 (security model: "The cloud
  never stores conversation content" gains "and stores endpoint configuration only as client-side ciphertext").
- Postman: `assets/postman/MuxCloud.postman_collection.json` (v2.1 schema). Folders: Health 1, Auth 10, Account 6,
  Machines 8, Relay 4, Billing 5, Tickets 1, Devices 3, Admin 17, Request history 5. Add an "Endpoint sync" folder and
  variables (`syncRecordId`, `afterSeq`). No em-dashes in descriptions.
- `CHANGELOG.md`: single `## 2.0.0` section today; a new entry needs a version heading the owner chooses.
- `src/MuxCloud.Protocol/PACKAGE.md` and the csproj `PackageReleaseNotes`.
- Docker: `docker/compose.yaml` (postgres 16, mysql 8.4, sqlserver 2022, init, server, dashboard), `docker/server/Dockerfile`,
  `docker/muxcloud.json` (add a `Sync` block if settings are added), `docker/update.sh|bat`, `docker/factory/reset.*`,
  `docker/demo/` (compose plus `mux.Dockerfile`, useful for a two-machine sync demo).
- Scripts: `scripts/e2e-real.sh` (builds dashboard, server, and mux from `../Mux`, two real hubs, Playwright) and
  `docs/LOCAL_TESTING.md` (scenario table). A sync scenario belongs there: edit on hub A, see it on hub B, edit in the
  dashboard, see it on both.
- CI: `.github/workflows/tests.yml` (3 OS x net8/net10 runners, provider matrix, dashboard job with lint, unit,
  build, Playwright).

---

## 7. God files and compliance

### 7.1 Files over 500 lines (C#, TS, TSX; excluding node_modules, bin, obj, ios, android, dist, archive)

| Lines | File |
| --- | --- |
| 1343 | `src/MuxCloud.Mobile/src/components/ConversationView.tsx` |
| 724 | `src/MuxCloud.Core/Services/AccountService.cs` |
| 651 | `src/MuxCloud.Dashboard/src/i18n/catalog/locales/fr.ts` |
| 650 | `src/MuxCloud.Dashboard/src/i18n/catalog/locales/de.ts` |
| 646 | `src/MuxCloud.Dashboard/src/i18n/catalog/en.ts` |
| 645 | `src/MuxCloud.Dashboard/src/i18n/catalog/locales/ms.ts` |
| 643 | `src/MuxCloud.Dashboard/src/i18n/catalog/locales/pt.ts` |
| 643 | `src/MuxCloud.Dashboard/src/i18n/catalog/locales/ja.ts` |
| 642 | `src/MuxCloud.Dashboard/src/i18n/catalog/locales/it.ts` |
| 642 | `src/MuxCloud.Dashboard/src/i18n/catalog/locales/es.ts` |
| 640 | `src/MuxCloud.Dashboard/src/i18n/catalog/locales/ru.ts` |
| 636 | `src/MuxCloud.Dashboard/src/i18n/catalog/locales/hi.ts` |
| 632 | `src/MuxCloud.Dashboard/src/i18n/catalog/locales/ar.ts` |
| 627 | `src/MuxCloud.Dashboard/src/i18n/catalog/locales/zh.ts` |
| 594 | `src/Test.Shared/Suites/ServerSuites.cs` |
| 573 | `src/MuxCloud.Mobile/src/types/mux.ts` |
| 556 | `src/MuxCloud.Server/MuxCloudServer.cs` |
| 543 | `src/MuxCloud.Mobile/src/components/ui.tsx` |
| 527 | `src/MuxCloud.Mobile/src/app/(app)/machines/[machineId]/manage/usage.tsx` |

### 7.2 `ConversationView.tsx` (1343 lines): responsibilities and split

| Lines | Responsibility |
| --- | --- |
| 1-79 | Imports, `ConversationViewProps` (55), turn key helper (73) |
| 80-166 | About 40 `useState`/`useRef` declarations: session, transcript, approvals, questions, endpoint choice, plan mode, auto-approve, model state, context, cwd, checkpoint, tasks, six sheet flags, suggestions, stream refs, keyboard |
| 167-205 | Session detail loading (`loadDetail`), prop-session sync, 404 tolerance for an unsaved first turn |
| 206-306 | Environment loading: endpoints and per-endpoint details, context window, skill names, model readiness (`POST /model/load`), checkpoint status, mark seen, task plan polling, `@path` suggestions, chat capabilities |
| 307-442 | Machine WebSocket subscription: approvals, `ask_user` questions, run started/completed, transcript reload, run id tracking |
| 443-462 | Approval decision and question answer |
| 463-610 | `runTurn`: SSE chat stream lifecycle and event reduction into turns |
| 611-818 | `note`/`answer` helpers and `runCommand`, an 18-case slash command switch |
| 819-907 | `send`, `stop`, `switchEndpoint`, `pickSuggestion` |
| 908-1055 | Render: header, connection banner, transcript, approval cards, plan card |
| 1056-1254 | Composer: input, suggestion strip, toolbar (endpoint, plan mode, attachments) |
| 1255-1313 | Sheets: endpoint picker (inline), TurnInfo, Stats, Effort, History, Instructions, AskUser, Trust |
| 1319-1343 | `HeaderAction` component |

Split (target: no file over 350 lines; `src/state/` already holds hooks such as `useMachineApi`, `useAsync`):

```
src/state/conversation/useConversationDetail.ts   167-205
src/state/conversation/useChatEnvironment.ts       206-306 (endpoints, model readiness, context, skills,
                                                   checkpoint, capabilities, task plan polling, suggestions)
src/state/conversation/useRunSocket.ts             307-442
src/state/conversation/useChatStream.ts            463-610 plus stop (850-855)
src/state/conversation/useChatCommands.ts          611-818 (lib/chatCommands.ts already parses; this executes)
src/components/chat/ChatTranscript.tsx             908-1055
src/components/chat/ChatComposer.tsx               1056-1254
src/components/chat/EndpointPickerSheet.tsx        1255-1281
src/components/chat/HeaderAction.tsx               1319-1343
src/components/ConversationView.tsx                orchestrator: props, composed hooks, layout (about 250 lines)
```

Each hook gets a jest test next to the existing `sse.test.ts` / `chatCommands.test.ts` style.

### 7.3 `AccountService.cs` (724 lines): responsibilities and split

| Lines | Responsibility |
| --- | --- |
| 22-78 | Event `UserDisconnected` (29), dependencies (35-45: db, settings, hasher, protector, notifier, audit, two `AttemptLimiter`s, three lifetimes), constructor (60) |
| 86-97 | `NormalizeEmail` (static, used by `DatabaseSeeder`) |
| 99-216 | Onboarding: `SignupAsync` (99), `VerifyEmailAsync` (175), `ResendVerificationAsync` (199) |
| 218-357 | Authentication and tokens: `AuthenticateCredentialsAsync` (218, also used by enrollment), `LoginAsync` (257), `RefreshAsync` (277, reuse detection), `ValidateAccessTokenAsync` (315), `ValidateSessionAsync` (341) |
| 358-402 | Session management: two `RevokeSessionAsync` overloads (358, 375), `ListSessionsAsync` (390) |
| 404-464 | Passwords: `ForgotPasswordAsync` (404), `ResetPasswordAsync` (422), `ChangePasswordAsync` (448) |
| 466-482 | Profile: `UpdateProfileAsync` |
| 483-533 | Account lifecycle: `DeleteUserAsync` (483, cascade across eight tables), `DeleteOwnAccountAsync` (517) |
| 534-593 | Admin: `AdminSetPasswordAsync` (534), `AdminSendPasswordResetAsync` (549), `AdminUpdateAsync` (569) |
| 594-602 | `ValidatePassword` |
| 605-650 | Private session issuing: `IssueSessionAsync`, `BuildResult` |
| 652-724 | Private helpers: `SetPasswordAsync`, `CreateOneTimeTokenAsync`, `ConsumeOneTimeTokenAsync`, `ConsumeAnonymous`, `ValidateEmail`, `Limit`, `Truncate` |

Split:

```
src/MuxCloud.Core/Services/SignupService.cs          Signup, VerifyEmail, ResendVerification
src/MuxCloud.Core/Services/SessionService.cs         AuthenticateCredentials, Login, Refresh, ValidateAccessToken,
                                                     ValidateSession, RevokeSession x2, ListSessions,
                                                     IssueSession, BuildResult (owns the login limiter)
src/MuxCloud.Core/Services/PasswordService.cs        Forgot, Reset, Change, AdminSetPassword,
                                                     AdminSendPasswordReset, ValidatePassword, SetPassword
src/MuxCloud.Core/Services/OneTimeTokenService.cs    Create and consume verification and reset tokens
src/MuxCloud.Core/Helpers/AccountInput.cs            NormalizeEmail, ValidateEmail, Limit, Truncate (static)
src/MuxCloud.Core/Services/AccountService.cs         UpdateProfile, DeleteUser (cascade, where sync purge is added),
                                                     DeleteOwnAccount, AdminUpdate, UserDisconnected event
```

Callers to update: `MuxCloudServer.cs:210-211` (construction), `RequestContextFactory.cs:40,53`
(`ValidateAccessTokenAsync`), `MachineService` (takes `AccountService` for `AuthenticateCredentialsAsync`),
`DatabaseSeeder.cs` (`NormalizeEmail`), `AuthHandler`, `AccountHandler`, `AdminHandler`, `EventsEndpoint` and
`WebSocketAuth` (session validation), `CoreFixture`, `AccountSuites`. A transitional option is to keep
`AccountService` as a thin facade for one release, but BACKEND_ARCHITECTURE discourages pass-through wrappers, so a
direct rename of call sites is cleaner.

### 7.4 Other files between 500 and 600

- `MuxCloudServer.cs` (556): extract `Events/AccountEventPublisher.cs` (`PublishMachineAsync`, `HandleMachineStatusAsync`,
  `OnMachineRevoked`, `OnUserDisconnected`, `OnEntitlementsChanged`, lines 253-300 and 515-556) and
  `Services/MaintenanceService.cs` (`MaintenanceAsync`, 488-513). Do this before adding sync so sync fan-out lands in
  `Sync/SyncFanout.cs` instead of here.
- `ServerSuites.cs` (594): it already has two descriptors; move `Tunnel()` (190-578) to `Suites/TunnelSuites.cs` and the
  duplicated `WaitUntilAsync` (580; same helper in `DeviceSuites.cs:140`) to `TestWait.cs`.
- `mux.ts` (573): split by domain (`types/mux/sessions.ts`, `endpoints.ts`, `usage.ts`, `skills.ts`, ... with an index).
- `ui.tsx` (543): many small components in one module; split into `components/ui/` (Button, Field, ListRow, Section,
  Badge, Notice, ...) with an index re-export so imports do not change.
- `usage.tsx` (527): chart and table subcomponents into `components/usage/`.
- i18n catalogs (627-651): data files. Optional: split `en.ts` by top-level namespace into `catalog/en/*.ts` merged in
  `en.ts`; only worth it if `check-i18n.mjs` is taught the layout. Sync adds roughly 40 keys per locale.

### 7.5 CODE_STYLE sample check (scripted scan of all C# and TS in the repo, same exclusions)

| Rule | Count | Notes and examples |
| --- | --- | --- |
| `var` | 0 | |
| Tuples | 0 | Multiple `out` parameters are used instead: `RelayHandler.TryParse(..., out string machineId, out string localPath)` (`RelayHandler.cs:55`), `PasswordHasher.Hash(..., out string hash, out string salt)` (`PasswordHasher.cs:44`). Acceptable, but a result class would read better. |
| More than one public type per file | 0 | |
| Partial classes | 1 | `MuxCloud.Protocol/TunnelJsonContext.cs:11`, required by System.Text.Json source generation. Document the exception. |
| `Console.*` in library code | 1 | `MuxCloud.Server/Bootstrapper.cs:38` `Console.Error.WriteLine("Mux Cloud could not load its settings: ...")` before logging exists. Server is an executable, so this is borderline acceptable. `Test.Automated/Program.cs` is a console app. |
| `await` without `ConfigureAwait(false)` | 0 real | One false positive (multi-line expression in `ServerSuites.cs:233`). |
| Async without `CancellationToken` (library) | 5 real | `EventHub.DisconnectUserAsync(string)` (`EventHub.cs:76`), `ConnectionRegistry.DrainAsync(int)` (`ConnectionRegistry.cs:108`), `RelayHandler.CancelAsync` (private static, `RelayHandler.cs:245`), `MuxCloudServer.PublishMachineAsync` (259) and `HandleMachineStatusAsync` (279) (the class owns `_Stopping`, so they are technically allowed but use `CancellationToken.None` instead of `_Stopping.Token`). `MachineTunnel.CloseAsync` (277) and `MuxCloudServer.StopAsync` (230) are covered by class-owned token sources. About 20 more in test helpers (`FakeMachine`, `WsClient`, `TestDatabase.DropAllAsync`, `WaitUntilAsync`). |
| `localhost` | 0 | C# and TS both clean. |
| Em-dash U+2014 | 2 | Both inside tests about em-dashes: `src/MuxCloud.Mobile/src/__tests__/chatCommands.test.ts:25` (`memoryNameFromText('<U+2014> use pnpm')`) and `src/Test.Shared/Suites/EmailSuites.cs:53` (asserts templates contain no em-dash). Build the character from its code point (U+2014) instead of typing it, to satisfy "no em-dashes anywhere". No em-dash in any `.md`, `.json`, `.yaml`, or production code. |
| En-dash U+2013 | 16 | Used as an empty-value glyph in mobile UI: `ChatSheets.tsx:19,20,48,61,77,148,149,159,310`, `usage.tsx:87,277`, `processes.tsx:173,174`, `[resource].tsx:297,299`, `TurnView.tsx:168`. Not forbidden, but worth one shared `EMPTY_VALUE` constant. |
| Private field naming | 0 violations found | `_PascalCase` everywhere sampled. |
| XML docs | Enforced by the compiler (warnings as errors per CLAUDE.md). |

The scanner and its raw output were session scratch files and are not kept; rerun the checks with the size and style scripts added in phase 0.

---

## 8. Open decisions for the owner

1. Whole-record encryption (recommended: name, URL, model, key, headers all ciphertext; the cloud sees only record
   keys, versions, sequence, origin, and timestamps) versus plaintext non-secret fields (lets the dashboard list
   without unlocking, leaks private base URLs and names).
2. Key model: random account data key wrapped by a passphrase-derived key (recommended; passphrase change is a rewrap),
   plus an optional printable recovery key. How a machine obtains the key (passphrase typed on the machine, or a
   QR/short-code transfer from an unlocked device) is a Mux-side decision.
3. Conflict policy: reject stale `baseVersion` and let the client rebase (recommended) versus last-writer-wins by
   server order.
4. Entitlement gating and the seeding gap (section 1.4).
5. Protocol package and server version numbers (section 2.4).
6. Log retention: keep the full op log, or prune ops older than N days once every capable machine's cursor is past
   them (`MaintenanceAsync`).
7. Rollback protection: the server can withhold or replay old ciphertext. Binding `(userId, recordKey, version,
   keyVersion)` into AES-GCM AAD stops cross-record swaps; clients should also refuse a record version lower than one
   they have seen.
