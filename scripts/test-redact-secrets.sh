#!/usr/bin/env bash
# redact_secrets must mask dev keys in plain/JSON/escaped-JSON/.env forms and fail CLOSED on sed errors.
set -euo pipefail
cd "$(dirname "$0")"

log_fail() { :; }
for fn in _redact_sed redact_secrets; do
  body=$(sed -n "/^${fn}() {/,/^}/p" af-scenario-runner.sh)
  [[ -n "$body" ]] || { echo "FAIL: could not extract ${fn}"; exit 1; }
  eval "$body"
  declare -F "$fn" >/dev/null || { echo "FAIL: ${fn} not defined after eval"; exit 1; }
done

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
cd "$work"
ASSERTIONS=0
assert() { ASSERTIONS=$((ASSERTIONS + 1)); [[ "$1" == "0" ]] || { echo "FAIL: $2"; exit 1; }; }

unset AF_DEV_KEY DEV_KEY
f="$work/log.txt"

# 1. Key/value forms: plain, JSON, escaped JSON, alternate key names.
cat > "$f" <<'EOF'
AF_DEV_KEY=plainSecret123
{"appsflyerKey":"jsonSecret456","x":1}
{\"DEV_KEY\":\"escSecret789\"}
afDevKey: camelSecret000
EOF
redact_secrets "$f"
for leaked in plainSecret123 jsonSecret456 escSecret789 camelSecret000; do
  rc=0; grep -qF "$leaked" "$f" || rc=$?
  assert "$((rc == 1 ? 0 : 1))" "leaked $leaked: $(cat "$f")"
done
rc=0; grep -qF 'REDACTED' "$f" || rc=$?; assert "$rc" "no REDACTED marker written"

# 2. Literal values from the environment and from .env (quoted, CRLF) anywhere in the text.
printf '%s\n' 'sdk init with token envLiteralKey99 and dotenvKey12345 done' > "$f"
AF_DEV_KEY=envLiteralKey99
printf 'export DEV_KEY="dotenvKey12345"\r\n' > .env
redact_secrets "$f"
for leaked in envLiteralKey99 dotenvKey12345; do
  rc=0; grep -qF "$leaked" "$f" || rc=$?
  assert "$((rc == 1 ? 0 : 1))" "literal $leaked leaked: $(cat "$f")"
done
unset AF_DEV_KEY; rm -f .env

# 3. Fail closed: when sed fails, the file is withheld, the return is non-zero, no tmp is left behind.
printf '%s\n' 'AF_DEV_KEY=stillSecret123' > "$f"
shim="$work/shim"; mkdir -p "$shim"
printf '#!/bin/sh\nexit 2\n' > "$shim/sed"; chmod +x "$shim/sed"
rc=0; PATH="$shim:$PATH" redact_secrets "$f" || rc=$?
assert "$((rc != 0 ? 0 : 1))" "redact_secrets returned 0 despite sed failure"
rc=0; grep -qF stillSecret123 "$f" || rc=$?
assert "$((rc == 1 ? 0 : 1))" "secret survived sed failure: $(cat "$f")"
rc=0; grep -qF 'REDACTION FAILED' "$f" || rc=$?; assert "$rc" "withheld marker missing"
rc=0; [[ -z "$(ls "$work" | grep -F '.redact.' || true)" ]] || rc=1; assert "$rc" "tmp file left behind"

# 4. Missing file is a no-op.
rc=0; redact_secrets "$work/does-not-exist" || rc=$?; assert "$rc" "missing file must return 0"

echo "PASS: redact_secrets masks key forms and fails closed (${ASSERTIONS} assertions)"
