#!/usr/bin/env bash
# Sobe o backend (dotnet watch em 127.0.0.1:15000) e, quando existir, o frontend (Vite).
# Uso: scripts/unix/dev.sh            → backend + frontend
#      NOCTUA_HOME=/tmp/x scripts/unix/dev.sh  → pasta de dados alternativa
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
BACKEND="$ROOT/noctua-backend"
FRONTEND="$ROOT/noctua-frontend"

# O SDK do .NET 10 pode estar em ~/.dotnet (instalador oficial sem sudo).
if [[ -x "$HOME/.dotnet/dotnet" ]]; then
  export DOTNET_ROOT="$HOME/.dotnet"
  export PATH="$DOTNET_ROOT:$PATH"
fi
export DOTNET_CLI_TELEMETRY_OPTOUT=1

pids=()

# Todos os descendentes de um processo (o dotnet watch cria vários níveis: dotnet run → app).
descendants() {
  local child
  for child in $(pgrep -P "$1" 2>/dev/null); do
    echo "$child"
    descendants "$child"
  done
}

# O dotnet watch ignora SIGTERM quando não está num terminal; por isso encerra-se a árvore toda
# e, se algo resistir por ~5 s, usa-se SIGKILL. Sem isto o servidor ficaria órfão na porta 15000.
cleanup() {
  trap - EXIT INT TERM
  local all=() pid alive
  for pid in "${pids[@]:-}"; do
    [[ -z "$pid" ]] && continue
    all+=("$pid" $(descendants "$pid"))
  done
  [[ ${#all[@]} -eq 0 ]] && return 0

  kill -TERM "${all[@]}" 2>/dev/null || true
  for _ in 1 2 3 4 5 6 7 8 9 10; do
    alive=0
    for pid in "${all[@]}"; do
      kill -0 "$pid" 2>/dev/null && alive=1
    done
    [[ $alive -eq 0 ]] && return 0
    sleep 0.5
  done
  kill -KILL "${all[@]}" 2>/dev/null || true
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

# exec: o PID guardado passa a ser o do dotnet watch, que o trap consegue encerrar (com o app filho).
(cd "$BACKEND" && exec dotnet watch --project ExtendFile.Noctua.Presentation --no-hot-reload run) &
pids+=($!)

if [[ -f "$FRONTEND/package.json" ]]; then
  (cd "$FRONTEND" && exec npm run dev) &
  pids+=($!)
else
  echo "noctua-frontend ainda não existe; subindo só o backend."
fi

echo "Backend: http://127.0.0.1:15000  (Swagger: /swagger)"
wait
