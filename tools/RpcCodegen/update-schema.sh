#!/usr/bin/env bash
# Pull pinned RPC schema from appsflyerrnd/appsflyer-plugins-rpc-schema. The AppsFlyer.Maui build runs RpcCodegen.
# Repo is private: authenticate via `gh auth login`, or set GH_TOKEN / GITHUB_TOKEN in .env or your shell.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT"

# Same as Makefile SMOKE_LOAD_ENV: env already set wins over .env.
if [[ -f .env ]]; then
  for key in GH_TOKEN GITHUB_TOKEN SCHEMA_REF; do
    [[ -n "${!key:-}" ]] && continue
    line="$(grep -E "^(export )?${key}=" .env | tail -n 1 || true)"
    value="${line#*=}"
    value="${value%$'\r'}"
    if [[ "$value" == \"* ]]; then value="${value#\"}"; value="${value%%\"*}"
    elif [[ "$value" == \'* ]]; then value="${value#\'}"; value="${value%%\'*}"
    else value="${value%%[[:space:]]#*}"; value="${value%"${value##*[![:space:]]}"}"
    fi
    [[ -n "$value" ]] && export "$key=$value"
  done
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

# Best effort: record which commit the ref resolved to so schema changes are reviewable.
SHA="$(gh api "repos/appsflyerrnd/appsflyer-plugins-rpc-schema/commits/${REF}" --jq .sha 2>/dev/null || true)"

mkdir -p schema
mv "$TMP" schema/appsflyer-plugins-rpc-schema.json
echo "Schema source: appsflyerrnd/appsflyer-plugins-rpc-schema@${REF} (${SHA:-unresolved sha})"
echo "Wrote schema/appsflyer-plugins-rpc-schema.json (the next build regenerates src/AppsFlyer.Maui/Generated)"
