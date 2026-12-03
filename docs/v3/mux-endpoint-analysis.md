# Mux side analysis: E2EE bidirectional endpoint sync through Mux Cloud

Repository: `~/Code/Mux`, branch `main` (HEAD `37d0c6a`, Mux 2.1.0). Read-only analysis. All paths are relative to
`~/Code/Mux` unless noted. Line numbers are as of this commit.

---

## 0. Headline findings

1. **There is a single persistence choke point, but no semantic one.** Every surface that writes endpoints ends in
   `SettingsLoader.SaveEndpoints` (`src/Mux.Core/Settings/SettingsLoader.cs:549`), always in-process. But each
   caller does its own load-modify-save of the *whole list*, with its own merge, default-demotion, rename, and
   duplicate logic, and there is no change identity (identity is the case-insensitive `Name`), no version, no lock,
   and no change event. A sync engine cannot learn "what changed" from the call; it must diff.
2. **Nothing detects hand edits to `endpoints.json`.** The only `FileSystemWatcher` on config is
   `CloudTunnelHost` watching `settings.json` (`src/Mux.Server/Cloud/CloudTunnelHost.cs:114`), and
   `SessionStoreWatcher` on `sessions/*.json`. Readers mostly re-read the file per call (server routes, desktop
   per turn), so hand edits are picked up lazily, but cached lists (desktop `EndpointsWindow`, desktop model picker,
   TUI active endpoint object, dashboard `_ep`, VS Code tree) go stale and can write stale data back.
3. **Whole-list replace is a data-loss vector.** `PUT /v1.0/api/endpoints` replaces the collection with what the
   client sends (`EndpointRoutes.cs:76-124`); desktop `EndpointsWindow` saves a list loaded when the window opened
   (`EndpointsWindow.cs:35`, `:250`). Any endpoint added elsewhere (or by sync) while those are open is silently
   deleted on their next save. A sync engine applying remote changes makes this race routine.
4. **Bug: `SaveEndpoints` drops `authPlacement` and `authParameterName`.** `NormalizeEndpointsForPersistence`
   uses the hand-rolled `CloneEndpoint` (`SettingsLoader.cs:1850-1888`), which omits both fields added later
   (`EndpointConfig.cs:311-330`). Every save resets them to bearer/null. `EndpointConfig.Clone()` (JSON round trip,
   `EndpointConfig.cs:342`) exists precisely to avoid this and is not used. No test covers the save path
   (`EndpointAuthPlacementSuite` only tests JSON and `Clone`). Any new sync field (`id`, `syncExclude`) would be
   dropped the same way unless this is fixed. A second hand-rolled clone, `AgentLoop.CloneEndpoint`
   (`src/Mux.Core/Agent/AgentLoop.cs:1451`), drops `ApiKey`, `Region`, `Project`, `ApiVersion`, `AuthPlacement`,
   `ReasoningEffort` for the compaction sidecar call (`CreateSidecarEndpoint`, `:1440`); with the key only in
   `apiKey`, `LlmClient.RequireKey` (`LlmClient.cs:1346`) will throw for that call. Probable bug; verify.
5. **The natural home for the sync engine is `CloudTunnelHost`** (`src/Mux.Server/Cloud/CloudTunnelHost.cs`): it
   runs in exactly one process per machine (guarded by `cloud-tunnel.lock`), already watches config, already owns
   the `CloudTunnelClient`, and is started by all three hub owners (tray `AgentHost.cs:184`, `mux serve`
   `ServeCommand.cs:125`, desktop embedded server `EmbeddedServerService.cs:229`).
6. **The tunnel is forward compatible but capability-blind.** Mux sends `TunnelCapabilities.All` from the package
   in `tunnel.hello` (`CloudTunnelClient.cs:262`) and ignores `welcome.Capabilities` (`:304-316`). Unknown inbound
   types fall through `DispatchAsync`'s default branch (`:478`). New sync frames need a new capability string,
   new message types and payloads in `MuxCloud.Protocol` (a package version change, which needs owner approval per
   the versioning rule), and mux must start checking the welcome's capability list.
7. **No event exists for config changes.** `/v1.0/ws` only has `sessions_changed`, `transcript_changed`, run
   envelopes, `server.connected`, `error`. Surfaces refresh endpoints only after their own writes.

---

## 1. Endpoint lifecycle on every surface

Legend: **SL** = calls `SettingsLoader` directly in-process. **REST** = goes through the local hub's
`/v1.0/api/endpoints*` routes (which themselves call SL in the hub process).

### 1.1 Core (`Mux.Core`)

| Operation | Location | Notes |
|---|---|---|
| Load | `Settings/SettingsLoader.cs:450-484` `LoadEndpoints()` | Reads `endpoints.json` with `FileShare.ReadWrite|Delete` and retry (`ReadAllTextShared` `:491`, `WithIoRetry` `:509`). Returns the file's list **without normalization** (two defaults in a hand edit stay two until a save). Empty or missing file returns `[]`. Malformed JSON throws `ConfigFileJsonException` (`:476`). No caching. |
| Save | `SettingsLoader.cs:549-566` `SaveEndpoints()` | `EnsureConfigDirectory()`, `NormalizeEndpointsForPersistence` (`:1502`: clone, default headers/quirks, single default, first becomes default if none), atomic write (`WriteAllTextAtomic` `:536`: temp file + `File.Move(overwrite)`). No lock, no change detection, no event. |
| Seed | `SettingsLoader.cs:137-147` in `EnsureConfigDirectory()` | Writes `ollama-local` seed (`CreateSeedEndpoint` `:89`, base URL `http://localhost:11434` `:81`) only when the file is missing. `IsSeedEndpoint` `:116`. Mirrored in the dashboard as `epIsSeed` (`DashboardTemplate.cs:2162`). |
| Resolve | `SettingsLoader.cs:1142-1247` `ResolveEndpoint()` | By name (case-insensitive), else first `IsDefault`, else first, else hard-coded Ollama fallback (`:1176-1183`). Mutates the instance (CLI overrides, `${VAR}` header expansion). |
| Import (copy) | `Utility/EndpointModelImport.cs:50` `CreateEndpoints()` | `source.Clone()` per model with `UniqueName` (`:88`). Used by REST import and TUI. Copies everything, including any future sync id. |
| Model listing | `Utility/EndpointModelLister.cs` | Read-only. |
| Advisories | `Settings/EndpointAdvisories.cs` | Read-only validation hints. |

### 1.2 Mux.Server REST (`src/Mux.Server/Routes/EndpointRoutes.cs`)

Provider is `Func<List<EndpointConfig>>`, wired to `() => SettingsLoader.LoadEndpoints()` by every host
(`ServeCommand.cs:108`, `AgentHost.cs:170`, `EmbeddedServerService.cs:216`), so every request re-reads disk.

| Route | Line | Behavior |
|---|---|---|
| `GET /v1.0/api/endpoints` | `:46` | Summary list (name, adapter, base URL, model, default). |
| `GET /v1.0/api/endpoints/detail` | `:66` | Full DTO, secrets masked (`ApiKeySet`, header `ValueSet`) via `ToDto` `:250`. |
| `PUT /v1.0/api/endpoints` | `:76`, save `:117` | **Replaces the whole collection.** Merges each item with the prior entry **of the same name** (`FromDto` `:291`): blank key/header value keeps the stored secret. A rename looks up the *new* name, so it loses the stored key and header values. Items not sent are deleted. `ReasoningEffort` and `Quirks` are always taken from prior (not editable here). |
| `DELETE /v1.0/api/endpoints?name=` | `:125`, save `:145` | Load, filter by name, save. |
| `GET /v1.0/api/endpoints/models?name=` | `:151` | Read-only listing. |
| `POST /v1.0/api/endpoints/import` | `:196`, save `:231` | Server-side clone via `EndpointModelImport` (keeps secrets). |

