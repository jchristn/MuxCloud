# Maestro smoke flows

End-to-end smoke tests for the Mux mobile app (ENDPOINT_SYNC_PLAN.md P4.4, audit MOB-15), run with
[Maestro](https://maestro.mobile.dev) against a build on a simulator, emulator, or device. They are not part of
`npm run verify`, because they need a running app and a real Mux Cloud account.

| Flow | What it checks |
| --- | --- |
| `smoke.yaml` | Server choice, sign-in, the machines list, the first online machine, the new-conversation screen, the conversations tab, and the account screen |
| `smoke-dark.yaml` | The same tour after switching App settings > Appearance to Dark |
| `smoke-pseudo.yaml` | Screenshots in the `qps-ploc` and `qps-rtl` pseudo-locales (development builds only; release builds hide them) |

`flows/` holds the shared sub-flows (`sign-in.yaml`, `tour.yaml`).

## Running

1. Build and install the app on a booted simulator (for example `npx expo run:ios`, or a `development` EAS build).
2. Use an account with at least one online machine running mux 3.0.
3. Run:

```
npm run maestro:smoke -- -e MUX_EMAIL=you@example.com -e MUX_PASSWORD=...
maestro test -e MUX_EMAIL=you@example.com -e MUX_PASSWORD=... .maestro/smoke-dark.yaml
```

Maestro also reads `MAESTRO_MUX_EMAIL`-style environment variables. `MUX_SERVER_URL` defaults to `https://app.usemux.ai`; for a local server use `http://127.0.0.1:<port>` on the iOS
simulator. Screenshots land in the working directory. The flows match English labels, so run them with the device in
English (the pseudo-locale flow switches language itself).
