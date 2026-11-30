#!/usr/bin/env bash
# Pull pinned RPC schema from appsflyerrnd/appsflyer-plugins-rpc-schema.
# After this script, run: make update-schema (or: dotnet run --project tools/RpcCodegen).
# Repo is private: authenticate via `gh auth login`, or set GH_TOKEN / GITHUB_TOKEN in .env or your shell.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT"

TMP="$(mktemp)"
trap 'rm -f "$TMP"' EXIT

# Pre-set shell env wins over .env; strip CR via $TMP so CRLF .env files work on Bash 3.2+.
if [[ -f .env ]]; then
  _gh_token="${GH_TOKEN:-}"
  _github_token="${GITHUB_TOKEN:-}"
  _schema_ref="${SCHEMA_REF:-}"
  tr -d '\r' < .env > "$TMP"
  set -a
  # shellcheck disable=SC1090
  . "$TMP"
  set +a
  : > "$TMP"
  GH_TOKEN="${_gh_token:-${GH_TOKEN:-}}"
  GITHUB_TOKEN="${_github_token:-${GITHUB_TOKEN:-}}"
  SCHEMA_REF="${_schema_ref:-${SCHEMA_REF:-}}"
  [[ -n "$GH_TOKEN" ]] && export GH_TOKEN || unset GH_TOKEN
  [[ -n "$GITHUB_TOKEN" ]] && export GITHUB_TOKEN || unset GITHUB_TOKEN
fi

REF="${SCHEMA_REF:-main}"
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
echo "Wrote schema/appsflyer-plugins-rpc-schema.json (the next build regenerates src/AppsFlyer.Maui/Generated)"