Other readers via the provider: `ChatRoutes.cs:37/83`, `SessionCompactRoutes.cs:164`, `ContextRoutes.cs:207`,
`OverviewRoutes.cs:61`, `MuxServer.cs:332-353` (registration). `EndpointModelsDto` and `EndpointImportRequest` are
extra public types in `EndpointRoutes.cs` (one-type-per-file violation). DTOs: `Models/ConfigDtos.cs:14`
(`EndpointDto`, 15 public types in one file).

Concurrency: no in-process lock around load-modify-save; two concurrent PUTs (dashboard plus phone through the relay)
race and last writer wins.

### 1.3 Web dashboard (`src/Mux.Server/DashboardTemplate.cs`), always REST

| Operation | Line | Notes |
|---|---|---|
| Chat endpoint picker | `loadEndpoints()` `:1762` | `GET /endpoints`, rebuilt after its own writes only. |
| Admin list | `loadEndpointsAdmin()` `:2102` | `GET /endpoints/detail` into `_ep` (cached). |
| Add / edit | `openEp()` `:2139`, save `:2151` | Builds the full list from cached `_ep`, then `PUT` (`saveCollection`). Name is disabled on edit (`epFields` `:2116`), so no rename. |
| Set default | `:2147-2150` | Via the edit form's `IsDefault` checkbox; client demotes the others. |
| Duplicate | row menu `:3326` `openEp(-1, dupOf(_ep[i],"Name"))` | Starts from the masked DTO, so **the duplicate loses the API key and header values** (server finds no prior under the new name). |
| Delete | `delEp()` `:2153` | `DELETE ?name=`. |
| Import models | `importEpModels()` `:3222-3236` | `GET /models` then `POST /import`. |
| Setup wizard | `:2156-2219` (`maybeStartWizard`, `wizStepEndpoint` `:2189`) | Reuses `openEp`. |

Because the PUT body is built from `_ep`, an endpoint created elsewhere since the page loaded is deleted on save.

### 1.4 TUI (`src/Mux.Cli/App/MuxTuiApp.cs`), always SL in-process

All reads go through `LoadEndpointsSafe()` (`:5357`), which **returns `[]` on any exception**. A malformed file
then becomes an empty list, and the next save from that flow (`RemoveEndpointConfirmAsync`, imports) writes
`[]`, wiping endpoints.

| Operation | Line | Notes |
|---|---|---|
| `/endpoint` modal | `OpenEndpointModal()` `:4609`, `ResolveEndpointModalAsync()` `:4653` | Menu actions (`EndpointMenuAction.cs`): Switch, Add, Edit, Remove, Import (Ollama), ImportModels. |
| `/endpoint <name>` | `TryHandleEndpointCommand()` `:3368` | Switch only (in memory; `SwitchEndpoint()` `:4764` does not persist). |
| Add | `AddEndpointFormAsync()` `:4842` then `SaveEndpoint(isNew)` `:4849` | Form `EndpointFormModal.cs` builds a **new** `EndpointConfig` (`Complete()` `:290-325`); it carries `ApiVersion` and `Quirks` from `_Existing`, but any field it does not know about is dropped. |
| Edit / rename / set default | `EditEndpointAsync()` `:5033`, `SaveEndpoint()` `:5056-5088`, save `:5079` | Removes by new name and by `previousName`, demotes other defaults, **appends at the end** (reorders the list). |
| Remove | `RemoveEndpointAsync()` `:5090`, `RemoveEndpointConfirmAsync()` `:5110`, save `:5125` | |
| Import from Ollama | `ImportFromOllamaAsync()` `:5134`, save `:5258` | Builds new minimal endpoints (prompt default `http://localhost:11434` `:5137`). |
| Import models from endpoint | `ImportModelsFromEndpointAsync()` `:5271`, save `:5336` | Uses `EndpointModelImport`. |
| Reasoning effort | `OpenEffortSelector()` `:813`, `ApplyEffort()` `:843`, save `:868` | Remove + append (reorders). |
| Toggle thinking | `ToggleThinking()` `:973`, save `:989` | Remove + append (reorders). |
| First-run wizard | `RunFirstRunWizardAsync()` `:4930`, `SaveEndpoint` `:4955` | |
| Reads | `:958` (active), `:1011/:1031` (labels), `:4915` (setup check), `:7270` (slash completion) | |

Caching: the running session holds the `EndpointConfig` handed to `_OnEndpointSelected` (`Program.cs:709`); a hand
edit or sync update to the active endpoint is not applied until the user re-selects it.

### 1.5 CLI commands (`src/Mux.Cli`)

No CLI command writes endpoints. `mux endpoint list|show|models` is read-only (`Commands/EndpointCommand.cs:74-90`;
6 public types in the file). Other reads: `CommandRuntimeResolver.cs:65`, `Program.cs:577` (subagent overrides),
`SkillCommand.cs:225`, `McpServeCommand.cs:193` (provider to `MuxMcpTools`), `ServeCommand.cs:108` (provider to
the hub), `ObservabilityShared/MuxObservabilityHost.cs:293` (count). `mux cloud` (`CloudCommand.cs`) touches only
`settings.json`.

### 1.6 Desktop (`src/Mux.Desktop`), always SL in-process

| Operation | Line | Notes |
|---|---|---|
| Endpoints window | `Views/EndpointsWindow.cs:35` loads once into `_Endpoints` | Never reloaded while open. |
| Add | `OnAdd()` `:118` | Default base URL `http://localhost:11434` (`:124`). |
| Edit / rename | `OnEdit()` `:138` | `EndpointFormDialog` edits the object in place (rename keeps secrets). |
| Duplicate | `OnDuplicate()` `:146` | `source.Clone()` (copies any future sync id). |
| Import | `OnImport()` `:164-198` | Builds new endpoints copying only `ApiKey`, temperature, max tokens, context, timeout: **drops headers, region, project, auth placement**, unlike `EndpointModelImport`. |
| Delete | `OnDelete()` `:215` | |
| Set default | `OnSetDefault()` `:225` | |
| Persist | `Persist()` `:235`, save `:250` | Saves the cached list (stale-overwrite risk); errors swallowed. |
| Effort picker | `Shell/MainWindow.cs:1272`, save `:1291` | Fresh load, then save. |
| Setup wizard | `Views/SetupWizardWindow.cs:163-188`, save `:183` | Default base URL `localhost` (`:139`). |
| Reads | `MainWindow.cs:553` (setup check), `:1021`/`:1038` (`UseEndpoint`/`/endpoint`), `PopulateModelPicker()` `:2109-2140` (called only at `:240`, `:583`, `:1298`, `:2071`, i.e. after own writes), `:4582` (overview), `Views/SubagentFormDialog.cs:56` | |
| Turn runner | `src/Mux.Desktop.Core/Conversation/AgentLoopTurnRunner.cs:158`, `:181` | Re-reads per turn, so turns see hand edits; picker does not. Deleting the active endpoint makes `ResolveEndpoint` throw. |

### 1.7 VS Code (`src/Mux.VSCode`), always REST

| Operation | Line | Notes |
|---|---|---|
| Client | `src/api/ApiClient.ts:87` (list), `:129` (detail), `:135` (`putEndpoints`), `:140` (models), `:145` (import), `:171` (delete) | |
| Tree | `src/manage/ManageTree.ts:174` `endpointNodes()` | Refreshed on its own actions and on server state change (`extension.ts:115`). |
| Add / edit / rename | `src/manage/actions.ts:63`, `:68`, `editEndpointFormWith()` `:131-203`, PUT `:200` | Name is editable: filters out the old name and pushes the edited one, so a **rename loses the stored key and header values** on the server. |
| Delete | `:206`, `:222` | |
| Set default | `:228-240`, PUT `:237` | Fresh detail fetch, then whole-list PUT. |
| Import models | `:85-123`, `:120` | |
| Picker | `src/config/endpointPicker.ts` (`extension.ts:75`, `:152`); VS Code setting `mux.defaultEndpoint` (`extension.ts:169`) is a per-editor preference, not `endpoints.json`. | |

### 1.8 Mux.Agent (tray)

