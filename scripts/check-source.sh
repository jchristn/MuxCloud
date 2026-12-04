#!/usr/bin/env bash
# Source guardrails: file size budget, em-dashes, and localhost (ENDPOINT_SYNC_PLAN.md task P0.5). The rules and
# options are documented at the top of check-source.cs; extra arguments (--ratchet, --quiet) pass through.
# Needs the .NET 10 SDK. Exit code 0 means no violations.
# When a Mux checkout is present (MuxRoot, default ../Mux), the vendored @mux/sdk in src/vendor/mux-sdk must match it
# (vendor-mux-sdk.sh --check); without one that check is skipped with a message.
set -euo pipefail
DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
MUX_ROOT="${MuxRoot:-$DIR/../../Mux}"
if [ -f "$MUX_ROOT/sdk/typescript/package.json" ]; then
  node "$DIR/vendor-mux-sdk.mjs" --check --mux-root "$MUX_ROOT"
else
  echo "check-source: skipped the vendored @mux/sdk check (no Mux checkout at $MUX_ROOT; set MuxRoot to check it)."
fi
exec dotnet run --file "$DIR/check-source.cs" -- --root "$DIR/.." "$@"
