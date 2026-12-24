#!/usr/bin/env bash
# Refresh the embedded list of temporary email domains: two public lists (disposable-email-domains, CC0 1.0, and
# disposable/disposable-email-domains, MIT), plus disposable-domains-include.txt, minus disposable-domains-exclude.txt.
# Review the diff, run the tests, and commit the result.
set -euo pipefail
export LC_ALL=C
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
OUT="$HERE/../src/MuxCloud.Core/Resources/disposable-email-domains.txt"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
fetch() { # name, minimum lines, url
    curl -fsSL "$3" | tr -d '\r' | tr 'A-Z' 'a-z' | { grep -E '^[a-z0-9-]+(\.[a-z0-9-]+)+$' || true; } | sort -u > "$TMP/$1"
    local count; count="$(wc -l < "$TMP/$1" | tr -d ' ')"
    if [ "$count" -lt "$2" ]; then echo "Only $count domains downloaded from $3; the list was not changed." >&2; exit 1; fi
}
fetch a 10000 https://raw.githubusercontent.com/disposable-email-domains/disposable-email-domains/main/disposable_email_blocklist.conf
fetch b 60000 https://raw.githubusercontent.com/disposable/disposable-email-domains/master/domains.txt
grep -v '^#' "$HERE/disposable-domains-include.txt" | sort -u > "$TMP/include"
grep -v '^#' "$HERE/disposable-domains-exclude.txt" | sort -u > "$TMP/exclude"
# Accredited schools and governments use these endings, and the larger list contains some of them.
grep -vE '\.(edu|gov|mil)$|\.(ac|gov)\.[a-z]{2}$' "$TMP/b" > "$TMP/b2"
sort -u "$TMP/a" "$TMP/b2" "$TMP/include" | comm -23 - "$TMP/exclude" > "$TMP/out"
cp "$TMP/out" "$OUT"
echo "Wrote $(wc -l < "$OUT" | tr -d ' ') domains to $OUT"
