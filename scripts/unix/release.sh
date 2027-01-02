#!/usr/bin/env bash
# Gera os pacotes prontos para instalar (um por sistema) em dist/release e, se pedido, publica numa release do GitHub.
# O instalador baixa esses pacotes em vez de compilar na máquina da pessoa: por isso ela não precisa de Node nem de .NET.
# Uso: scripts/unix/release.sh [--upload TAG] [--rid RID]...
#   --upload TAG   cria (ou atualiza) a release TAG no GitHub com `gh` e envia os pacotes
#   --rid RID      gera só este sistema (repita para vários). Padrão: win-x64 win-arm64 osx-arm64 osx-x64 linux-x64 linux-arm64
# Windows fica em .zip; macOS e Linux em .tar.gz (preserva o bit de execução e não exige `unzip`).
set -euo pipefail

tag=""; rids=()
while [[ $# -gt 0 ]]; do
  case "$1" in
    --upload) tag="$2"; shift 2 ;;
    --rid) rids+=("$2"); shift 2 ;;
    -h|--help) sed -n '2,8p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) echo "Opção desconhecida: $1 (use --help)" >&2; exit 2 ;;
  esac
done
(( ${#rids[@]} )) || rids=(win-x64 win-arm64 osx-arm64 osx-x64 linux-x64 linux-arm64)

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
OUT="$ROOT/dist/release"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
if [[ -x "$HOME/.dotnet/dotnet" ]]; then export DOTNET_ROOT="$HOME/.dotnet"; export PATH="$DOTNET_ROOT:$PATH"; fi

echo "==> Frontend"
(cd "$ROOT/noctua-frontend" && npm ci && npm run build)

rm -rf "$OUT"; mkdir -p "$OUT"
assets=()
for rid in "${rids[@]}"; do
  echo "==> Backend ($rid)"
  stage="$OUT/stage/$rid"
  dotnet publish "$ROOT/noctua-backend/ExtendFile.Noctua.Presentation" -c Release -r "$rid" --self-contained true \
    -p:DebugType=none -p:DebugSymbols=false -o "$stage"
  rm -rf "$stage/wwwroot"; cp -R "$ROOT/noctua-frontend/dist" "$stage/wwwroot"
  if [[ "$rid" == win-* ]]; then
    asset="noctua-$rid.zip"; (cd "$stage" && zip -qr "$OUT/$asset" .)
  else
    asset="noctua-$rid.tar.gz"; tar -C "$stage" -czf "$OUT/$asset" .
  fi
  assets+=("$OUT/$asset")
  rm -rf "$stage"
done
rm -rf "$OUT/stage"

# Atalhos de duplo clique para quem não usa terminal: baixam e rodam o instalador.
cp "$ROOT/scripts/windows/Instalar-Noctua.cmd" "$ROOT/scripts/unix/Instalar-Noctua.command" "$OUT/"
assets+=("$OUT/Instalar-Noctua.cmd" "$OUT/Instalar-Noctua.command")

ls -lh "$OUT"
if [[ -n "$tag" ]]; then
  echo "==> Publicando a release $tag"
  gh release view "$tag" >/dev/null 2>&1 || gh release create "$tag" --title "Noctua $tag" --notes "Pacotes prontos para instalar. Veja o README."
  gh release upload "$tag" "${assets[@]}" --clobber
fi
