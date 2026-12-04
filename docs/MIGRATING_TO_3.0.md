# Migrating to Mux Cloud 3.0

Mux Cloud 3.0.0 ships with mux 3.0.0. It is a breaking release: nothing from the 2.x API, events socket, or tunnel
protocol is served any more, and a 2.x client gets an "update" answer instead of a partial one. This guide is for two
readers: people who call the Mux Cloud API from their own code, and people who run their own Mux Cloud server. The
full list of changes is in [CHANGELOG.md](../CHANGELOG.md); every route is in [REST_API.md](../REST_API.md) and every
socket in [WEBSOCKETS_API.md](../WEBSOCKETS_API.md).

## What stops working on 2.x

| Client | What it sees against a 3.0 server | What to do |
| --- | --- | --- |
| mux 2.x on a machine | The tunnel closes with `4426` and "Update mux to 3.0 to reconnect to Mux Cloud". Enroll and sign-out answer `426`. | Update mux to 3.0 on every machine. |
| Mobile app 2.0.0 | Every call answers `426 ClientUpgradeRequired` and the events socket closes with the same message. | Update the app from the store. |
| A browser with the 2.x dashboard open | The same `426` answers. | Reload the page. |
| Your scripts on `/v1.0/...` | `426` with `{ "error": "ClientUpgradeRequired", "message": "..." }` | Follow the next section. |

The `426` body for a `/v1.0` path keeps the 2.x shape on purpose, so 2.x clients can show it. Everything under
`/v3.0` uses the new error body.

## For API clients

### 1. Paths

Replace the version segment. Nothing else in the path tree moved except audit.

