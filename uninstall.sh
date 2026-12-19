#!/usr/bin/env bash
# Remove o Noctua instalado por ./install.sh: para e tira do início do sistema, apaga o aplicativo e o apelido do /etc/hosts.
# Os dados (~/.noctua: banco, segredos, logs) ficam, a não ser que você peça --purge.
#
# Uso: ./uninstall.sh [--yes] [--purge] [--prefix DIR] [--home DIR] [--keep-hosts] [--dry-run]
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
NAME="noctua.localhost"
yes=0; purge=0; keep_hosts=0; dry=0
prefix=""; data_home="${NOCTUA_HOME:-$HOME/.noctua}"

while [[ $# -gt 0 ]]; do
  case "$1" in
    --yes|-y) yes=1; shift ;;
    --purge) purge=1; shift ;;
    --keep-hosts) keep_hosts=1; shift ;;
    --prefix) prefix="$2"; shift 2 ;;
    --home) data_home="$2"; shift 2 ;;
    --dry-run) dry=1; shift ;;
    -h|--help) sed -n '2,6p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) echo "Opção desconhecida: $1 (use --help)" >&2; exit 2 ;;
  esac
done

say()  { printf '\033[1m==> %s\033[0m\n' "$*"; }
warn() { printf '\033[33maviso:\033[0m %s\n' "$*" >&2; }
run()  { if (( dry )); then printf '[dry-run] %s\n' "$*"; else "$@"; fi; }
confirm() {
  (( yes )) && return 0
  [[ -t 0 ]] || return 1
  local answer; read -r -p "$1 [s/N] " answer || true
  [[ "$answer" =~ ^[sSyY] ]]
}

case "$(uname -s)" in
  Darwin) [[ -n "$prefix" ]] || prefix="$HOME/Library/Application Support/Noctua" ;;
  Linux)  [[ -n "$prefix" ]] || prefix="${XDG_DATA_HOME:-$HOME/.local/share}/noctua" ;;
  *) echo "Sistema sem suporte neste script. No Windows use uninstall.cmd." >&2; exit 1 ;;
esac

say "Parando e removendo o início automático"
args=(); (( dry )) && args+=(--no-start)
if (( dry )); then echo "[dry-run] scripts/uninstall-service.sh"; else "$ROOT/scripts/uninstall-service.sh" ${args[@]+"${args[@]}"}; fi

say "Removendo o aplicativo ($prefix)"
if [[ -d "$prefix" ]]; then run rm -rf "$prefix"; else echo "  (não estava instalado)"; fi

if (( ! keep_hosts )) && grep -Eq '^127\.0\.0\.1[[:space:]]+noctua\.localhost[[:space:]]+# noctua$' /etc/hosts 2>/dev/null; then
  say "Removendo $NAME do /etc/hosts"
  if (( dry )); then
    echo "[dry-run] remover a linha do /etc/hosts (sudo)"
  else
    tmp="$(mktemp -t noctua-hosts.XXXXXX)"
    grep -Ev '^127\.0\.0\.1[[:space:]]+noctua\.localhost[[:space:]]+# noctua$' /etc/hosts > "$tmp" || true
    if sudo cp "$tmp" /etc/hosts; then echo "  Linha removida."; else warn "Não consegui editar o /etc/hosts; remova a linha '127.0.0.1 $NAME # noctua' à mão."; fi
    rm -f "$tmp"
  fi
fi

if (( purge )); then
  if [[ -d "$data_home" ]] && confirm "Apagar TODOS os dados em $data_home (automações, histórico, segredos)? Isto não tem volta."; then
    say "Apagando os dados"
    run rm -rf "$data_home"
  else
    echo "  Dados mantidos em $data_home."
  fi
else
  echo "Dados mantidos em $data_home (use --purge para apagar)."
fi
say "Noctua removido"
