# Changelog

All notable changes to Mux Cloud are recorded here. The format follows [Keep a Changelog](https://keepachangelog.com)
and versions follow [Semantic Versioning](https://semver.org). Releases are cut by pushing a `v<version>` tag, which
requires a `## [<version>]` section here (see `.github/workflows/release.yml`).

## [Unreleased]

### Added

- Signup can require a CAPTCHA (Cloudflare Turnstile, free). It is on while `Signup.CaptchaSiteKey` and
  `Signup.CaptchaSecretKey` are both set, and can be turned on or off in Settings without a restart. The server checks the
  token before it looks the address up. `GET /v3.0/api/auth/signup` gives the site key. Mobile apps already released cannot
  show the check: they say to create the account on the web, and signing in is unchanged.
- Signup refuses far more temporary email services: the embedded list went from 12,717 to about 111,000 domains, and a domain
  whose mail server belongs to such a service is refused too, because these services change domains often. Privacy aliases
  and private mail providers are still accepted. The server downloads the lists again every day
  (`Signup.EmailDomainListRefreshHours`, 0 to turn off) and keeps them in `data/`. Major mail providers can never be blocked
  by a download, and a failed or damaged download changes nothing.
- Each user keeps the IP address they signed up from (`signupIp`, shown to administrators under Users). Migration 7 fills it
  in for existing users from the audit log.

## [3.1.1] - 2026-12-24

Protection against automated signups that use up the email quota.

### Added

- Accounts not verified within 60 minutes of signing up are deleted, and the verification link stops working at the
  same moment (`Signup.UnverifiedLifetimeMinutes`; links used to last 48 hours). Accounts that ever signed in,
  administrators, and protected users are never deleted this way. **Upgrading deletes existing accounts that were never
  verified and never used** when `Auth.RequireEmailVerification` is on.
- One signup per hour from one IP address (one /64 for IPv6) and for one email address (`Signup.MaxPerAddressPerHour`).
- Signup refuses disposable email providers and domains that cannot receive email (`Signup.ScreenEmailDomains`,
  `BlockedEmailDomains`, `AllowedEmailDomains`). A failed DNS lookup never refuses a signup.
- Limits on the verification and reset email a signed-out visitor can cause (`Email.AnonymousPerRecipientPerHour`,
  `Email.AnonymousPerHour`).
- A user may send 10 team invitations in any 7 days, across all teams (`Invitations.MaxPerUserPerWeek`; `429
  InvitationLimitReached`). Deleting a team does not reset the count: it erases the invited addresses and keeps who sent
  each invitation and when for 30 days.
- The team's invitation list shows who sent each invitation (`invitedByEmail`).
- Operator notifications: an email for each signup and a daily digest of signups, verifications, expired accounts, and
  email sent (`Notifications`). Off until `Notifications.Recipients` is set.

### Fixed

- Behind a load balancer, the client IP is the last `X-Forwarded-For` entry. The first one, used before, is supplied by
  the client, so per-IP limits could be avoided by forging it.

### Changed

- The release workflow no longer publishes the server image. It still builds and smoke-tests it on both architectures;
  the image is published only with `build-server.sh` or `build-server.bat`.

## [3.1.0] - 2026-12-23

Mux Cloud 3.1.0, in step with mux 3.1.0. It is the first tagged release since 2.0.0, so it also carries the 3.0.0
changes below (3.0.0 was merged but never tagged). Against 2.x it is a breaking release: 2.x clients and machines are
refused with an upgrade message rather than served. Upgrading is described in
[docs/MIGRATING_TO_3.0.md](docs/MIGRATING_TO_3.0.md).

### Breaking

- .NET 8 is no longer a target; Mux and Mux Cloud build, test, and ship for .NET 10 only.
- One version for everything: product 3.0.0, REST under `/v3.0/api`, sockets at `/v3.0/events` and `/v3.0/tunnel`, and
  tunnel protocol 3. Every `/v1.0` request gets `426 ClientUpgradeRequired` in the 2.x error shape, and machines on
  protocol 1 or 2 (or the 2.x tunnel path) are closed with `4426` and "Update mux to 3.0 to reconnect to Mux Cloud".
- Errors use one body with mux: `ErrorResponse { code, message, requestId, errors?, field?, detailCode?, args? }` plus
  the 403 denial fields (`requiredPermission`, `tenantId`, `resourceId`, and others). The 2.x `error` key is gone.
- Every list route returns a page (`items`, `pageNumber`, `pageSize`, `totalCount`, `totalPages`) and takes
  `pageNumber`, `pageSize`, `sortBy` (a per-route allow-list), `sortDir`, `fromUtc`, and `toUtc`. Devices, plans, and
  overrides were arrays in 2.x.
- Multi-tenancy: sessions, tokens, tickets, and credentials are bound to one tenant. Sign in can answer
  `tenant_selection_required`, and `POST /v3.0/api/auth/tenant` selects or switches the tenant. Machines, devices,
  audit records, and request history belong to a tenant.
- Audit moved from `GET /admin/audit` to the tenant-scoped `/v3.0/api/audit`.
- The access token lifetime is clamped to 15 to 60 minutes (it was 5 to 1440).
- Clients send `X-Mux-Client: web/<version>` or `mobile/<version>`; the server can retire old clients with `426`.

### Added

- Team tenants with roles (`owner`, `admin`, `member`, `viewer`) and permissions, members, invitations (accepted from
  the invitee's inbox; the email carries no token), ownership transfer, and leaving a tenant.
- API key credentials for scripts and services (`x-access-key` with a secret or an HMAC signature), 25 per user per
  tenant, and an administrator view of every tenant's credentials.
- Optional multi-factor authentication (TOTP with recovery codes); sign in answers `202 MfaRequired` when it is on,
  and administrators can reset a user's MFA.
- Runtime settings: `GET`, `PUT /v3.0/api/admin/settings` with field metadata and per-field errors, a writable
  `muxcloud.json`, and `POST /v3.0/api/admin/restart`, with a form-based settings page in the dashboard.
- Denied requests (401, 403, 429, and signed-in 404s) are audited with request context; audit records and request
  history can be filtered and deleted by tenant owners; per-IP limits on the auth routes.
- `GET /v3.0/api/machines/summary`, request history ids equal to `X-Request-Id`, and an OpenAPI document that
  declares every operation's parameters, bodies, and response schemas.
- Telemetry: meters and spans on auth, sessions, enrollment, the tunnel, the relay, events, push, email, the database,
  and maintenance; OTLP export, an internal Prometheus listener (127.0.0.1:9464 by default), Loki logs, and Grafana
  dashboards under an `observability` compose profile.
- Localization: the dashboard in 12 locales with pseudo-locales and right-to-left layout, and every email localized
  in the user's stored locale (migration 5 adds `users.locale`).
- Dashboard: team, roles, invitations, API keys, two-step sign-in, audit, and administrator credential pages.
- Release engineering: `.github/workflows/release.yml` (tag and changelog checks, multi-arch server image with
  immutable version tags, `MuxCloud.Protocol` with symbols and its license file, GitHub Release), `.gitattributes`,
  and healthchecks with healthy dependencies in every compose profile.
- Docs: a full `REST_API.md` entry for every operation, a Postman collection covering every operation, a test that
  keeps OpenAPI, `REST_API.md`, and Postman in step, and the 2.x to 3.0 migration guide.
- Mobile, for machines on mux 3.1 (older machines keep the 3.0 behavior or show "update mux"):
  - Approval cards name the approval rule that asked and offer "Always allow {tool}" and "Always allow {pattern}"
    (only when the machine's mux takes those answers), and a new Approval rules screen lists, edits, and reorders
    the user's rules and shows the project's rules read only.
  - Pricing shows the price source, last refresh, stale and fallback state, and the last error, with a source picker
    and Refresh; each price shows where it comes from, and only `pricing.json` prices can be deleted.
  - Retry (a button on the last prompt, and `/retry [prompt]`) rewinds the conversation, says whether files were
    restored, and runs the prompt again; a rewind on another surface reloads the conversation.
  - Import MCP servers from other tools on the machine, with per-server checkboxes, an opt-in for secrets, "do not
    offer again" per source, and localized skip reasons.
  - Send now steers the app's own running turn; the message shows when mux reads it, and a message the turn ended
    without reading goes out as the next prompt.
  - Verify command notices in the transcript.
  - Model routing: a Model routing screen (and `/routing`) lists, adds, renames, and deletes routing profiles, edits
    and reorders their rules, chooses the active profile or Off, and shows today's spend and the spend caps. In the
    chat, route notices, the turn's spend against the caps, unpriced model warnings, and a clear stop line when a run
    reaches a spend cap.

### Changed

- Database migrations 3 (schema hygiene, session and audit columns), 4 (tenancy, roles, credentials, and MFA; every
  existing user becomes the owner of their personal tenant), and 5 (user locale) run at startup on all four engines.
- `muxcloud.json` is mounted read-write in Docker so the settings page can save changes.
- `MuxCloud.Protocol` ships `LICENSE.md` as its license file.
- Large server classes were split by responsibility (`MuxCloudServer`, `AccountService`, and the server suites) with no
  behavior change.
- The dashboard's Machines and Conversations tables shrink their name and host columns instead of scrolling sideways
  with wider platform fonts, and Linux CI compares screenshots against Linux baselines.
- The vendored `@mux/sdk` is refreshed from mux 3.1 (approval rules, price sources, retry, MCP import, steering,
  the update check, and model routing with spend caps). Mobile approvals use the SDK's typed `approve()`, which now
  takes `always-tool` and `always-pattern[:<glob>]`.

### Fixed

- A machine's dashboard opened through the relay stays live. Its socket carries a ticket the machine issued, which the
  relay took for an invalid Mux Cloud ticket and refused (`4401`), so the status pill flickered between "Connecting" and
  "Offline" while the machine was online. The relay now ignores such a ticket and checks the session cookie and Origin.
- The dashboard sidebar's scrollbar uses the sidebar's colors in both themes.
- The app-review demo hub image includes mux's web dashboard; it was built without one and showed only a notice.

## [2.0.0] - 2026-11-18

First release, versioned in step with mux 2.0.0. `MuxCloud.Protocol` 2.0.0 is on NuGet (0.1.0-alpha was published
briefly before it) and `jchristn77/muxcloud-server:v2.0.0` is on Docker Hub for amd64 and arm64.

- Admin: `PUT /v1.0/api/admin/users/{id}/password` sets a user's password without any email and signs them out
  everywhere; `POST /v1.0/api/admin/users/{id}/password-reset` emails them the standard reset link. Both are in the
  Users page row menu and the edit dialog.
- Request history: records API traffic only (no dashboard files or SPA shell), returns request and response headers
  as name to value objects (they had rendered one character per row), and captures redacted response headers. The
  request history chart is twice as tall and both activity charts draw at their real pixel size, so axis labels are no
  longer stretched.
- API Explorer: a full-width operation dropdown with the request and the response stacked beneath it.
- Docker: the compose stack requires a stable `MUXCLOUD_AUTH_SIGNING_KEY`, passes the public URL, forwarded-header
  trust, email provider, and Expo token through from `.env`, prepares the bind-mounted folders for the non-root server
  user, mounts `muxcloud.json` read-only, and rotates container logs. New `MUXCLOUD_TRUST_FORWARDED_HEADERS` override.
- `MuxCloud.Protocol`: the tunnel wire contract (envelope and payload models, handshake proof, close and error
  codes, capabilities, header filtering, reconnect backoff), with source-generated JSON for AOT.
- `MuxCloud.Core`: settings (`muxcloud.json` with `MUXCLOUD_*` overrides), a hand-written SQL layer for Sqlite,
  Postgresql, Mysql, and SqlServer with tracked migrations and an idempotent seed, PBKDF2-SHA256 passwords, AES-256-GCM
  access tokens and machine secrets, rotating refresh tokens with reuse detection, lockout, entitlements, enrollment,
  and audit.
- `MuxCloud.Email`: Mailgun (from no-reply@usemux.ai through the mg.usemux.ai domain), File, and Disabled providers, a dark-mode-aware layout, and
  eight templates.
- `MuxCloud.Server`: the REST API, cookie and bearer auth with Origin enforcement, WebSocket tickets, the machine tunnel
  endpoint, the `/m/{machineId}` relay with streamed responses and relayed WebSockets, the account events socket,
  request history that never stores relay bodies, and dashboard serving on the same origin.
- Push devices: `POST`, `GET`, and `DELETE /v1.0/api/devices` (Expo push tokens stored, never returned, scoped to
  the user, removed with the user), and Expo push for `approval_requested` and `run_completed` machine status pushes,
  behind `IPushSender`, `Push.Enabled`, the `mobile.access` entitlement, and `MUXCLOUD_EXPO_ACCESS_TOKEN`. Devices Expo
  reports as `DeviceNotRegistered` are removed. Schema migration 2 adds the `devices` table on all four engines.
- `POST /v1.0/api/machines/sign-out`: a machine signs itself out with a sign-out proof (`mux-signout:` HMAC over the
  machine secret, `MachineSignOutRequest` in `MuxCloud.Protocol`), which revokes it and closes its tunnel with `4403`.
  Signing in again from the same machine restores it.
- Tunnel handshake: a machine clock more than 120 seconds off closes with `4400` (mux keeps retrying and shows "check
  this machine's clock") instead of the terminal `4401`, and a stored secret that no longer decrypts closes with `4401`
  (sign in again) instead of `4403` (removed).
- A real end-to-end suite (`scripts/e2e-real.sh`): the server, a scripted model, two real mux hubs, and Playwright
  driving the dashboard and each machine's own dashboard through the relay. See `docs/LOCAL_TESTING.md`.
- Clicking a machine in the machine list opens it; Rename moved to the row menu.
- Admin responses match the dashboard: audit records carry `principal`, overrides return `limit` and `expiresUtc`
  (always present).
- Dashboard HTML is served with a strict Content-Security-Policy (`script-src 'self'`, `frame-ancestors 'self'`);
  relayed machine pages get only `frame-ancestors 'self'` and `X-Frame-Options: SAMEORIGIN`.
- `MuxCloud.Dashboard`: the web dashboard (React 19, Vite, React Router 7, TypeScript, i18next): sign up and sign in,
  machines with live status, each machine's own mux dashboard through the relay, conversations across machines,
  account, plan, legal pages, and administration, with unit tests, an i18n gate, and Playwright functional and visual
  checks.
- `MuxCloud.Mobile`: the iOS and Android app (Expo): machines with live status, conversations, streaming chat, tool
  approvals, new conversations, machine management, and push notifications, sharing the dashboard's API client,
  types, and translations.
- Docker stack (server plus PostgreSQL, with MySQL and SQL Server profiles), update and factory reset scripts.
- Shared Touchstone suites run by the console runner, xUnit v3, and NUnit on Linux, Windows, and macOS, plus a
  provider matrix job for the three server engines, a dashboard job (unit tests, build, Playwright), and a mobile job
  (typecheck, lint, tests).

## [0.1.0-alpha] - 2026-11-18

`MuxCloud.Protocol` only, published to NuGet as a preview of the tunnel contract and replaced the same day by 2.0.0.
