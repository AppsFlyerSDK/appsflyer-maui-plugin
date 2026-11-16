#!/usr/bin/env bash
# Pull pinned RPC schema from appsflyerrnd/appsflyer-plugins-rpc-schema. The AppsFlyer.Maui build runs RpcCodegen.
# Repo is private: authenticate via `gh auth login`, or set GH_TOKEN / GITHUB_TOKEN in .env or your shell.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT"

if [[ -f .env ]]; then
  while IFS= read -r line || [[ -n "$line" ]]; do
    line="${line%$'\r'}"
    if [[ "$line" =~ ^[[:space:]]*$ || "$line" =~ ^[[:space:]]*\# ]]; then
      continue
    fi
    line="${line#"${line%%[![:space:]]*}"}"
    if [[ "$line" == export[[:space:]]* ]]; then
      line="${line#export}"
      line="${line#"${line%%[![:space:]]*}"}"
    fi
    if [[ "$line" != *=* ]]; then
      continue
    fi
    key="${line%%=*}"
    key="${key%"${key##*[![:space:]]}"}"
    val="${line#*=}"
    val="${val#"${val%%[![:space:]]*}"}"
    val="${val%"${val##*[![:space:]]}"}"
    if [[ "$val" == \"*\" ]]; then
      val="${val#\"}"
      val="${val%\"}"
    elif [[ "$val" == \'*\' ]]; then
      val="${val#\'}"
      val="${val%\'}"
    fi
    case "$key" in
      GH_TOKEN) GH_TOKEN="${GH_TOKEN:-$val}" ;;
      GITHUB_TOKEN) GITHUB_TOKEN="${GITHUB_TOKEN:-$val}" ;;
      SCHEMA_REF) SCHEMA_REF="${SCHEMA_REF:-$val}" ;;
    esac
  done < .env
fi

REF="${SCHEMA_REF:-main}"
if [[ ! "$REF" =~ ^[A-Za-z0-9._/-]+$ ]]; then
  echo "Invalid SCHEMA_REF: only A-Za-z0-9._/- allowed." >&2
  exit 1
fi

TMP="$(mktemp)"
trap 'rm -f "$TMP"' EXIT

token="${GH_TOKEN:-${GITHUB_TOKEN:-}}"
[[ -n "$token" ]] && export GH_TOKEN="$token"
if ! gh api \
    -H "Accept: application/vnd.github.raw" \
    "repos/appsflyerrnd/appsflyer-plugins-rpc-schema/contents/appsflyer-plugins-rpc-schema.json?ref=${REF}" > "$TMP" \
  || ! python3 -c 'import json, sys; d = json.load(open(sys.argv[1], encoding="utf-8-sig")); assert isinstance(d, dict) and "methods" in d' "$TMP"; then
  echo "Failed to download appsflyer-plugins-rpc-schema.json@${REF}." >&2
  echo "Run 'gh auth login' or set GH_TOKEN in .env (GitHub PAT with repo read)." >&2
  exit 1
fi

mkdir -p schema
mv "$TMP" schema/appsflyer-plugins-rpc-schema.json
echo "Wrote schema/appsflyer-plugins-rpc-schema.json (the next build regenerates src/AppsFlyer.Maui/Generated)"
