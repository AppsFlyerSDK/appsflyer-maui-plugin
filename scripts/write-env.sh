#!/usr/bin/env bash
# Write the ENV_FILE secret to ./.env (mode 600) and register every value of
# length >= 4 as a GitHub Actions mask so it never shows up in logs.
#
# Input: ENV_FILE env var (contents of .env). If unset, argv[1] is used.
# Usage (workflow step):
#   env:
#     ENV_FILE: ${{ secrets.ENV_FILE }}
#   run: bash scripts/write-env.sh
set -euo pipefail

ENV_FILE="${ENV_FILE:-${1:-}}"
: "${ENV_FILE:?ENV_FILE secret is not set}"

while IFS= read -r line || [[ -n "$line" ]]; do
  line="${line%$'\r'}"
  ws="${line%%[![:blank:]]*}"; line="${line#"$ws"}"
  if [[ -z "$line" || "$line" == \#* ]]; then continue; fi
  if [[ "$line" == export[[:blank:]]* ]]; then
    line="${line#export}"
    ws="${line%%[![:blank:]]*}"; line="${line#"$ws"}"
  fi
  [[ "$line" == *=* ]] || continue
  val="${line#*=}"
  ws="${val%%[![:blank:]]*}"; val="${val#"$ws"}"
  if [[ "$val" == \"*\"* ]]; then
    val="${val#\"}"
    val="${val%%\"*}"
  elif [[ "$val" == \'*\'* ]]; then
    val="${val#\'}"
    val="${val%%\'*}"
  else
    val="${val%%#*}"
    ws="${val##*[![:blank:]]}"; val="${val%"$ws"}"
  fi
  if [[ ${#val} -ge 4 ]]; then echo "::add-mask::${val}"; fi
done <<< "$ENV_FILE"
umask 077
printf '%s\n' "$ENV_FILE" > .env && chmod 600 .env
