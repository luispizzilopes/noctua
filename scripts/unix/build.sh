#!/usr/bin/env bash
# Gera o pacote de um único processo: backend publicado com o frontend em wwwroot (ADR-04).
# Uso: scripts/unix/build.sh [--runtime RID] [--self-contained] [--zip]   → dist/noctua/ (rode depois scripts/unix/install-service.sh, ou use ./install.sh que faz tudo)
#   --runtime RID      sistema de destino: win-x64, win-arm64, osx-arm64, osx-x64, linux-x64, linux-arm64 (padrão: o da máquina)
#   --self-contained   publica sem exigir o .NET na máquina de destino
#   --zip              também gera dist/noctua-RID.zip
set -euo pipefail

runtime=""; self_contained="false"; zip=0
while [[ $# -gt 0 ]]; do
  case "$1" in
    --runtime) runtime="$2"; shift 2 ;;
    --self-contained) self_contained="true"; shift ;;
    --zip) zip=1; shift ;;
    -h|--help) sed -n '2,8p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) echo "Opção desconhecida: $1 (use --help)" >&2; exit 2 ;;
  esac
done

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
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
publish_args=(publish "$ROOT/noctua-backend/ExtendFile.Noctua.Presentation" -c Release -o "$OUT" --self-contained "$self_contained")
[[ -n "$runtime" ]] && publish_args+=(-r "$runtime")
dotnet "${publish_args[@]}"

echo "==> Copiando o frontend para wwwroot"
rm -rf "$OUT/wwwroot"
cp -R "$ROOT/noctua-frontend/dist" "$OUT/wwwroot"

if (( zip )); then
  zip_name="noctua-${runtime:-local}.zip"
  (cd "$ROOT/dist" && rm -f "$zip_name" && zip -qr "$zip_name" noctua)
  echo "Pacote: $ROOT/dist/$zip_name"
fi

echo "Pronto: $OUT"