Writes nothing itself. Hosts the hub (`AgentHost.cs:170` provider) and the cloud tunnel (`AgentHost.cs:184`); the
tray menu shows cloud status live via `CloudTunnelHost.StatusChanged` (`App.cs:90-100`, `:145-150`).

### 1.9 Hand edits and caching summary

| Consumer | Picks up a hand edit? |
|---|---|
| REST routes (all hosts) | Yes, next request (re-read per call). |
| Desktop turns | Yes, next turn. Picker and open Endpoints window: no. |
| TUI | Lists: yes (re-read). Running session's active endpoint: no, until re-selected. |
| Dashboard, VS Code | Only on the next manual reload or their own write. |
| Any watcher/event | None for `endpoints.json`. |

Comments in a hand-edited file are accepted on read (`_JsonOptions` `SettingsLoader.cs:23-28`) but discarded by the
next save from any surface. Unknown JSON properties are dropped on save (no `[JsonExtensionData]` on
`EndpointConfig`), so an older mux binary on the same machine would strip new sync fields.

---

## 2. Persistence details

### 2.1 Files and formats

- Config directory: `SettingsLoader.GetConfigDirectory()` `:46` (`MUX_CONFIG_DIR`, else `~/.mux`), with an
  `AsyncLocal` test override (`PushConfigDirectoryOverride` `:68`).
- `endpoints.json`: `{ "endpoints": [ EndpointConfig... ] }`, wrapper is the private nested `EndpointsFile`
  (`:1424`). Written indented, camelCase via `[JsonPropertyName]`.
- `EndpointConfig` (`src/Mux.Core/Models/EndpointConfig.cs`, 350 lines): `name`, `adapterType`, `baseUrl`, `model`,
  `isDefault`, `maxTokens`, `temperature`, `contextWindow`, `timeoutMs`, `headers`, `autoApproveTools`,
  `toolAutoApproveSeconds`, `maxAgentIterations`, `quirks`, `reasoningEffort`, `showThinking`, `apiKey`, `region`,
  `project`, `apiVersion`, `authPlacement`, `authParameterName`; `ContextWindowSource` is `[JsonIgnore]`. No id,
  no timestamps, no version. Secrets (`apiKey`, header values) are plaintext or `${VAR}` references
  (`ExpandEnvironmentVariables` `:1249`, `ValidateEnvironmentReferences` `:1325`).
- Directory contents observed: `agent.lock`, `cloud-tunnel.lock`, `desktop.lock`, `desktop.json`, `endpoints.json`,
  `hooks.json`, `keybindings.json`, `mcp-servers.json`, `memory/`, `pricing.json` (+`.seeded.json`),
  `prompt-history.json`, `prompts.json`, `sessions/`, `settings.json`, `skills/`, `subagents.json`
  (+`.seeded.json`), `usage.db` (+WAL), `backups/`.

### 2.2 Atomicity and concurrency

- `endpoints.json`, `skills.json`, `prompts.json` and seeds: atomic temp + move (`WriteAllTextAtomic` `:536`).
- `settings.json`: **not atomic** (`File.WriteAllText` at `:739`, `:773`, `:796`). `LoadSettings()` itself
  rewrites the file when normalization changes it (`:733-740`), so a read can write.
- Cross-process: CLI, TUI, desktop, tray, `mux serve`, and VS Code (via a hub) can all run at once. There is **no
  file lock** for config writes; each write is atomic, but load-modify-save sequences race (last writer wins).
  Exclusive locks exist only as process-singleton guards: `CloudTunnelLock` (`Cloud/CloudTunnelLock.cs`,
  `cloud-tunnel.lock`), `AgentInstanceLock` (`agent.lock`), `DesktopInstanceLock` (`desktop.lock`).
- In-process: no lock around endpoint load-modify-save in routes or surfaces.

### 2.3 Cloud credential and settings

- `MuxSettings.Cloud` (`Models/MuxSettings.cs:62`, `:656-664`) is `CloudSettings` (`Models/CloudSettings.cs`):
  `enabled`, `serverUrl`, `machineId`, `machineName`, `machineSecret` (`mcs_` prefix, plaintext), `accountEmail`,
  `allowRemoteToolApproval` (default true, `:114-119`), `heartbeatSeconds` (clamp 5-300), `reconnectMaxDelaySeconds`
  (clamp 5-3600), `allowInvalidCertificates`, `IsEnrolled` (`[JsonIgnore]`).
- Credential protection pattern: `SaveSettings` (`SettingsLoader.cs:750-774`) re-reads disk and preserves
  `Enabled`, `MachineId`, `MachineSecret`, `AccountEmail`; only `UpdateCloud(Action<CloudSettings>)` (`:784`) writes
  them. Login: `CloudAccountService.LoginAsync` (`Cloud/CloudAccountService.cs:50-80`) is the only moment the account
  password is in mux's hands (sent once, never stored).
- Env overrides: `ApplyEnvironmentOverrides` (`:1703`): `MUX_CLOUD_ENABLED`, `MUX_CLOUD_SERVER_URL`,
  `MUX_CLOUD_ALLOW_REMOTE_TOOL_APPROVAL` (credential never from env).
- Normalization: `NormalizeCloudSettings` (`:1680-1701`) re-runs validating setters; a new property must be added here
  or it is lost on load.

**Every place `allowRemoteToolApproval` is plumbed** (the template for a new `cloud.endpointSync` setting):
`CloudSettings.cs:114`; `SettingsLoader.cs:1696` (normalize), `:1719` (env); `Server/Models/SettingsDto.cs:55`,
`:225`, `:290`; `Routes/SettingsRoutes.cs:56-100`; `Documentation/ApiDoc.cs:1374`, `:1811`;
`Cloud/CloudStatus.cs:65`; `Cloud/CloudAccountService.cs:163`; `Server/Cloud/CloudTunnelHost.cs:62`, `:157`, `:195`,
`:330`; dashboard `DashboardTemplate.cs:1844`, `:1871`; desktop `Views/MuxCloudWindow.cs:136-140`; TUI
`App/SettingsFormModal.cs:131`, `:303` and `MuxTuiApp.cs:5992` (`/cloud remote-approval`); CLI
`Commands/CloudCommand.cs:98`, `:206`; VS Code `src/api/types.ts:228`, `:259`, `src/cloud/cloudCommands.ts:30-41`,
`src/cloud/CloudStatusBar.ts:68`; docs `docs/CONFIG.md:571-626`, `docs/REST_API.md:334`, `WEBSOCKETS_API.md:253-294`,
`README.md:407-487`.

### 2.4 Where the new sync pieces would naturally live

| Piece | Suggested home | Rationale |
|---|---|---|
| Sync setting | `CloudSettings.EndpointSync` (bool, default false) or a nested `cloud.endpointSync` block; plumbed through every place listed in 2.3. | Matches the parity rule: the cloud block is the remote-relevant config; editable from any surface. |
| Per-endpoint exclude | `EndpointConfig.SyncExclude` (`syncExclude`, `WhenWritingDefault`). Plus a stable `Id` (`id`, PrettyId, e.g. prefix `ep_`) assigned at save when missing. | Name is not a stable identity (renames are delete+add on two surfaces). Must be carried through `SettingsLoader.CloneEndpoint` (replace with `Clone()`), `EndpointRoutes.ToDto/FromDto` + `EndpointDto`, `EndpointFormModal.Complete`, desktop import, TUI Ollama import, dashboard `epFields`, VS Code form and `types.ts`. Duplicate paths that use `Clone()` (`EndpointsWindow.OnDuplicate`, `EndpointModelImport`, dashboard `dupOf`) must mint a new id; simplest is save-time normalization that re-mints the later of two equal ids. |
| Sync state / changelog | `~/.mux/endpoint-sync.db` (SQLite) next to `usage.db`. | Reuse the `SqliteUsageStore` conventions (`Telemetry/SqliteUsageStore.cs`): `Microsoft.Data.Sqlite` (`Mux.Core.csproj:45`), WAL + `synchronous=NORMAL` + `busy_timeout=5000` (`:725-729`), in-process `SemaphoreSlim` write gate (`:42`), `schema_version` table with idempotent migrations (`:45`, `:661-694`). Tables: last-applied snapshot hash per endpoint id, outbox of local changes, tombstones, server cursor. Hand-written SQL, typed columns. A JSON alternative would use `WriteAllTextAtomic`. |
| Local key store | `~/.mux/keys/endpoint-sync.key` (or a `sync` block written only through an `UpdateCloud`-style method), mode 0600. | There is no OS keychain, DPAPI, or crypto usage anywhere in `src` today (grep for `ProtectedData`, `Keychain`, `AesGcm`, `ECDiffieHellman`, `Rfc2898`: none). Secrets already sit in plaintext JSON. `File.SetUnixFileMode` precedent: `Mux.Agent/AgentHost.cs:216`. The key must never be returned by REST (mask it like `machineSecret`, `SettingsDto.cs:23`/`MachineSecretSet`) and must not be writable through `SaveSettings`. |
| Sync engine | `Mux.Core/Cloud/Sync/` (engine, diff, crypto, store) driven by `Mux.Server/Cloud/CloudTunnelHost`. | Single tunnel per machine, already the config watcher. A TUI-only or desktop-only session with no hub running still edits the file; the engine catches up by diffing against its last snapshot at the next start. |

