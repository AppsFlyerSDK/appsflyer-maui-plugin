#!/usr/bin/env bash
# Boots a plain iPhone on the newest iOS 17/18 runtime and exports IOS_SIMULATOR_UDID.
# iOS 17.0 prompts "Open in <App>?" for custom-scheme openurl, which CI can't
# dismiss; iOS 17.4+/18.x deliver the URL directly.
set -euo pipefail
DEVICES_JSON="$(xcrun simctl list -j devices available)"
UDID="$(echo "$DEVICES_JSON" | jq -r '
  .devices
  | to_entries
  | map(select(.key | test("iOS-1[78]")))
  | sort_by(.key) | reverse
  | map(.value | map(select(.name | test("^iPhone 1[5-7]$"))) | first | select(. != null))
  | first // empty
  | .udid // empty
')"
if [[ -z "$UDID" ]]; then
  echo "No plain iPhone 15/16/17 on iOS 17/18; falling back to first available iPhone."
  UDID="$(echo "$DEVICES_JSON" | jq -r '.devices[][] | select(.name | test("^iPhone")) | .udid' | head -1)"
fi
[[ -n "$UDID" ]] || { echo "::error::No iOS simulator available"; exit 1; }
boot_out="$(xcrun simctl boot "$UDID" 2>&1)" || {
  [[ "$boot_out" == *"current state: Booted"* ]] || { echo "$boot_out" >&2; exit 1; }
  echo "Simulator $UDID already booted."
}
# No GNU timeout on macOS: run bootstatus in the background under a 180s watchdog.
xcrun simctl bootstatus "$UDID" -b &
bs_pid=$!
for _ in $(seq 1 180); do
  kill -0 "$bs_pid" 2>/dev/null || break
  sleep 1
done
if kill -0 "$bs_pid" 2>/dev/null; then
  kill "$bs_pid" 2>/dev/null || true
  echo "::error::Simulator $UDID did not finish booting within 180s"
  exit 1
fi
wait "$bs_pid"
echo "IOS_SIMULATOR_UDID=$UDID" >> "$GITHUB_ENV"
