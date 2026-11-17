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
xcrun simctl boot "$UDID"
xcrun simctl bootstatus "$UDID" -b
echo "IOS_SIMULATOR_UDID=$UDID" >> "$GITHUB_ENV"
