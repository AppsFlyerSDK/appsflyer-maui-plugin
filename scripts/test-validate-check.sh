#!/usr/bin/env bash
# validate_check must emit valid JSON when patterns contain quotes and honor per-platform patterns.
set -euo pipefail
cd "$(dirname "$0")"

log_debug() { :; }
for fn in validate_check scrub_ids; do
  body=$(sed -n "/^${fn}() {/,/^}/p" af-scenario-runner.sh)
  [[ -n "$body" ]] || { echo "FAIL: could not extract ${fn} from af-scenario-runner.sh"; exit 1; }
  eval "$body"
  declare -F "$fn" >/dev/null || { echo "FAIL: ${fn} not defined after eval"; exit 1; }
done

ASSERTIONS=0
# expect <expected-status> <label> <validate_check output>
expect() {
  local got
  got=$(printf '%s' "$3" | jq -r '.status')
  ASSERTIONS=$((ASSERTIONS + 1))
  [[ "$got" == "$1" ]] || { echo "FAIL: $2: expected $1, got $got: $3"; exit 1; }
}

tmp=$(mktemp)
trap 'rm -f "$tmp"' EXIT

# 1. Failing regex_match with embedded double quotes must still emit valid JSON.
printf '%s\n' '[AF_QA][setCustomerUserId] result: e2e_user_42' > "$tmp"
PLATFORM=ios
quoted_regex='{"id":"q1","type":"regex_match","pattern":"(preparing data:|\"customer_user_id\").*e2e_user_42","fail_action":"fail"}'
out=$(validate_check "$tmp" "$quoted_regex")
status=$(printf '%s' "$out" | jq -r '.status')
[[ "$status" == "FAIL" ]] || { echo "FAIL: expected FAIL for unmatched quoted regex, got: $out"; exit 1; }

# 2. Failing log_contains with embedded double quotes must still emit valid JSON.
quoted_contains='{"id":"q2","type":"log_contains","pattern":"\"key\":\"val\"","fail_action":"warn"}'
out=$(validate_check "$tmp" "$quoted_contains")
status=$(printf '%s' "$out" | jq -r '.status')
[[ "$status" == "WARN" ]] || { echo "FAIL: expected WARN for unmatched quoted log_contains, got: $out"; exit 1; }

# 3. Actual phase_5 checks from .af-e2e/test-plan.json: native payload on Android (FAIL when missing);
# iOS cannot observe the payload, so the QA app's own [AF_QA] echo must never produce PASS (WARN: unverified).
plan="../.af-e2e/test-plan.json"
uid_check=$(jq -c '.phases[] | select(.id=="phase_5") | .checks[] | select(.id=="user_id_in_payload")' "$plan")
add_check=$(jq -c '.phases[] | select(.id=="phase_5") | .checks[] | select(.id=="additional_data_in_payload")' "$plan")

printf '%s\n' '[AF_QA][logEvent] name=af_qa_identity_check params={customer_user_id: e2e_user_42, tenant: qa_eu, experiment: rc_pipeline_v1}' > "$tmp"

PLATFORM=ios
expect WARN "iOS user_id_in_payload must WARN on the QA echo" "$(validate_check "$tmp" "$uid_check")"
expect WARN "iOS additional_data_in_payload must WARN on the QA echo" "$(validate_check "$tmp" "$add_check")"

PLATFORM=android
expect FAIL "Android user_id_in_payload must FAIL on [AF_QA]-only logs" "$(validate_check "$tmp" "$uid_check")"
expect FAIL "Android additional_data_in_payload must FAIL on [AF_QA]-only logs" "$(validate_check "$tmp" "$add_check")"

printf '%s\n' 'AppsFlyer_7.0.4: preparing data: {"eventName":"af_qa_custom_purchase","eventValue":"{\"metadata\":{\"tenant\":\"qa_eu\"}}"}' >> "$tmp"
expect FAIL "Android additional_data_in_payload must FAIL on custom event metadata.tenant without custom_data" "$(validate_check "$tmp" "$add_check")"

printf '%s\n' 'AppsFlyer_7.0.4: preparing data: {"appUserId":"e2e_user_42","customData":"{\"tenant\":\"qa_eu\",\"experiment\":\"rc_pipeline_v1\"}"}' >> "$tmp"
expect PASS "Android user_id_in_payload on native preparing data" "$(validate_check "$tmp" "$uid_check")"
expect PASS "Android additional_data_in_payload on native preparing data" "$(validate_check "$tmp" "$add_check")"

PLATFORM=unknown
expect FAIL "per-platform fail_action defaults to FAIL for unknown platform" "$(validate_check "$tmp" '{"id":"fa1","type":"log_contains","pattern":"never-matches","fail_action":{"ios":"warn"}}')"

# 4. absent: literal by default, ERE with "regex": true.
printf '%s\n' '[AF_QA][logEvent] error: boom' 'clean line' > "$tmp"
expect FAIL "absent literal finds bracketed text" "$(validate_check "$tmp" '{"id":"a1","type":"absent","patterns":["[AF_QA][logEvent] error:"]}')"
expect PASS "absent literal, text not present" "$(validate_check "$tmp" '{"id":"a2","type":"absent","patterns":["[AF_QA][startSDK] error:"]}')"
expect PASS "absent literal must not treat [..] as a regex class" "$(validate_check "$tmp" '{"id":"a3","type":"absent","patterns":["[AF_QA][logEvent] erro."]}')"
expect FAIL "absent regex matches" "$(validate_check "$tmp" '{"id":"a4","type":"absent","regex":true,"patterns":["error: bo+m"]}')"
expect PASS "absent regex, no match" "$(validate_check "$tmp" '{"id":"a5","type":"absent","regex":true,"patterns":["error: bo{5}m"]}')"

