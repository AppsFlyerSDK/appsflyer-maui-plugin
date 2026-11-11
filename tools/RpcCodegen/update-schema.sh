#!/usr/bin/env bash
# Pull pinned RPC schema from appsflyerrnd/appsflyer-plugins-rpc-schema, then run RpcCodegen.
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
# Override with SCHEMA_PATH if the file moves in the upstream repo.
CANDIDATES=(
  "${SCHEMA_PATH:-}"
  "appsflyer-plugins-rpc-schema.json"
  "schema/appsflyer-plugins-rpc-schema.json"
)

AUTH=()
if [[ -n "$TOKEN" ]]; then
  AUTH=(-H "Authorization: Bearer ${TOKEN}" -H "Accept: application/vnd.github.raw+json")
fi

TMP="$(mktemp)"
trap 'rm -f "$TMP"' EXIT

ok=0
for path in "${CANDIDATES[@]}"; do
  [[ -z "$path" ]] && continue
  url="https://raw.githubusercontent.com/${OWNER_REPO}/${REF}/${path}"
  echo "Trying ${url} ..."
  code="$(curl -sS -L -o "$TMP" -w "%{http_code}" "${AUTH[@]}" "$url" || true)"
  if [[ "$code" == "200" ]] && head -c 1 "$TMP" | grep -q '{'; then
    ok=1
    break
  fi
  # Fallback: GitHub Contents API (works with token on private repos)
  api="https://api.github.com/repos/${OWNER_REPO}/contents/${path}?ref=${REF}"
  code="$(curl -sS -L -o "$TMP" -w "%{http_code}" \
    -H "Accept: application/vnd.github.raw" \
    ${TOKEN:+-H "Authorization: Bearer ${TOKEN}"} \
    "$api" || true)"
  if [[ "$code" == "200" ]] && head -c 1 "$TMP" | grep -q '{'; then
    ok=1
    break
  fi
done

if [[ "$ok" != "1" ]]; then
  echo "Failed to download schema from ${OWNER_REPO}@${REF}." >&2
  echo "Set GH_TOKEN in .env (GitHub PAT with repo read), or set SCHEMA_PATH to the JSON path in that repo." >&2
  exit 1
fi

mkdir -p schema
cp "$TMP" schema/appsflyer-plugins-rpc-schema.json
echo "Wrote schema/appsflyer-plugins-rpc-schema.json"

dotnet run --project tools/RpcCodegen/RpcCodegen.csproj -c Release -- schema/appsflyer-plugins-rpc-schema.json
