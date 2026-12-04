# Mux Cloud REST API

This is the reference for every REST route Mux Cloud serves. The WebSocket surfaces (`/v3.0/tunnel`, `/v3.0/events`, and relayed machine sockets) are in [WEBSOCKETS_API.md](WEBSOCKETS_API.md).

## Conventions

| Topic | Rule |
| --- | --- |
| Base URL | `https://app.usemux.ai`. A local server defaults to `http://127.0.0.1:8800`. |
| Versioning | Every REST route is under `/v3.0/api/`. There is no second route tree. |
| Format | JSON request and response bodies, `Content-Type: application/json`, camelCase names, UTC ISO 8601 timestamps. Null properties are omitted. |
| IDs | PrettyId k-sortable strings with a type prefix: `usr_`, `ten_`, `acct_`, `ses_`, `mch_`, `mcn_`, `dev_`, `pln_`, `sub_`, `eno_`, `aud_`, `req_`. |
| Errors | `ErrorResponse`: `{ "code": "<Code>", "message": "<human readable>", "requestId": "req_...", "errors": [...] }`. `code` is a stable code clients localize; `message` is English fallback text. See [Errors](#errors). |
| Request ids | Every response carries `X-Request-Id` (the `req_` id in error bodies and request history). A caller may send `X-Correlation-Id` (1 to 128 letters, digits, and `.-_:`); it is echoed in the response header, else the request id is. A W3C `traceparent` header sets the trace id used in logs. |
| Client version | Clients send `X-Mux-Client: web/<version>` or `mobile/<version>`. See [Client versions](#client-versions). |
| Lists | Every list route returns a page, `{ "items": [...], "pageNumber": 1, "pageSize": 25, "totalCount": 248, "totalPages": 10 }`, and takes the [list parameters](#lists). |
| OpenAPI | `GET /openapi.json` (document) and `GET /swagger` (browser UI). |

### Status codes

| Status | Meaning |
| --- | --- |
| 200 | OK |
| 201 | Created |
| 202 | Accepted (the request was queued, or a privacy-preserving answer that reveals nothing, for example "if that email exists, we sent a link") |
| 204 | No content |
| 400 | `BadRequest`: validation failed. `field`, `detailCode`, and `errors` name the field. |
| 401 | `Unauthorized`, `InvalidCredentials`, or `InvalidToken`. Every authenticated route answers an anonymous caller with `401 Unauthorized` before its handler runs. |
| 402 | `EntitlementExceeded`: the account's plan does not allow this (for example `machines.max`) |
| 403 | `Forbidden`, `EmailNotVerified`, `OriginNotAllowed`, or `AccountDisabled` |
| 404 | `NotFound`. Resources in another account are also reported as `NotFound`, never as `Forbidden`. |
| 409 | `Conflict` or `EmailInUse` |
| 413 | `BodyTooLarge` (relay) |
| 426 | `ClientUpgradeRequired`: the client is older than the server accepts, or the request used a 2.x `/v1.0` path |
| 429 | `TooManyAttempts`, with a `Retry-After` header in seconds |
| 501 | `NotImplemented` (billing checkout and portal while no billing provider is configured) |
| 503 | `MachineOffline` or `TooManyStreams` (relay) |
| 504 | `Timeout` (relay) |
| 500 | `InternalServerError` |

### Errors

Every failed call returns an `ErrorResponse`. Members that do not apply are omitted.

```json
{
  "code": "BadRequest",
  "message": "password must be at least 10 characters.",
  "requestId": "req_2xH8mN0pQ4rS6tU8vW0yZ1",
  "field": "password",
  "detailCode": "TooShort",
  "args": { "min": "10" },
  "errors": [ { "field": "password", "code": "TooShort", "message": "password must be at least 10 characters.", "args": { "min": "10" } } ]
}
```

| Member | Meaning |
| --- | --- |
| `code` | Stable error code from the status table above. Clients translate it. |
| `message` | English text with context, shown when the client has no translation. |
| `requestId` | The request id, equal to the `X-Request-Id` header. Quote it when reporting a problem. |
| `errors` | Per-field validation errors (`field`, `code`, `message`, optional `args`). 400 only. |
| `field`, `detailCode`, `args` | The field the error is about, a finer stable code under `code` (for example `TooShort`, `TooLong`, `Required`, `Invalid`, `InvalidJson`, `MachineNotFound`), and values for the localized text. |
| `retryAfterSeconds` | Seconds before retrying, equal to the `Retry-After` header (429). |
| `reason`, `requiredScope`, `requiredPermission`, `requestType`, `tenantId`, `resourceId` | Denial context on 403 (AUTHENTICATION.md). Each is present only when the server determined it, and the body never lists the permissions the caller does hold. |

The 2.x shape `{ "error", "message" }` is used only for the `426` answer to `/v1.0` requests (see [Client versions](#client-versions)).

### Lists

Every list route accepts these query parameters beside its own filters. Filters apply before paging, so `totalCount` and `totalPages` count every match.

| Query | Description |
| --- | --- |
| `pageNumber` | 1-based page, default 1 |
| `pageSize` | Default 25. Values outside 1 to 1000 are clamped. |
| `sortBy` | A field from the route's sort list below, case-insensitive. Anything else is `400 BadRequest` with `field: "sortBy"`, `detailCode: "UnsupportedSort"`, and `args.allowed`. |
| `sortDir` | `asc` or `desc`, case-insensitive. Default per route. Empty values sort last in both directions, and the id breaks ties. |
| `fromUtc`, `toUtc` | ISO 8601 range on the route's time field, `fromUtc` inclusive, `toUtc` exclusive. `toUtc` must be after `fromUtc`. |

A malformed number, boolean, or timestamp in any query parameter is `400 BadRequest` naming the parameter in `field`.

| Route | Sort fields (default first) | Time field |
| --- | --- | --- |
| `GET /v3.0/api/machines`, `GET /v3.0/api/admin/machines` | `online` (desc: online first, then most recently seen, then name), `name`, `hostname`, `lastSeenUtc`, `createdUtc` | `createdUtc` |
| `GET /v3.0/api/machines/{id}/connections` | `connectedUtc` (desc), `disconnectedUtc` | `connectedUtc` |
| `GET /v3.0/api/devices` | `createdUtc` (desc), `name`, `platform` | `createdUtc` |
| `GET /v3.0/api/account/sessions` | `createdUtc` (desc), `lastUsedUtc` | `createdUtc` |
| `GET /v3.0/api/billing/plans`, `GET /v3.0/api/admin/plans` | `priceCents` (asc), `code`, `name`, `createdUtc` | `createdUtc` |
| `GET /v3.0/api/admin/users` | `createdUtc` (desc), `email`, `lastLoginUtc` | `createdUtc` |
| `GET /v3.0/api/admin/accounts/{accountId}/overrides` | `createdUtc` (asc), `featureKey`, `expiresUtc` | `createdUtc` |
| `GET /v3.0/api/audit` | `createdUtc` (desc), `eventType`, `result`, `sourceIp` | `createdUtc` |
| `GET /v3.0/api/request-history` | `createdUtc` (desc), `durationMs`, `statusCode`, `path` | `createdUtc` |

Name sorts ignore case.

### Client versions

The web dashboard sends `X-Mux-Client: web/<version>` and the mobile app sends `X-Mux-Client: mobile/<version>` on every REST call. A request without the header counts as an unidentified 2.0.0 client. The settings `Clients.MinimumWebVersion`, `Clients.MinimumMobileVersion`, and `Clients.MinimumUnidentifiedVersion` (all empty by default, so nothing is retired) set the lowest accepted versions. A client below its minimum gets `426 ClientUpgradeRequired` with `args.client` and `args.minimumVersion`. Health, the machine routes (`enroll` and `sign-out`), the relay, WebSockets (browsers cannot set headers on them), and the dashboard files are never checked.

Every request to a `/v1.0` path (REST, events, enroll, sign-out) gets `426` in the 2.x shape that 2.x clients already display:

```json
{ "error": "ClientUpgradeRequired", "message": "This version of Mux Cloud needs a newer client. Update the Mux Cloud app, reload the dashboard, or update mux to 3.0." }
```

## Authentication

Mux Cloud accepts exactly one of these per request:

| Carrier | Used by | Details |
| --- | --- | --- |
| `muxcloud_session` cookie | Browser (cloud dashboard, relayed machine dashboard) | Set by `POST /v3.0/api/auth/login` with `"client": "web"`. `HttpOnly; SameSite=Strict; Path=/`, plus `Secure` when served over HTTPS. Holds the access token (60 minutes; 15 for administrators). |
| `muxcloud_refresh` cookie | Browser | Set alongside the session cookie. `HttpOnly; SameSite=Strict; Path=/v3.0/api/auth`, plus `Secure` over HTTPS. Holds the refresh token (30 days; 12 hours for administrators). Only sent to the auth routes. |
| `Authorization: Bearer <accessToken>` | Mobile app, scripts | Tokens are returned in the login body when `"client": "mobile"`. |

**Cookie requests that change state** (any method other than GET, HEAD, and OPTIONS) must carry an `Origin` header equal to the server's public origin (`https://app.usemux.ai` in production, `Server.PublicUrl` in settings). Otherwise the server returns `403 OriginNotAllowed`. Bearer requests are not Origin-checked.

Access tokens are opaque (AES-256 encrypted with a random IV, backed by a server-side session row) and revocable. Refresh tokens rotate on every use. A refresh token that has already been used revokes its whole session.

Auth routes are rate limited per IP and per email. Ten failed logins for one email within 15 minutes lock that email for 15 minutes (`429 TooManyAttempts` with `Retry-After`). Separately, each source IP gets a budget of requests per window on each of signup, login, refresh, logout, machine enroll, and machine sign-out (`Auth.IpAuthRequestsPerWindow`, default 60, per `Auth.IpAuthWindowSeconds`, default 300). Over budget, the route returns `429 TooManyAttempts` with `Retry-After` before doing any work.

Access token lifetime is `Auth.AccessTokenMinutes` (default 60, range 15 to 60). Administrator sessions are shorter: `Auth.AdminAccessTokenMinutes` (default 15) and `Auth.AdminSessionHours` (default 12) instead of `Auth.RefreshTokenDays`. A session stops working, and sign in and refresh are refused, as soon as its user, account, or tenant is disabled (`403 AccountDisabled` on sign in, `401` otherwise; tenant and account status is cached for up to `Auth.StatusCacheSeconds`, default 30).

Denied requests are audited: every `401`, `403`, and `429`, and every `404` for a signed-in caller on a route with an identifier, writes an `authorization.denied` (or, for `429`, `rate_limit.exceeded`) audit record with the method, path, route template, status code, authentication and authorization results, and the `X-Correlation-Id` and W3C `traceparent` trace identifiers when sent. At most `Auth.DenialAuditsPerIpPerMinute` (default 30) are written per source IP per minute; the next record written for that IP says how many were skipped. Wrong-password sign ins are audited as `auth.login` failures instead.

---

## Health

### `GET /v3.0/api/health`

Anonymous.

```json
200
{ "status": "healthy", "product": "MuxCloud", "version": "2.0.0", "utc": "2026-11-17T18:00:00.0000000Z" }
```

---

## Auth

### `POST /v3.0/api/auth/signup`

Anonymous. Creates a user with a personal tenant and account. The user is inactive until the email is verified. A verification email is sent.

Request:

```json
{
  "email": "ada@example.com",
  "password": "correct horse battery staple",
  "firstName": "Ada",
  "lastName": "Lovelace",
  "acceptTerms": true
}
```

| Field | Rules |
| --- | --- |
| `email` | Required, valid address, at most 254 characters. Unique across the service, compared case-insensitively. |
| `password` | Required, 10 to 256 characters |
| `firstName`, `lastName` | Optional, at most 100 characters each |
| `acceptTerms` | Must be `true`. The accepted terms version is recorded on the user. |

Responses:

```json
201
{ "userId": "usr_01JD...", "email": "ada@example.com", "status": "pending_verification" }
```

`400 BadRequest`, `409 EmailInUse`, `429 TooManyAttempts`.

### `POST /v3.0/api/auth/verify`

Anonymous. Confirms an email address with the token from the verification email. Tokens are single use and expire after 48 hours.

```json
{ "token": "evf_..." }
```

```json
200
{ "verified": true, "email": "ada@example.com" }
```

`400 InvalidToken`.

### `POST /v3.0/api/auth/verify/resend`

Anonymous. Sends a new verification email if the address belongs to an unverified user. It always answers the same way, so it reveals nothing.

```json
{ "email": "ada@example.com" }
```

`202 { "accepted": true }`. `429 TooManyAttempts`.

### `POST /v3.0/api/auth/login`

Anonymous.

```json
{ "email": "ada@example.com", "password": "...", "client": "web", "deviceName": "Firefox on Linux" }
```

| Field | Rules |
| --- | --- |
| `client` | `web` (default) sets the cookies and omits tokens from the body. `mobile` returns tokens in the body and sets no cookies. |
| `deviceName` | Optional label shown in the session list, at most 100 characters |

Response (`client: "mobile"`):

```json
200
{
  "sessionId": "ses_01JD...",
  "user": {
    "id": "usr_01JD...",
    "email": "ada@example.com",
    "firstName": "Ada",
    "lastName": "Lovelace",
    "emailVerified": true,
    "isAdmin": false,
    "tenantId": "ten_01JD...",
    "accountId": "acct_01JD...",
    "createdUtc": "2026-11-17T18:00:00.0000000Z"
  },
  "accessToken": "mca_...",
  "accessTokenExpiresUtc": "2026-11-17T19:00:00.0000000Z",
  "refreshToken": "mcr_...",
  "refreshTokenExpiresUtc": "2026-12-17T18:00:00.0000000Z"
}
```

For `client: "web"`, `accessToken` and `refreshToken` are omitted and the two cookies are set.

`400 BadRequest`, `401 InvalidCredentials`, `403 EmailNotVerified`, `403 AccountDisabled`, `429 TooManyAttempts`.

### `POST /v3.0/api/auth/refresh`

Anonymous route. Authenticates with a refresh token taken from the body (`{ "refreshToken": "mcr_..." }`) or from the `muxcloud_refresh` cookie. Returns the login response shape with new tokens (or new cookies), and invalidates the old refresh token.

`401 InvalidToken`.

### `POST /v3.0/api/auth/logout`

Authenticated. Revokes the current session and clears the cookies.

`204`.

### `POST /v3.0/api/auth/password/forgot`

Anonymous. Emails a reset link (valid for 1 hour) if the address belongs to a user. It always answers the same way.

```json
{ "email": "ada@example.com" }
```

`202 { "accepted": true }`.

### `POST /v3.0/api/auth/password/reset`

Anonymous.

```json
{ "token": "pwr_...", "password": "new password" }
```

`200 { "reset": true }`. Every session for the user is revoked and a "password changed" email is sent. `400 InvalidToken`, `400 BadRequest`.

### `GET /v3.0/api/auth/me`

Authenticated. Returns the current user, session, and entitlements.

```json
200
{
  "user": { "id": "usr_...", "email": "ada@example.com", "firstName": "Ada", "lastName": "Lovelace", "emailVerified": true, "isAdmin": false, "tenantId": "ten_...", "accountId": "acct_...", "createdUtc": "..." },
  "sessionId": "ses_...",
  "entitlements": { "accountId": "acct_...", "planCode": "free", "features": [ { "key": "web.access", "enabled": true, "limit": null } ] }
}
```

---

## Account

All routes are authenticated and act on the current user.

| Route | Request | Response |
| --- | --- | --- |
| `GET /v3.0/api/account` | none | `200` user object |
| `PUT /v3.0/api/account` | `{ "firstName": "Ada", "lastName": "Lovelace" }` | `200` user object |
| `POST /v3.0/api/account/password` | `{ "currentPassword": "...", "newPassword": "..." }` | `204`. Revokes every other session and sends a "password changed" email. `401 InvalidCredentials` if the current password is wrong. |
| `GET /v3.0/api/account/sessions` | paging | `200` page of session objects |
| `DELETE /v3.0/api/account/sessions/{id}` | none | `204` |
| `DELETE /v3.0/api/account` | `{ "password": "..." }` | `204`. Deletes the account, revokes every machine and closes its tunnel, deletes the user's data, and sends an "account deleted" email. |

Session object:

```json
{
  "id": "ses_...",
  "client": "web",
  "deviceName": "Firefox on Linux",
  "sourceIp": "203.0.113.7",
  "userAgent": "Mozilla/5.0 ...",
  "createdUtc": "...",
  "lastUsedUtc": "...",
  "expiresUtc": "...",
  "current": true
}
```

---

## Machines

### `POST /v3.0/api/machines/enroll`

Anonymous route. The user's credentials go in the body. Mux calls this once per machine from "Connect to Mux Cloud" and stores the result in `settings.json` under `cloud`. It never stores the password.

Request:

```json
{
  "email": "ada@example.com",
  "password": "...",
  "machineName": "studio-mac",
  "hostname": "studio.local",
  "os": "macOS 26.0 arm64",
  "muxVersion": "2.0.0",
  "fingerprint": "3b9f0c...64 hex"
}
```

| Field | Rules |
| --- | --- |
| `email`, `password` | Required. The same credentials as login. |
| `machineName` | Required, 1 to 100 characters |
| `hostname`, `os`, `muxVersion` | Optional, at most 200 characters each |
| `fingerprint` | Required, 16 to 128 characters. A stable per-installation value, such as SHA-256 of the machine name and mux config directory. If the same user enrolls the same fingerprint again, the existing machine is kept and its secret is rotated. |

Response:

```json
201
{
  "machineId": "mch_01JD...",
  "machineSecret": "mcs_9tQe...48 characters",
  "machineName": "studio-mac"
}
```

`machineSecret` is returned only here, only once. The tunnel handshake proves possession of it (see `WEBSOCKETS_API.md`). A "new machine connected" security email goes to the user, unless the call re-enrolled an existing fingerprint.

Errors:

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | Missing or invalid fields |
| 401 | `InvalidCredentials` | Wrong email or password |
| 403 | `EmailNotVerified` | The email address is not verified yet |
| 403 | `AccountDisabled` | The user is disabled |
| 402 | `EntitlementExceeded` | A new machine would exceed `machines.max` for the plan. Re-enrolling an existing fingerprint is always allowed. |
| 429 | `TooManyAttempts` | Lockout, shared with login |

### `POST /v3.0/api/machines/sign-out`

Anonymous route, called by mux when its owner signs the machine out (`mux cloud logout`, `/cloud logout`, or Sign out in the desktop app, local dashboard, or VS Code). It revokes the machine and closes its tunnel with `4403`, so the machine stops appearing as an offline machine in the account. No password or token is sent; the body proves possession of the machine secret.

```json
{
  "machineId": "mch_01JD...",
  "timestampUtc": "2026-11-18T14:02:30.2239110Z",
  "nonce": "9f1c0b7e4a2d4c55a1b2c3d4e5f60718",
  "proof": "64 lowercase hex characters"
}
```

`proof = hex(HMAC-SHA256(key: UTF8(machineSecret), message: UTF8("mux-signout:" + machineId + ":" + timestampUtc + ":" + nonce)))`. The `mux-signout:` prefix differs from the tunnel handshake's `mux-tunnel:`, so neither proof can be replayed as the other. `timestampUtc` must be within 120 seconds of the server clock. `MuxCloud.Protocol` builds the body with `MachineSignOutRequest.Create(machineId, machineSecret, DateTime.UtcNow)`.

Response: `204`. No email is sent, because the owner asked for it. Signing in again from the same machine restores it under the same id.

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Unknown or already revoked machine, wrong proof, or a stale timestamp. Mux treats this as already signed out. |

### `GET /v3.0/api/machines`

Authenticated. Returns a page of the current user's machines, online first, then most recently seen, then by name.

| Query | Description |
| --- | --- |
| `online` | `true` or `false` to filter by state, before paging |
| `name` | Case-insensitive substring filter on the name or host name |
| `includeRevoked` | `true` to include revoked machines (default `false`) |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | [List parameters](#lists) |

```json
200
{
  "items": [
    {
      "id": "mch_01JD...",
      "name": "studio-mac",
      "hostname": "studio.local",
      "os": "macOS 26.0 arm64",
      "muxVersion": "2.0.0",
      "protocolVersion": 1,
      "online": true,
      "lastSeenUtc": "...",
      "lastConnectedUtc": "...",
      "lastDisconnectedUtc": "...",
      "activeRuns": 1,
      "awaitingApproval": 0,
      "remoteToolApproval": true,
      "secretLast4": "Xa9Q",
      "revoked": false,
      "createdUtc": "..."
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 1,
  "totalPages": 1
}
```

### `GET /v3.0/api/machines/summary`

Authenticated. Counts over all of the current user's machines, whatever the list's page and filters, for dashboard totals. `total`, `online`, and `offline` count machines that are not revoked; `activeRuns` and `awaitingApproval` add up the last status of online machines.

```json
200
{ "total": 3, "online": 1, "offline": 2, "revoked": 1, "activeRuns": 2, "awaitingApproval": 1 }
```

### `GET /v3.0/api/machines/{id}`

`200` machine object. `404 NotFound`.

### `PUT /v3.0/api/machines/{id}`

Rename a machine. The new name is sent to the machine on its next welcome.

```json
{ "name": "studio" }
```

`200` machine object. `400 BadRequest`, `404 NotFound`.

### `POST /v3.0/api/machines/{id}/revoke`

Invalidates the machine secret and closes the live tunnel with `4403`. The machine record stays (`revoked: true`) so its history remains visible. The machine has to be enrolled again before it can reconnect. A "machine revoked" email is sent.

`200` machine object. `404 NotFound`.

### `DELETE /v3.0/api/machines/{id}`

Revokes the machine (as above) and deletes the record and its connection history.

`204`. `404 NotFound`.

### `GET /v3.0/api/machines/{id}/connections`

Connection history, newest first, paged.

```json
{
  "items": [
    {
      "id": "mcn_...",
      "machineId": "mch_...",
      "nodeId": "node-1",
      "remoteIp": "198.51.100.4",
      "protocolVersion": 1,
      "muxVersion": "2.0.0",
      "connectedUtc": "...",
      "disconnectedUtc": "...",
      "closeCode": 4409,
      "closeReason": "replaced",
      "bytesIn": 18233,
      "bytesOut": 9921
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 3,
  "totalPages": 1
}
```

---

## Billing

| Route | Auth | Response |
| --- | --- | --- |
| `GET /v3.0/api/billing/plans` | Anonymous | `200` page of plans, public active plans only, cheapest first |
| `GET /v3.0/api/billing/subscription` | Authenticated | `200` subscription object, or `200 null` when the account has none |
| `GET /v3.0/api/billing/entitlements` | Authenticated | `200` entitlements object |
| `POST /v3.0/api/billing/checkout` | Authenticated | `{ "planCode": "pro" }`. Returns `200 { "url": "..." }` from the billing provider. `501 NotImplemented` while no provider is configured (2.0.0). |
| `POST /v3.0/api/billing/portal` | Authenticated | `200 { "url": "..." }`, or `501 NotImplemented` |
| `POST /v3.0/api/billing/webhooks/{provider}` | Provider signature | `200`. `404 NotFound` for a provider that is not configured. |

Plan:

```json
{
  "id": "pln_...",
  "code": "free",
  "name": "Free",
  "priceCents": 0,
  "currency": "usd",
  "interval": "month",
  "features": [
    { "key": "web.access", "limit": null },
    { "key": "mobile.access", "limit": null },
    { "key": "machines.max", "limit": null },
    { "key": "relay.concurrentStreams.max", "limit": null }
  ]
}
```

For a feature, `limit: null` means enabled and unlimited, `0` means disabled, and a positive number is a cap.

Subscription:

```json
{ "id": "sub_...", "planId": "pln_...", "planCode": "free", "status": "Active", "provider": "none", "currentPeriodEndUtc": null, "cancelAtPeriodEnd": false, "createdUtc": "..." }
```

`status` is one of `Trialing`, `Active`, `PastDue`, `Canceled`, `Expired`.

Entitlements:

```json
{
  "accountId": "acct_...",
  "planCode": "free",
  "features": [
    { "key": "web.access", "enabled": true, "limit": null },
    { "key": "mobile.access", "enabled": true, "limit": null },
    { "key": "machines.max", "enabled": true, "limit": null },
    { "key": "relay.concurrentStreams.max", "enabled": true, "limit": null }
  ]
}
```

Entitlements merge every active subscription with the account's admin overrides. Features are checked by key, never by plan name.

---

## WebSocket tickets

### `POST /v3.0/api/ws-tickets`

Authenticated, bearer only. This is how the mobile app authenticates WebSocket connections. Browsers use the session cookie instead.

```json
201
{ "ticket": "wst_...", "expiresUtc": "2026-11-17T18:00:30.0000000Z" }
```

A ticket is single use and valid for 30 seconds. Pass it as `?ticket=` to `/v3.0/events` or `/m/{machineId}/v3.0/ws`.

---

## Relay

### `ANY /m/{machineId}/{path}`

Authenticated, by cookie or bearer. Relays the request to the machine's local mux API through its tunnel.

The path after `/m/{machineId}` is the machine-local path: `GET /m/mch_x/v3.0/api/sessions` reaches the machine's `GET /v3.0/api/sessions`, and `GET /m/mch_x/dashboard` returns that machine's own mux dashboard, rendered to call back through the relay. Under the parity rule the response is exactly what the machine returned. Streamed responses, such as the server-sent events from `POST /m/{id}/v3.0/api/chat/stream`, are flushed to the client as they arrive.

Before relaying, Mux Cloud:

1. Authenticates the user. The Origin check applies to cookie requests that change state.
2. Loads the machine for the user's tenant. A missing machine, or another account's, is `404 NotFound`.
3. Checks the `web.access` entitlement (cookie requests) or `mobile.access` (bearer requests). Failure is `402 EntitlementExceeded`.
4. Checks that the machine is online. Offline is `503 MachineOffline`.
5. Checks the body size against `maxRequestBodyBytes` (default 8 MiB). Too large is `413 BodyTooLarge`.
6. Checks the tunnel's concurrent stream limit. Full is `503 TooManyStreams`.

Header handling is described in `WEBSOCKETS_API.md` section 1.9. In short: cloud cookies and credentials are removed, and the machine adds its own local API key. HTML responses get `Content-Security-Policy: frame-ancestors 'self'` so the relayed dashboard can be framed by the cloud dashboard and by nothing else.

A response that has not started within 30 seconds is `504 Timeout`. If the client disconnects, the machine is told to cancel.

Request history records method, path template (`/m/{machineId}/...`), status, duration, and sizes for relay routes, but never their bodies.

---

## Devices

Push devices for the mobile app. All routes are authenticated and scoped to the current user's tenant and user. The Expo push token is stored but never returned.

### `POST /v3.0/api/devices`

Register this device for push notifications.

```json
{ "expoPushToken": "ExponentPushToken[xxxxxxxxxxxxxxxxxxxxxx]", "platform": "ios", "name": "Ada's iPhone" }
```

| Field | Rules |
| --- | --- |
| `expoPushToken` | Required. `ExponentPushToken[...]` or `ExpoPushToken[...]`, at most 256 characters. |
| `platform` | `ios` or `android` |
| `name` | Optional, at most 100 characters |

`201` for a new device, `200` with the same device when the user already registered that token (the platform and name are updated):

```json
{ "id": "dev_01JD...", "platform": "ios", "name": "Ada's iPhone", "createdUtc": "2026-11-18T10:00:00.0000000Z" }
```

`400 BadRequest` for an invalid token, platform, or name. `409 Conflict` past `Push.MaxDevicesPerUser` (default 20).

### `GET /v3.0/api/devices`

`200` with a page of the user's devices, newest first, in the same shape (no tokens).

### `DELETE /v3.0/api/devices/{id}`

`204`. `404 NotFound` for a device that is missing or belongs to someone else. Deleting a user deletes their devices.

### Push notifications

When a machine sends `machine.status` with `kind` `approval_requested` or `run_completed` (see `WEBSOCKETS_API.md`), Mux Cloud sends an Expo push (`POST https://exp.host/--/api/v2/push/send`) to each of the owner's devices:

| Field | Value |
| --- | --- |
| `title` | The machine name |
| `body` | "A tool is waiting for your approval." or "A run finished." |
| `data` | `{ "machineId", "sessionId", "runId", "kind" }` |

Notifications never contain conversation content, including the conversation title. They are sent only when `Push.Enabled` is true (the default) and the account has the `mobile.access` entitlement. Devices that Expo reports as `DeviceNotRegistered` are removed. Set `MUXCLOUD_EXPO_ACCESS_TOKEN` when Expo enhanced push security is on.

---

## Admin

Every admin route requires a user with `isAdmin: true`. Anyone else gets `403 Forbidden`.

| Route | Description |
| --- | --- |
| `GET /v3.0/api/admin/stats` | `200 { "users": 12, "machines": 30, "onlineMachines": 18, "liveConnections": 18, "relayStreams": 4, "eventSubscribers": 7 }` |
| `GET /v3.0/api/admin/users` | Paged users. Filter with `email` (substring). |
| `GET /v3.0/api/admin/users/{id}` | User object |
| `PUT /v3.0/api/admin/users/{id}` | `{ "active": true, "isAdmin": false, "emailVerified": true, "firstName": "...", "lastName": "..." }`. Disabling a user revokes their sessions and closes their machines' tunnels. |
| `DELETE /v3.0/api/admin/users/{id}` | Deletes the user and their account. `409 Conflict` for the protected seed admin. |
| `PUT /v3.0/api/admin/users/{id}/password` | `{ "password": "..." }` sets the user's password (same length rules as signup). Sends no email. Revokes all of the user's sessions and refresh tokens; when an administrator sets their own password, the session making the call stays signed in. Returns `204`. Audited as `admin.user.password.set`. |
| `POST /v3.0/api/admin/users/{id}/password-reset` | Emails the user the standard password reset link (valid one hour) and changes nothing else. Returns `202 { "accepted": true }`; `409 Conflict` when the user is disabled. Audited as `admin.user.password.reset`. |
| `GET /v3.0/api/admin/machines` | Paged machines across all accounts. Filter with `online`, `name`, `userId`, and `includeRevoked`; filters apply before paging. |
| `GET /v3.0/api/admin/plans` | Paged plans, including inactive and private ones |
| `POST /v3.0/api/admin/plans` | Create a plan: `{ "code": "pro", "name": "Pro", "priceCents": 900, "currency": "usd", "interval": "month", "active": true, "public": true, "features": [ { "key": "machines.max", "limit": 10 } ] }` |
| `PUT /v3.0/api/admin/plans/{id}` | Update a plan. The same body as create. |
| `GET /v3.0/api/admin/accounts/{accountId}/overrides` | Paged entitlement overrides for an account |
| `POST /v3.0/api/admin/accounts/{accountId}/overrides` | `{ "featureKey": "machines.max", "limit": null, "reason": "comp", "expiresUtc": null }` returns `201` with the override |
| `DELETE /v3.0/api/admin/accounts/{accountId}/overrides/{id}` | `204` |
| `GET /v3.0/api/admin/settings` | Saved server settings with secrets shown as `"(set)"` or `"(not set)"`, plus field metadata and status. See [Runtime settings](#runtime-settings). |
| `GET /v3.0/api/admin/settings/fields` | Field metadata only: an array of field objects. |
| `PUT /v3.0/api/admin/settings` | Change settings. `200` with the saved settings, `400 ValidationFailed` with per-field `errors`, `409 SettingsNotWritable`. Audited as `admin.settings.update`. |
| `POST /v3.0/api/admin/restart` | `202 { "accepted": true }`, then the server drains its tunnels and exits so its supervisor starts it again. `409 RestartUnavailable` when the host cannot restart it. Audited as `admin.restart`. |
| `POST /v3.0/api/admin/email/test` | `{ "to": "ops@example.com" }` sends the admin test email. Returns `202`. |

User object (the admin routes and `GET /v3.0/api/account` return the same shape):

```json
{
  "id": "usr_...",
  "email": "ada@example.com",
  "firstName": "Ada",
  "lastName": "Lovelace",
  "emailVerified": true,
  "isAdmin": false,
  "active": true,
  "tenantId": "ten_...",
  "accountId": "acct_...",
  "lastLoginUtc": "2026-11-18T09:00:00.0000000Z",
  "createdUtc": "2026-11-17T18:00:00.0000000Z"
}
```

`active: false` means the user cannot sign in and their machines cannot connect. `lastLoginUtc` is omitted until the first sign in.

Entitlement override (the override routes return these; `limit` and `expiresUtc` are always present):

```json
{ "id": "eno_...", "accountId": "acct_...", "featureKey": "machines.max", "limit": null, "reason": "comp", "expiresUtc": null, "createdUtc": "2026-11-18T09:00:00.0000000Z" }
```

### Runtime settings

`GET /v3.0/api/admin/settings` returns:

```json
{
  "settings": { "server": { "publicUrl": "https://app.usemux.ai", "...": "..." }, "auth": { "signingKey": "(set)", "accessTokenMinutes": 60, "...": "..." }, "...": {} },
  "environmentOverrides": [ "Database.Password", "Auth.SigningKey" ],
  "fields": [ { "path": "auth.accessTokenMinutes", "...": "..." } ],
  "pendingRestart": [ "rest.port" ],
  "writable": true,
  "restartAvailable": true,
  "changed": []
}
```

- `settings` holds the saved values. A restart-mode field changed since the server started shows its new value and is listed in `pendingRestart`.
- `writable` is false when the settings file is missing or mounted read only; updates then answer `409 SettingsNotWritable`.
- `restartAvailable` is false when the process was started by a host that cannot restart it (for example an embedding test host).
- `changed` lists the paths an update changed (always empty on `GET`).

Field object (`fields` and `GET /v3.0/api/admin/settings/fields`):

```json
{
  "path": "auth.accessTokenMinutes",
  "section": "auth",
  "type": "integer",
  "applyMode": "live",
  "secret": false,
  "minimum": 15,
  "maximum": 60,
  "default": 60,
  "allowedValues": [],
  "format": "any",
  "environmentVariable": null,
  "environmentOverridden": false,
  "pendingRestart": false,
  "description": "Access token lifetime in minutes."
}
```

- `type` is `string`, `integer`, `boolean`, `enum` (one of `allowedValues`), `stringList`, or `syslogServerList` (an array of `{ "hostname", "port" }`).
- `applyMode` is `live` (applies to the running server at once) or `restart` (saved now, applied at the next start).
- `format` constrains strings: `any`, `notBlank`, `url` (absolute http or https), `email`, `hostname`, or `signingKey` (32 characters or more).
- `default` is null for secrets. Paths are camelCase and match the JSON of `settings`. Clients label fields by path.

Live fields: `server.trustForwardedHeaders`; `auth.accessTokenMinutes`, `auth.adminAccessTokenMinutes`, `auth.adminSessionHours`, `auth.refreshTokenDays`, `auth.minimumPasswordLength`, `auth.requireEmailVerification`, `auth.termsVersion`; `email.fromName`, `email.fromAddress`, and `email.mailgun.*`; every `tunnel.*` field except the handshake failure limits (heartbeat and stream limits apply to tunnels that connect afterwards); every `requestHistory.*` and `push.*` field. Everything else needs a restart.

`PUT /v3.0/api/admin/settings` takes an object of the same shape as `settings`, with any subset of sections and fields. Property names match ignoring case, so the settings file's PascalCase names work too. Sending back the whole `settings` object from `GET` is safe:

- Secrets sent as `"(set)"`, `"(not set)"`, or `null` are left unchanged. Any other value replaces the secret, and the response never echoes it.
- A field set by an environment variable may only be sent with its current value; any other value is an `EnvironmentOverridden` error.
- Unchanged values are skipped. `createdUtc` is ignored.
- Nothing changes when any field is invalid. The answer is the standard [error body](#errors) with code `ValidationFailed` and one entry per field in `errors`:

```json
{
  "code": "ValidationFailed",
  "message": "2 settings are invalid.",
  "requestId": "req_...",
  "errors": [
    { "field": "auth.accessTokenMinutes", "code": "OutOfRange", "message": "auth.accessTokenMinutes must be between 15 and 60." },
    { "field": "email.provider", "code": "InvalidValue", "message": "email.provider must be one of disabled, file, mailgun." }
  ]
}
```

Field error codes: `UnknownSetting`, `InvalidType`, `OutOfRange`, `InvalidValue`, `Required`, `EnvironmentOverridden`.

Changes are written to the settings file in place (so a single-file Docker bind mount works; mount it read-write), then live fields are applied. The request body is never captured in request history.

`POST /v3.0/api/admin/restart` answers `202`, drains machine tunnels (machines reconnect after `tunnel.drainRetryAfterSeconds`), and exits with code 75. The Docker compose file's `restart: unless-stopped` policy, or a systemd unit with `Restart=on-failure`, starts the server again. Run outside a supervisor, the process simply exits.

### Audit

Audit records are tenant-scoped. A signed-in user sees only their own tenant's records (`403 Forbidden` for another `tenantId`, `404 NotFound` for another tenant's record). A system administrator sees every tenant, or one with `tenantId`. Only administrators delete. (Removed in 3.0.0: `GET /v3.0/api/admin/audit`.)

| Route | Description |
| --- | --- |
| `GET /v3.0/api/audit` | Paged audit records, newest first, with the [list parameters](#lists). Filters: `tenantId`, `eventType`, `result`, `userId`, `sourceIp`, `fromUtc`, `toUtc`. |
| `GET /v3.0/api/audit/{id}` | One audit record |
| `DELETE /v3.0/api/audit/{id}` | Administrators. `204`. |
| `DELETE /v3.0/api/audit` | Administrators. Delete by the same filters; at least one is required (`400` otherwise). Returns `200 { "deletedCount": 42 }`. |

Audit record:

```json
{
  "id": "aud_...",
  "eventType": "authorization.denied",
  "result": "denied",
  "reason": "Forbidden",
  "userId": "usr_...",
  "tenantId": "ten_...",
  "principal": "ada@example.com",
  "resourceType": "",
  "resourceId": "",
  "sourceIp": "203.0.113.7",
  "requestId": "...",
  "message": "Administrator access is required.",
  "correlationId": "...",
  "traceId": "0af7651916cd43dd8448eb211c80319c",
  "authScheme": "Bearer",
  "principalType": "User",
  "sessionId": "ses_...",
  "method": "GET",
  "path": "/v3.0/api/admin/stats",
  "requestType": "/v3.0/api/admin/stats",
  "authnResult": "Success",
  "authzResult": "DeniedImplicit",
  "requiredPermission": "admin",
  "statusCode": 403,
  "createdUtc": "2026-11-18T09:00:00.0000000Z"
}
```

`principal` is the acting user's email when known, the user identifier when the user no longer exists, `administrator` when an administrator outside the caller's tenant acted, and `system` when no user was involved. `result` is `success`, `failure`, or `denied`. The request fields (`method` through `statusCode`) are filled for denial records and empty (`0` for `statusCode`) otherwise. `principalType` is `User`, `Administrator`, or `Anonymous`; `authnResult` is `Success`, `Invalid` (a credential was sent but rejected), or `NotFound` (none was sent).

### Request history

Request history is tenant-scoped the same way as audit: a signed-in user sees, summarizes, and deletes only their own tenant's requests; a system administrator sees every tenant, or one with `tenantId`. Bodies are never captured for relay routes.

| Route | Description |
| --- | --- |
| `GET /v3.0/api/request-history` | Paged list without bodies. Filters: `tenantId`, `method`, `statusCode` (exact), `statusMin` and `statusMax` (inclusive), `failed` (`true` for 400 and above, `false` for below), `minDurationMs` and `maxDurationMs` (inclusive), `requestId` (the `X-Request-Id` the request was answered with), `pathContains`, `fromUtc`, `toUtc`, `userId`. |
| `GET /v3.0/api/request-history/summary?fromUtc=&toUtc=&bucketMinutes=` | `{ "totalCount", "totalSuccess", "totalFailure", "averageDurationMs", "buckets": [ { "bucketStartUtc", "bucketEndUtc", "successCount", "failureCount", "averageDurationMs" } ] }`. Counted in the database; empty buckets are filled in (at most 2000). Accepts the list filters. |
| `GET /v3.0/api/request-history/{id}` | Full entry, including captured (truncated, redacted) bodies for non-relay routes |
| `DELETE /v3.0/api/request-history/{id}` | `204` |
| `DELETE /v3.0/api/request-history` | Delete by the same filters. Returns `200 { "deletedCount": 42 }`. |

A request history entry:

```json
{
  "id": "req_...",
  "method": "GET",
  "path": "/v3.0/api/machines",
  "pathTemplate": "/v3.0/api/machines",
  "statusCode": 200,
  "durationMs": 3.41,
  "requestBytes": 0,
  "responseBytes": 812,
  "userId": "usr_...",
  "tenantId": "ten_...",
  "sourceIp": "203.0.113.7",
  "isRelay": false,
  "createdUtc": "..."
}
```

The detail route adds `requestHeaders`, `responseHeaders`, `requestBody`, `responseBody`, `requestBodyTruncated`, and `responseBodyTruncated`. Headers are objects of name to value, with credentials (`Authorization`, `Cookie`, `Set-Cookie`, and names containing `token`, `secret`, or `api-key`) shown as `(redacted)`. Relay entries and list results carry empty header objects.

```json
"requestHeaders": { "Accept": "application/json", "X-Forwarded-For": "203.0.113.7" }
```

Only API traffic is recorded: `/v3.0/api/...` (except `/v3.0/api/health`), relayed `/m/{machineId}/...` traffic, and the `/v3.0/tunnel` and `/v3.0/events` sockets. Dashboard files and the dashboard page itself are never recorded.
