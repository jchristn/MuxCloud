<p align="center">
  <img src="assets/logo-green.png" width="300" alt="mux">
</p>

<p align="center"><em>Your mux machines, from anywhere.</em></p>

# Mux Cloud

Mux Cloud lets you use the [mux](https://github.com/jchristn/Mux) agents running on your own computers from a browser on another computer or from your phone. Each machine keeps one outbound WebSocket open to Mux Cloud. When you pick a machine, you get that machine's own mux dashboard and conversations, exactly as if you were sitting at it: chat, tool approvals, settings, endpoints, MCP servers, skills, everything.

Conversations stay on your machines. Mux Cloud stores your account and the list of your machines, and passes traffic through without keeping it.

The hosted service runs at [app.usemux.ai](https://app.usemux.ai). The code is MIT licensed, and you can run your own.

> **Status:** 3.0.0 in development on `main`, in step with mux 3.0.0 ([ENDPOINT_SYNC_PLAN.md](ENDPOINT_SYNC_PLAN.md)). 2.0.0 is the released version. [PLAN.md](PLAN.md) has the architecture, decisions, and roadmap.

## How it works

```
 Browser (dashboard)     Mobile app
        |  cookie            |  bearer token / ticket
        v                    v
 +---------------------------------------------+
 |              MuxCloud.Server                 |
 |  /v3.0/api/*   accounts, machines, billing   |
 |  /v3.0/events  live machine online/offline   |
 |  /m/{id}/*     relay (REST, SSE, WebSocket)  |
 |  /v3.0/tunnel  machine tunnels               |
 |  /             the dashboard (same origin)   |
 +---------------------------------------------+
        ^  one persistent outbound WebSocket per machine
        |
 mux on your machine (tray agent or mux serve) -> 127.0.0.1 mux API
```

A machine signs in once with your email and password, receives a per-machine secret, and forgets the password. From then on it proves possession of the secret on every connection. Relayed requests run concurrently over the tunnel, responses stream (so chat output appears as it is generated), and relayed WebSockets carry frames in both directions. When a tunnel drops, the machine reconnects with backoff, and the dashboard and app learn it went offline from the events socket.

The machine side lives in the mux repository. The wire contract is the `MuxCloud.Protocol` package in this repository, documented in [WEBSOCKETS_API.md](WEBSOCKETS_API.md).

## Repository layout

| Path | Contents |
| --- | --- |
| `src/MuxCloud.Protocol` | Tunnel wire contract shared with mux (NuGet `MuxCloud.Protocol`) |
| `src/MuxCloud.Core` | Settings, models, the database layer (Sqlite, Postgresql, Mysql, SqlServer), and account, machine, and entitlement services |
| `src/MuxCloud.Email` | Email layout, templates, and the Mailgun, File, and Disabled providers |
| `src/MuxCloud.Server` | The Watson host: REST routes, tunnel endpoint, relay, events socket, dashboard files |
| `src/MuxCloud.Dashboard` | The web dashboard (React) |
| `src/MuxCloud.Mobile` | The iOS and Android app (Expo) |
| `src/Test.Shared` | Every test suite (Touchstone), including end-to-end relay tests with a fake machine |
| `src/Test.Automated`, `src/Test.Xunit3`, `src/Test.Nunit` | Runners for the shared suites |
| `docker/` | Compose stack, server image, update and factory reset scripts |
| `build-*.sh`, `build-*.bat` | Multi-architecture image build and push to Docker Hub |
| `assets/postman/` | Postman collection for the REST API |

## Building the Docker image

`build-server.sh` / `build-server.bat <tag>` (or `build-all`) builds `jchristn77/muxcloud-server` for `linux/amd64` and
`linux/arm64/v8` on the `cloud-jchristn77-jchristn77` buildx builder, pushes `:<tag>` and `:latest` to Docker Hub, and
pulls both locally. Version tags are immutable: both scripts refuse a tag that is already on Docker Hub. The dashboard
is built into the server image, so it is the only image.

Releases are cut by pushing a `v<version>` tag (`.github/workflows/release.yml`): the tag must equal `<Version>` in
`src/Directory.Build.props` and `CHANGELOG.md` must have a `## [<version>]` section. The workflow tests, builds and
smoke-tests the image on both architectures, packs `MuxCloud.Protocol` with symbols and its license file, then pushes
the package and creates the GitHub Release. It never publishes the image: run `build-server.sh v<version>` for that,
before pushing the tag, because the release notes point to it. Running the workflow by hand is a dry run that
publishes nothing.

## Getting started with Docker

```
cd docker
echo "MUXCLOUD_DB_PASSWORD=choose-a-database-password" > .env
echo "MUXCLOUD_ADMIN_PASSWORD=choose-an-admin-password" >> .env
echo "MUXCLOUD_AUTH_SIGNING_KEY=$(openssl rand -hex 48)" >> .env
docker compose up -d
curl http://127.0.0.1:8800/v3.0/api/health
```

Open `http://127.0.0.1:8800`, sign in as `admin@muxcloud.local` with the admin password, or sign up. With the default `File` email provider, verification and reset emails land in `docker/email-outbox/`. Point mux at the server with `cloud.serverUrl` set to `http://127.0.0.1:8800`.

`docker/update.sh` (or `update.bat`) pulls newer images and recreates the stack without touching data. `docker/factory/reset.sh` (or `reset.bat`) deletes everything and restores the default settings.

## Running from source

Requires the .NET 10 SDK.

```
dotnet build src/MuxCloud.sln
dotnet run --project src/MuxCloud.Server --framework net10.0
```

The first run writes `muxcloud.json` with a generated signing key, uses SQLite (`muxcloud.db`), listens on `http://127.0.0.1:8800`, and logs a generated administrator password once. If `src/MuxCloud.Dashboard/dist` exists when the server builds, the dashboard is served from the same origin.

## Dashboard

`src/MuxCloud.Dashboard` is the web dashboard: sign up and sign in, machines with live status, each machine's own mux dashboard through the relay, conversations across machines, account and plan, and administration. React 19, Vite, React Router 7, TypeScript, and i18next.

```
cd src/MuxCloud.Dashboard
npm install
npm run dev        # http://127.0.0.1:5173, proxying the API to http://127.0.0.1:8800
npm run build      # dist/, served by the server from the same origin
npm test           # i18n gate and unit tests
npm run test:e2e   # Playwright against a mocked API
```

The server copies `dist/` next to itself when it builds, and the Docker image builds it in its own stage. Dashboard pages get a strict Content-Security-Policy; see [src/MuxCloud.Dashboard/README.md](src/MuxCloud.Dashboard/README.md).

## Mobile app

`src/MuxCloud.Mobile` is the iPhone, iPad, and Android app (Expo): machines with live online state, conversations, streaming chat, tool approvals, new conversations in any folder, machine management, and push notifications for approvals and finished runs. It shares the dashboard's API client, types, and translations.

```
cd src/MuxCloud.Mobile
npm install
npm start          # Expo dev server; i for iOS, a for Android
npm run verify     # typecheck, lint, i18n, parity, audit, tests
```

It talks to `https://app.usemux.ai` by default; change the server on the sign-in screen for local development. See [src/MuxCloud.Mobile/README.md](src/MuxCloud.Mobile/README.md).

## Configuration

Settings live in `muxcloud.json` (path from `--config`, then `MUXCLOUD_SETTINGS_FILE`). Environment variables override the file and are never written back to it.

| Setting | Default | Environment variable |
| --- | --- | --- |
| `Server.PublicUrl` | `http://127.0.0.1:8800` (production: `https://app.usemux.ai`) | `MUXCLOUD_PUBLIC_URL` |
| `Server.DashboardDirectory` | `./dashboard` | `MUXCLOUD_DASHBOARD_DIR` |
| `Server.TrustForwardedHeaders` | `false` (enable behind one trusted reverse proxy or load balancer; the client IP is the last `X-Forwarded-For` entry) | `MUXCLOUD_TRUST_FORWARDED_HEADERS` |
| `Server.AdditionalOrigins` | none (add a dashboard dev server here) | |
| `Rest.Hostname`, `Rest.Port` | `127.0.0.1`, `8800` | `MUXCLOUD_REST_HOST`, `MUXCLOUD_REST_PORT` |
| `Database.Type` | `Sqlite` (`Sqlite`, `Postgresql`, `Mysql`, `SqlServer`) | `MUXCLOUD_DB_TYPE` |
| `Database.Server`, `Port`, `DatabaseName`, `Username`, `Password` | | `MUXCLOUD_DB_SERVER`, `_PORT`, `_DATABASE`, `_USERNAME`, `_PASSWORD` |
| `Auth.SigningKey` | generated | `MUXCLOUD_AUTH_SIGNING_KEY` |
| `Admin.Email`, `Admin.Password` | `admin@muxcloud.local`, generated | `MUXCLOUD_ADMIN_EMAIL`, `MUXCLOUD_ADMIN_PASSWORD` |
| `Email.Provider` | `File` | `MUXCLOUD_EMAIL_PROVIDER` |
| `Email.Mailgun.ApiKey` | | `MUXCLOUD_MAILGUN_API_KEY` |
| `Email.AnonymousPerRecipientPerHour`, `Email.AnonymousPerHour` | `3`, `30` | |
| `Signup.MaxPerAddressPerHour` | `1` (per source IP, and per email address) | |
| `Signup.UnverifiedLifetimeMinutes` | `60` (an account not verified by then is deleted) | |
| `Signup.ScreenEmailDomains` | `true` (refuse temporary email services, by domain and by mail server, and domains that cannot receive email) | |
| `Signup.EmailDomainListRefreshHours` | `24` (download the public lists of temporary email services daily; `0` uses only the built-in list) | |
| `Signup.BlockedEmailDomains`, `Signup.AllowedEmailDomains` | none (your own additions and exceptions) | |
| `Signup.CaptchaSiteKey` | none (Cloudflare Turnstile, free; signup needs a CAPTCHA while both keys are set) | `MUXCLOUD_CAPTCHA_SITE_KEY` |
| `Signup.CaptchaSecretKey` | none | `MUXCLOUD_CAPTCHA_SECRET_KEY` |
| `Invitations.MaxPerUserPerWeek` | `10` (team invitations one user may send in any 7 days, across all teams) | |
| `Notifications.Recipients` | none (addresses that get signup alerts and the daily digest) | |
| `Notifications.SignupAlertsPerHour`, `DailyDigest`, `DigestHourUtc` | `10`, `true`, `17` | |
| `Push.Enabled` | `true` | `MUXCLOUD_PUSH_ENABLED` |
| `Push.ExpoAccessToken` | | `MUXCLOUD_EXPO_ACCESS_TOKEN` |
| `Tunnel.*` | heartbeat 20 s, 3 missed pings, 32 streams, 8 MiB bodies, 30 s first byte | |
| `Telemetry.OtlpEndpoint` | empty (off) | `MUXCLOUD_OTLP_ENDPOINT` |
| `Telemetry.OtlpTracesOnly` | `false` (`true` for a traces-only endpoint such as Tempo) | `MUXCLOUD_OTLP_TRACES_ONLY` |
| `Telemetry.PrometheusEnable`, `PrometheusHostname`, `PrometheusPort` | `false`, `127.0.0.1`, `9464` | `MUXCLOUD_PROMETHEUS_ENABLE`, `_HOSTNAME`, `_PORT` |
| `Telemetry.LokiEndpoint` | empty (off) | `MUXCLOUD_LOKI_ENDPOINT` |

Changing `Auth.SigningKey` signs everyone out and invalidates every machine secret, so machines must sign in again. [EMAIL.md](EMAIL.md) covers email settings.

Administrators can also change settings on the dashboard's Server settings page (`PUT /v3.0/api/admin/settings`). The
server validates every field, writes the change to `muxcloud.json`, and applies live fields (token lifetimes, request
history, push, tunnel timings, and a few more) at once; the rest are marked as waiting for a restart. Secrets are never
shown, and a field set by an environment variable is read only. "Restart server" (`POST /v3.0/api/admin/restart`)
drains tunnels and exits with code 75, so run the server under a supervisor that restarts it (the Docker compose file's
`restart: unless-stopped`, or systemd's `Restart=on-failure`). Invalid values in `muxcloud.json` stop the server at
startup with the field named. See [REST_API.md](REST_API.md#runtime-settings).

### Telemetry

The server measures itself with OpenTelemetry: Watson's HTTP metrics and request spans plus the `MuxCloud` meter and
activity source (authentication and denials, audited domain events, tunnel handshakes, disconnects, heartbeats, and
frames, relays by kind (`rest`, `sse`, `websocket`) with time to first byte, account events, push, email, every
database call, maintenance, and request history writes). Histograms are in seconds and named `_seconds`; counters end
in `_total`. Labels are a small fixed vocabulary: no identifiers, names, emails, URLs, tokens, or content ever become
a label or span name, and conversation content is never measured.

Nothing is exported until it is configured. `Telemetry.OtlpEndpoint` sends metrics, traces, and logs over OTLP gRPC;
with `OtlpTracesOnly` it sends only traces there (for Tempo) and metrics go to the scrape endpoint instead.
`PrometheusEnable` serves `/metrics` on its own listener (`PrometheusHostname:PrometheusPort`, loopback by default),
never on the public port. `LokiEndpoint` ships the server's log lines, stamped with the trace id when written during a
traced request. `Telemetry.Enable` turns all of it off.

`docker compose --profile observability up -d` (in `docker/`) adds Prometheus, Tempo, Loki, and Grafana on
`127.0.0.1`, with the Mux Cloud dashboards from `assets/grafana` (Overview, HTTP, Tunnel and relay, Auth and
sessions, Events and push, Database and maintenance, Integrations). The header of `docker/compose.yaml` lists the
`.env` values that point the server at them.

## Documentation

| Document | Contents |
| --- | --- |
| [PLAN.md](PLAN.md) | Architecture, decisions, phases |
| [REST_API.md](REST_API.md) | Every REST route |
| [WEBSOCKETS_API.md](WEBSOCKETS_API.md) | Tunnel protocol, account events, relayed sockets |
| [EMAIL.md](EMAIL.md) | Email providers, layout, templates |
| [CHANGELOG.md](CHANGELOG.md) | Changes by release |
| [docs/MIGRATING_TO_3.0.md](docs/MIGRATING_TO_3.0.md) | Upgrading API clients and self-hosted servers from 2.x |
| [assets/postman](assets/postman) | Postman collection for every route |

## Testing

```
dotnet run --project src/Test.Automated --framework net10.0
dotnet run --project src/Test.Automated --framework net10.0 -- --provider Postgresql
dotnet test src/Test.Xunit3
dotnet test src/Test.Nunit
dotnet publish src/Test.Aot -c Release -r osx-arm64 -o out/aot && ./out/aot/Test.Aot
```

`--provider` selects `Sqlite` (default), `Postgresql`, `Mysql`, or `SqlServer`. Server engines read `MUXCLOUD_TEST_DB_HOST`, `_PORT`, `_USER`, and `_PASSWORD`, and each test gets its own database. CI runs every suite on Linux, Windows, and macOS, the protocol suites as a native AOT binary on the same three (see AOT support), the three server engines, the dashboard (unit tests, build, Playwright), and the mobile app (typecheck, lint, tests).

## AOT support

- `MuxCloud.Protocol`: **Supported.** It uses source-generated JSON and no reflection. `src/Test.Aot` publishes its suites (`MuxCloudProtocolSuites.All` in `src/Test.Shared.Protocol`: `ProtocolEnvelope`, `ProtocolProof`, `ProtocolPolicy`) as a native AOT binary with trim and AOT warnings as errors, and CI runs it on Linux (`linux-x64`), Windows (`win-x64`), and macOS (`osx-arm64`).
- `MuxCloud.Core`, `MuxCloud.Email`, `MuxCloud.Server`: **Not supported.** Settings, tokens, push, and API serialization use reflection-based System.Text.Json; `DatabaseExecutor` uses `DataTable.Load`; and `Microsoft.Data.SqlClient`, `MySql.Data`, `SendWithMailgun`, and `System.Configuration.ConfigurationManager` produce trim and AOT warnings of their own. Every suite in `MuxCloudSuites.All` other than the three protocol suites needs one of these, so Test.Aot leaves them out; the JIT hosts (Test.Automated, Test.Xunit3, Test.Nunit) run all of them on every OS.

## Security

An account on Mux Cloud can operate its connected machines remotely, including approving tools, so the account is the key. Use a strong password and watch for "new machine connected" emails. A machine owner can turn off remote tool approval with `cloud.allowRemoteToolApproval: false` in mux. Report vulnerabilities to hello@latticetech.ai.

## License

MIT. See [LICENSE.md](LICENSE.md). Mux Cloud is operated by Lattice AI, LLC.
