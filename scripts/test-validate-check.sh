#!/usr/bin/env bash
# validate_check must emit valid JSON when patterns contain quotes and honor per-platform patterns.
set -euo pipefail
cd "$(dirname "$0")"

log_debug() { :; }
eval "$(sed -n '/^validate_check() {/,/^}/p' af-scenario-runner.sh)"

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

# 3. Actual phase_5 checks from .af-e2e/test-plan.json: strict native payload on Android, [AF_QA] identity event on iOS.
plan="../.af-e2e/test-plan.json"
uid_check=$(jq -c '.phases[] | select(.id=="phase_5") | .checks[] | select(.id=="user_id_in_payload")' "$plan")
add_check=$(jq -c '.phases[] | select(.id=="phase_5") | .checks[] | select(.id=="additional_data_in_payload")' "$plan")

printf '%s\n' '[AF_QA][logEvent] name=af_qa_identity_check params={customer_user_id: e2e_user_42, tenant: qa_eu, experiment: rc_pipeline_v1}' > "$tmp"

PLATFORM=ios
[[ "$(validate_check "$tmp" "$uid_check" | jq -r '.status')" == "PASS" ]] || { echo "FAIL: iOS user_id_in_payload did not pass"; exit 1; }
[[ "$(validate_check "$tmp" "$add_check" | jq -r '.status')" == "PASS" ]] || { echo "FAIL: iOS additional_data_in_payload did not pass"; exit 1; }

PLATFORM=android
[[ "$(validate_check "$tmp" "$uid_check" | jq -r '.status')" == "FAIL" ]] || { echo "FAIL: Android user_id_in_payload must not pass on [AF_QA]-only logs"; exit 1; }
[[ "$(validate_check "$tmp" "$add_check" | jq -r '.status')" == "FAIL" ]] || { echo "FAIL: Android additional_data_in_payload must not pass on [AF_QA]-only logs"; exit 1; }

printf '%s\n' 'AppsFlyer_7.0.4: preparing data: {"appUserId":"e2e_user_42","tenant":"qa_eu"}' >> "$tmp"
[[ "$(validate_check "$tmp" "$uid_check" | jq -r '.status')" == "PASS" ]] || { echo "FAIL: Android user_id_in_payload failed on native preparing data"; exit 1; }
[[ "$(validate_check "$tmp" "$add_check" | jq -r '.status')" == "PASS" ]] || { echo "FAIL: Android additional_data_in_payload failed on native preparing data"; exit 1; }

echo "PASS: validate_check JSON escaping and per-platform phase_5 patterns verified"