| 2.x | 3.0 |
| --- | --- |
| `/v1.0/api/...` | `/v3.0/api/...` |
| `/v1.0/events` | `/v3.0/events` |
| `/v1.0/tunnel` (machines only) | `/v3.0/tunnel` |
| `GET /v1.0/api/admin/audit` | `GET /v3.0/api/audit` (tenant-scoped; administrators see every tenant) |
| `/m/{machineId}/v1.0/...` (relay) | `/m/{machineId}/v3.0/...`: the relay is unchanged, but the machine behind it now runs mux 3.0 and serves its own `/v3.0` API (see mux's migration guide) |

### 2. Identify the client

Send `X-Mux-Client: <name>/<version>` on every REST call. The dashboard uses `web/3.0.0` and the mobile app
`mobile/3.0.0`. A request without it counts as an unidentified 2.0.0 client, which an operator can retire with the
`clients.minimumUnidentifiedVersion` setting; nothing is retired by default.

### 3. Errors

2.x returned `{ "error": "NotFound", "message": "..." }`. 3.0 returns:

```json
{
  "code": "BadRequest",
  "message": "password must be at least 10 characters.",
  "requestId": "req_...",
  "field": "password",
  "detailCode": "TooShort",
  "args": { "min": "10" },
  "errors": [ { "field": "password", "code": "TooShort", "message": "password must be at least 10 characters.", "args": { "min": "10" } } ]
}
```

Read `code` where you read `error` before. Members that do not apply are omitted. A `403` can add
`requiredPermission`, `tenantId`, `resourceId`, and the other denial fields. `requestId` equals the `X-Request-Id`
response header. Codes are listed in REST_API.md, "Status codes".

### 4. Lists are pages

Every list route returns a page, including the ones that returned a bare array in 2.x (`GET /devices`,
`/billing/plans`, `/admin/plans`, `/admin/accounts/{accountId}/overrides`):

```json
{ "items": [ ... ], "pageNumber": 1, "pageSize": 25, "totalCount": 248, "totalPages": 10 }
```

Every list takes `pageNumber`, `pageSize` (1 to 1000, default 25), `sortBy` (from the route's allow-list; anything else
is `400` with `detailCode: "UnsupportedSort"`), `sortDir`, `fromUtc`, and `toUtc`. Read `items` and page until
`pageNumber` reaches `totalPages`.

### 5. Tenants

Every user has a personal tenant, and can belong to team tenants. Every session, token, ticket, and API key is bound
to one tenant, and every request acts in it.

- Signing in with one tenant works as before, and the answer adds `"status": "authenticated"` and the session's
  `tenant`.
- A user in several tenants who sends no `tenantId` gets `"status": "tenant_selection_required"`, the `tenants` list,
  and a `tenantSelectionToken`. Finish with `POST /v3.0/api/auth/tenant`. The same route switches a signed-in session to
  another tenant; reconnect `/v3.0/events` after a switch.
- A route under `/v3.0/api/tenants/{id}` for any tenant other than the session's answers `404`.
- Permissions come from the caller's role in the tenant. A missing one is `403 Forbidden` with `requiredPermission`.
  `GET /v3.0/api/auth/permissions` lists the caller's.
- Machine enrollment from mux takes `tenantId` when the user belongs to several tenants (`409
  TenantSelectionRequired` otherwise).

### 6. Multi-factor authentication

MFA is opt-in per user. When it is on, sign in answers `202` with `code: "MfaRequired"` and an `mfaToken`; finish
with `POST /v3.0/api/auth/login/mfa`. Machine enrollment then needs `mfaCode`.

### 7. API key credentials for scripts

Scripts no longer need a user's password or a refresh-token dance. Create a credential with
`POST /v3.0/api/account/credentials` (from a signed-in session) and send `x-access-key` with either `x-secret-key` or
an HMAC signature (`x-date`, `x-nonce`, `x-signature`). A credential acts in its tenant with its user's permissions,
and cannot call the sessions-only routes (account, MFA, credentials, tenant creation and transfer, invitation
actions, billing checkout and portal). See REST_API.md, "API key credentials".

### 8. Other behavior to check

- Access tokens live 15 to 60 minutes (2.x allowed up to 1440). Refresh before expiry with
  `POST /v3.0/api/auth/refresh`; refresh tokens rotate on every use.
- Denied requests are audited and the auth routes have per-IP budgets (`429 TooManyAttempts` with `Retry-After`).
- Request history ids equal the request's `X-Request-Id`.
- `GET /openapi.json` describes every operation, and the Postman collection in `assets/postman/` covers every route
  against `http://127.0.0.1:8800`.

## For self-hosters

### Before you upgrade

1. Back up the database. Migrations 3, 4, and 5 run automatically at the first start of 3.0 and cannot be reversed by
   starting a 2.x server again.
2. Plan to update mux on every machine and the mobile app at the same time: 2.x machines stay disconnected (`4426`)
   until they run mux 3.0.
3. Keep `MUXCLOUD_AUTH_SIGNING_KEY` (or `Auth.SigningKey`) unchanged. Changing it signs everyone out and makes every
   machine sign in again.

### Upgrade the Docker stack

1. Take the 3.0 `docker/compose.yaml` and `docker/muxcloud.json` changes into your copy. Notable differences:
   - The server image is `jchristn77/muxcloud-server:v3.0.0`. Pin the version tag; release tags are never overwritten,
     and `latest` follows the newest stable release.
   - `muxcloud.json` is mounted read-write so the dashboard's Server settings page can save changes, and the
     `muxcloud-init` job gives the server's user group write access to it. Append `:ro` to the volume line to lock
     settings instead.
   - Every long-running service has a healthcheck, and the server waits for a healthy database (including the `mysql` and
     `sqlserver` profiles; this needs Docker Compose 2.20 or later).
   - A new `observability` profile adds Prometheus, Tempo, Loki, and Grafana on 127.0.0.1 ports.
2. `docker/update.sh` (or `update.bat`) pulls the new image and recreates the stack without touching data.
3. Check `curl http://127.0.0.1:8800/v3.0/api/health`; it reports `"version": "3.0.0"`.

### What the migrations do

| Migration | Change |
| --- | --- |
| 3 | Schema hygiene; new session and audit columns. |
| 4 | Tenant memberships, roles and permissions, invitations, API key credentials, and MFA. Every existing user becomes the owner of their personal tenant, and every machine stays in its enrolling user's tenant. |
| 5 | `users.locale` (default `en`), the language of each user's email. |

Machine records, secrets, and connection history are kept. A machine updated to mux 3.0 reconnects with its stored
enrollment; if it reports that it must sign in again, run "Connect to Mux Cloud" on it once more.

### Settings

New settings, all optional, with their defaults:

| Setting | Default | Purpose |
| --- | --- | --- |
| `Auth.AdminAccessTokenMinutes`, `Auth.AdminSessionHours` | 15, 12 | Shorter sessions for administrators |
| `Auth.IpAuthRequestsPerWindow`, `Auth.IpAuthWindowSeconds` | 60, 300 | Per-IP budget on the auth routes |
| `Auth.DenialAuditsPerIpPerMinute` | 30 | Cap on denial audit records per source IP |
| `Auth.StatusCacheSeconds` | 30 | How long user, account, and tenant status is cached |
| `Clients.MinimumWebVersion`, `Clients.MinimumMobileVersion`, `Clients.MinimumUnidentifiedVersion` | empty | Retire old clients with `426` |
| `Telemetry.OtlpEndpoint`, `Telemetry.OtlpTracesOnly`, `Telemetry.PrometheusEnable`, `Telemetry.PrometheusHostname`, `Telemetry.PrometheusPort`, `Telemetry.LokiEndpoint` | off, `127.0.0.1:9464` | OTLP export, the internal Prometheus listener, and Loki logs |

`Auth.AccessTokenMinutes` is now clamped to 15 to 60; a larger saved value is read as 60. Administrators can change
settings on the dashboard's Server settings page or with `PUT /v3.0/api/admin/settings`; a value set by an environment
variable is read only there. `POST /v3.0/api/admin/restart` exits with code 75 so the compose `restart:
unless-stopped` policy (or a systemd `Restart=on-failure` unit) starts the server again.

### Running from source

Nothing changes: `dotnet run --project src/MuxCloud.Server --framework net10.0` migrates the database on start.

## Downgrading

Not supported. After 3.0 has migrated a database, restore the backup you took before upgrading to go back to 2.x.
