#!/usr/bin/env bash
# Pull pinned RPC schema from appsflyerrnd/appsflyer-plugins-rpc-schema.
# After this script, run: dotnet run --project tools/RpcCodegen (or run 'make update-schema' to do both).
# Repo is private: authenticate via `gh auth login`, or set GH_TOKEN / GITHUB_TOKEN in .env or your shell.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT"

TMP="$(mktemp)"
trap 'rm -f "$TMP"' EXIT

# Parse only GH_TOKEN, GITHUB_TOKEN, and SCHEMA_REF from .env without sourcing it.
# Pre-set shell env wins over .env (if either token is pre-set, skip both token vars from .env).
if [[ -f .env ]]; then
  _preset_token=0
  if [[ -n "${GH_TOKEN:-}" || -n "${GITHUB_TOKEN:-}" ]]; then
    _preset_token=1
  fi
  _preset_schema_ref=0
  if [[ -n "${SCHEMA_REF:-}" ]]; then
    _preset_schema_ref=1
  fi
  _env_gh_token=""
  _env_github_token=""
  _env_schema_ref=""
  while IFS= read -r line || [[ -n "$line" ]]; do
    line="${line%$'\r'}"
    ws="${line%%[![:blank:]]*}"; line="${line#"$ws"}"
    if [[ -z "$line" || "$line" == \#* ]]; then continue; fi
    if [[ "$line" == export[[:blank:]]* ]]; then
      line="${line#export}"
      ws="${line%%[![:blank:]]*}"; line="${line#"$ws"}"
    fi
    [[ "$line" == *=* ]] || continue
    key="${line%%=*}"
    ws="${key##*[![:blank:]]}"; key="${key%"$ws"}"
    case "$key" in
      GH_TOKEN|GITHUB_TOKEN|SCHEMA_REF) ;;
      *) continue ;;
    esac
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
    case "$key" in
      GH_TOKEN)     _env_gh_token="$val" ;;
      GITHUB_TOKEN) _env_github_token="$val" ;;
      SCHEMA_REF)   _env_schema_ref="$val" ;;
    esac
  done < .env

  if [[ "$_preset_token" == "0" ]]; then
    if [[ -n "$_env_gh_token" ]]; then export GH_TOKEN="$_env_gh_token"; else unset GH_TOKEN; fi
    if [[ -n "$_env_github_token" ]]; then export GITHUB_TOKEN="$_env_github_token"; else unset GITHUB_TOKEN; fi
  fi
  if [[ "$_preset_schema_ref" == "0" && -n "$_env_schema_ref" ]]; then
    SCHEMA_REF="$_env_schema_ref"
  fi
fi

REF="${SCHEMA_REF:-master}"
if [[ ! "$REF" =~ ^[A-Za-z0-9._/-]+$ ]]; then
  echo "Invalid SCHEMA_REF: only A-Za-z0-9._/- allowed." >&2
  exit 1
fi

if ! gh api \
    -H "Accept: application/vnd.github.raw" \
    "repos/appsflyerrnd/appsflyer-plugins-rpc-schema/contents/appsflyer-plugins-rpc-schema.json?ref=${REF}" > "$TMP" \
  || ! python3 -c 'import json, sys; d = json.load(open(sys.argv[1], encoding="utf-8-sig")); assert isinstance(d, dict) and "methods" in d' "$TMP"; then
  echo "Failed to download appsflyer-plugins-rpc-schema.json@${REF}." >&2
  echo "Run 'gh auth login' or set GH_TOKEN in .env (GitHub PAT with repo read)." >&2
  exit 1
fi

# Best effort: record which commit the ref resolved to so schema changes are reviewable.
SHA="$(gh api "repos/appsflyerrnd/appsflyer-plugins-rpc-schema/commits/${REF}" --jq .sha 2>/dev/null || true)"

mkdir -p schema
mv "$TMP" schema/appsflyer-plugins-rpc-schema.json
echo "Schema source: appsflyerrnd/appsflyer-plugins-rpc-schema@${REF} (${SHA:-unresolved sha})"
echo "Wrote schema/appsflyer-plugins-rpc-schema.json (run 'dotnet run --project tools/RpcCodegen' to regenerate src/AppsFlyer.Maui/Generated)"
