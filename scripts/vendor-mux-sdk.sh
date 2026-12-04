#!/usr/bin/env bash
# Vendors @mux/sdk from a Mux checkout (MuxRoot, default ../Mux) into src/vendor/mux-sdk. --check reports drift
# instead of writing. Options and exit codes are documented at the top of vendor-mux-sdk.mjs. Needs Node.js 20+.
set -euo pipefail
DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
exec node "$DIR/vendor-mux-sdk.mjs" "$@"
