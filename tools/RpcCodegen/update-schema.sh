#!/usr/bin/env bash
# Pull pinned RPC schema from appsflyerrnd/appsflyer-plugins-rpc-schema. The AppsFlyer.Maui build runs RpcCodegen.
# Repo is private: set GH_TOKEN (or GITHUB_TOKEN) in .env at repo root, or export it.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT"

if [[ -f .env ]]; then
  # al: naive KEY=VAL load; enough for GH_TOKEN — use a real dotenv parser if values get quoted/complex
  set -a
  # shellcheck disable=SC1091
  source .env
  set +a
fi

TOKEN="${GH_TOKEN:-${GITHUB_TOKEN:-}}"
OWNER_REPO="${SCHEMA_REPO:-appsflyerrnd/appsflyer-plugins-rpc-schema}"
REF="${SCHEMA_REF:-main}"
SCHEMA_PATH="${SCHEMA_PATH:-appsflyer-plugins-rpc-schema.json}"

TMP="$(mktemp)"
trap 'rm -f "$TMP"' EXIT

if ! curl -fsSL -o "$TMP" \
    -H "Accept: application/vnd.github.raw" \
    -H "Authorization: Bearer ${TOKEN}" \
    "https://api.github.com/repos/${OWNER_REPO}/contents/${SCHEMA_PATH}?ref=${REF}" \
  || ! head -c 1 "$TMP" | grep -q '{'; then
  echo "Failed to download ${SCHEMA_PATH} from ${OWNER_REPO}@${REF}." >&2
  echo "Set GH_TOKEN in .env (GitHub PAT with repo read), or set SCHEMA_PATH to the JSON path in that repo." >&2
  exit 1
fi

mkdir -p schema
cp "$TMP" schema/appsflyer-plugins-rpc-schema.json
echo "Wrote schema/appsflyer-plugins-rpc-schema.json (the next build regenerates src/AppsFlyer.Maui/Generated)"
