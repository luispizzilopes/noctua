#!/usr/bin/env bash
# Remove o Noctua instalado por ./install.sh: para e tira do início do sistema, apaga o aplicativo e o apelido do /etc/hosts.
# Os dados (~/.noctua: banco, segredos, logs) ficam, a não ser que você peça --purge.
#
# Uso: ./uninstall.sh [--yes] [--purge] [--prefix DIR] [--home DIR] [--keep-hosts] [--dry-run]
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

purge=0; keep_hosts=0
prefix=""; data_home="${NOCTUA_HOME:-$HOME/.noctua}"

parse_args() {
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
}

remove_service() {
  say "Parando e removendo o início automático"
  if (( dry )); then echo "[dry-run] scripts/unix/uninstall-service.sh"; return 0; fi
  "$UNIX_SCRIPTS/uninstall-service.sh"
}

remove_app() {
  say "Removendo o aplicativo ($prefix)"
  if [[ -d "$prefix" ]]; then run rm -rf "$prefix"; else echo "  (não estava instalado)"; fi
}

remove_hosts_entry() {
  (( ! keep_hosts )) && hosts_has_own_entry || return 0
  say "Removendo $NOCTUA_NAME do $HOSTS_FILE"
  if (( dry )); then echo "[dry-run] remover a linha do $HOSTS_FILE (sudo)"; return 0; fi
  if hosts_remove_own_entry; then echo "  Linha removida."
  else warn "Não consegui editar o $HOSTS_FILE; remova a linha '127.0.0.1 $NOCTUA_NAME $HOSTS_TAG' à mão."; fi
}

handle_data() {
  if (( ! purge )); then echo "Dados mantidos em $data_home (use --purge para apagar)."; return 0; fi
  if [[ -d "$data_home" ]] && confirm "Apagar TODOS os dados em $data_home (automações, histórico, segredos)? Isto não tem volta." n; then
    say "Apagando os dados"
    run rm -rf "$data_home"
  else
    echo "  Dados mantidos em $data_home."
  fi
}

main() {
  parse_args "$@"
  detect_platform
  [[ -n "$prefix" ]] || prefix="$default_prefix"

  remove_service
  remove_app
  remove_hosts_entry
  handle_data
  say "Noctua removido"
}

main "$@"
