#!/usr/bin/env bash
# Refresh the embedded list of disposable email domains from the public disposable-email-domains project (CC0 1.0).
# Review the diff, run the tests, and commit the result.
set -euo pipefail
OUT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/src/MuxCloud.Core/Resources/disposable-email-domains.txt"
URL="https://raw.githubusercontent.com/disposable-email-domains/disposable-email-domains/main/disposable_email_blocklist.conf"
TMP="$(mktemp)"
trap 'rm -f "$TMP"' EXIT
curl -fsSL "$URL" | grep -E '^[A-Za-z0-9.-]+$' | tr 'A-Z' 'a-z' | LC_ALL=C sort -u > "$TMP"
COUNT="$(wc -l < "$TMP" | tr -d ' ')"
if [ "$COUNT" -lt 1000 ]; then echo "Only $COUNT domains downloaded; the list was not changed." >&2; exit 1; fi
cp "$TMP" "$OUT"
echo "Wrote $COUNT domains to $OUT"
