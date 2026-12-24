# Mux Cloud REST API

This is the reference for every REST route Mux Cloud serves. The WebSocket surfaces (`/v3.0/tunnel`, `/v3.0/events`, and relayed machine sockets) are in [WEBSOCKETS_API.md](WEBSOCKETS_API.md).

## Conventions

| Topic | Rule |
| --- | --- |
| Base URL | `https://app.usemux.ai`. A local server defaults to `http://127.0.0.1:8800`. |
| Versioning | Every REST route is under `/v3.0/api/`. There is no second route tree. |
| Format | JSON request and response bodies, `Content-Type: application/json`, camelCase names, UTC ISO 8601 timestamps. Null properties are omitted. |
| IDs | PrettyId k-sortable strings with a type prefix: `usr_`, `ten_`, `acct_`, `tmb_` (membership), `rol_`, `inv_`, `crd_` (API key credential), `ses_`, `mch_`, `mcn_`, `dev_`, `pln_`, `sub_`, `eno_`, `aud_`, `req_`. |
| Errors | `ErrorResponse`: `{ "code": "<Code>", "message": "<human readable>", "requestId": "req_...", "errors": [...] }`. `code` is a stable code clients localize; `message` is English fallback text. See [Errors](#errors). |
| Request ids | Every response carries `X-Request-Id` (the `req_` id in error bodies and request history). A caller may send `X-Correlation-Id` (1 to 128 letters, digits, and `.-_:`); it is echoed in the response header, else the request id is. A W3C `traceparent` header sets the trace id used in logs. |
| Client version | Clients send `X-Mux-Client: web/<version>` or `mobile/<version>`. See [Client versions](#client-versions). |
| Lists | Every list route returns a page, `{ "items": [...], "pageNumber": 1, "pageSize": 25, "totalCount": 248, "totalPages": 10 }`, and takes the [list parameters](#lists). |
| OpenAPI | `GET /openapi.json` (document) and `GET /swagger` (browser UI). Every operation has its `operationId` (the operation name in [Operation scopes](#operation-scopes)), its path and query parameters (paging, the `sortBy` allow-list, and filters), its request body, and its responses, with request and response types under `components.schemas` (a page of `T` is `TPage`). |

### Status codes

| Status | Meaning |
| --- | --- |
| 200 | OK |
| 201 | Created |
| 202 | Accepted (the request was queued, or a privacy-preserving answer that reveals nothing, for example "if that email exists, we sent a link"). Sign in answers `202 MfaRequired` when the user has MFA on. |
| 204 | No content |
| 400 | `BadRequest`: validation failed. `field`, `detailCode`, and `errors` name the field. `InvalidMfaCode` for a wrong or spent MFA code. |
| 401 | `Unauthorized`, `InvalidCredentials`, `InvalidToken`, or `MfaRequired` (machine enrollment without `mfaCode`). Every authenticated route answers an anonymous caller with `401 Unauthorized` before its handler runs. |
| 402 | `EntitlementExceeded`: the account's plan does not allow this (for example `machines.max`) |
| 403 | `Forbidden`, `EmailNotVerified`, `OriginNotAllowed`, or `AccountDisabled` |
| 404 | `NotFound`. Resources in another tenant, and `/v3.0/api/tenants/{id}` routes naming a tenant other than the session's, are reported as `NotFound`, never as `Forbidden`. |
| 409 | `Conflict`, `EmailInUse`, `LastOwner` (the change would leave a tenant without an owner), or `TenantSelectionRequired` (machine enrollment by a user with several tenants and no `tenantId`) |
| 413 | `BodyTooLarge` (relay) |
| 426 | `ClientUpgradeRequired`: the client is older than the server accepts, or the request used a 2.x `/v1.0` path |
| 429 | `TooManyAttempts` or `InvitationLimitReached`, with a `Retry-After` header in seconds |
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
| `GET /v3.0/api/tenants` | `createdUtc` (asc, when you joined), `name`, `role` | `createdUtc` |
| `GET /v3.0/api/tenants/{id}/members` | `createdUtc` (asc), `email`, `role` | `createdUtc` |
| `GET /v3.0/api/tenants/{id}/invitations`, `GET /v3.0/api/invitations` | `createdUtc` (desc), `email`, `expiresUtc`, `status` | `createdUtc` |
| `GET /v3.0/api/account/credentials`, `GET /v3.0/api/admin/credentials` | `createdUtc` (desc), `name`, `lastUsedUtc`, `expiresUtc` | `createdUtc` |
| `GET /v3.0/api/roles` | `name` (asc), `createdUtc` | `createdUtc` |

Name sorts ignore case.

### Client versions

The web dashboard sends `X-Mux-Client: web/<version>` and the mobile app sends `X-Mux-Client: mobile/<version>` on every REST call. A request without the header counts as an unidentified 2.0.0 client. The settings `Clients.MinimumWebVersion`, `Clients.MinimumMobileVersion`, and `Clients.MinimumUnidentifiedVersion` (all empty by default, so nothing is retired) set the lowest accepted versions. A client below its minimum gets `426 ClientUpgradeRequired` with `args.client` and `args.minimumVersion`. Health, the machine routes (`enroll` and `sign-out`), the relay, WebSockets (browsers cannot set headers on them), and the dashboard files are never checked.

Every request to a `/v1.0` path (REST, events, enroll, sign-out) gets `426` in the 2.x shape that 2.x clients already display:

```json
{ "error": "ClientUpgradeRequired", "message": "This version of Mux Cloud needs a newer client. Update the Mux Cloud app, reload the dashboard, or update mux to 3.0. Scripts: see docs/MIGRATING_TO_3.0.md at https://github.com/jchristn/MuxCloud." }
```

## Authentication

Mux Cloud accepts exactly one of these per request:

| Carrier | Used by | Details |
| --- | --- | --- |
| `muxcloud_session` cookie | Browser (cloud dashboard, relayed machine dashboard) | Set by `POST /v3.0/api/auth/login` with `"client": "web"`. `HttpOnly; SameSite=Strict; Path=/`, plus `Secure` when served over HTTPS. Holds the access token (60 minutes; 15 for administrators). |
| `muxcloud_refresh` cookie | Browser | Set alongside the session cookie. `HttpOnly; SameSite=Strict; Path=/v3.0/api/auth`, plus `Secure` over HTTPS. Holds the refresh token (30 days; 12 hours for administrators). Only sent to the auth routes. |
| `Authorization: Bearer <accessToken>` | Mobile app, scripts | Tokens are returned in the login body when `"client": "mobile"`. |
| `x-access-key` with `x-secret-key`, or with `x-date`, `x-nonce`, and `x-signature` | Scripts and services | An API key credential (see [API key credentials](#api-key-credentials)). Never accepted from a browser: a request with an `Origin` header is not authenticated by a credential. |

**Cookie requests that change state** (any method other than GET, HEAD, and OPTIONS) must carry an `Origin` header equal to the server's public origin (`https://app.usemux.ai` in production, `Server.PublicUrl` in settings). Otherwise the server returns `403 OriginNotAllowed`. Bearer requests are not Origin-checked.

### Tenants and permissions

A user is one identity (one email and password, one MFA setting) that can belong to several tenants. Every user has a personal tenant, created at signup, which only they belong to and which cannot be shared, transferred, left, or deleted on its own. Team tenants are created with `POST /v3.0/api/tenants` and shared by invitation.

Every session, access token, refresh token, WebSocket ticket, and API key credential is bound to one tenant, and every request acts in that tenant. A token is refused in any other tenant; `/v3.0/api/tenants/{id}` routes for any tenant other than the session's answer `404`. To act in another tenant, switch with `POST /v3.0/api/auth/tenant`. Machines, devices, audit records, request history, and events belong to a tenant; everyone in the tenant with the right permission sees them.

Each membership has one role. Roles grant permissions; a role may also deny one, and a deny on any role wins. Effective permissions are cached for up to `Auth.StatusCacheSeconds` and refreshed at once when a membership, role, or grant changes through the API.

| Role | Permissions |
| --- | --- |
| `viewer` | `tenant.read`, `members.read`, `machines.read`, `billing.read`, `credentials.own`, `devices.own` |
| `member` | viewer, plus `machines.enroll`, `machines.relay.own`, `machines.manage.own` (the machines they enrolled) |
| `admin` | member, plus `machines.relay.any`, `machines.manage` (every machine of the tenant), `members.manage`, `invitations.manage`, `tenant.manage`, `audit.read`, `requests.read` |
| `owner` | admin, plus `tenant.delete`, `tenant.transfer`, `audit.delete`, `requests.delete`, `billing.manage` |
| `system` | `system.admin`: the `/v3.0/api/admin` routes and reading across tenants. Held by Mux Cloud administrators only, never by a tenant member. |

A tenant always keeps at least one owner (`409 LastOwner`). `GET /v3.0/api/roles` lists the roles and `GET /v3.0/api/auth/permissions` the caller's effective permissions. Every operation, with its permission, is listed in [Operation scopes](#operation-scopes). A missing permission is `403 Forbidden` with `requiredPermission`. When a system administrator reads another tenant's audit records or request history, the read is itself audited as `authz.bypass`.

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
{ "status": "healthy", "product": "MuxCloud", "version": "3.0.0", "utc": "2026-11-17T18:00:00.0000000Z" }
```

---

## Auth

### `GET /v3.0/api/auth/signup`

Anonymous. What a signup form needs. `captchaSiteKey` is the Cloudflare Turnstile site key, or `null` when signup needs no CAPTCHA.

```json
200
{ "captchaSiteKey": "0x4AAAAAAA..." }
```

### `POST /v3.0/api/auth/signup`

Anonymous. Creates a user with a personal tenant and account, and sends a verification email. The user cannot sign in until the email is verified, and is deleted if that does not happen in time (`Signup.UnverifiedLifetimeMinutes`, 60 minutes by default). One account can be created per hour from one IP address (one /64 for IPv6) and for one email address (`Signup.MaxPerAddressPerHour`).

Request:

```json
{
  "email": "ada@example.com",
  "password": "correct horse battery staple",
  "firstName": "Ada",
  "lastName": "Lovelace",
  "acceptTerms": true,
  "locale": "de"
}
```

| Field | Rules |
| --- | --- |
| `email` | Required, valid address, at most 254 characters. Unique across the service, compared case-insensitively. |
| `password` | Required, 10 to 256 characters |
| `firstName`, `lastName` | Optional, at most 100 characters each |
| `acceptTerms` | Must be `true`. The accepted terms version is recorded on the user. |
| `locale` | Optional. The language for the user's email, a BCP 47 tag. When absent or unsupported, the best supported language in the request's `Accept-Language` header is stored (q weights honored), else `en`. |
| `captchaToken` | Required when `GET /v3.0/api/auth/signup` gives a `captchaSiteKey`: the token from a Turnstile widget rendered with that key and the action `signup`. A token works once. |

Supported locales, the same 12 as the dashboard: `en`, `es`, `pt`, `fr`, `it`, `de`, `zh`, `ar`, `ru`, `ms`, `hi`, `ja`. A regional tag stores its language (`pt-BR` stores `pt`, `zh-Hans` stores `zh`). Every email Mux Cloud sends (verification, welcome, password reset and change, machine connected and revoked, and account deleted) is written in the recipient's stored locale. The administrator test message uses the requesting administrator's locale, and an invitation is written in the invitee's locale when they already have an account, else in the inviter's.

Responses:

```json
201
{ "userId": "usr_01JD...", "email": "ada@example.com", "status": "pending_verification" }
```

`400 BadRequest`, with `detailCode` `DisposableEmail` for a throwaway email provider or `UndeliverableEmail` for a domain that cannot receive email, and `CaptchaRequired` or `CaptchaFailed` for a missing or refused `captchaToken`; `409 EmailInUse`; `429 TooManyAttempts`.

### `POST /v3.0/api/auth/verify`

Anonymous. Confirms an email address with the token from the verification email. Tokens are single use and stop working when the unverified account is due to be deleted, 60 minutes after signup by default.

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

`202 { "accepted": true }`. `429 TooManyAttempts`, also after 3 verification and reset emails for one address in an hour, whether or not it has an account.

### `POST /v3.0/api/auth/login`

Anonymous.

```json
{ "email": "ada@example.com", "password": "...", "client": "web", "deviceName": "Firefox on Linux", "tenantId": "ten_01JD..." }
```

| Field | Rules |
| --- | --- |
| `client` | `web` (default) sets the cookies and omits tokens from the body. `mobile` returns tokens in the body and sets no cookies. |
| `deviceName` | Optional label shown in the session list, at most 100 characters |
| `tenantId` | Optional tenant to sign in to. Without it, a user with one tenant signs in to it, and a user with several gets a selection step. |

Sign in has three outcomes:

1. **MFA on.** `202 MfaRequired` with `{ "code": "MfaRequired", "message": "...", "mfaToken": "mfc_...", "expiresUtc": "..." }`. Finish with [`POST /v3.0/api/auth/login/mfa`](#post-v30apiauthloginmfa) within 5 minutes; that answer is one of the two outcomes below.
2. **Several tenants, none named.** `200` with `"status": "tenant_selection_required"`, the `tenants` list, and a `tenantSelectionToken` (`tsl_...`, valid 5 minutes, single use). No session is created and no cookie is set. Finish with [`POST /v3.0/api/auth/tenant`](#post-v30apiauthtenant).
3. **Signed in.** `200` with `"status": "authenticated"`, the session's `tenant`, and the tokens (or cookies):

```json
200
{
  "status": "authenticated",
  "tenant": { "tenantId": "ten_01JD...", "name": "Ada Lovelace", "role": "owner", "isPersonal": true, "joinedUtc": "..." },
  "tenants": [ { "tenantId": "ten_01JD...", "name": "Ada Lovelace", "role": "owner", "isPersonal": true, "joinedUtc": "..." } ],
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

`user.tenantId` is the user's personal tenant; `tenant.tenantId` is the tenant the session acts in. `tenants` lists every tenant the user belongs to, the personal one first.

`400 BadRequest`, `401 InvalidCredentials`, `403 EmailNotVerified`, `403 AccountDisabled`, `403 Forbidden` (`tenantId` names a tenant the user is not in), `429 TooManyAttempts`.

### `POST /v3.0/api/auth/login/mfa`

Anonymous, rate limited with login. Finishes a sign in that answered `202 MfaRequired`.

```json
{ "mfaToken": "mfc_...", "code": "123456", "client": "mobile", "deviceName": "Pixel 9" }
```

`code` is a current six-digit authenticator code or an unused recovery code (`xxxxx-xxxxx`). An authenticator code is accepted for 30 seconds either side of now, and only once. The answer is the login response above (or the tenant selection step). `400 InvalidToken` (unknown, used, or expired `mfaToken`), `400 InvalidMfaCode`.

### `POST /v3.0/api/auth/tenant`

Selects the tenant after a `tenant_selection_required` sign in, or switches a signed-in session to another tenant.

```json
{ "tenantId": "ten_01JD...", "tenantSelectionToken": "tsl_...", "client": "mobile", "deviceName": "Pixel 9" }
```

With `tenantSelectionToken` the route is anonymous and returns the login response for that tenant. Without it the caller must be signed in: a new session in the named tenant is returned (in the same form as the current session: cookies for web, tokens in the body for mobile) and the current session is revoked. `400 BadRequest` (`tenantId` missing), `400 InvalidToken`, `401` (no token and no session), `403 Forbidden` (not an active member of the tenant, the tenant is disabled, or the caller is an API key credential, which is bound to its tenant).

### `GET /v3.0/api/auth/permissions`

Authenticated. The caller's role and effective permissions in the session's tenant.

```json
200
{ "tenantId": "ten_...", "tenantName": "Studio", "userId": "usr_...", "role": "member", "permissions": [ "billing.read", "credentials.own", "devices.own", "machines.enroll", "machines.manage.own", "machines.read", "machines.relay.own", "members.read", "tenant.read" ] }
```

### `GET /v3.0/api/roles`

Authenticated. A page of the built-in roles with the permissions each allows: `{ "name": "member", "displayName": "Member", "description": "...", "scope": "tenant", "permissions": [ ... ] }`. The `system` role has scope `system`.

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

`202 { "accepted": true }`. `429 TooManyAttempts`, also after 3 verification and reset emails for one address in an hour, whether or not it has an account.

### `POST /v3.0/api/auth/password/reset`

Anonymous.

```json
{ "token": "pwr_...", "password": "new password" }
```

`200 { "reset": true }`. Every session for the user is revoked and a "password changed" email is sent. `400 InvalidToken`, `400 BadRequest`.

### `GET /v3.0/api/auth/me`

Authenticated. Returns the current user, session, the session's tenant with the caller's role, the caller's effective permissions there, and the tenant account's entitlements.

```json
200
{
  "user": { "id": "usr_...", "email": "ada@example.com", "firstName": "Ada", "lastName": "Lovelace", "emailVerified": true, "isAdmin": false, "tenantId": "ten_...", "accountId": "acct_...", "createdUtc": "...", "locale": "en" },
  "sessionId": "ses_...",
  "entitlements": { "accountId": "acct_...", "planCode": "free", "features": [ { "key": "web.access", "enabled": true, "limit": null } ] },
  "tenant": { "tenantId": "ten_...", "name": "Studio", "role": "member", "isPersonal": false, "joinedUtc": "..." },
  "permissions": [ "billing.read", "credentials.own", "devices.own", "machines.enroll", "machines.manage.own", "machines.read", "machines.relay.own", "members.read", "tenant.read" ]
}
```

---

## Account

All routes are authenticated and act on the current user. Except for reading the profile, they need a signed-in session: an API key credential gets `403 Forbidden`. Sessions are listed and revoked across all of the user's tenants.

### `GET /v3.0/api/account`

Read the current user's profile.

Access: any signed-in caller.

Response `200 OK`, the [user object](#user-object):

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
  "lastLoginUtc": "2026-11-18T10:15:00.0000000Z",
  "createdUtc": "2026-11-18T09:00:00.0000000Z",
  "locale": "en"
}
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/account" -H "Authorization: Bearer $TOKEN"
```

### `PUT /v3.0/api/account`

Update the current user's profile. Each field is optional; an absent or null field is unchanged. `locale` is the language of the user's email: a supported locale or a regional tag of one (see [signup](#post-v30apiauthsignup)).

Access: any signed-in caller; sessions only (no API key credentials).

Request body:

```json
{ "firstName": "Ada", "lastName": "Lovelace", "locale": "ja" }
```

Response `200 OK`, the updated user:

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
  "lastLoginUtc": "2026-11-18T10:15:00.0000000Z",
  "createdUtc": "2026-11-18T09:00:00.0000000Z",
  "locale": "ja"
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | `firstName` or `lastName` too long, or `locale` not supported (`field: "locale"`); nothing changes |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | Called with an API key credential |

Example:

```sh
curl -X PUT "http://127.0.0.1:8800/v3.0/api/account" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"firstName":"Ada","lastName":"Lovelace","locale":"ja"}'
```

### `POST /v3.0/api/account/password`

Change the current user's password. Every other session of the user is revoked and a "password changed" email is sent.

Access: any signed-in caller; sessions only (no API key credentials).

Request body:

```json
{ "currentPassword": "correct horse battery", "newPassword": "another long password" }
```

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | `newPassword` is shorter than `Auth.MinimumPasswordLength` (default 10) |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 401 | `InvalidCredentials` | `currentPassword` is wrong |
| 403 | `Forbidden` | Called with an API key credential |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/account/password" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"currentPassword":"correct horse battery","newPassword":"another long password"}'
```

### `GET /v3.0/api/account/sessions`

The current user's active sessions across all of their tenants, newest first. `current` marks the session making the call.

Access: any signed-in caller; sessions only (no API key credentials).

| Parameter | In | Description |
| --- | --- | --- |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of sessions:

```json
{
  "items": [
    {
      "id": "ses_...",
      "client": "web",
      "deviceName": "Firefox on Linux",
      "sourceIp": "203.0.113.7",
      "userAgent": "Mozilla/5.0 ...",
      "createdUtc": "2026-11-18T09:00:00.0000000Z",
      "...": "..."
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 1,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | Called with an API key credential |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/account/sessions" -H "Authorization: Bearer $TOKEN"
```

### `DELETE /v3.0/api/account/sessions/{id}`

Revoke one of the current user's sessions, in any tenant. Its access and refresh tokens stop working at once. Revoking the current session signs the caller out.

Access: any signed-in caller; sessions only (no API key credentials).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | Session id (`ses_...`) |

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | Called with an API key credential |
| 404 | `NotFound` | No session with that id belongs to the caller |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/account/sessions/ses_..." -H "Authorization: Bearer $TOKEN"
```

### `DELETE /v3.0/api/account`

Delete the current user. Every machine the user enrolled (in any tenant) is revoked and its tunnel closed, the user's data and memberships are deleted, and an "account deleted" email is sent. Team tenants the user belonged to keep their other members.

Access: any signed-in caller; sessions only (no API key credentials).

Request body:

```json
{ "password": "correct horse battery" }
```

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | The body is not valid JSON, or a field is invalid |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 401 | `InvalidCredentials` | `password` is missing or wrong |
| 403 | `Forbidden` | Called with an API key credential |
| 409 | `LastOwner` | The user is the only owner of a team tenant: transfer it or delete it first |
| 409 | `Conflict` | The protected seed administrator |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/account" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"password":"correct horse battery"}'
```

### Session object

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

### API key credentials

For scripts and services. A credential belongs to the user who created it and is bound to the session's tenant; it acts with that user's permissions there, and stops working when it is revoked, expires, or the user leaves the tenant. Each user may hold 25 active credentials per tenant. Credentials cannot call the sessions-only routes (account, password, sessions, MFA, creating credentials or tenants, transfer, leave, invitations inbox actions, billing checkout and portal, and switching tenant).

#### `POST /v3.0/api/account/credentials`

Create an API key credential for the current user in the session's tenant. The secret key is returned only in this response.

Access: permission `credentials.own` in the session's tenant; sessions only (no API key credentials).

Request body:

```json
{ "name": "ci", "expiresUtc": null }
```

| Field | Rules |
| --- | --- |
| `name` | Required, 1 to 100 characters |
| `expiresUtc` | Optional. A future UTC time, or null for no expiry |

Response `201 Created`, the credential and its secret key:

```json
{
  "credential": {
    "id": "crd_...",
    "tenantId": "ten_...",
    "userId": "usr_...",
    "name": "ci",
    "accessKey": "access_...",
    "secretLast4": "Xa9Q",
    "expiresUtc": null,
    "lastUsedUtc": null,
    "revokedUtc": null,
    "createdUtc": "2026-11-18T09:00:00.0000000Z"
  },
  "secretKey": "secret_..."
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | `name` is missing or too long, or `expiresUtc` is not in the future |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `credentials.own` (`requiredPermission`), or called with an API key credential |
| 409 | `Conflict` | The user already holds 25 active credentials in this tenant |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/account/credentials" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"name":"ci","expiresUtc":null}'
```

#### `GET /v3.0/api/account/credentials`

The caller's active (not revoked) credentials in the session's tenant. Secrets are never returned; `secretLast4` identifies one.

Access: permission `credentials.own` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of credentials:

```json
{
  "items": [
    {
      "id": "crd_...",
      "tenantId": "ten_...",
      "userId": "usr_...",
      "name": "ci",
      "accessKey": "access_...",
      "secretLast4": "Xa9Q",
      "...": "..."
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 1,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `credentials.own` (`requiredPermission`) |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/account/credentials" -H "Authorization: Bearer $TOKEN"
```

#### `GET /v3.0/api/account/credentials/{id}`

Read one of the caller's credentials.

Access: permission `credentials.own` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | Credential id (`crd_...`) |

Response `200 OK`, the credential:

```json
{
  "id": "crd_...",
  "tenantId": "ten_...",
  "userId": "usr_...",
  "name": "ci",
  "accessKey": "access_...",
  "secretLast4": "Xa9Q",
  "expiresUtc": null,
  "lastUsedUtc": "2026-11-18T10:15:00.0000000Z",
  "revokedUtc": null,
  "createdUtc": "2026-11-18T09:00:00.0000000Z"
}
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `credentials.own` (`requiredPermission`) |
| 404 | `NotFound` | Missing, revoked, or another user's credential |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/account/credentials/crd_..." -H "Authorization: Bearer $TOKEN"
```

#### `DELETE /v3.0/api/account/credentials/{id}`

Revoke one of the caller's credentials. Requests signed with it fail from now on.

Access: permission `credentials.own` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | Credential id (`crd_...`) |

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `credentials.own` (`requiredPermission`) |
| 404 | `NotFound` | Missing, already revoked, or another user's credential |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/account/credentials/crd_..." -H "Authorization: Bearer $TOKEN"
```

#### Credential object

`{ "id": "crd_...", "tenantId": "ten_...", "userId": "usr_...", "name": "ci", "accessKey": "access_...", "secretLast4": "Xa9Q", "expiresUtc": null, "lastUsedUtc": "...", "revokedUtc": null, "createdUtc": "..." }`.

A request authenticates with `x-access-key` and either:

- `x-secret-key: <secretKey>` (simple; the secret travels with every request), or
- a signature, so the secret never leaves the caller: `x-date` (ISO 8601 UTC, within 300 seconds of the server clock), `x-nonce` (16 to 128 characters, never reused within 10 minutes), and `x-signature` = base64(HMAC-SHA256(key: UTF8(secretKey), message: UTF8(METHOD + "\n" + path + "\n" + query + "\n" + x-date + "\n" + x-nonce + "\n" + lowercase hex SHA-256 of the body bytes))). `path` excludes the query string and `query` is the raw query string without `?` (empty when none).

A failed credential check is `401 Unauthorized`.

### Multi-factor authentication

Time-based one-time codes (RFC 6238: SHA-1, 6 digits, 30-second steps) from any authenticator app, plus ten single-use recovery codes. MFA belongs to the user, so it applies in every tenant. All routes are authenticated and sessions only.

#### `GET /v3.0/api/account/mfa`

The current user's MFA state. `pending` is true between enroll and confirm.

Access: any signed-in caller; sessions only (no API key credentials).

Response `200 OK`:

```json
{ "enabled": true, "pending": false, "recoveryCodesRemaining": 10 }
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | Called with an API key credential |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/account/mfa" -H "Authorization: Bearer $TOKEN"
```

#### `POST /v3.0/api/account/mfa/enroll`

Start MFA enrollment. Returns a new TOTP secret, shown once, as base32 and as an `otpauth://` URI for a QR code. Starting again replaces an unconfirmed secret. MFA is not on until [confirm](#post-v30apiaccountmfaconfirm).

Access: any signed-in caller; sessions only (no API key credentials).

Request body:

```json
{ "password": "correct horse battery" }
```

Response `200 OK`:

```json
{
  "secret": "JBSWY3DPEHPK3PXP...",
  "otpauthUri": "otpauth://totp/Mux%20Cloud:ada%40example.com?secret=JBSWY3DPEHPK3PXP...&issuer=Mux%20Cloud"
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | The body is not valid JSON, or a field is invalid |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 401 | `InvalidCredentials` | `password` is missing or wrong |
| 403 | `Forbidden` | Called with an API key credential |
| 409 | `Conflict` | MFA is already on |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/account/mfa/enroll" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"password":"correct horse battery"}'
```

#### `POST /v3.0/api/account/mfa/confirm`

Finish enrollment with a current code from the authenticator. MFA is on from now, and ten single-use recovery codes are returned once.

Access: any signed-in caller; sessions only (no API key credentials).

Request body:

```json
{ "code": "123456" }
```

Response `200 OK`:

```json
{ "recoveryCodes": ["abcde-fghij", "klmno-pqrst", "..."] }
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | The body is not valid JSON, or a field is invalid |
| 400 | `InvalidMfaCode` | The code is wrong, or no enrollment is pending (`field: "code"`) |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | Called with an API key credential |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/account/mfa/confirm" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"code":"123456"}'
```

#### `POST /v3.0/api/account/mfa/recovery-codes`

Replace the recovery codes. The old ones stop working.

Access: any signed-in caller; sessions only (no API key credentials).

Request body:

```json
{ "code": "123456" }
```

Response `200 OK`:

```json
{ "recoveryCodes": ["abcde-fghij", "klmno-pqrst", "..."] }
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | The body is not valid JSON, or a field is invalid |
| 400 | `InvalidMfaCode` | The code is wrong or already used, or MFA is not on |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | Called with an API key credential |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/account/mfa/recovery-codes" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"code":"123456"}'
```

#### `POST /v3.0/api/account/mfa/disable`

Turn MFA off. Needs the password and a current code or a recovery code.

Access: any signed-in caller; sessions only (no API key credentials).

Request body:

```json
{ "password": "correct horse battery", "code": "123456" }
```

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | The body is not valid JSON, or a field is invalid |
| 400 | `InvalidMfaCode` | The code is wrong or already used, or MFA is not on |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 401 | `InvalidCredentials` | `password` is missing or wrong |
| 403 | `Forbidden` | Called with an API key credential |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/account/mfa/disable" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"password":"correct horse battery","code":"123456"}'
```

With MFA on, sign in answers `202 MfaRequired` (see [login](#post-v30apiauthlogin)) and machine enrollment needs `mfaCode`. Every MFA change is audited. A Mux Cloud administrator can turn a user's MFA off with `DELETE /v3.0/api/admin/users/{id}/mfa`.

---

## Tenants

All routes are authenticated. Routes under `/v3.0/api/tenants/{id}` act only on the session's tenant: any other `{id}` answers `404`. The permission each needs is in [Operation scopes](#operation-scopes).

### `GET /v3.0/api/tenants`

The tenants the caller belongs to, with the caller's role in each. The personal tenant is always listed.

Access: any signed-in caller.

| Parameter | In | Description |
| --- | --- | --- |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of tenants:

```json
{
  "items": [
    {
      "tenantId": "ten_...",
      "name": "Studio",
      "role": "owner",
      "isPersonal": false,
      "joinedUtc": "2026-11-18T09:00:00.0000000Z"
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 2,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/tenants" -H "Authorization: Bearer $TOKEN"
```

### `POST /v3.0/api/tenants`

Create a team tenant. The caller becomes its owner, and it gets its own billing account on the free plan. Switch to it with [`POST /v3.0/api/auth/tenant`](#post-v30apiauthtenant).

Access: any signed-in caller; sessions only (no API key credentials).

Request body:

```json
{ "name": "Studio" }
```

| Field | Rules |
| --- | --- |
| `name` | Required, 1 to 100 characters |

Response `201 Created`, the tenant, with the caller's role:

```json
{
  "tenantId": "ten_...",
  "name": "Studio",
  "role": "owner",
  "isPersonal": false,
  "joinedUtc": "2026-11-18T09:00:00.0000000Z"
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | `name` is missing or too long |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | Called with an API key credential |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/tenants" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"name":"Studio"}'
```

### `GET /v3.0/api/tenants/{id}`

Read the session's tenant, with the caller's role.

Access: permission `tenant.read` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | The session's tenant id (`ten_...`) |

Response `200 OK`:

```json
{
  "tenantId": "ten_...",
  "name": "Studio",
  "role": "owner",
  "isPersonal": false,
  "joinedUtc": "2026-11-18T09:00:00.0000000Z"
}
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `tenant.read` (`requiredPermission`) |
| 404 | `NotFound` | `id` is not the session's tenant |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/tenants/ten_..." -H "Authorization: Bearer $TOKEN"
```

### `PUT /v3.0/api/tenants/{id}`

Rename the session's tenant.

Access: permission `tenant.manage` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | The session's tenant id (`ten_...`) |

Request body:

```json
{ "name": "Studio" }
```

| Field | Rules |
| --- | --- |
| `name` | Required, 1 to 100 characters |

Response `200 OK`, the tenant:

```json
{
  "tenantId": "ten_...",
  "name": "Studio",
  "role": "owner",
  "isPersonal": false,
  "joinedUtc": "2026-11-18T09:00:00.0000000Z"
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | `name` is missing or too long |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `tenant.manage` (`requiredPermission`) |
| 404 | `NotFound` | `id` is not the session's tenant |

Example:

```sh
curl -X PUT "http://127.0.0.1:8800/v3.0/api/tenants/ten_..." \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"name":"Studio"}'
```

### `DELETE /v3.0/api/tenants/{id}`

Delete a team tenant and its billing account, with its machines (their tunnels close), memberships, invitations, credentials, devices, sessions, audit records, and request history. Members keep their users and their other tenants. The invited addresses are erased; who sent each invitation and when is kept for 30 days, so that deleting a tenant does not reset the sender's invitation limit.

Access: permission `tenant.delete` in the session's tenant; sessions only (no API key credentials).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | The session's tenant id (`ten_...`) |

Request body:

```json
{ "password": "correct horse battery" }
```

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | The body is not valid JSON, or a field is invalid |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 401 | `InvalidCredentials` | `password` is missing or wrong |
| 403 | `Forbidden` | The caller lacks `tenant.delete` (`requiredPermission`), or called with an API key credential |
| 404 | `NotFound` | `id` is not the session's tenant |
| 409 | `Conflict` | A personal tenant |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/tenants/ten_..." \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"password":"correct horse battery"}'
```

### `POST /v3.0/api/tenants/{id}/transfer`

Make another member the owner. The caller becomes an admin.

Access: permission `tenant.transfer` in the session's tenant; sessions only (no API key credentials).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | The session's tenant id (`ten_...`) |

Request body:

```json
{ "userId": "usr_..." }
```

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | `userId` is missing or is the caller (`detailCode: "Self"`) |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `tenant.transfer` (`requiredPermission`), or called with an API key credential |
| 404 | `NotFound` | `id` is not the session's tenant, or `userId` is not a member |
| 409 | `Conflict` | A personal tenant |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/tenants/ten_.../transfer" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"userId":"usr_..."}'
```

### `POST /v3.0/api/tenants/{id}/leave`

End the caller's membership. The caller's sessions and credentials in the tenant end with it.

Access: permission `tenant.read` in the session's tenant; sessions only (no API key credentials).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | The session's tenant id (`ten_...`) |

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `tenant.read` (`requiredPermission`), or called with an API key credential |
| 404 | `NotFound` | `id` is not the session's tenant |
| 409 | `LastOwner` | The caller is the only owner |
| 409 | `Conflict` | A personal tenant |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/tenants/ten_.../leave" -H "Authorization: Bearer $TOKEN"
```

### Members

#### `GET /v3.0/api/tenants/{id}/members`

Members of the session's tenant.

Access: permission `members.read` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | The session's tenant id (`ten_...`) |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of members:

```json
{
  "items": [
    {
      "userId": "usr_...",
      "email": "grace@example.com",
      "firstName": "Grace",
      "lastName": "Hopper",
      "role": "admin",
      "joinedUtc": "2026-11-18T09:00:00.0000000Z"
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 3,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `members.read` (`requiredPermission`) |
| 404 | `NotFound` | `id` is not the session's tenant |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/tenants/ten_.../members" -H "Authorization: Bearer $TOKEN"
```

#### `PUT /v3.0/api/tenants/{id}/members/{userId}`

Change a member's role. Making or unmaking an owner also needs `tenant.transfer`.

Access: permission `members.manage` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | The session's tenant id (`ten_...`) |
| `userId` | path | The member's user id (`usr_...`) |

Request body:

```json
{ "role": "admin" }
```

| Field | Rules |
| --- | --- |
| `role` | `owner`, `admin`, `member`, or `viewer` |

Response `200 OK`, the member:

```json
{
  "userId": "usr_...",
  "email": "grace@example.com",
  "firstName": "Grace",
  "lastName": "Hopper",
  "role": "admin",
  "joinedUtc": "2026-11-18T09:00:00.0000000Z"
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | `role` is not a tenant role |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `members.manage` (`requiredPermission`), or an owner change without `tenant.transfer` |
| 404 | `NotFound` | `id` is not the session's tenant, or `userId` is not a member |
| 409 | `LastOwner` | The change would leave no owner |
| 409 | `Conflict` | A personal tenant |

Example:

```sh
curl -X PUT "http://127.0.0.1:8800/v3.0/api/tenants/ten_.../members/usr_..." \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"role":"admin"}'
```

#### `DELETE /v3.0/api/tenants/{id}/members/{userId}`

Remove a member. Their sessions, credentials, and devices in the tenant end at once. Machines they enrolled stay with the tenant but are refused (`4403`) on their next connect. Removing an owner also needs `tenant.transfer`; to remove yourself, [leave](#post-v30apitenantsidleave).

Access: permission `members.manage` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | The session's tenant id (`ten_...`) |
| `userId` | path | The member's user id (`usr_...`) |

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | `userId` is the caller (`detailCode: "Self"`) |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `members.manage` (`requiredPermission`), or removing an owner without `tenant.transfer` |
| 404 | `NotFound` | `id` is not the session's tenant, or `userId` is not a member |
| 409 | `LastOwner` | The member is the only owner |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/tenants/ten_.../members/usr_..." \
  -H "Authorization: Bearer $TOKEN"
```

#### `GET /v3.0/api/tenants/{id}/members/{userId}/permissions`

A member's role and effective permissions in the session's tenant, in the shape of [`GET /v3.0/api/auth/permissions`](#get-v30apiauthpermissions).

Access: permission `members.read` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | The session's tenant id (`ten_...`) |
| `userId` | path | The member's user id (`usr_...`) |

Response `200 OK`:

```json
{
  "tenantId": "ten_...",
  "tenantName": "Studio",
  "userId": "usr_...",
  "role": "member",
  "permissions": [
    "billing.read",
    "credentials.own",
    "devices.own",
    "machines.enroll",
    "machines.manage.own",
    "machines.read",
    "machines.relay.own",
    "members.read",
    "tenant.read"
  ]
}
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `members.read` (`requiredPermission`) |
| 404 | `NotFound` | `id` is not the session's tenant, or `userId` is not a member |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/tenants/ten_.../members/usr_.../permissions" \
  -H "Authorization: Bearer $TOKEN"
```

### Invitations

#### `GET /v3.0/api/tenants/{id}/invitations`

Invitations of the session's tenant, in every status.

Access: permission `invitations.manage` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | The session's tenant id (`ten_...`) |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of [invitations](#invitation-object):

```json
{
  "items": [
    {
      "id": "inv_...",
      "tenantId": "ten_...",
      "tenantName": "Studio",
      "email": "grace@example.com",
      "role": "member",
      "status": "pending",
      "...": "..."
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 1,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `invitations.manage` (`requiredPermission`) |
| 404 | `NotFound` | `id` is not the session's tenant |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/tenants/ten_.../invitations" -H "Authorization: Bearer $TOKEN"
```

#### `POST /v3.0/api/tenants/{id}/invitations`

Invite someone by email. An email with a link to the dashboard's invitations page is sent; it carries no token, and the invitation is accepted by a user signed in with that email.

A user may send 10 invitations in any 7 days, across all of their tenants (`Invitations.MaxPerUserPerWeek`). Revoked, declined, and expired invitations count, and so do those of tenants since deleted.

Access: permission `invitations.manage` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | The session's tenant id (`ten_...`) |

Request body:

```json
{ "email": "grace@example.com", "role": "member" }
```

| Field | Rules |
| --- | --- |
| `email` | Required, a valid email address |
| `role` | `admin`, `member`, or `viewer`. Default `member` |

Response `201 Created`, the invitation:

```json
{
  "id": "inv_...",
  "tenantId": "ten_...",
  "tenantName": "Studio",
  "email": "grace@example.com",
  "role": "member",
  "status": "pending",
  "invitedByUserId": "usr_...",
  "invitedByEmail": "ada@example.com",
  "expiresUtc": "2026-11-25T09:00:00.0000000Z",
  "acceptedUtc": null,
  "createdUtc": "2026-11-18T09:00:00.0000000Z"
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | `email` is invalid or `role` is not allowed |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `invitations.manage` (`requiredPermission`) |
| 404 | `NotFound` | `id` is not the session's tenant |
| 409 | `Conflict` | A personal tenant, an existing member, or a pending invitation to the same email |
| 429 | `InvitationLimitReached` | The caller has sent as many invitations as allowed in 7 days; `Retry-After` says when the next one is possible |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/tenants/ten_.../invitations" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"email":"grace@example.com","role":"member"}'
```

#### `DELETE /v3.0/api/tenants/{id}/invitations/{invitationId}`

Revoke a pending invitation.

Access: permission `invitations.manage` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | The session's tenant id (`ten_...`) |
| `invitationId` | path | Invitation id (`inv_...`) |

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `invitations.manage` (`requiredPermission`) |
| 404 | `NotFound` | `id` is not the session's tenant, or no pending invitation has that id |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/tenants/ten_.../invitations/inv_..." \
  -H "Authorization: Bearer $TOKEN"
```

#### `GET /v3.0/api/invitations`

Pending invitations sent to the caller's email, in any tenant.

Access: any signed-in caller.

| Parameter | In | Description |
| --- | --- | --- |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of invitations:

```json
{
  "items": [
    {
      "id": "inv_...",
      "tenantId": "ten_...",
      "tenantName": "Studio",
      "email": "grace@example.com",
      "role": "member",
      "status": "pending",
      "...": "..."
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 1,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/invitations" -H "Authorization: Bearer $TOKEN"
```

#### `POST /v3.0/api/invitations/{id}/accept`

Accept an invitation sent to the caller's email. The caller joins the tenant with the invited role; switch to it with [`POST /v3.0/api/auth/tenant`](#post-v30apiauthtenant).

Access: any signed-in caller; sessions only (no API key credentials).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | Invitation id (`inv_...`) |

Response `200 OK`, the joined tenant:

```json
{
  "tenantId": "ten_...",
  "name": "Studio",
  "role": "member",
  "isPersonal": false,
  "joinedUtc": "2026-11-18T09:00:00.0000000Z"
}
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | Called with an API key credential |
| 404 | `NotFound` | Missing, expired, already used, revoked, or sent to another email |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/invitations/inv_.../accept" -H "Authorization: Bearer $TOKEN"
```

#### `POST /v3.0/api/invitations/{id}/decline`

Decline an invitation sent to the caller's email.

Access: any signed-in caller; sessions only (no API key credentials).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | Invitation id (`inv_...`) |

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | Called with an API key credential |
| 404 | `NotFound` | Missing, expired, already used, revoked, or sent to another email |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/invitations/inv_.../decline" -H "Authorization: Bearer $TOKEN"
```

#### Invitation object

`{ "id": "inv_...", "tenantId": "ten_...", "tenantName": "Studio", "email": "grace@example.com", "role": "member", "status": "pending", "invitedByUserId": "usr_...", "invitedByEmail": "ada@example.com", "expiresUtc": "...", "acceptedUtc": null, "createdUtc": "..." }`. `invitedByEmail` is null in the invited user's inbox and when the sender no longer exists. `status` is `pending`, `accepted`, `declined`, `revoked`, or `expired`. An invitation expires after 7 days and can be used once, only by a user signed in with the invited email; anything else is `404`.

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
  "fingerprint": "3b9f0c...64 hex",
  "tenantId": "ten_01JD...",
  "mfaCode": "123456"
}
```

| Field | Rules |
| --- | --- |
| `email`, `password` | Required. The same credentials as login. |
| `machineName` | Required, 1 to 100 characters |
| `hostname`, `os`, `muxVersion` | Optional, at most 200 characters each |
| `tenantId` | The tenant to enroll into, by id or by name. Optional when the user belongs to one tenant; otherwise `409 TenantSelectionRequired`. The machine belongs to the tenant, and its credential works only there. |
| `mfaCode` | Required when the user has MFA on: an authenticator code or a recovery code |
| `fingerprint` | Required, 16 to 128 characters. A stable per-installation value, such as SHA-256 of the machine name and mux config directory. If the same user enrolls the same fingerprint again, the existing machine is kept and its secret is rotated. |

Response:

```json
201
{
  "machineId": "mch_01JD...",
  "machineSecret": "mcs_9tQe...48 characters",
  "machineName": "studio-mac",
  "tenantId": "ten_01JD...",
  "tenantName": "Studio"
}
```

`machineSecret` is returned only here, only once. The tunnel handshake proves possession of it (see `WEBSOCKETS_API.md`). A "new machine connected" security email goes to the user, unless the call re-enrolled an existing fingerprint.

Errors:

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | Missing or invalid fields |
| 401 | `InvalidCredentials` | Wrong email or password |
| 401 | `MfaRequired` | The user has MFA on and `mfaCode` is missing (`InvalidMfaCode` 400 when it is wrong) |
| 403 | `Forbidden` | The user is not a member of `tenantId`, or their role lacks `machines.enroll` |
| 409 | `TenantSelectionRequired` | The user belongs to several tenants and sent no `tenantId` |
| 403 | `EmailNotVerified` | The email address is not verified yet |
| 403 | `AccountDisabled` | The user is disabled |
| 402 | `EntitlementExceeded` | A new machine would exceed the tenant account's `machines.max`. Re-enrolling an existing fingerprint is always allowed. |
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

Authenticated (`machines.read`). Returns a page of the session tenant's machines, whoever enrolled them, online first, then most recently seen, then by name. Members rename, revoke, and delete the machines they enrolled (`machines.manage.own`); owners and admins any machine of the tenant (`machines.manage`). Each machine object's `userId` is the user who enrolled it.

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

Authenticated (`machines.read`). Counts over all of the session tenant's machines, whatever the list's page and filters, for dashboard totals. `total`, `online`, and `offline` count machines that are not revoked; `activeRuns` and `awaitingApproval` add up the last status of online machines.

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

Billing belongs to the session tenant's account: a personal tenant uses the user's own account, and each team tenant has its own. Reading needs `billing.read`; checkout and the portal need `billing.manage` (owners).

### `GET /v3.0/api/billing/plans`

Public, active plans, cheapest first. Anonymous, so a pricing page can call it.

Access: Anonymous.

| Parameter | In | Description |
| --- | --- | --- |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of plans:

```json
{
  "items": [
    {
      "id": "pln_...",
      "code": "free",
      "name": "Free",
      "priceCents": 0,
      "currency": "usd",
      "interval": "month",
      "...": "..."
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 1,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/billing/plans"
```

### `GET /v3.0/api/billing/subscription`

The session tenant's account subscription. `status` is `Trialing`, `Active`, `PastDue`, `Canceled`, or `Expired`.

Access: permission `billing.read` in the session's tenant.

Response `200 OK`, the subscription, or `null` when the account has none:

```json
{
  "id": "sub_...",
  "planId": "pln_...",
  "planCode": "free",
  "status": "Active",
  "provider": "none",
  "currentPeriodEndUtc": null,
  "cancelAtPeriodEnd": false,
  "createdUtc": "2026-11-18T09:00:00.0000000Z"
}
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `billing.read` (`requiredPermission`) |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/billing/subscription" -H "Authorization: Bearer $TOKEN"
```

### `GET /v3.0/api/billing/entitlements`

The session tenant's account entitlements: every active subscription merged with the account's administrator overrides. Features are checked by key, never by plan name.

Access: permission `billing.read` in the session's tenant.

Response `200 OK`:

```json
{
  "accountId": "acct_...",
  "planCode": "free",
  "features": [
    {
      "key": "web.access",
      "enabled": true,
      "limit": null
    },
    {
      "key": "mobile.access",
      "enabled": true,
      "limit": null
    },
    {
      "key": "machines.max",
      "enabled": true,
      "limit": null
    },
    {
      "key": "relay.concurrentStreams.max",
      "enabled": true,
      "limit": null
    }
  ]
}
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `billing.read` (`requiredPermission`) |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/billing/entitlements" -H "Authorization: Bearer $TOKEN"
```

### `POST /v3.0/api/billing/checkout`

Start a checkout for a plan with the billing provider and return its URL.

Access: permission `billing.manage` in the session's tenant; sessions only (no API key credentials).

Request body:

```json
{ "planCode": "pro" }
```

Response `200 OK`:

```json
{ "url": "https://billing.example.com/checkout/..." }
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | The body is not valid JSON, or a field is invalid |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `billing.manage` (`requiredPermission`), or called with an API key credential |
| 404 | `NotFound` | No plan has that `planCode` |
| 501 | `NotImplemented` | No billing provider is configured |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/billing/checkout" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"planCode":"pro"}'
```

### `POST /v3.0/api/billing/portal`

Open the billing provider's customer portal and return its URL.

Access: permission `billing.manage` in the session's tenant; sessions only (no API key credentials).

Response `200 OK`:

```json
{ "url": "https://billing.example.com/portal/..." }
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `billing.manage` (`requiredPermission`), or called with an API key credential |
| 501 | `NotImplemented` | No billing provider is configured |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/billing/portal" -H "Authorization: Bearer $TOKEN"
```

### `POST /v3.0/api/billing/webhooks/{provider}`

Called by the billing provider, not by clients. The body is the provider's own payload and is verified with the provider's signature header.

Access: Anonymous; verified by the provider's signature.

| Parameter | In | Description |
| --- | --- | --- |
| `provider` | path | The configured billing provider's name |

Request body:

```json
{ ...provider payload... }
```

Response `200 OK`:

```json
{ "accepted": true }
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | The signature or payload is rejected |
| 404 | `NotFound` | `provider` is not the configured billing provider |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/billing/webhooks/example" \
  -H "Content-Type: application/json" -H "<provider signature header>: ..." -d @payload.json
```

### Plan, subscription, and entitlements objects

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

Authenticated, by cookie, bearer, or API key credential. Relays the request to the machine's local mux API through its tunnel. Needs `machines.relay.own` for a machine the caller enrolled and `machines.relay.any` for any other machine of the tenant (`403 Forbidden` otherwise).

The path after `/m/{machineId}` is the machine-local path: `GET /m/mch_x/v3.0/api/sessions` reaches the machine's `GET /v3.0/api/sessions`, and `GET /m/mch_x/dashboard` returns that machine's own mux dashboard, rendered to call back through the relay. Under the parity rule the response is exactly what the machine returned. Streamed responses, such as the server-sent events from `POST /m/{id}/v3.0/api/chat/stream`, are flushed to the client as they arrive.

Before relaying, Mux Cloud:

1. Authenticates the user. The Origin check applies to cookie requests that change state.
2. Loads the machine in the session's tenant and checks the relay permission. A missing machine, or another tenant's, is `404 NotFound`.
3. Checks the `web.access` entitlement (cookie requests) or `mobile.access` (bearer requests). Failure is `402 EntitlementExceeded`.
4. Checks that the machine is online. Offline is `503 MachineOffline`.
5. Checks the body size against `maxRequestBodyBytes` (default 8 MiB). Too large is `413 BodyTooLarge`.
6. Checks the tunnel's concurrent stream limit. Full is `503 TooManyStreams`.

Header handling is described in `WEBSOCKETS_API.md` section 1.9. In short: cloud cookies and credentials are removed, and the machine adds its own local API key. HTML responses get `Content-Security-Policy: frame-ancestors 'self'` so the relayed dashboard can be framed by the cloud dashboard and by nothing else.

A response that has not started within 30 seconds is `504 Timeout`. If the client disconnects, the machine is told to cancel.

Request history records method, path template (`/m/{machineId}/...`), status, duration, and sizes for relay routes, but never their bodies.

---

## Devices

Push devices for the mobile app. All routes are authenticated (`devices.own`) and scoped to the session's tenant and the current user; a device receives pushes for machines of that tenant the user can relay to. The Expo push token is stored but never returned.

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

Every admin route requires `system.admin`, held by users with `isAdmin: true`. Anyone else gets `403 Forbidden` with `requiredPermission: "system.admin"`.

### User object

The admin routes and `GET /v3.0/api/account` return this shape:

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
  "createdUtc": "2026-11-17T18:00:00.0000000Z",
  "locale": "en",
  "signupIp": "203.0.113.9"
}
```

`active: false` means the user cannot sign in and their machines cannot connect. `lastLoginUtc` is omitted until the first sign in. `locale` is the language of the user's email (see signup). `signupIp` is the IP address the user signed up from, omitted when unknown (users created by the server, and users who signed up before 3.1.1 whose audit record is gone).

### Entitlement override

The override routes return these; `limit` and `expiresUtc` are always present:

```json
{ "id": "eno_...", "accountId": "acct_...", "featureKey": "machines.max", "limit": null, "reason": "comp", "expiresUtc": null, "createdUtc": "2026-11-18T09:00:00.0000000Z" }
```

### `GET /v3.0/api/admin/stats`

Service counters for the administrator overview.

Access: Mux Cloud administrators (`system.admin`).

Response `200 OK`:

```json
{
  "users": 12,
  "machines": 30,
  "onlineMachines": 18,
  "liveConnections": 18,
  "relayStreams": 4,
  "eventSubscribers": 7
}
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/admin/stats" -H "Authorization: Bearer $TOKEN"
```

### `GET /v3.0/api/admin/users`

Every user, across tenants.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `email` | query | Email contains (case-insensitive) |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of [users](#user-object):

```json
{
  "items": [
    {
      "id": "usr_...",
      "email": "ada@example.com",
      "firstName": "Ada",
      "lastName": "Lovelace",
      "emailVerified": true,
      "isAdmin": false,
      "...": "..."
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 12,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/admin/users?email=example.com&pageSize=50" \
  -H "Authorization: Bearer $TOKEN"
```

### `GET /v3.0/api/admin/users/{id}`

Read any user.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | User id (`usr_...`) |

Response `200 OK`, the [user](#user-object):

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
  "lastLoginUtc": "2026-11-18T10:15:00.0000000Z",
  "createdUtc": "2026-11-18T09:00:00.0000000Z",
  "locale": "en"
}
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 404 | `NotFound` | No user has that id |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/admin/users/usr_..." -H "Authorization: Bearer $TOKEN"
```

### `PUT /v3.0/api/admin/users/{id}`

Update a user. Each field is optional. Disabling a user (`active: false`) revokes their sessions and closes their machines' tunnels.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | User id (`usr_...`) |

Request body:

```json
{ "active": true, "isAdmin": false, "emailVerified": true, "firstName": "Ada", "lastName": "Lovelace" }
```

Response `200 OK`, the updated [user](#user-object):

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
  "lastLoginUtc": "2026-11-18T10:15:00.0000000Z",
  "createdUtc": "2026-11-18T09:00:00.0000000Z",
  "locale": "en"
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A name is too long |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 404 | `NotFound` | No user has that id |
| 409 | `Conflict` | Disabling or demoting the protected seed administrator |

Example:

```sh
curl -X PUT "http://127.0.0.1:8800/v3.0/api/admin/users/usr_..." \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"active":true,"isAdmin":false,"emailVerified":true,"firstName":"Ada","lastName":"Lovelace"}'
```

### `DELETE /v3.0/api/admin/users/{id}`

Delete a user and their account, as [`DELETE /v3.0/api/account`](#delete-v30apiaccount) does.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | User id (`usr_...`) |

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 404 | `NotFound` | No user has that id |
| 409 | `Conflict` | The protected seed administrator |
| 409 | `LastOwner` | The user is the only owner of a team tenant |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/admin/users/usr_..." -H "Authorization: Bearer $TOKEN"
```

### `PUT /v3.0/api/admin/users/{id}/password`

Set a user's password (the same length rules as signup) without sending an email. All of the user's sessions and refresh tokens are revoked; when administrators set their own password, the calling session stays signed in. Audited as `admin.user.password.set`.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | User id (`usr_...`) |

Request body:

```json
{ "password": "another long password" }
```

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | `password` is too short |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 404 | `NotFound` | No user has that id |

Example:

```sh
curl -X PUT "http://127.0.0.1:8800/v3.0/api/admin/users/usr_.../password" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"password":"another long password"}'
```

### `POST /v3.0/api/admin/users/{id}/password-reset`

Email the user the standard password reset link (valid one hour). Nothing else changes. Audited as `admin.user.password.reset`.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | User id (`usr_...`) |

Response `202 Accepted`:

```json
{ "accepted": true }
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 404 | `NotFound` | No user has that id |
| 409 | `Conflict` | The user is disabled |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/admin/users/usr_.../password-reset" \
  -H "Authorization: Bearer $TOKEN"
```

### `DELETE /v3.0/api/admin/users/{id}/mfa`

Turn a user's MFA off, for a lost authenticator. Audited as `admin.user.mfa.reset`.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | User id (`usr_...`) |

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 404 | `NotFound` | No user has that id |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/admin/users/usr_.../mfa" -H "Authorization: Bearer $TOKEN"
```

### `GET /v3.0/api/admin/credentials`

API key credentials of every tenant.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `tenantId` | query | Tenant id |
| `userId` | query | Owning user id |
| `includeRevoked` | query | `true` to include revoked credentials. Default `false` |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of credentials:

```json
{
  "items": [
    {
      "id": "crd_...",
      "tenantId": "ten_...",
      "userId": "usr_...",
      "name": "ci",
      "accessKey": "access_...",
      "secretLast4": "Xa9Q",
      "...": "..."
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 1,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/admin/credentials?tenantId=ten_...&includeRevoked=true" \
  -H "Authorization: Bearer $TOKEN"
```

### `DELETE /v3.0/api/admin/credentials/{id}`

Revoke any credential.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | Credential id (`crd_...`) |

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 404 | `NotFound` | Missing or already revoked |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/admin/credentials/crd_..." -H "Authorization: Bearer $TOKEN"
```

### `GET /v3.0/api/admin/machines`

Machines of every tenant. Filters apply before paging.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `online` | query | `true` for machines connected now, `false` for the others |
| `name` | query | Name contains (case-insensitive) |
| `userId` | query | Enrolling user id |
| `includeRevoked` | query | `true` to include revoked machines. Default `false` |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of [machines](#get-v30apimachines):

```json
{
  "items": [
    {
      "id": "mch_...",
      "name": "studio",
      "hostname": "studio.lan",
      "os": "macOS 15.2",
      "muxVersion": "3.0.0",
      "protocolVersion": 3,
      "...": "..."
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 30,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/admin/machines?online=true&name=studio" -H "Authorization: Bearer $TOKEN"
```

### `GET /v3.0/api/admin/plans`

Every plan, including inactive and private ones.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of plans:

```json
{
  "items": [
    {
      "id": "pln_...",
      "code": "pro",
      "name": "Pro",
      "priceCents": 900,
      "currency": "usd",
      "interval": "month",
      "...": "..."
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 3,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/admin/plans" -H "Authorization: Bearer $TOKEN"
```

### `POST /v3.0/api/admin/plans`

Create a plan.

Access: Mux Cloud administrators (`system.admin`).

Request body:

```json
{
  "code": "pro",
  "name": "Pro",
  "priceCents": 900,
  "currency": "usd",
  "interval": "month",
  "active": true,
  "public": true,
  "features": [
    {
      "key": "machines.max",
      "limit": 10
    },
    {
      "key": "web.access",
      "limit": null
    }
  ]
}
```

| Field | Rules |
| --- | --- |
| `code` | Required, 1 to 64 characters, unique |
| `name` | Required, 1 to 100 characters |
| `priceCents` | 0 or more |
| `currency` | ISO 4217 code, default `usd` |
| `interval` | `month` or `year` |
| `active` | Offered to new subscriptions |
| `public` | Listed by `GET /v3.0/api/billing/plans` |
| `features` | Each `key` once, from `web.access`, `mobile.access`, `machines.max`, `relay.concurrentStreams.max`. `limit`: null for unlimited, 0 for disabled, or a cap |

Response `201 Created`, the plan:

```json
{
  "id": "pln_...",
  "code": "pro",
  "name": "Pro",
  "priceCents": 900,
  "currency": "usd",
  "interval": "month",
  "active": true,
  "public": true,
  "features": [
    {
      "key": "machines.max",
      "limit": 10
    },
    {
      "key": "web.access",
      "limit": null
    }
  ]
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A field breaks the rules above |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 409 | `Conflict` | A plan with that `code` exists |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/admin/plans" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"code":"pro","name":"Pro","priceCents":900,"currency":"usd","interval":"month","active":true,"public":true,"features":[{"key":"machines.max","limit":10},{"key":"web.access","limit":null}]}'
```

### `PUT /v3.0/api/admin/plans/{id}`

Update a plan. The body is the same as [create](#post-v30apiadminplans); the features are replaced.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | Plan id (`pln_...`) |

Request body:

```json
{
  "code": "pro",
  "name": "Pro",
  "priceCents": 1200,
  "currency": "usd",
  "interval": "month",
  "active": true,
  "public": true,
  "features": [
    {
      "key": "machines.max",
      "limit": 20
    }
  ]
}
```

Response `200 OK`, the plan:

```json
{
  "id": "pln_...",
  "code": "pro",
  "name": "Pro",
  "priceCents": 1200,
  "currency": "usd",
  "interval": "month",
  "active": true,
  "public": true,
  "features": [
    {
      "key": "machines.max",
      "limit": 20
    }
  ]
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A field breaks the create rules |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 404 | `NotFound` | No plan has that id |

Example:

```sh
curl -X PUT "http://127.0.0.1:8800/v3.0/api/admin/plans/pln_..." \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"code":"pro","name":"Pro","priceCents":1200,"currency":"usd","interval":"month","active":true,"public":true,"features":[{"key":"machines.max","limit":20}]}'
```

### `GET /v3.0/api/admin/accounts/{accountId}/overrides`

Entitlement overrides of an account.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `accountId` | path | Account id (`acct_...`) |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of [overrides](#entitlement-override):

```json
{
  "items": [
    {
      "id": "eno_...",
      "accountId": "acct_...",
      "featureKey": "machines.max",
      "limit": null,
      "reason": "comp",
      "expiresUtc": null,
      "createdUtc": "2026-11-18T09:00:00.0000000Z"
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 1,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 404 | `NotFound` | No account has that id |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/admin/accounts/acct_.../overrides" -H "Authorization: Bearer $TOKEN"
```

### `POST /v3.0/api/admin/accounts/{accountId}/overrides`

Grant or restrict a feature for one account, on top of its plans.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `accountId` | path | Account id (`acct_...`) |

Request body:

```json
{ "featureKey": "machines.max", "limit": null, "reason": "comp", "expiresUtc": null }
```

| Field | Rules |
| --- | --- |
| `featureKey` | Required: `web.access`, `mobile.access`, `machines.max`, or `relay.concurrentStreams.max` |
| `limit` | null for unlimited, 0 for disabled, or a cap |
| `reason` | Free text for the audit trail |
| `expiresUtc` | Optional end time, or null for none |

Response `201 Created`, the override:

```json
{
  "id": "eno_...",
  "accountId": "acct_...",
  "featureKey": "machines.max",
  "limit": null,
  "reason": "comp",
  "expiresUtc": null,
  "createdUtc": "2026-11-18T09:00:00.0000000Z"
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | `featureKey` is not a feature key |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 404 | `NotFound` | No account has that id |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/admin/accounts/acct_.../overrides" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"featureKey":"machines.max","limit":null,"reason":"comp","expiresUtc":null}'
```

### `DELETE /v3.0/api/admin/accounts/{accountId}/overrides/{id}`

Delete an override.

Access: Mux Cloud administrators (`system.admin`).

| Parameter | In | Description |
| --- | --- | --- |
| `accountId` | path | Account id (`acct_...`) |
| `id` | path | Override id (`eno_...`) |

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 404 | `NotFound` | No override with that id belongs to the account |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/admin/accounts/acct_.../overrides/eno_..." \
  -H "Authorization: Bearer $TOKEN"
```

### `POST /v3.0/api/admin/email/test`

Send the administrator test email through the configured provider. `accepted` is false when the provider refused it or email is disabled.

Access: Mux Cloud administrators (`system.admin`).

Request body:

```json
{ "to": "ops@example.com" }
```

Response `202 Accepted`:

```json
{ "accepted": true }
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | `to` is missing (`detailCode: "Required"`) |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/admin/email/test" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"to":"ops@example.com"}'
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

#### `GET /v3.0/api/admin/settings`

The saved server settings, with secrets shown as `"(set)"` or `"(not set)"`, plus field metadata and status. See [Runtime settings](#runtime-settings).

Access: Mux Cloud administrators (`system.admin`).

Response `200 OK`:

```json
{
  "settings": {
    "server": {
      "publicUrl": "https://app.usemux.ai",
      "...": "..."
    },
    "auth": {
      "signingKey": "(set)",
      "accessTokenMinutes": 60,
      "...": "..."
    },
    "...": {}
  },
  "environmentOverrides": [
    "Database.Password"
  ],
  "fields": [
    {
      "path": "auth.accessTokenMinutes",
      "...": "..."
    }
  ],
  "pendingRestart": [],
  "writable": true,
  "restartAvailable": true,
  "changed": []
}
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/admin/settings" -H "Authorization: Bearer $TOKEN"
```

#### `GET /v3.0/api/admin/settings/fields`

Field metadata only. See [Runtime settings](#runtime-settings) for the field object.

Access: Mux Cloud administrators (`system.admin`).

Response `200 OK`, an array of field objects:

```json
[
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
]
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/admin/settings/fields" -H "Authorization: Bearer $TOKEN"
```

#### `PUT /v3.0/api/admin/settings`

Change settings: any subset of sections and fields, in the shape of `settings`. The rules (secrets, environment overrides, live and restart fields) are in [Runtime settings](#runtime-settings). Audited as `admin.settings.update`; the body is never captured in request history.

Access: Mux Cloud administrators (`system.admin`).

Request body:

```json
{ "auth": { "accessTokenMinutes": 30 }, "push": { "enabled": false } }
```

Response `200 OK`, the saved settings, with the changed paths in `changed`:

```json
{
  "settings": {
    "server": {
      "publicUrl": "https://app.usemux.ai",
      "...": "..."
    },
    "auth": {
      "signingKey": "(set)",
      "accessTokenMinutes": 60,
      "...": "..."
    },
    "...": {}
  },
  "environmentOverrides": [
    "Database.Password"
  ],
  "fields": [
    {
      "path": "auth.accessTokenMinutes",
      "...": "..."
    }
  ],
  "pendingRestart": [],
  "writable": true,
  "restartAvailable": true,
  "changed": [
    "auth.accessTokenMinutes",
    "push.enabled"
  ]
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `ValidationFailed` | One or more fields are invalid; `errors` has one entry per field and nothing changes |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 409 | `SettingsNotWritable` | The settings file is missing or read only |

Example:

```sh
curl -X PUT "http://127.0.0.1:8800/v3.0/api/admin/settings" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"auth":{"accessTokenMinutes":30},"push":{"enabled":false}}'
```

#### `POST /v3.0/api/admin/restart`

Restart the server: it answers, drains machine tunnels (machines reconnect after `tunnel.drainRetryAfterSeconds`), and exits with code 75 so its supervisor starts it again. Audited as `admin.restart`.

Access: Mux Cloud administrators (`system.admin`).

Response `202 Accepted`:

```json
{ "accepted": true }
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller is not an administrator (`requiredPermission: "system.admin"`) |
| 409 | `RestartUnavailable` | The host cannot restart the process |

Example:

```sh
curl -X POST "http://127.0.0.1:8800/v3.0/api/admin/restart" -H "Authorization: Bearer $TOKEN"
```
### Audit

Audit records are tenant-scoped. Reading needs `audit.read` (owners and admins) and deleting `audit.delete` (owners), in the session's tenant only (`403 Forbidden` for another `tenantId`, `404 NotFound` for another tenant's record). A system administrator sees and deletes across every tenant, or one with `tenantId`; each such read is audited as `authz.bypass`. (Removed in 3.0.0: `GET /v3.0/api/admin/audit`.)

#### `GET /v3.0/api/audit`

Audit records of the session's tenant, newest first. A system administrator sees every tenant, or one with `tenantId`, and each such read is itself audited as `authz.bypass`.

Access: permission `audit.read` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `tenantId` | query | Tenant id. System administrators only; anyone else may give only the session's tenant |
| `eventType` | query | Event type, for example `auth.login` or `authorization.denied` |
| `result` | query | `success`, `failure`, or `denied` |
| `userId` | query | Acting user id |
| `sourceIp` | query | Source IP address |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of [audit records](#audit-record):

```json
{
  "items": [
    {
      "id": "aud_...",
      "eventType": "auth.login",
      "result": "success",
      "reason": "",
      "userId": "usr_...",
      "tenantId": "ten_...",
      "...": "..."
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 42,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `audit.read` (`requiredPermission`), or `tenantId` names another tenant and the caller is not a system administrator |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/audit?eventType=authorization.denied&fromUtc=2026-11-18T00:00:00Z" \
  -H "Authorization: Bearer $TOKEN"
```

#### `GET /v3.0/api/audit/{id}`

Read one audit record.

Access: permission `audit.read` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | Audit record id (`aud_...`) |

Response `200 OK`, the [audit record](#audit-record):

```json
{
  "id": "aud_...",
  "eventType": "auth.login",
  "result": "success",
  "reason": "",
  "userId": "usr_...",
  "tenantId": "ten_...",
  "principal": "ada@example.com",
  "resourceType": "session",
  "resourceId": "ses_...",
  "sourceIp": "203.0.113.7",
  "requestId": "req_...",
  "message": "Signed in.",
  "correlationId": "",
  "traceId": "",
  "authScheme": "",
  "principalType": "User",
  "sessionId": "ses_...",
  "method": "",
  "path": "",
  "requestType": "AuthLogin",
  "authnResult": "",
  "authzResult": "",
  "requiredPermission": "",
  "statusCode": 0,
  "createdUtc": "2026-11-18T09:00:00.0000000Z"
}
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `audit.read` (`requiredPermission`) |
| 404 | `NotFound` | Missing, or in another tenant |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/audit/aud_..." -H "Authorization: Bearer $TOKEN"
```

#### `DELETE /v3.0/api/audit/{id}`

Delete one audit record.

Access: permission `audit.delete` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | Audit record id (`aud_...`) |

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `audit.delete` (`requiredPermission`) |
| 404 | `NotFound` | Missing, or in another tenant |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/audit/aud_..." -H "Authorization: Bearer $TOKEN"
```

#### `DELETE /v3.0/api/audit`

Delete every record matching the filters. At least one filter (including `fromUtc` or `toUtc`) is required.

Access: permission `audit.delete` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `tenantId` | query | Tenant id. System administrators only; anyone else may give only the session's tenant |
| `eventType` | query | Event type, for example `auth.login` or `authorization.denied` |
| `result` | query | `success`, `failure`, or `denied` |
| `userId` | query | Acting user id |
| `sourceIp` | query | Source IP address |
| `fromUtc` | query | Created at or after (ISO 8601) |
| `toUtc` | query | Created before (ISO 8601) |

Response `200 OK`:

```json
{ "deletedCount": 42 }
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | No filter was given, or a filter is malformed |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `audit.delete` (`requiredPermission`), or `tenantId` names another tenant and the caller is not a system administrator |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/audit?eventType=authorization.denied&toUtc=2026-11-01T00:00:00Z" \
  -H "Authorization: Bearer $TOKEN"
```

#### Audit record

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
  "requestType": "AdminStats",
  "authnResult": "Success",
  "authzResult": "DeniedImplicit",
  "requiredPermission": "system.admin",
  "statusCode": 403,
  "createdUtc": "2026-11-18T09:00:00.0000000Z"
}
```

`principal` is the acting user's email when known, the user identifier when the user no longer exists, `administrator` when an administrator outside the caller's tenant acted, and `system` when no user was involved. `result` is `success`, `failure`, or `denied`. The request fields (`method` through `statusCode`) are filled for denial records and empty (`0` for `statusCode`) otherwise. `requestType` is the operation name from [Operation scopes](#operation-scopes). `authzResult` is `DeniedImplicit`, `DeniedExplicit` (a role denies the permission), `NotFound`, or `Bypass`. `principalType` is `User`, `Administrator`, `Credential`, or `Anonymous`; `authnResult` is `Success`, `Invalid` (a credential was sent but rejected), or `NotFound` (none was sent).

### Request history

Request history is tenant-scoped the same way as audit: `requests.read` to see and summarize and `requests.delete` to delete, in the session's tenant only; a system administrator sees every tenant, or one with `tenantId`. Bodies are never captured for relay routes.

#### `GET /v3.0/api/request-history`

Recorded API requests of the session's tenant, newest first, without headers or bodies. A system administrator sees every tenant, or one with `tenantId`.

Access: permission `requests.read` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `tenantId` | query | Tenant id. System administrators only |
| `method` | query | HTTP method, for example `GET` |
| `statusCode` | query | Exact status code |
| `statusMin` | query | Lowest status code, inclusive |
| `statusMax` | query | Highest status code, inclusive |
| `failed` | query | `true` for status 400 and above, `false` for below |
| `minDurationMs` | query | Shortest duration in milliseconds, inclusive |
| `maxDurationMs` | query | Longest duration in milliseconds, inclusive |
| `requestId` | query | The `X-Request-Id` the request was answered with |
| `pathContains` | query | Path contains |
| `userId` | query | Calling user id |
| `pageNumber`, `pageSize`, `sortBy`, `sortDir`, `fromUtc`, `toUtc` | query | The [list parameters](#lists) |

Response `200 OK`, a page of [request history entries](#request-history-entry):

```json
{
  "items": [
    {
      "id": "req_...",
      "tenantId": "ten_...",
      "userId": "usr_...",
      "method": "GET",
      "path": "/v3.0/api/machines",
      "pathTemplate": "/v3.0/api/machines",
      "...": "..."
    }
  ],
  "pageNumber": 1,
  "pageSize": 25,
  "totalCount": 248,
  "totalPages": 1
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A query parameter is malformed, or `sortBy` is not in the sort list |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `requests.read` (`requiredPermission`) |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/request-history?failed=true&pathContains=/machines" \
  -H "Authorization: Bearer $TOKEN"
```

#### `GET /v3.0/api/request-history/summary`

Counts and average duration over a time range, in buckets, counted in the database. Empty buckets are filled in; at most 2000 buckets are returned. Accepts the list filters above.

Access: permission `requests.read` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `fromUtc` | query | Required. Range start (ISO 8601), inclusive |
| `toUtc` | query | Required. Range end, exclusive; after `fromUtc` |
| `bucketMinutes` | query | Required. Bucket width in minutes, 1 or more |

Response `200 OK`:

```json
{
  "totalCount": 248,
  "totalSuccess": 240,
  "totalFailure": 8,
  "averageDurationMs": 4.2,
  "buckets": [
    {
      "bucketStartUtc": "2026-11-18T00:00:00.0000000Z",
      "bucketEndUtc": "2026-11-18T01:00:00.0000000Z",
      "successCount": 10,
      "failureCount": 1,
      "averageDurationMs": 3.9
    }
  ]
}
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | `fromUtc`, `toUtc`, or `bucketMinutes` is missing or invalid, or `toUtc` is not after `fromUtc` |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `requests.read` (`requiredPermission`) |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/request-history/summary?fromUtc=2026-11-18T00:00:00Z&toUtc=2026-11-19T00:00:00Z&bucketMinutes=60" \
  -H "Authorization: Bearer $TOKEN"
```

#### `GET /v3.0/api/request-history/{id}`

One entry with its headers (credentials redacted) and, for non-relay routes, the captured (truncated, redacted) bodies.

Access: permission `requests.read` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | Request id (`req_...`), equal to the request's `X-Request-Id` |

Response `200 OK`:

```json
{
  "id": "req_...",
  "tenantId": "ten_...",
  "userId": "usr_...",
  "method": "GET",
  "path": "/v3.0/api/machines",
  "pathTemplate": "/v3.0/api/machines",
  "statusCode": 200,
  "durationMs": 3.41,
  "requestBytes": 0,
  "responseBytes": 812,
  "sourceIp": "203.0.113.7",
  "userAgent": "Mozilla/5.0 ...",
  "isRelay": false,
  "requestHeaders": {
    "Accept": "application/json",
    "Authorization": "(redacted)"
  },
  "responseHeaders": {
    "Content-Type": "application/json",
    "X-Request-Id": "req_..."
  },
  "requestBodyTruncated": false,
  "responseBodyTruncated": false,
  "createdUtc": "2026-11-18T09:00:00.0000000Z",
  "requestBody": "",
  "responseBody": "{\"items\":[...]}"
}
```

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `requests.read` (`requiredPermission`) |
| 404 | `NotFound` | Missing, or in another tenant |

Example:

```sh
curl "http://127.0.0.1:8800/v3.0/api/request-history/req_..." -H "Authorization: Bearer $TOKEN"
```

#### `DELETE /v3.0/api/request-history/{id}`

Delete one entry.

Access: permission `requests.delete` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| `id` | path | Request id (`req_...`) |

Response `204 No content`, with no body.

| Status | Code | When |
| --- | --- | --- |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `requests.delete` (`requiredPermission`) |
| 404 | `NotFound` | Missing, or in another tenant |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/request-history/req_..." -H "Authorization: Bearer $TOKEN"
```

#### `DELETE /v3.0/api/request-history`

Delete every entry matching the filters of [the list](#get-v30apirequest-history), plus `fromUtc` and `toUtc`.

Access: permission `requests.delete` in the session's tenant.

| Parameter | In | Description |
| --- | --- | --- |
| filters | query | The list filters, `fromUtc`, and `toUtc` |

Response `200 OK`:

```json
{ "deletedCount": 42 }
```

| Status | Code | When |
| --- | --- | --- |
| 400 | `BadRequest` | A filter is malformed |
| 401 | `Unauthorized` | Not signed in, or the token or credential is not valid |
| 403 | `Forbidden` | The caller lacks `requests.delete` (`requiredPermission`) |

Example:

```sh
curl -X DELETE "http://127.0.0.1:8800/v3.0/api/request-history?statusCode=404&toUtc=2026-11-01T00:00:00Z" \
  -H "Authorization: Bearer $TOKEN"
```

#### Request history entry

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

---

## API documents

### `GET /openapi.json`

The OpenAPI 3 document for every REST operation: operation ids (the names in [Operation scopes](#operation-scopes)), path and query parameters, request bodies, responses, and the component schemas. The dashboard's API Explorer and the documentation parity test read it.

Access: Anonymous.

Response `200 OK`, the OpenAPI document (abridged):

```json
{
  "openapi": "3.0.3",
  "info": {
    "title": "Mux Cloud",
    "version": "3.0.0"
  },
  "paths": {
    "/v3.0/api/health": {
      "get": {
        "operationId": "HealthRead",
        "summary": "Health check",
        "...": "..."
      }
    },
    "...": {}
  },
  "components": {
    "schemas": {
      "HealthResponse": {
        "type": "object",
        "...": "..."
      },
      "...": {}
    }
  }
}
```

Example:

```sh
curl "http://127.0.0.1:8800/openapi.json"
```

### `GET /swagger`

A browser UI (Swagger UI) over `GET /openapi.json`.

Access: Anonymous.

Response `200 OK`, an HTML page (`Content-Type: text/html`):

```html
<!DOCTYPE html>
<html>...Swagger UI...</html>
```

Example:

```sh
curl "http://127.0.0.1:8800/swagger"
```
---

## Operation scopes

Every operation the server performs has a request type, used in audit records (`requestType`) and denial errors. `Access` is `Anonymous` (no caller), `Authenticated` (any signed-in caller, in their session's tenant), `Tenant` (the permission in the session's tenant), `System` (`system.admin`), or `Machine` (a machine's tunnel credential). "Sessions only" operations refuse API key credentials. `EVENT` rows are delivered on `/v3.0/events` only to subscribers with the permission, and `TUNNEL` rows are the tunnel messages (see WEBSOCKETS_API.md).

| Operation | Method and path | Access | Permission | Sessions only |
| --- | --- | --- | --- | --- |
| `HealthRead` | `GET /v3.0/api/health` | Anonymous |  |  |
| `AuthSignupOptions` | `GET /v3.0/api/auth/signup` | Anonymous |  |  |
| `AuthSignup` | `POST /v3.0/api/auth/signup` | Anonymous |  |  |
| `AuthVerify` | `POST /v3.0/api/auth/verify` | Anonymous |  |  |
| `AuthVerifyResend` | `POST /v3.0/api/auth/verify/resend` | Anonymous |  |  |
| `AuthLogin` | `POST /v3.0/api/auth/login` | Anonymous |  |  |
| `AuthLoginMfa` | `POST /v3.0/api/auth/login/mfa` | Anonymous |  |  |
| `AuthTenant` | `POST /v3.0/api/auth/tenant` | Anonymous |  |  |
| `AuthRefresh` | `POST /v3.0/api/auth/refresh` | Anonymous |  |  |
| `AuthLogout` | `POST /v3.0/api/auth/logout` | Authenticated |  | yes |
| `AuthPasswordForgot` | `POST /v3.0/api/auth/password/forgot` | Anonymous |  |  |
| `AuthPasswordReset` | `POST /v3.0/api/auth/password/reset` | Anonymous |  |  |
| `AuthMe` | `GET /v3.0/api/auth/me` | Authenticated |  |  |
| `AuthPermissions` | `GET /v3.0/api/auth/permissions` | Authenticated |  |  |
| `AccountRead` | `GET /v3.0/api/account` | Authenticated |  |  |
| `AccountUpdate` | `PUT /v3.0/api/account` | Authenticated |  | yes |
| `AccountDelete` | `DELETE /v3.0/api/account` | Authenticated |  | yes |
| `AccountPassword` | `POST /v3.0/api/account/password` | Authenticated |  | yes |
| `AccountSessionList` | `GET /v3.0/api/account/sessions` | Authenticated |  | yes |
| `AccountSessionRevoke` | `DELETE /v3.0/api/account/sessions/{id}` | Authenticated |  | yes |
| `MfaStatus` | `GET /v3.0/api/account/mfa` | Authenticated |  | yes |
| `MfaEnroll` | `POST /v3.0/api/account/mfa/enroll` | Authenticated |  | yes |
| `MfaConfirm` | `POST /v3.0/api/account/mfa/confirm` | Authenticated |  | yes |
| `MfaRecoveryCodes` | `POST /v3.0/api/account/mfa/recovery-codes` | Authenticated |  | yes |
| `MfaDisable` | `POST /v3.0/api/account/mfa/disable` | Authenticated |  | yes |
| `CredentialCreate` | `POST /v3.0/api/account/credentials` | Tenant | `credentials.own` | yes |
| `CredentialList` | `GET /v3.0/api/account/credentials` | Tenant | `credentials.own` |  |
| `CredentialRead` | `GET /v3.0/api/account/credentials/{id}` | Tenant | `credentials.own` |  |
| `CredentialRevoke` | `DELETE /v3.0/api/account/credentials/{id}` | Tenant | `credentials.own` |  |
| `TenantList` | `GET /v3.0/api/tenants` | Authenticated |  |  |
| `TenantCreate` | `POST /v3.0/api/tenants` | Authenticated |  | yes |
| `TenantRead` | `GET /v3.0/api/tenants/{id}` | Tenant | `tenant.read` |  |
| `TenantUpdate` | `PUT /v3.0/api/tenants/{id}` | Tenant | `tenant.manage` |  |
| `TenantDelete` | `DELETE /v3.0/api/tenants/{id}` | Tenant | `tenant.delete` | yes |
| `TenantTransfer` | `POST /v3.0/api/tenants/{id}/transfer` | Tenant | `tenant.transfer` | yes |
| `TenantLeave` | `POST /v3.0/api/tenants/{id}/leave` | Tenant | `tenant.read` | yes |
| `MemberList` | `GET /v3.0/api/tenants/{id}/members` | Tenant | `members.read` |  |
| `MemberUpdate` | `PUT /v3.0/api/tenants/{id}/members/{userId}` | Tenant | `members.manage` |  |
| `MemberRemove` | `DELETE /v3.0/api/tenants/{id}/members/{userId}` | Tenant | `members.manage` |  |
| `MemberPermissions` | `GET /v3.0/api/tenants/{id}/members/{userId}/permissions` | Tenant | `members.read` |  |
| `InvitationList` | `GET /v3.0/api/tenants/{id}/invitations` | Tenant | `invitations.manage` |  |
| `InvitationCreate` | `POST /v3.0/api/tenants/{id}/invitations` | Tenant | `invitations.manage` |  |
| `InvitationRevoke` | `DELETE /v3.0/api/tenants/{id}/invitations/{invitationId}` | Tenant | `invitations.manage` |  |
| `InboxList` | `GET /v3.0/api/invitations` | Authenticated |  |  |
| `InboxAccept` | `POST /v3.0/api/invitations/{id}/accept` | Authenticated |  | yes |
| `InboxDecline` | `POST /v3.0/api/invitations/{id}/decline` | Authenticated |  | yes |
| `RoleList` | `GET /v3.0/api/roles` | Authenticated |  |  |
| `AuditList` | `GET /v3.0/api/audit` | Tenant | `audit.read` |  |
| `AuditRead` | `GET /v3.0/api/audit/{id}` | Tenant | `audit.read` |  |
| `AuditDelete` | `DELETE /v3.0/api/audit/{id}` | Tenant | `audit.delete` |  |
| `AuditDeleteByFilter` | `DELETE /v3.0/api/audit` | Tenant | `audit.delete` |  |
| `RequestHistoryList` | `GET /v3.0/api/request-history` | Tenant | `requests.read` |  |
| `RequestHistorySummary` | `GET /v3.0/api/request-history/summary` | Tenant | `requests.read` |  |
| `RequestHistoryRead` | `GET /v3.0/api/request-history/{id}` | Tenant | `requests.read` |  |
| `RequestHistoryDelete` | `DELETE /v3.0/api/request-history/{id}` | Tenant | `requests.delete` |  |
| `RequestHistoryDeleteByFilter` | `DELETE /v3.0/api/request-history` | Tenant | `requests.delete` |  |
| `BillingPlans` | `GET /v3.0/api/billing/plans` | Anonymous |  |  |
| `BillingSubscription` | `GET /v3.0/api/billing/subscription` | Tenant | `billing.read` |  |
| `BillingEntitlements` | `GET /v3.0/api/billing/entitlements` | Tenant | `billing.read` |  |
| `BillingCheckout` | `POST /v3.0/api/billing/checkout` | Tenant | `billing.manage` | yes |
| `BillingPortal` | `POST /v3.0/api/billing/portal` | Tenant | `billing.manage` | yes |
| `BillingWebhook` | `POST /v3.0/api/billing/webhooks/{provider}` | Anonymous |  |  |
| `MachineEnroll` | `POST /v3.0/api/machines/enroll` | Anonymous |  |  |
| `MachineSignOut` | `POST /v3.0/api/machines/sign-out` | Anonymous |  |  |
| `MachineList` | `GET /v3.0/api/machines` | Tenant | `machines.read` |  |
| `MachineSummary` | `GET /v3.0/api/machines/summary` | Tenant | `machines.read` |  |
| `MachineRead` | `GET /v3.0/api/machines/{id}` | Tenant | `machines.read` |  |
| `MachineRename` | `PUT /v3.0/api/machines/{id}` | Tenant | `machines.manage.own` |  |
| `MachineDelete` | `DELETE /v3.0/api/machines/{id}` | Tenant | `machines.manage.own` |  |
| `MachineRevoke` | `POST /v3.0/api/machines/{id}/revoke` | Tenant | `machines.manage.own` |  |
| `MachineConnections` | `GET /v3.0/api/machines/{id}/connections` | Tenant | `machines.read` |  |
| `DeviceRegister` | `POST /v3.0/api/devices` | Tenant | `devices.own` |  |
| `DeviceList` | `GET /v3.0/api/devices` | Tenant | `devices.own` |  |
| `DeviceDelete` | `DELETE /v3.0/api/devices/{id}` | Tenant | `devices.own` |  |
| `TicketCreate` | `POST /v3.0/api/ws-tickets` | Tenant | `tenant.read` |  |
| `AdminStats` | `GET /v3.0/api/admin/stats` | System | `system.admin` |  |
| `AdminUserList` | `GET /v3.0/api/admin/users` | System | `system.admin` |  |
| `AdminUserRead` | `GET /v3.0/api/admin/users/{id}` | System | `system.admin` |  |
| `AdminUserUpdate` | `PUT /v3.0/api/admin/users/{id}` | System | `system.admin` |  |
| `AdminUserDelete` | `DELETE /v3.0/api/admin/users/{id}` | System | `system.admin` |  |
| `AdminUserPasswordSet` | `PUT /v3.0/api/admin/users/{id}/password` | System | `system.admin` |  |
| `AdminUserPasswordReset` | `POST /v3.0/api/admin/users/{id}/password-reset` | System | `system.admin` |  |
| `AdminUserMfaReset` | `DELETE /v3.0/api/admin/users/{id}/mfa` | System | `system.admin` |  |
| `AdminMachineList` | `GET /v3.0/api/admin/machines` | System | `system.admin` |  |
| `AdminPlanList` | `GET /v3.0/api/admin/plans` | System | `system.admin` |  |
| `AdminPlanCreate` | `POST /v3.0/api/admin/plans` | System | `system.admin` |  |
| `AdminPlanUpdate` | `PUT /v3.0/api/admin/plans/{id}` | System | `system.admin` |  |
| `AdminOverrideList` | `GET /v3.0/api/admin/accounts/{accountId}/overrides` | System | `system.admin` |  |
| `AdminOverrideCreate` | `POST /v3.0/api/admin/accounts/{accountId}/overrides` | System | `system.admin` |  |
| `AdminOverrideDelete` | `DELETE /v3.0/api/admin/accounts/{accountId}/overrides/{id}` | System | `system.admin` |  |
| `AdminEmailTest` | `POST /v3.0/api/admin/email/test` | System | `system.admin` |  |
| `AdminCredentialList` | `GET /v3.0/api/admin/credentials` | System | `system.admin` |  |
| `AdminCredentialRevoke` | `DELETE /v3.0/api/admin/credentials/{id}` | System | `system.admin` |  |
| `AdminSettingsRead` | `GET /v3.0/api/admin/settings` | System | `system.admin` |  |
| `AdminSettingsFields` | `GET /v3.0/api/admin/settings/fields` | System | `system.admin` |  |
| `AdminSettingsUpdate` | `PUT /v3.0/api/admin/settings` | System | `system.admin` |  |
| `AdminRestart` | `POST /v3.0/api/admin/restart` | System | `system.admin` |  |
| `RelayHttp` | `ANY /m/{machineId}/*` | Tenant | `machines.relay.own` |  |
| `RelayWebSocket` | `WS /m/{machineId}/v3.0/ws` | Tenant | `machines.relay.own` |  |
| `EventsConnect` | `WS /v3.0/events` | Tenant | `machines.read` |  |
| `EventMachineOnline` | `EVENT machine.online` | Tenant | `machines.read` |  |
| `EventMachineOffline` | `EVENT machine.offline` | Tenant | `machines.read` |  |
| `EventMachineUpdated` | `EVENT machine.updated` | Tenant | `machines.read` |  |
| `EventMachineRemoved` | `EVENT machine.removed` | Tenant | `machines.read` |  |
| `EventMachineStatus` | `EVENT machine.status` | Tenant | `machines.read` |  |
| `EventSubscriptionUpdated` | `EVENT subscription.updated` | Tenant | `billing.read` |  |
| `TunnelConnect` | `WS /v3.0/tunnel` | Machine |  |  |
| `TunnelTunnelHello` | `TUNNEL tunnel.hello` | Machine |  |  |
| `TunnelTunnelWelcome` | `TUNNEL tunnel.welcome` | Machine |  |  |
| `TunnelTunnelPing` | `TUNNEL tunnel.ping` | Machine |  |  |
| `TunnelTunnelPong` | `TUNNEL tunnel.pong` | Machine |  |  |
| `TunnelTunnelGoaway` | `TUNNEL tunnel.goaway` | Machine |  |  |
| `TunnelHttpRequest` | `TUNNEL http.request` | Machine |  |  |
| `TunnelHttpResponseStart` | `TUNNEL http.response.start` | Machine |  |  |
| `TunnelHttpResponseChunk` | `TUNNEL http.response.chunk` | Machine |  |  |
| `TunnelHttpResponseEnd` | `TUNNEL http.response.end` | Machine |  |  |
| `TunnelHttpCancel` | `TUNNEL http.cancel` | Machine |  |  |
| `TunnelWsOpen` | `TUNNEL ws.open` | Machine |  |  |
| `TunnelWsOpened` | `TUNNEL ws.opened` | Machine |  |  |
| `TunnelWsFrame` | `TUNNEL ws.frame` | Machine |  |  |
| `TunnelWsClose` | `TUNNEL ws.close` | Machine |  |  |
| `TunnelStreamError` | `TUNNEL stream.error` | Machine |  |  |
| `TunnelMachineStatus` | `TUNNEL machine.status` | Machine |  |  |