---

## 3. Cloud integration

### 3.1 Connection and authentication (`src/Mux.Core/Cloud/CloudTunnelClient.cs`, 649 lines)

- `Start()` `:108` runs `RunAsync` `:171`: loop with `TunnelReconnectPolicy` (base 2 s, max
  `reconnectMaxDelaySeconds`, jitter 0.2) `:173`; a `Replaced` close waits the max delay `:203`; `goaway`
  sets `RetryAfter` `:398`; terminal outcomes (revoked, unauthorized, unsupported version) stop the loop `:186-190`
  and are mapped in `ApplyClose` `:545-596`.
- `RunConnectionAsync` `:219`: `ClientWebSocket` to `TunnelProtocol.ToTunnelUri(serverUrl)`; optional
  invalid-cert acceptance `:240`; handshake timeout.
- `tunnel.hello` `:254-266`: `MachineId`, `ProtocolVersion`, `MuxVersion`, `MachineName`, `Hostname`, `Os`,
  `Capabilities = TunnelCapabilities.All` (package constant: `http.relay`, `http.streaming`, `http.cancel`,
  `ws.relay`, `machine.status`), `TimestampUtc`, `Nonce`, `Proof = TunnelProof.ComputeProof(machineSecret,
  machineId, timestamp, nonce)` (HMAC). The machine secret never crosses the wire.
- `tunnel.welcome` `:292-316`: reads `ConnectionId`, `HeartbeatSeconds`, `MaxConcurrentStreams`, `MachineName`.
  **`welcome.Capabilities` is ignored.** `MaxRequestBodyBytes` is also not used.
- Receive loop `:350`, `DispatchAsync` `:378-481`: ping/pong, goaway, `http.request` (to `CloudRelayForwarder`),
  `http.cancel`, `ws.open/frame/close`; default branch ignores unknown types (forward compatible).
- Heartbeat `:493`; three missed pongs reconnect.
- Outbound: only `SendMachineStatusAsync` `:150` (`TunnelProtocol.CreateMachineStatus`), gated on Connected.
- Enrollment: `CloudEnrollmentClient.cs` (`POST /v1.0/api/machines/enroll`, sign-out with HMAC proof).

### 3.2 Host (`src/Mux.Server/Cloud/CloudTunnelHost.cs`, 344 lines)

- Constructed by the hub owner, sets `server.CloudHost = this` `:93`.
- `Start()` `:99`: subscribes `Runs.RunRegistered`, `Refresh()`, `FileSystemWatcher(configDir, "settings.json")`
  `:114` with 400 ms debounce (`ScheduleRefresh` `:278`), 60 s status timer `:127`.
- `Refresh()` `:134-219`: reloads settings, updates `CloudRoutePolicy`, builds a client key from
  url/id/secret/name/certs/delay; (re)creates `CloudTunnelClient` + `CloudRelayForwarder` under
  `CloudTunnelLock.TryAcquire()` `:178`; otherwise reports `another_process`.
- `machine.status`: `PushStatusAsync` `:309-342` with `MachineStatusPayload` (kind, version, name, active runs,
  awaiting approval, remote approval, session id, run id; no content). Kinds: `status` (on connect `:288`, each new
  run `:304`, every 60 s), `approval_requested`, `run_completed`.
- Plug-in points for sync:
  - **Machine to cloud**: a new `CloudTunnelClient.SendAsync(envelope)`-style method (generalize
    `SendMachineStatusAsync`), called by an `EndpointSyncService` owned by the host. Trigger points: a second
    watcher on `endpoints.json` (same debounce pattern; consider `SessionStoreWatcher`'s poll fallback,
    `Sessions/SessionStoreWatcher.cs`), connect (`OnClientStatus` `:285`), and the settings watcher (sync toggled).
  - **Cloud to machine**: new `case` branches in `DispatchAsync` (before `default` `:478`) delegating to an injected
    handler (same shape as `CloudRelayForwarder` injection at construction `CloudTunnelClient.cs:80`).
  - Capability gating: keep the welcome's `Capabilities` on `CloudStatus` or the client, and only start sync when the
    server advertises it.
  - Status: add sync state to `CloudStatus` (`Cloud/CloudStatus.cs`) so every surface shows it via
    `/v1.0/api/cloud/status`.

### 3.3 Exposure to surfaces

- Routes: `Routes/CloudRoutes.cs`: `GET /v1.0/api/cloud/status` `:49`, `POST /cloud/login` `:56` (calls
  `CloudHost.Refresh()` `:91`), `POST /cloud/logout` `:96`. `CurrentStatus()` `:108` falls back to
  `CloudAccountService.OfflineStatus` with `not_hosted_here` when this process is not the tunnel host.
- Settings: `GET/PUT /v1.0/api/settings` (`SettingsRoutes.cs:44`, `:56`), cloud DTO `SettingsDto.cs:30-70`; the
  connect switch goes through `UpdateCloud` (`SettingsRoutes.cs` around `:89-95`).
- `CloudAccountService` (static, `Cloud/CloudAccountService.cs`): `LoginAsync` `:50`, `LogoutAsync` `:90`,
  `Logout` `:121`, `OfflineStatus` `:138/150`, remote-access notice text `:21-29`.
- `CloudHubStatusClient` (`Cloud/CloudHubStatusClient.cs`): CLI/TUI/desktop read status from the local hub at
  `http://127.0.0.1:<port>/v1.0/api/cloud/status`.

### 3.4 How each surface shows cloud status today

| Surface | Mechanism |
|---|---|
| Tray agent | Live `StatusChanged` event, menu header (`Mux.Agent/App.cs:90-100`, `:145-162`). |
| Dashboard | Settings view Mux Cloud panel `loadCloud()` `DashboardTemplate.cs:1825`, 5 s poll while visible `:1874`. |
| Desktop | `Views/MuxCloudWindow.cs` (301 lines), 2 s `DispatcherTimer` while open (`:28`, `:89-97`); opened from palette/sidebar/menu (`MainWindow.cs:483`, `:670`, `:1076`, `:1358`). No persistent indicator in the main window. |
| TUI | On demand: `/cloud [status|login|logout|remote-approval]` (`MuxTuiApp.cs:5965-6056`), `CloudLoginModal.cs`; no footer indicator. |
| CLI | `mux cloud status|login|logout|remote-approval` (`CloudCommand.cs`, `WriteStatus`). |
| VS Code | Status bar item polling every 10 s (`src/cloud/CloudStatusBar.ts:25`), commands in `src/cloud/cloudCommands.ts`. |

---

## 4. Change notification

- WebSocket bridge: `src/Mux.Server/Runs/WebSocketBridge.cs` (412 lines), mounted at `/v1.0/ws`
  (`MuxServer.cs:176`). Documented in `WEBSOCKETS_API.md`.
