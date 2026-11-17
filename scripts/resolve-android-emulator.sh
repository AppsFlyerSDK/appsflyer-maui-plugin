#!/usr/bin/env bash
# Pick an x86_64 system image available to sdkmanager on this runner.
# Writes api-level + target to GITHUB_OUTPUT (and stdout).
# Fallback: API 34 / google_apis (emulator-runner can still download it).
set -euo pipefail

SDK="${ANDROID_HOME:-${ANDROID_SDK_ROOT:-}}"
if [[ -z "$SDK" ]]; then
  for d in /usr/local/lib/android/sdk "$HOME/Android/Sdk"; do
    [[ -d "$d" ]] && SDK=$d && break
  done
fi
export ANDROID_HOME="${SDK:-}"
export ANDROID_SDK_ROOT="${SDK:-}"

SM=""
if [[ -n "$SDK" ]]; then
  shopt -s nullglob
  for c in \
    "$SDK/cmdline-tools/latest/bin/sdkmanager" \
    "$SDK/cmdline-tools/"*/bin/sdkmanager; do
    [[ -x "$c" ]] && SM=$c && break
  done
  shopt -u nullglob
fi
command -v sdkmanager >/dev/null 2>&1 && SM="${SM:-$(command -v sdkmanager)}"

LIST=""
if [[ -n "$SM" ]]; then
  # --list prints available packages; ignore license prompts / non-zero.
  LIST="$("$SM" --list 2>/dev/null || true)"
fi

pick=""
target=""
# Highest API first; prefer google_apis (default images often missing for recent APIs).
for api in 35 34 33 32 31 30; do
  for t in google_apis google_apis_playstore default aosp_atd; do
    if printf '%s\n' "$LIST" | grep -qE "system-images;android-${api};${t};x86_64"; then
      pick=$api
      target=$t
      break 2
    fi
  done
done

if [[ -z "$pick" ]]; then
  echo "::warning::Could not enumerate system images from sdkmanager; defaulting to API 34 google_apis"
  pick=34
  target=google_apis
fi

echo "Resolved Android emulator: api-level=$pick target=$target arch=x86_64"
if [[ -n "${GITHUB_OUTPUT:-}" ]]; then
  {
    echo "api-level=$pick"
    echo "target=$target"
  } >> "$GITHUB_OUTPUT"
fi
