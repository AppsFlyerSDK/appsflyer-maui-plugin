#!/usr/bin/env bash
# redact_secrets must mask dev keys in plain/JSON/escaped-JSON/.env forms and fail CLOSED on sed errors.
set -euo pipefail
cd "$(dirname "$0")"

log_fail() { :; }
for fn in _redact_sed redact_secrets scrub_ids scrub_ids_file; do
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

# 2b. .env syntax aligned with QaEnv.targets: spaces around '=', inline comments, leading whitespace.
printf '%s\n' 'logs with spacedSecret12 and commentSecret99 plus inline note intact' > "$f"
cat > .env <<'EOF'
  DEV_KEY = "spacedSecret12"
AF_DEV_KEY = commentSecret99 # inline note
EOF
redact_secrets "$f"
for leaked in spacedSecret12 commentSecret99; do
  rc=0; grep -qF "$leaked" "$f" || rc=$?
  assert "$((rc == 1 ? 0 : 1))" "dotenv variant $leaked leaked: $(cat "$f")"
done
rc=0; grep -qF 'inline note intact' "$f" || rc=$?; assert "$rc" "non-secret text altered: $(cat "$f")"
rm -f .env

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

# 5. scrub_ids_file: masks device/customer IDs in place and fails closed on sed error.
printf '%s\n' 'preparing data: {"advertiserId":"38400000-8cf0-11bd-b23e-10b96e40000d","appUserId":"e2e_user_42","customer_user_id":"cust_998877"}' > "$f"
scrub_ids_file "$f"
for leaked in 38400000-8cf0 e2e_user_42 cust_998877; do
  rc=0; grep -qF "$leaked" "$f" || rc=$?
  assert "$((rc == 1 ? 0 : 1))" "scrub_ids_file leaked $leaked: $(cat "$f")"
done
rc=0; grep -qF '<id>' "$f" || rc=$?; assert "$rc" "no <id> marker written by scrub_ids_file"

printf '%s\n' '{"appUserId":"still_e2e_user_42"}' > "$f"
rc=0; PATH="$shim:$PATH" scrub_ids_file "$f" || rc=$?
assert "$((rc != 0 ? 0 : 1))" "scrub_ids_file returned 0 despite sed failure"
rc=0; grep -qF still_e2e_user_42 "$f" || rc=$?
assert "$((rc == 1 ? 0 : 1))" "id survived scrub_ids_file sed failure: $(cat "$f")"
rc=0; grep -qF 'ID SCRUB FAILED' "$f" || rc=$?; assert "$rc" "scrub withheld marker missing"
rc=0; [[ -z "$(ls "$work" | grep -F '.scrub.' || true)" ]] || rc=1; assert "$rc" "scrub tmp file left behind"
rc=0; scrub_ids_file "$work/does-not-exist" || rc=$?; assert "$rc" "scrub_ids_file missing file must return 0"

echo "PASS: redact_secrets and scrub_ids_file mask sensitive values and fail closed (${ASSERTIONS} assertions)"