- Server-to-client frames: `server.connected` (`ConnectedFrame` `:390`), `sessions_changed` (`:395`, sent to sockets
  that subscribed with `all: true`, `:138-144`), `transcript_changed` (`:400`, session subscribers), `error`
  (`:405`; codes `unauthorized`, `not_found`, `forbidden`), and run envelopes (`run_started`, `assistant_text`,
  `assistant_thinking`, `tool_call_proposed`, `approval_requested`, `approval_resolved`, `ask_user`,
  `ask_user_resolved`, `tool_call_approved`, `tool_call_completed`, `heartbeat`, `context_status`,
  `context_compacted`, `task_plan_updated`, `hook`, `error`, `run_completed`; `WEBSOCKETS_API.md:93-117`).
- Client-to-server actions: `subscribe` (run / session / all), `approve`, `answer`, `publish`, `notify`,
  `notify-transcript` (`WEBSOCKETS_API.md:120-205`).
- Plumbing: `RunRegistry.AddSessionsListener/NotifySessionsChanged` (`Mux.Core/Runs/RunRegistry.cs:57`, `:76`),
  `AddTranscriptListener/NotifyTranscriptChanged` (`:95`, `:116`); `SessionStoreWatcher` feeds both
  (`MuxServer.cs:180-191`); in-process surfaces call `SessionMirrorClient.NotifySessionsChangedAsync` /
  `NotifyTranscriptChangedAsync` (`Mux.Core/Runs/SessionMirrorClient.cs:114`, `:140`).
