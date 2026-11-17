#!/usr/bin/env bash
# Prints the native SDK pins committed on the current checkout as key=value lines
# (GITHUB_OUTPUT format), for release Slack messages.
set -euo pipefail
cd "$(dirname "$0")/.."
GRADLE=native/android/shim/build.gradle.kts
echo "android_sdk=$(sed -nE 's|.*af-android-sdk:([^"]+)".*|\1|p' "$GRADLE" | head -1)"
echo "android_bridge=$(sed -nE 's|.*af-android-plugin-bridge:([^"]+)".*|\1|p' "$GRADLE" | head -1)"
echo "ios_lib=$(awk -F'|' '/\| AppsFlyerLib \|/ {gsub(/ /,"",$3); print $3; exit}' native/ios/VERSIONS.md)"
echo "ios_rpc=$(awk -F'|' '/\| AppsFlyerRPC \|/ {gsub(/ /,"",$3); print $3; exit}' native/ios/VERSIONS.md)"
