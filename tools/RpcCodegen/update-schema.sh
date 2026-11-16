#!/usr/bin/env bash
# Pull pinned RPC schema from appsflyerrnd/appsflyer-plugins-rpc-schema. The AppsFlyer.Maui build runs RpcCodegen.
# Repo is private: set GH_TOKEN (or GITHUB_TOKEN) in .env at repo root, or export it.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT"

if [[ -f .env ]]; then
  # al: single-line KEY=VALUE parser for allowlisted vars; use a full dotenv tool if multiline/escaped values are needed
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
      SCHEMA_REPO) SCHEMA_REPO="${SCHEMA_REPO:-$val}" ;;
      SCHEMA_REF) SCHEMA_REF="${SCHEMA_REF:-$val}" ;;
      SCHEMA_PATH) SCHEMA_PATH="${SCHEMA_PATH:-$val}" ;;
    esac
  done < .env
fi

TOKEN="${GH_TOKEN:-${GITHUB_TOKEN:-}}"
OWNER_REPO="${SCHEMA_REPO:-appsflyerrnd/appsflyer-plugins-rpc-schema}"
REF="${SCHEMA_REF:-main}"
SCHEMA_PATH="${SCHEMA_PATH:-appsflyer-plugins-rpc-schema.json}"

TMP="$(mktemp)"
trap 'rm -f "$TMP"' EXIT

if ! {
  if [[ -n "$TOKEN" ]]; then
    printf 'header = "Authorization: Bearer %s"\n' "$TOKEN"
  fi
} | curl -fsSL --config - -o "$TMP" \
    -H "Accept: application/vnd.github.raw" \
    "https://api.github.com/repos/${OWNER_REPO}/contents/${SCHEMA_PATH}?ref=${REF}" \
  || ! python3 -c 'import json, sys; d = json.load(open(sys.argv[1], encoding="utf-8-sig")); assert isinstance(d, dict) and "methods" in d' "$TMP"; then
  echo "Failed to download ${SCHEMA_PATH} from ${OWNER_REPO}@${REF}." >&2
  echo "Set GH_TOKEN in .env (GitHub PAT with repo read), or set SCHEMA_PATH to the JSON path in that repo." >&2
  exit 1
fi

mkdir -p schema
mv "$TMP" schema/appsflyer-plugins-rpc-schema.json
echo "Wrote schema/appsflyer-plugins-rpc-schema.json (the next build regenerates src/AppsFlyer.Maui/Generated)"
