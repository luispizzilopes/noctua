#!/usr/bin/env bash
# Sobe o backend (dotnet watch em 127.0.0.1:15000) e, quando existir, o frontend (Vite).
# Uso: scripts/dev.sh            → backend + frontend
#      NOCTUA_HOME=/tmp/x scripts/dev.sh  → pasta de dados alternativa
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
BACKEND="$ROOT/noctua-backend"
FRONTEND="$ROOT/noctua-frontend"

# O SDK do .NET 10 pode estar em ~/.dotnet (instalador oficial sem sudo).
if [[ -x "$HOME/.dotnet/dotnet" ]]; then
  export DOTNET_ROOT="$HOME/.dotnet"
  export PATH="$DOTNET_ROOT:$PATH"
fi
export DOTNET_CLI_TELEMETRY_OPTOUT=1

pids=()
cleanup() {
  for pid in "${pids[@]:-}"; do
    [[ -n "$pid" ]] && kill "$pid" 2>/dev/null || true
  done
}
trap cleanup EXIT INT TERM

(cd "$BACKEND" && dotnet watch --project ExtendFile.Noctua.Presentation --no-hot-reload run) &
pids+=($!)

if [[ -f "$FRONTEND/package.json" ]]; then
  (cd "$FRONTEND" && npm run dev) &
  pids+=($!)
else
  echo "noctua-frontend ainda não existe; subindo só o backend."
fi

echo "Backend: http://127.0.0.1:15000  (Swagger: /swagger)"
wait
