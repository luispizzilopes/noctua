#!/usr/bin/env bash
# Remove o serviço do Noctua instalado por scripts/unix/install-service.sh (launchd no macOS, systemd de usuário no Linux).
# Não apaga a pasta de dados (~/.noctua): bancos, logs e segredos continuam onde estão.
#
# Uso: scripts/unix/uninstall-service.sh [--no-start]
#   --no-start   só apaga o arquivo; não chama launchctl/systemctl
# NOCTUA_SERVICE_OS=macos|linux força o formato (testes).
set -euo pipefail

LABEL="dev.noctua"
UNIT="noctua"
stop=1

while [[ $# -gt 0 ]]; do
  case "$1" in
    --no-start) stop=0; shift ;;
    -h|--help) sed -n '2,8p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) echo "Opção desconhecida: $1 (use --help)" >&2; exit 2 ;;
  esac
done

os="${NOCTUA_SERVICE_OS:-}"
if [[ -z "$os" ]]; then
  case "$(uname -s)" in
    Darwin) os="macos" ;;
    Linux) os="linux" ;;
    *) echo "Sistema sem suporte: só macOS e Linux." >&2; exit 1 ;;
  esac
fi

if [[ "$os" == "macos" ]]; then
  target="$HOME/Library/LaunchAgents/$LABEL.plist"
  (( stop )) && launchctl bootout "gui/$(id -u)/$LABEL" 2>/dev/null || true
else
  target="$HOME/.config/systemd/user/$UNIT.service"
  if (( stop )); then
    systemctl --user disable --now "$UNIT" 2>/dev/null || true
  fi
fi

if [[ -e "$target" ]]; then
  rm -f "$target"
  [[ "$os" == "linux" && $stop -eq 1 ]] && systemctl --user daemon-reload 2>/dev/null || true
  echo "Serviço removido: $target"
else
  echo "O serviço não estava instalado ($target)."
fi
