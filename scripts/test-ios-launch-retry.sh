#!/usr/bin/env bash
# ios_launch must survive `simctl install` returning before FrontBoard registers the app.
set -euo pipefail
cd "$(dirname "$0")"

log_info() { :; }; log_warn() { :; }; log_fail() { :; }; log_debug() { :; }
ios_ensure_udid() { :; }
sleep() { :; }
eval "$(sed -n '/^ios_launch() {/,/^}/p' af-scenario-runner.sh)"

# shellcheck disable=SC2034  # read by the eval'd ios_launch
IOS_UDID=TEST-UDID PACKAGE_NAME=com.appsflyer.engagement
# xcrun runs inside $(...), so the launch counter has to live in a file.
counter=$(mktemp)
trap 'rm -f "$counter"' EXIT
xcrun() {
  local calls=$(( $(cat "$counter") + 1 ))
  echo "$calls" > "$counter"
  if (( calls < 3 )); then
    echo "The request was denied by service delegate (SBMainWorkspace) for reason: NotFound (\"Application \"$PACKAGE_NAME\" is unknown to FrontBoard\")."
    return 4
  fi
  echo "$PACKAGE_NAME: 4242"
}

echo 0 > "$counter"
ios_launch >/dev/null
[[ "$IOS_LAST_PID" == 4242 ]] || { echo "FAIL: IOS_LAST_PID='$IOS_LAST_PID' after $(cat "$counter") launches"; exit 1; }

echo -100 > "$counter"
if ios_launch >/dev/null; then echo "FAIL: ios_launch succeeded while FrontBoard never registered the app"; exit 1; fi

echo "PASS: ios_launch retries FrontBoard NotFound and fails once retries run out"