- **No event for settings or endpoints.** No `settings_changed`, `endpoints_changed`, or config bus. Surfaces poll
  (cloud status) or refresh after their own writes. For sync, add an `EndpointsFileWatcher` (copy
  `SessionStoreWatcher`'s debounce and poll fallback) in `MuxServer.Start`, a `config_changed`/`endpoints_changed`
  frame delivered to `all: true` subscribers, a `notify-config` action for in-process writers (TUI, desktop), and
  subscribe in the dashboard (`loadEndpoints`/`loadEndpointsAdmin`), VS Code (`ManageTree.refresh`, endpoint picker),
  and desktop (`PopulateModelPicker`, open `EndpointsWindow`). The tray agent's `CloudTunnelHost` would raise the
  same signal after applying a remote change.

---

## 5. Tests

- Layout: `src/Test.Shared` (Touchstone suites, 194 suite files in `Suites/`, plus `Support/`, `Llm/`, fixtures),
  `src/Test.Automated` (console runner `Program.cs`; `--suite <id>`, `--results`, live LLM flags, `--docker`),
  `src/Test.Xunit` (`MuxXunitTheoryTests.cs`, Touchstone xUnit theory adapter), `src/Test.Nunit`
  (`MuxNunitTests.cs`, `TouchstoneNunitCases.From(MuxSuites.All)`). Note the Mux project is `Test.Xunit`, not
  `Test.Xunit3`.
- Registration: `Test.Shared/MuxSuites.cs` `All` (193 `Create()` entries). Each suite is a static class with
  `Create()` returning `new TestSuiteDescriptor(SuiteId, title, List<TestCaseDescriptor>)`; case ids are PascalCase
  (`TestCaseDescriptor(SuiteId, "CaseId", "description", body)`). Config isolation via temp dir + `MUX_CONFIG_DIR`
  or `SettingsLoader.PushConfigDirectoryOverride`.
- Relevant suites:
  - Settings/endpoints: `SettingsLoaderSuite.cs` (741 lines: load/save endpoints, defaults, settings normalization,
    env overrides, resolve), `SettingsSuite.cs`, `EndpointConfigSuite.cs`, `EndpointAuthPlacementSuite.cs` (no
    `SaveEndpoints` round trip, which is why the bug in section 0 is uncaught), `EndpointManagementSuite.cs` (TUI modal
    add/edit/remove via `MUX_CONFIG_DIR`), `EndpointSwitchingSuite.cs`, `EndpointCommandParserSuite.cs`,
    `EndpointModelListerSuite.cs`, `DesktopEndpointSelectionSuite.cs`, `TuiShellSuite.cs`, `PalettesSuite.cs`
    (covers `POST /endpoints/import` `:470`).
  - Routes: `MuxServerRouteSuite.cs` (1065 lines; GET endpoints/auth/404), `MobileParityRoutesSuite.cs` (619 lines;
    relayed parity cases such as `SettingsFieldsAndPartialPut`, `ExistingRoutesRelayed`). No test exercises
    `PUT` or `DELETE /v1.0/api/endpoints`.
  - Cloud: `CloudTunnelSuite.cs` (handshake/proof, revoke, clock skew, reconnect, replaced, heartbeat, SSE, cancel,
    headers, WebSocket channel, `MachineStatusPush`, enrollment client, route policy, tunnel lock),
    `CloudHostSuite.cs` (settings round trip, secret masking, relay, sign-out/in following, one tunnel per machine,
    remote approval switch, login route + status push), `CloudGroundworkSuite.cs`, `CloudCliSuite.cs`,
    `CloudTuiSuite.cs`.
  - Fakes: `Support/FakeCloudServer.cs` (Watson server speaking the tunnel protocol at `/v1.0/tunnel` plus
    enroll/sign-out; scriptable hello/pings/frames/close; `Channel<TunnelEnvelope>` inbound), `Support/LocalHubStub.cs`,
    `MockHttpServer.cs`, `Support/StubHttpServer.cs`.
  - Cross-surface: `SurfaceWiringSuite.cs`, `I18nCatalogsSuite.cs` (runs `node tools/i18n/gen.js --check`).
- VS Code: `src/Mux.VSCode/test/unit/*.test.ts` via `node --test` (`package.json` `test:unit`), e.g.
  `apiClient.test.ts`, `cloud.test.ts`, `modelSwitch.test.ts`; integration under `test/integration`.
- New sync tests would naturally be: `EndpointSyncStoreSuite`, `EndpointSyncDiffSuite`, `EndpointSyncCryptoSuite`,
  `EndpointSyncTunnelSuite` (extend `FakeCloudServer` with sync frames), `EndpointsWatcherSuite`, plus a
  `SaveEndpoints` field round-trip case that would have caught the auth-placement bug.

---

## 6. Docs and localization

- REST: `docs/REST_API.md` (endpoints `:99-104`, cloud `:334-336`, relay headers `:350-351`) and OpenAPI metadata in
  `src/Mux.Server/Documentation/ApiDoc.cs` (`EndpointsList` `:205`, `EndpointsDetail` `:213`, `EndpointsPut` `:221`,
  schemas for endpoints around `:1297`, cloud `:1374`, settings `:1811`).
- WebSocket: `WEBSOCKETS_API.md` (section 9 "Mux Cloud tunnel (client side)" `:253-294`).
- Config: `docs/CONFIG.md` (`endpoints.json` `:63`, `settings.json` `:245`, Mux Cloud `:571-626`).
- `README.md` Mux Cloud section `:407-487`; `CHANGELOG.md` keeps `## [Unreleased]` at the top.
- `postman/` holds only provider mocks and simulations (Ollama, xAI); there is no mux REST collection.
- Localization:
  - Dashboard: inline `I18N` packs (`DashboardTemplate.cs:859-1137`, 11 locales: en, es, pt, fr, it, de, zh, ar,
    ru, ms, hi), `t()` `:1139`, `setLocale` `:1165`, `data-i18n` attributes.
  - Desktop: `Mux.Desktop.Core/I18n/` `Localizer.T`, `LocalizationService` merges `DesktopStrings` over
    `DashboardStrings`. Both are **generated** by `tools/i18n/gen.js` from `tools/i18n/desktop-i18n.js` and the
    dashboard packs plus `tools/i18n/dashboard-keys.js`; `gen.js --check` enforced by `I18nCatalogsSuite`.
  - VS Code: `vscode.l10n.t` with `l10n/bundle.l10n.*.json` and `package.nls.*.json` (adds `ja`, `qps-ploc`);
    `npm run i18n` check script.
  - TUI and CLI: English only, hard-coded.
  - Note: `DesktopStrings.cs` contains `http://localhost` in strings (11) and em-dashes (115), both from the
    authored source.

---

## 7. God files and compliance

### 7.1 Per-file breakdown and split proposals

Size guidance: CODE_STYLE requires one class per file, regions above 500 lines; BACKEND_ARCHITECTURE asks for
route registrars per feature, typed DTOs, and thin composition roots. No file below violates "partial class"; the
splits below must therefore be composition (collaborator classes), not `partial`.

**1. `src/Mux.Cli/App/MuxTuiApp.cs`: 7726 lines (largest hand-written file)**

Concerns: fields `46-202`; constructor and command catalog registration `203-480` (`_Catalog.Add(...)` around
`:379`); public members `482-690`; run loop and effort/thinking/settings `691-1056`; themes/palettes/layout/borders
`1057-1666`; approvals, session snapshot/save/restore/replay `1667-2097`; key handling, paste, enter `2168-2360`;
memory commands `2362-2511`; turn execution, plan mode, ask_user `2512-3022`; queue/composer/thinking animation
`3023-3356`; slash routing and composer editing `3357-3582`; save/export/hooks/custom commands/undo/redo
`3583-3899`; working dir, labels, tags, rename, session browser `3900-4463`; notices, command menu, quit
`4502-4608`; endpoints and first-run wizard `4609-5368`; MCP `5370-5619`; skills and trust `5620-5816`; loops,
cloud, worktrees, processes `5817-6359`; skills management and packs `6360-6966`; composer metrics, compaction,
mirror `6967-7189`; footer, mentions, slash completion `7190-7499`; usage view `7500-7678`; sidebar/stats `7679-7726`.
67 async methods lack a `CancellationToken` (the class owns `_Cts`, which the rule allows, but many of these are
fire-and-forget `_ = ...Async()` without it).

Split (each a sealed collaborator receiving a narrow `ITuiShell` interface for `WriteNotice`, `Modals`,
`RefreshSidebar/Footer`, `_Sync`):
- `TuiEndpointController` (`4609-5368`, `813-1056` effort/thinking): all endpoint flows, routing every write
  through a new `EndpointMutations` core service (see 7.2). This is the piece sync touches.
- `TuiFirstRunWizard` (`4861-5012`).
- `TuiThemeController` (`1057-1666`).
- `TuiSessionController` (`1667-2097`, `3583-3660`, `3900-4463`): snapshot, save, restore, labels, tags, rename,
  browser, export.
- `TuiTurnRunner` (`2512-3022`, `3257-3356`): turns, plan mode, ask_user, thinking animation.
- `TuiComposerController` (`2168-2360`, `3357-3582`, `6967-6994`, `7190-7499`): keys, editing, history, mentions,
  slash completion.
- `TuiMemoryCommands`, `TuiMcpController` (`5370-5619`), `TuiSkillsController` (`5620-5816`, `6360-6966`),
  `TuiLoopsController` and `TuiProcessesController` (`5817-6359` minus cloud), `TuiCloudCommands` (`5965-6057`),
  `TuiUsageView` (`7500-7678`), `TuiCommandCatalogBuilder` (constructor registrations).
- `MuxTuiApp` keeps construction, layout, the render loop, and the `ITuiShell` implementation.

**2. `src/Mux.Desktop/Shell/MainWindow.cs`: 4738 lines**

Concerns: fields and context `47-181`; ctor, runners, tool runtimes, keybindings `182-466`; palette, splash, setup
wizard `467-589`; layout, sidebar, threads, nav, manage drawer `590-972`; window launchers `973-1113`; header
flyout, checkpoints undo/redo `1114-1271`; effort picker, about, native menus `1272-1381`; theme/locale/preferences
`1382-1610`; chat column and tabs `1611-1870`; header, composer, transcript `1871-2061`; rebuild, model picker,
thread loading, model validation `2062-2261`; composer keys and slash completion `2262-2444`; send, open thread,
store/session watch, mirror `2445-2746`; compaction and send pipeline `2747-3145`; slash commands
(`HandleSlashCommand` `3146-3286`, skills, trust, memory, worktrees, processes `3287-3609`); stats/help/context
`3610-3769`; event projection and tool cards `3770-3893`; persistence, titles, labels, tags, delete, export
`3894-4248`; streaming bubbles and notices `4249-4564`; overview `4565-4678`; misc `4679-4738`. 91 awaits without
`ConfigureAwait` (UI thread; acceptable for Avalonia but should be stated), 30 async methods without a token.

Split: `MainWindowLayoutBuilder` (sidebar, nav, header, composer, transcript builders), `ConversationTabsController`
(tabs, open/close/select, prune), `ModelPickerController` (`PopulateModelPicker`, `OnModelSelected`,
`ValidateModelAsync`, `UseEndpoint`, `SelectEndpointCommand`, effort picker) which subscribes to the new
`endpoints_changed` signal, `DesktopSlashCommandRouter` (`3146-3609`), `TranscriptRenderer` (bubbles, tool cards,
notices, task plan `3770-3893`, `4249-4564`), `ThreadPersistenceController` (`3894-4248`), `ThemeLocaleController`
(`1382-1610`), `NativeMenuBuilder` (`1321-1381`), `OverviewPanel` (`4565-4678`), `WindowLauncher` (`973-1113`).

**3. `src/Mux.Server/DashboardTemplate.cs`: 3387 lines (one C# raw string constant)**

Concerns: CSS `24-546`; HTML body `548-852`; i18n packs and `t()` `853-1169`; markdown, transcript, conversations,
sync, streaming, approvals `1170-1761`; endpoint picker, model warm, settings, cloud panel `1762-1911`;
modal/table/form infra `1912-2099`; endpoints admin `2100-2155`; setup wizard `2156-2219`; MCP, prompts, catalog,
subagents, hooks, keybindings, skills, sessions, home `2220-2495`; usage analytics `2496-3109`; pricing and status
`3110-3153`; palettes, model import, bootstrap `3154-3381`. 470 `var` (JavaScript, not C#), 44 em-dashes.

Split: move to embedded resources under `src/Mux.Server/Dashboard/` (`dashboard.html`, `dashboard.css`,
`js/i18n.js`, `js/core.js` (api, t, markdown, toast), `js/forms.js`, `js/chat.js`, `js/sync.js`,
`js/cloud.js`, `js/settings.js`, `js/endpoints.js`, `js/wizard.js`, `js/config-views.js`, `js/usage.js`,
`js/palettes.js`) and replace `DashboardTemplate` with a `DashboardAssets` class that loads and concatenates them once
(keeping the `__MUX_*__` placeholder contract with `DashboardPage.Render`). Update `tools/i18n/gen.js` (reads the
dashboard packs) and tests that assert on `DashboardTemplate.Html` (`SurfaceWiringSuite`,
`DashboardUsageChartsSuite`, `SecretInputSuite`, etc.) to use the assembled string.

**4. `src/Mux.Server/Documentation/ApiDoc.cs`: 2347 lines**

Concerns: tag constants `22-82`; `Configure()` OpenAPI settings and tag list `83-180`; ~96 `public static readonly`
route metadata fields `181-1164`; builder helpers `1165-1234`; schema helpers `1235-1256`; ~98 component schemas in
`RegisterSchemas` `1257-2347`.

Split: `ApiDocTags` (constants), `ApiDocConfiguration` (`Configure`), `OpenApiBuilders` (internal static helpers),
one route-metadata class per tag (`EndpointsApiDoc`, `ChatApiDoc`, `SessionsApiDoc`, `CloudApiDoc`,
`SettingsApiDoc`, `UsageApiDoc`, `RunsApiDoc`, ...) and one schema registrar per tag (`EndpointSchemas.Register(s)`,
...) called from `ApiDocConfiguration`. Route files change `Documentation.ApiDoc.EndpointsList` to
`EndpointsApiDoc.List`. The sync routes would land in a new `EndpointSyncApiDoc` rather than growing this file.

**5. `src/Mux.Core/Settings/SettingsLoader.cs`: 1939 lines (directly on the sync path)**

Concerns: JSON options `21-37`; config directory and override `40-73`, `1352-1391`; seed endpoint `74-127`;
`EnsureConfigDirectory` and seeding of subagents/pricing `129-360`; skills directory and index `362-445`;
endpoints load/save and IO helpers `447-566`; prompts `568-710`; settings load/save/`UpdateCloud` `711-822`; MCP
servers `823-870`, `1067-1090`; plugin config `871-916`; keybindings `917-974`; subagents `975-1021`; pricing
`1022-1066`; system prompt `1092-1135`; `ResolveEndpoint` `1137-1247`; env-var expansion and validation
`1249-1418`, `1454-1500`; private wrapper classes (7 nested types) `1419-1452`, `1890-1939`; normalizers and env
overrides `1502-1849`; `CloneEndpoint` `1850-1888`.

Split (keep `SettingsLoader` as a thin static facade so the ~100 call sites do not change at once):
`ConfigDirectory` (path + override scope), `AtomicFile` (shared read, atomic write, retry; also used to make
`settings.json` writes atomic), `ConfigSeeder`, `EndpointStore` (load/save/normalize using `EndpointConfig.Clone()`,
id assignment, and a cross-process lock file such as `endpoints.lock` around load-modify-save), `EndpointsFile`
(own file), `EndpointResolver`, `SettingsStore` + `SettingsNormalizer` + `SettingsEnvironmentOverrides`,
`PromptStore`, `McpServerStore`, `KeybindingStore`, `SubagentStore`, `PricingStore`, `SkillIndexStore`,
`EnvironmentReferenceExpander`. Add an `EndpointMutations` service (add, update, rename, delete, set default,
duplicate, import, set effort/thinking) taking a lock and returning a typed change set, so every surface (and sync
apply) shares one semantic choke point and the sync engine can record changes without diffing.

**6. `src/Mux.Core/Agent/AgentLoop.cs`: 1859 lines**

Concerns: setup `26-114`; `RunAsync` `115-213`; **`RunCoreAsync` `214-878` (one 660-line method)** covering the
iteration loop, streaming, tool dispatch, hooks, compaction, telemetry; cost/status `879-917`; conversation and tool
merge `937-1044`; context budget and compaction `1045-1349`; usage `1350-1413`; sidecar prompts `1414-1490`
(the lossy `CloneEndpoint` `1451`); digest/helpers `1491-1617`; tool execution and governance `1618-1859`.

Split: `AgentIteration` (one model call plus tool round, extracted from `RunCoreAsync`), `ContextCompactionCoordinator`
(`1045-1349`, `1398-1413`, `1491-1575`), `ToolExecutionCoordinator` (`1618-1859`), `AgentSidecarClient`
(`1414-1490`, using `EndpointConfig.Clone()`), `AgentUsageRecorder` (`879-917`, `1350-1397`), `AgentEventFactory`
(`1576-1617`).

**7. `src/Mux.Core/Llm/LlmClient.cs`: 1429 lines**

Concerns: ctor/members `30-147`; `SendAsync`/`SendCoreAsync` `158-266`; model load `267-438`; `StreamAsync` and
**`StreamCoreAsync` `523-756`** (230 lines); auth headers and query auth `786-855`; retry/recovery `856-896`;
telemetry/usage `897-1009`; request mapping `1010-1194`; client factory `CreateClient` `1195-1300` per adapter; model
listing `1301-1345`; key resolution `1346-1410`.

Split: `LlmRequestMapper` (`1010-1194`), `LlmClientFactory` (`1195-1300`, `1337-1410`), `LlmAuthApplier`
(`786-855`), `LlmRetryPolicy` (`856-896`), `LlmCallTelemetry` (`897-1009`), `ModelLoader` (`267-438`),
`LlmStreamReader` (streaming core); `LlmClient` stays as the facade.

**8. `src/Mux.Server/Routes/ChatRoutes.cs`: 1161 lines**

Concerns: route registration `100-358` (6 routes: `chat/stream` `:108`, `chat/capabilities` `:118`, `chat/answer`
`:128`, `chat/approve` `:163`, `model/load` `:213`, `chat` `:251`); tool runtimes `359-400`; **`StreamChatAsync`
`401-790`** (SSE run); persistence and title `791-924`; DTO mapping `925-986`; browser approvals/answers
`987-1089`; usage `1090-1102`; helpers `1103-1161`. 8 awaits without `ConfigureAwait`, one `var` (`:841`).

Split: `ChatRoutes` (registration only) plus `ChatStreamHandler`, `ChatApprovalRoutes` (answer/approve/capabilities),
`ModelLoadRoutes`, `ChatTurnPersister` (`791-924`), `ChatEventMapper` (`925-986`), `BrowserInteractionBroker`
(`987-1089`).

**9. `src/Mux.Cli/Commands/PrintCommand.cs`: 1501 lines**

Concerns: `PrintSettings` (second public class) `29-170`; **`ExecuteAsync` `188-698`** (510 lines: bootstrap,
config, MCP, session, output modes); permission prompt and tool patterns `701-775`; `RunTurnAsync` `776-1013`;
prompt expansion `1014-1121`; session resolution and persistence `1122-1286`; error emission and classification
`1287-1454`; output artifacts `1455-1501`. 29 `Console` writes (acceptable in an app, but routed inconsistently).

Split: `PrintSettings.cs` (own file), `PrintBootstrapper`, `PrintTurnExecutor`, `PrintPromptResolver`,
`PrintSessionResolver`, `PrintErrorReporter`, `PrintOutputArtifacts`.

**10. `src/Mux.Desktop/Views/UsageDashboardWindow.cs`: 1891 lines**

Concerns: static headers/tips `60-139`; layout, filter bar, tabs, toolbar `180-450`; export CSV/PNG `451-528`; event
table header and sort `559-603`; reload and drill `604-781`; KPIs `782-814`; heatmap `815-938`; chart dispatch and
over-time chart `944-1148`; failure panel, usage-by chart, legend `1149-1313`; candlesticks and distributions
`1314-1403`; tooltips `1404-1477`; axes and gridlines `1478-1688`; events rendering `1689-1798`; nested
`HeatmapXAxis` and `UsageLinesControl` `1799-1891`. 10 tuple generic args, 4 tuple deconstructions.

Split: `UsageFilterBar`, `UsageKpiStrip`, `UsageHeatmapView`, `UsageOverTimeChart`, `UsageByChart`,
`UsageDistributionChart`, `UsageChartAxes`, `UsageEventsTable`, `UsageExportService`, plus `HeatmapXAxis.cs` and
`UsageLinesControl.cs` as their own files; replace tuples with named types such as `SeriesStackEntry`.

**11. `src/Mux.VSCode/src/manage/UsagePanel.ts`: 1429 lines**

Concerns: payload interfaces `48-187`; panel host (show, prefs, export, load, chart shaping, heatmap, drill)
`188-502`; `render()` `503-1375` containing HTML shell `503-573`, CSS `574-677`, markup `678-709`, and about 660 lines
of webview JavaScript `710-1371`; helpers `1378-1429`.

Split: `usagePanelTypes.ts`, `UsagePanel.ts` (host and messaging), `usagePanelData.ts` (shaping, or merge into the
existing `usageCharts.ts`), `usagePanelHtml.ts` (shell with nonce/CSP), and static webview assets
`media/usage/usage.css` and `media/usage/usage.js` loaded through `webview.asWebviewUri` (add to the VSIX `files`).

**12. `src/Mux.Desktop.Core/I18n/DesktopStrings.cs`: 10826 lines (generated)**

Concerns: 11 locale dictionaries of about 978 keys each (`all["en"]` `:26`, `es` `:1043`, `pt` `:2021`, `fr`
`:2999`, `it` `:3977`, `de` `:4955`, `zh` `:5933`, `ar` `:6911`, `ru` `:7889`, `ms` `:8867`, `hi` `:9845`).

Split: change `tools/i18n/gen.js` to emit one class per locale (`DesktopStringsEn.cs` ... `DesktopStringsHi.cs`,
each `internal static class` with `Build()`), with `DesktopStrings.Build()` aggregating; or emit per-locale JSON
embedded resources loaded by `LocalizationService`. Do the same for `DashboardStrings.cs` (2478 lines). Keep
`gen.js --check` and `I18nCatalogsSuite` green.

### 7.2 Code-style sample (production = all non-`Test*` C# projects, 784 files; tests = 256 files)

Measured with scripted greps (comment lines excluded; `obj`/`bin` excluded). Counts are indicative, not a linter.

| Rule | Production | Tests | Examples |
|---|---|---|---|
| `var` (C#) | 12 in 6 files (plus 470 JavaScript `var` inside `DashboardTemplate.cs`) | 103 in 24 files | `Routes/ChatRoutes.cs:841`, `Sessions/SessionStoreWatcher.cs:173`, `:175`, `Telemetry/UsageQueryService.cs` (4), `Skills/DefaultHygieneSkills.cs` (3); tests: `McpServerToolsSuite.cs` (20), `LlmBridgeSuite.cs` (17) |
| Tuples | 53 in about 12 files: 25 tuple generic args, 10 tuple return types, 9 tuple literal returns, 8 deconstructions, 1 `.Item1` | 48 | `Utility/EndpointModelLister.cs:93`, `:98`, `:100` (`(string Code, string Message) Classify`), `Branding/BlockArt.cs:140`, `:144`, `Desktop.Core/Services/UsageChartShaping.cs` (5 return types), `Desktop/Views/UsageDashboardWindow.cs:979`, `:1019`, `:1120`, `Sessions/SessionStoreWatcher.cs` field `Dictionary<string,(long Length,long Written)>`, `Cli/App/UsageChartsModal.cs:806` (`.Item1`), `Cli/Program.cs` (2 deconstructions), `Desktop/Controls/BlockArtView.cs:64`, `:89` |
| Multiple top-level types per file | 34 files | n/a | `Server/Models/ConfigDtos.cs` (15 types), `ChatDtos.cs` (14), `ServerDtos.cs` (12), `RunDtos.cs` (4), `SettingsDto.cs` (3), `UsageDtos.cs` (3), `Routes/EndpointRoutes.cs` (3), `Cli/Commands/EndpointCommand.cs` (6), `PrintCommand.cs` (2) |
| Nested types | 18 files | 11 files | `SettingsLoader.cs` (7 nested wrappers), `Tools/McpToolManager.cs:815` (interface + 2 classes), `Routes/SkillRoutes.cs:216`, `Views/UsageDashboardWindow.cs:1799`, `Views/PricingWindow.cs:158` |
| Partial classes | 0 | 0 | |
| `Console.Write*` in library projects (`Mux.Core`, `Mux.Server`, `Mux.Desktop.Core`, `Mux.Search`, `ObservabilityShared`) | 0 | n/a | All 294 production hits are in app entry points and CLI commands (`SkillCommand.cs` 66, `PrintCommand.cs` 29, `Mux.Publisher/Program.cs` 22). |
| `await` without `ConfigureAwait(false)` | Library: 18 in 7 files (`ChatRoutes.cs` 8, `ContextRoutes.cs:125`, `:163`, `:194`, `McpToolManager.cs` 2, `AgentLoop.cs` 2). App/UI: 158 in 23 files (`MainWindow.cs` 91, mostly UI-thread continuations) | 223 | |
| Async methods without a `CancellationToken` parameter | 135 in 30 files (`MuxTuiApp.cs` 67 and `MainWindow.cs` 30 own a CTS or are UI handlers; real gaps include `CloudTunnelHost.PushStatusAsync` `:309`, `CloudTunnelClient.StopAsync` `:122`, `MuxServer.DefaultRouteAsync` `:365`) | 82 | |
| `localhost` instead of `127.0.0.1` | 41 in 19 files; code and defaults (not docs or skills): `SettingsLoader.cs:81` (seed), `:1180` (fallback), `Desktop/Views/EndpointsWindow.cs:124`, `SetupWizardWindow.cs:139`, `Cli/App/EndpointFormModal.cs:37-38`, `MuxTuiApp.cs:5137`, `McpServer/MuxMcpServerHost.cs:107`, `Cli/Commands/McpServeArguments.cs:16`, `McpServeCommand.cs:199`, dashboard placeholder `DashboardTemplate.cs:2118` and seed check `:2162`, `ApiDoc.cs:1297` | 71 in 26 files | Changing the seed URL requires changing `IsSeedEndpoint`, `epIsSeed`, and any setup-state detection together. |
| `using` outside namespace | 1 (`Mux.Cli/Properties/AssemblyInfo.cs:1`) | 3 (`TestMcpServer.cs:153-155`) | |
| Private field not `_PascalCase` | 5 in `Mux.Publisher` (`Orchestrator.cs:21-23` `_publishService`, `_runner`, `_log`) | | |
| Em-dashes (CODE_STYLE forbids) | 491 in 146 files (`DesktopStrings.cs` 115, `MuxTuiApp.cs` 59, `DashboardTemplate.cs` 44, `MainWindow.cs` 15, `LlmClient.cs` 10; also `SessionStoreWatcher.cs` docs, `MuxTuiApp.cs:5137` UI text) | | |

---

## 8. Sync-specific risks and design notes (Mux side)

1. **Identity.** Introduce a stable endpoint id. Renames today: TUI (`previousName`), desktop (in place), VS Code
   (delete+add over PUT), dashboard (none). Without an id, a rename syncs as delete + create, and the REST rename
   path already loses secrets.
2. **Seed collision.** Every fresh install has `ollama-local` (`IsSeedEndpoint`). Two machines' seeds must merge, not
   duplicate or conflict.
3. **Machine-relative URLs.** Loopback base URLs (`http://localhost:11434`, `127.0.0.1`) mean "this machine's
   service". Syncing them is correct only if every machine runs the same local service; consider a default exclude or
   a UI warning for loopback endpoints.
4. **`${VAR}` references** in `apiKey` and headers sync as references; the target machine may lack the variable.
   `ValidateEnvironmentReferences` (`SettingsLoader.cs:1325`) and `EndpointAdvisories` can surface this.
5. **Secrets.** `apiKey` and header values are the sensitive payload; the dashboard and VS Code never see them
   (masked DTOs), so E2EE encryption and decryption must happen in the hub process with the raw `EndpointConfig`, and
   relayed REST callers must never get the key or plaintext sync material (parity rule allows them to toggle the
   setting, not to read secrets, which matches the existing `machineSecret` masking).
6. **Default flag and order.** `isDefault` is list-global and normalized on save; TUI flows reorder the list on every
   effort/thinking change. Decide whether `isDefault`, order, `showThinking`, and `reasoningEffort` are per-machine
   preferences or synced fields.
7. **Write races.** Applying a remote change must take the same lock as local writers and must not run while a
   whole-list writer holds a stale copy; the dashboard PUT and desktop `EndpointsWindow` should move to per-endpoint
   operations (for example `POST/PATCH/DELETE /v1.0/api/endpoints/{id}`) or send an `If-Match`-style revision.
8. **Fix first.** `SettingsLoader.CloneEndpoint` (drops `authPlacement`/`authParameterName`), `LoadEndpointsSafe`
   (turns a parse error into an empty list that can be saved), dashboard duplicate and VS Code rename (lose secrets),
   desktop import (drops headers/region/project). A sync engine would replicate each of these losses to every machine.
9. **Versioning.** New `MuxCloud.Protocol` message types and capability mean a package release and a Mux dependency
   bump; per `VERSIONING.md` and the MuxCloud CLAUDE.md, version numbers change only with owner approval, and Mux work
   goes on `feature/v2.0.0` (MuxCloud CLAUDE.md), whereas this analysis was taken from Mux `main` (2.1.0); confirm the
   target branch with the owner.
