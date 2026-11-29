#!/usr/bin/env bash
# Bump Android Maven pins and/or refresh committed iOS XCFrameworks for RC-PREP.
# Empty env vars mean "leave current pin alone".
#
# Env (all optional):
#   ANDROID_SDK     af-android-sdk version
#   ANDROID_BRIDGE  af-android-plugin-bridge version
#   IOS_LIB         AppsFlyerLib release tag (AppsFlyerFramework)
#   IOS_RPC         AppsFlyerRPC release tag (appsflyer-apple-rpc)
#   ALLOW_UNVERIFIED_XCFRAMEWORKS  set to 1 to skip codesign/nm checks when the tools are missing
#                     (default: fail closed; use only off-macOS for non-release runs)
#   ANDROID_SDK_BASE  optional override; else resolved from the SDK POM on Maven Central
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"

GRADLE="native/android/shim/build.gradle.kts"
ANDROID_CSPROJ="src/AppsFlyer.Maui.Bindings.Android/AppsFlyer.Maui.Bindings.Android.csproj"
VERSIONS_MD="native/ios/VERSIONS.md"
FW="native/ios/frameworks"
AF_TEAM_ID="6UQAD4B3U2"
RPC_BRIDGE_SYMBOL="_OBJC_CLASS_\$__TtC12AppsFlyerRPC18AppsFlyerRPCBridge"

ver_ok() {
  [[ "$1" =~ ^[0-9]+(\.[0-9]+)+([.-][0-9A-Za-z.+-]+)?$ ]]
}

resolve_sdk_base() {
  local ver="$1" pom base
  # Cloudflare on repo1.maven.org rejects bare curl UAs with 403.
  pom="$(curl -fsSL -A 'Mozilla/5.0' \
    "https://repo1.maven.org/maven2/com/appsflyer/af-android-sdk/${ver}/af-android-sdk-${ver}.pom")"
  base="$(printf '%s\n' "$pom" | sed -n '/af-android-sdk-base/,/<\/dependency>/p' | sed -nE 's|.*<version>([^<]+)</version>.*|\1|p' | head -1)"
  [[ -n "$base" ]] || { echo "Could not resolve af-android-sdk-base from POM for $ver" >&2; exit 1; }
  printf '%s' "$base"
}

bump_android() {
  local sdk="$1" bridge="$2" base="$3"
  echo "Android pins -> sdk=$sdk bridge=$bridge sdk-base=$base"
  sed -i.bak -E \
    -e "s|api\\(\"com\\.appsflyer:af-android-plugin-bridge:[^\"]+\"\\)|api(\"com.appsflyer:af-android-plugin-bridge:${bridge}\")|" \
    -e "s|api\\(\"com\\.appsflyer:af-android-sdk:[^\"]+\"\\)|api(\"com.appsflyer:af-android-sdk:${sdk}\")|" \
    "$GRADLE"
  rm -f "${GRADLE}.bak"
  sed -i.bak -E \
    -e "s|(Include=\"com\\.appsflyer:af-android-plugin-bridge\" Version=\")[^\"]+(\")|\1${bridge}\2|" \
    -e "s|(Include=\"com\\.appsflyer:af-android-sdk\" Version=\")[^\"]+(\")|\1${sdk}\2|" \
    -e "s|(Include=\"com\\.appsflyer:af-android-sdk-base\" Version=\")[^\"]+(\")|\1${base}\2|" \
    "$ANDROID_CSPROJ"
  rm -f "${ANDROID_CSPROJ}.bak"
  # sed exits 0 even when a pattern matches nothing; fail loudly if any pin is missing.
  local pin
  for pin in "af-android-plugin-bridge:${bridge}\"" "af-android-sdk:${sdk}\""; do
    grep -qF "$pin" "$GRADLE" || { echo "Pin not updated in $GRADLE: $pin" >&2; exit 1; }
  done
  for pin in \
    "Include=\"com.appsflyer:af-android-plugin-bridge\" Version=\"${bridge}\"" \
    "Include=\"com.appsflyer:af-android-sdk\" Version=\"${sdk}\"" \
    "Include=\"com.appsflyer:af-android-sdk-base\" Version=\"${base}\""; do
    grep -qF "$pin" "$ANDROID_CSPROJ" || { echo "Pin not updated in $ANDROID_CSPROJ: $pin" >&2; exit 1; }
  done
  grep -n "af-android" "$GRADLE" "$ANDROID_CSPROJ"
}

