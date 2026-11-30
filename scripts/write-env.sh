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
  if [[ -z "${line//[[:space:]]/}" || "$line" == \#* ]]; then continue; fi
  [[ "$line" == *=* ]] || continue
  line="${line#export }"
  val="${line#*=}"; val="${val%$'\r'}"
  val="${val%"${val##*[![:space:]]}"}"
  val="${val%\"}"; val="${val#\"}"; val="${val%\'}"; val="${val#\'}"
  if [[ ${#val} -ge 4 ]]; then echo "::add-mask::${val}"; fi
done <<< "$ENV_FILE"
printf '%s\n' "$ENV_FILE" > .env && chmod 600 .env
