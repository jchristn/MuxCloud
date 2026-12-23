# mux hub for the app-review demo machine. Build from a clean export of Mux, with MuxCloud exported into .muxcloud
# inside it while MuxCloud.Protocol 3.0.0 is unpublished (the same layout CI uses):
#   git -C ~/Code/Mux archive --format=tar HEAD | tar -x -C <ctx>
#   mkdir <ctx>/.muxcloud && git -C ~/Code/MuxCloud archive --format=tar HEAD | tar -x -C <ctx>/.muxcloud
#   docker buildx build --platform linux/amd64 -f docker/demo/mux.Dockerfile -t muxcloud-demo-mux:local <ctx>
# Without .muxcloud, set --build-arg MUXCLOUD_ROOT= to restore MuxCloud.Protocol from NuGet instead.
# The dashboard stage builds mux's web dashboard, which the publish embeds; without it /dashboard is only a notice.
FROM --platform=$BUILDPLATFORM node:22-alpine AS dashboard
WORKDIR /src
COPY sdk/typescript/ sdk/typescript/
COPY dashboard/ dashboard/
RUN cd dashboard && npm ci --no-audit --no-fund && npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG MUXCLOUD_ROOT=/src/.muxcloud
ENV MuxCloudRoot=${MUXCLOUD_ROOT}
WORKDIR /src
COPY . .
COPY --from=dashboard /src/dashboard/dist/ dashboard/dist/
RUN dotnet publish src/Mux.Cli/Mux.Cli.csproj -c Release -f net10.0 -o /out -p:UseAppHost=false -p:MuxRequireDashboard=true

FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update && apt-get install -y --no-install-recommends curl git ca-certificates && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out ./
RUN printf '#!/bin/sh\nexec dotnet /app/Mux.Cli.dll "$@"\n' > /usr/local/bin/mux && chmod +x /usr/local/bin/mux
ENV MUX_CONFIG_DIR=/config
WORKDIR /workspace
ENTRYPOINT ["mux"]
CMD ["serve", "--host", "127.0.0.1", "--port", "8000"]