# Frameworks must be Apple-signed by AppsFlyer's team (macOS only; codesign is absent on Linux).
verify_ios_signature() {
  local fw="$1" out
  codesign --verify --strict "$fw" || { echo "Invalid code signature: $fw" >&2; exit 1; }
  out="$(codesign -dv --verbose=2 "$fw" 2>&1)"
  grep -qxF "TeamIdentifier=${AF_TEAM_ID}" <<< "$out" || {
    echo "Unexpected TeamIdentifier for $fw (want ${AF_TEAM_ID}):" >&2
    grep '^TeamIdentifier=' <<< "$out" >&2 || true
    exit 1
  }
}

# The iOS binding registers this mangled Swift class name (see native/ios/VERSIONS.md).
# If an RPC bump renames or drops it, the binding compiles but fails at runtime.
verify_rpc_bridge_symbol() {
  local xcfw="$1" bin syms found=0
  if ! command -v nm >/dev/null; then
    if [[ "${ALLOW_UNVERIFIED_XCFRAMEWORKS:-}" == "1" ]]; then
      echo "WARNING: nm not available; ALLOW_UNVERIFIED_XCFRAMEWORKS=1 set, skipping ${RPC_BRIDGE_SYMBOL} check" >&2
      return 0
    fi
    echo "nm not available; cannot verify ${RPC_BRIDGE_SYMBOL} (set ALLOW_UNVERIFIED_XCFRAMEWORKS=1 to skip)" >&2
    exit 1
  fi
  for bin in "$xcfw"/*/AppsFlyerRPC.framework/AppsFlyerRPC; do
    [[ -f "$bin" ]] || continue
    found=1
    syms="$(nm -gU "$bin" 2>/dev/null || true)"
    grep -qF "$RPC_BRIDGE_SYMBOL" <<< "$syms" || {
      echo "Symbol ${RPC_BRIDGE_SYMBOL} missing in $bin; update the iOS binding before shipping this RPC version." >&2
      exit 1
    }
  done
  [[ "$found" == "1" ]] || { echo "No AppsFlyerRPC slice binaries found under $xcfw" >&2; exit 1; }
}

refresh_ios() {
  local lib_ver="$1" rpc_ver="$2"
  echo "iOS frameworks -> Lib=$lib_ver RPC=$rpc_ver"
  mkdir -p "$FW/_zips"
  (
    cd "$FW/_zips"
    gh release download "$lib_ver" --repo AppsFlyerSDK/AppsFlyerFramework \
      --pattern "AppsFlyerLib.xcframework.zip" --clobber
    gh release download "$rpc_ver" --repo AppsFlyerSDK/appsflyer-apple-rpc \
      --pattern "AppsFlyerRPC-static.xcframework.zip" --clobber
  )
  rm -rf "$FW/lib/AppsFlyerLib.xcframework" "$FW/rpc-static/AppsFlyerRPC.xcframework"
  unzip -q "$FW/_zips/AppsFlyerLib.xcframework.zip" -d "$FW/lib/"
  unzip -q "$FW/_zips/AppsFlyerRPC-static.xcframework.zip" -d "$FW/rpc-static/"
  # Some RPC zips unpack as AppsFlyerRPC-static.xcframework; product path is AppsFlyerRPC.xcframework.
  if [[ ! -d "$FW/rpc-static/AppsFlyerRPC.xcframework" && -d "$FW/rpc-static/AppsFlyerRPC-static.xcframework" ]]; then
    mv "$FW/rpc-static/AppsFlyerRPC-static.xcframework" "$FW/rpc-static/AppsFlyerRPC.xcframework"
  fi
  test -d "$FW/lib/AppsFlyerLib.xcframework"
  test -d "$FW/rpc-static/AppsFlyerRPC.xcframework"

  if command -v codesign >/dev/null; then
    verify_ios_signature "$FW/lib/AppsFlyerLib.xcframework"
    verify_ios_signature "$FW/rpc-static/AppsFlyerRPC.xcframework"
  elif [[ "${ALLOW_UNVERIFIED_XCFRAMEWORKS:-}" == "1" ]]; then
    echo "WARNING: codesign not available; ALLOW_UNVERIFIED_XCFRAMEWORKS=1 set, skipping XCFramework signature verification" >&2
  else
    echo "codesign not available; cannot verify XCFramework signatures." >&2
    echo "Run on macOS, or set ALLOW_UNVERIFIED_XCFRAMEWORKS=1 to skip verification (not for release builds)." >&2
    exit 1
  fi

  verify_rpc_bridge_symbol "$FW/rpc-static/AppsFlyerRPC.xcframework"

  # Refresh the pin table + download commands in VERSIONS.md (awk: portable vs BSD/GNU sed).
  awk -v lib="$lib_ver" -v rpc="$rpc_ver" '
    /^\| AppsFlyerLib \|/ {
      printf "| AppsFlyerLib | %s | https://github.com/AppsFlyerSDK/AppsFlyerFramework/releases/tag/%s |\n", lib, lib
      next
    }
    /^\| AppsFlyerRPC \|/ {
      printf "| AppsFlyerRPC | %s | https://github.com/AppsFlyerSDK/appsflyer-apple-rpc/releases/tag/%s |\n", rpc, rpc
      next
    }
    /gh release download .* --repo AppsFlyerSDK\/AppsFlyerFramework/ {
      sub(/gh release download [^ ]+/, "gh release download " lib)
    }
    /gh release download .* --repo AppsFlyerSDK\/appsflyer-apple-rpc/ {
      sub(/gh release download [^ ]+/, "gh release download " rpc)
    }
    { print }
  ' "$VERSIONS_MD" > "${VERSIONS_MD}.tmp"
  mv "${VERSIONS_MD}.tmp" "$VERSIONS_MD"
  sed -n '1,15p' "$VERSIONS_MD"
}

ANDROID_SDK="${ANDROID_SDK:-}"
ANDROID_BRIDGE="${ANDROID_BRIDGE:-}"
IOS_LIB="${IOS_LIB:-}"
IOS_RPC="${IOS_RPC:-}"
ANDROID_SDK_BASE="${ANDROID_SDK_BASE:-}"

if [[ -n "$ANDROID_SDK" || -n "$ANDROID_BRIDGE" ]]; then
  [[ -n "$ANDROID_SDK" && -n "$ANDROID_BRIDGE" ]] || {
    echo "ANDROID_SDK and ANDROID_BRIDGE must both be set to bump Android pins" >&2
    exit 1
  }
  ver_ok "$ANDROID_SDK" || { echo "Bad ANDROID_SDK: $ANDROID_SDK" >&2; exit 1; }
  ver_ok "$ANDROID_BRIDGE" || { echo "Bad ANDROID_BRIDGE: $ANDROID_BRIDGE" >&2; exit 1; }
  if [[ -z "$ANDROID_SDK_BASE" ]]; then
    ANDROID_SDK_BASE="$(resolve_sdk_base "$ANDROID_SDK")"
  fi
  ver_ok "$ANDROID_SDK_BASE" || { echo "Bad ANDROID_SDK_BASE: $ANDROID_SDK_BASE" >&2; exit 1; }
  bump_android "$ANDROID_SDK" "$ANDROID_BRIDGE" "$ANDROID_SDK_BASE"
fi

if [[ -n "$IOS_LIB" || -n "$IOS_RPC" ]]; then
  [[ -n "$IOS_LIB" && -n "$IOS_RPC" ]] || {
    echo "IOS_LIB and IOS_RPC must both be set to refresh iOS frameworks" >&2
    exit 1
  }
  ver_ok "$IOS_LIB" || { echo "Bad IOS_LIB: $IOS_LIB" >&2; exit 1; }
  ver_ok "$IOS_RPC" || { echo "Bad IOS_RPC: $IOS_RPC" >&2; exit 1; }
  command -v gh >/dev/null || { echo "gh is required to download iOS releases" >&2; exit 1; }
  refresh_ios "$IOS_LIB" "$IOS_RPC"
fi

if [[ -z "$ANDROID_SDK" && -z "$ANDROID_BRIDGE" && -z "$IOS_LIB" && -z "$IOS_RPC" ]]; then
  echo "No native pin inputs; leaving Android/iOS pins unchanged."
fi
