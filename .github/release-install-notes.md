## Installing

Server image, for linux/amd64 and linux/arm64:

```
docker pull jchristn77/muxcloud-server:v{version}
```

Run it with the compose file in `docker/` (see "Getting started with Docker" in the README). Upgrading from 2.x: read
`docs/MIGRATING_TO_3.0.md` first.

Tunnel contract for .NET clients, with symbols on the NuGet symbol server:

```
dotnet add package MuxCloud.Protocol --version {version}
```

`SHA256SUMS` covers the NuGet packages attached to this release.
