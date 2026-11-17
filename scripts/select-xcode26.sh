#!/usr/bin/env bash
# net10.0-ios26.0 pins the iOS 26.0 platform pack, which validates against Xcode 26.0.x.
set -e
shopt -s nullglob
candidates=(/Applications/Xcode_26.0*.app)
(( ${#candidates[@]} )) || candidates=(/Applications/Xcode_26*.app)
(( ${#candidates[@]} )) || { echo "::error::No Xcode 26 on this runner"; exit 1; }
XCODE="$(printf '%s\n' "${candidates[@]}" | sort -V | tail -1)"
sudo xcode-select -s "$XCODE"
xcodebuild -version