# 5. count_matches with per-platform pattern objects.
printf '%s\n' 'response code:200 OK' 'response code:200 OK' 'response_status=200' > "$tmp"
count_check='{"id":"c1","type":"count_matches","pattern":{"android":"response code:200 OK","ios":"response_status=200"},"minimum":2}'
PLATFORM=android; expect PASS "count_matches android pattern (2 >= 2)" "$(validate_check "$tmp" "$count_check")"
PLATFORM=ios;     expect FAIL "count_matches ios pattern (1 < 2)" "$(validate_check "$tmp" "$count_check")"

# 6. Empty / missing pattern, grep errors, and unknown types must fail closed (never PASS), even with fail_action warn.
for t in log_contains count_matches regex_match; do
  PLATFORM=ios
  expect FAIL "$t missing platform key" "$(validate_check "$tmp" '{"id":"m1","type":"'$t'","pattern":{"android":"response"},"fail_action":"warn"}')"
  expect FAIL "$t empty string pattern" "$(validate_check "$tmp" '{"id":"m2","type":"'$t'","pattern":""}')"
  expect FAIL "$t no pattern key" "$(validate_check "$tmp" '{"id":"m3","type":"'$t'"}')"
  PLATFORM=""
  expect FAIL "$t empty PLATFORM with pattern object" "$(validate_check "$tmp" '{"id":"m4","type":"'$t'","pattern":{"android":"response"}}')"
done
expect FAIL "absent empty patterns list" "$(validate_check "$tmp" '{"id":"m5","type":"absent","patterns":[]}')"
expect FAIL "absent no patterns key" "$(validate_check "$tmp" '{"id":"m6","type":"absent"}')"
expect FAIL "absent empty-string pattern" "$(validate_check "$tmp" '{"id":"m7","type":"absent","patterns":["nothing-here",""]}')"
expect FAIL "absent invalid regex" "$(validate_check "$tmp" '{"id":"m8","type":"absent","regex":true,"patterns":["(unclosed"]}')"
expect FAIL "absent missing log file" "$(validate_check "${tmp}.missing" '{"id":"m9","type":"absent","patterns":["anything"]}')"
expect FAIL "unknown check type" "$(validate_check "$tmp" '{"id":"m10","type":"regex_matc","pattern":"response"}')"

# 7. suppressed_event_no_http from the real plan against sample logs.
sup_check=$(jq -c '[.phases[].checks[] | select(.id=="suppressed_event_no_http")][0]' "$plan")
[[ -n "$sup_check" && "$sup_check" != "null" ]] || { echo "FAIL: suppressed_event_no_http not found in plan"; exit 1; }
PLATFORM=android
printf '%s\n' '[AF_QA][logEvent] name=af_qa_suppressed params={}' 'AppsFlyer_7.0.4: response code:200 OK' > "$tmp"
expect PASS "suppressed: only the QA app's own log line" "$(validate_check "$tmp" "$sup_check")"
printf '%s\n' 'AppsFlyer_7.0.4: preparing data: {"eventName":"af_qa_suppressed"}' > "$tmp"
expect FAIL "suppressed: native preparing data leak" "$(validate_check "$tmp" "$sup_check")"
printf '%s\n' 'AppsFlyerLib: sendTrackingWithEvent: af_qa_suppressed' > "$tmp"
expect FAIL "suppressed: sendTrackingWithEvent leak" "$(validate_check "$tmp" "$sup_check")"

# 7b. suppressed_event_control: Android native stop log; iOS QA suppressed: line (Sdk code 11 path).
ctl_check=$(jq -c '[.phases[].checks[] | select(.id=="suppressed_event_control")][0]' "$plan")
[[ -n "$ctl_check" && "$ctl_check" != "null" ]] || { echo "FAIL: suppressed_event_control not found in plan"; exit 1; }
PLATFORM=android
printf '%s\n' 'AppsFlyer_7.0.4: AppsFlyer SDK is stopped: the request was not sent to the server' > "$tmp"
expect PASS "control android native stop log" "$(validate_check "$tmp" "$ctl_check")"
PLATFORM=ios
printf '%s\n' '[AF_QA][logEvent(af_qa_suppressed)] error: code=11 msg=logEvent completed with error' > "$tmp"
expect FAIL "control ios must not PASS on Error path (code 11 without suppressed:)" "$(validate_check "$tmp" "$ctl_check")"
printf '%s\n' '[AF_QA][logEvent(af_qa_suppressed)] suppressed: code=11 msg=logEvent completed with error' > "$tmp"
expect PASS "control ios suppressed: line" "$(validate_check "$tmp" "$ctl_check")"

# 8. Evidence must not carry device/customer identifiers.
printf '%s\n' 'preparing data: {"advertiserId":"38400000-8cf0-11bd-b23e-10b96e40000d","oaid":"OAID123456","android_id":"a1b2c3d4e5f6","customer_user_id":"cust_998877"}' > "$tmp"
PLATFORM=android
out=$(validate_check "$tmp" '{"id":"e1","type":"regex_match","pattern":"preparing data:"}')
expect PASS "evidence scrub check passes" "$out"
for leaked in 38400000-8cf0 OAID123456 a1b2c3d4e5f6 cust_998877; do
  ASSERTIONS=$((ASSERTIONS + 1))
  if printf '%s' "$out" | grep -qF "$leaked"; then echo "FAIL: evidence leaked ${leaked}: $out"; exit 1; fi
done

echo "PASS: validate_check JSON escaping, per-platform patterns, absent, count_matches, fail-closed empty patterns, suppressed_event, evidence scrub (${ASSERTIONS} assertions)"
