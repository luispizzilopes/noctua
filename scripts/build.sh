#!/usr/bin/env bash
# Gera o pacote de um único processo: backend publicado com o frontend em wwwroot (ADR-04).
# Uso: scripts/build.sh   → dist/noctua/ (rode depois scripts/install-service.sh)
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT="$ROOT/dist/noctua"

if [[ -x "$HOME/.dotnet/dotnet" ]]; then
  export DOTNET_ROOT="$HOME/.dotnet"
  export PATH="$DOTNET_ROOT:$PATH"
fi
export DOTNET_CLI_TELEMETRY_OPTOUT=1

echo "==> Frontend"
(cd "$ROOT/noctua-frontend" && npm ci && npm run build)

echo "==> Backend"
rm -rf "$OUT"
dotnet publish "$ROOT/noctua-backend/ExtendFile.Noctua.Presentation" -c Release -o "$OUT"

echo "==> Copiando o frontend para wwwroot"
rm -rf "$OUT/wwwroot"
cp -R "$ROOT/noctua-frontend/dist" "$OUT/wwwroot"

echo "Pronto: $OUT"
