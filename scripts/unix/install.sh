#!/usr/bin/env bash
# Instala o Noctua nesta máquina (macOS ou Linux): compila, copia para uma pasta fixa, registra para iniciar com o sistema,
# liga e abre no navegador. Rode da raiz do projeto baixado:   ./install.sh
#
# Uso: ./install.sh [--yes] [--prefix DIR] [--home DIR] [--no-hosts] [--no-open] [--no-start] [--linger] [--skip-build] [--dry-run]
#   --yes          responde "sim" a tudo (instala o .NET se faltar, grava o apelido no /etc/hosts)
#   --prefix DIR   onde o aplicativo fica (padrão: macOS ~/Library/Application Support/Noctua · Linux ~/.local/share/noctua)
#   --home DIR     pasta de dados (padrão: $NOCTUA_HOME ou ~/.noctua; bancos, segredos e logs)
#   --no-hosts     não grava noctua.localhost no /etc/hosts (os navegadores resolvem *.localhost sozinhos)
#   --no-open      não abre o navegador no fim
#   --no-start     instala, mas não liga agora (começa no próximo login)
#   --linger       Linux: inicia no boot, mesmo sem login
#   --skip-build   usa o dist/noctua já gerado
#   --dry-run      só mostra o que seria feito
#
# O Noctua escuta só em 127.0.0.1:15000 e usa o `claude` instalado e autenticado por você.
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/lib/common.sh"

hosts=1; open_browser=1; start=1; linger=0; skip_build=0
prefix=""; data_home="${NOCTUA_HOME:-$HOME/.noctua}"

parse_args() {
  while [[ $# -gt 0 ]]; do
    case "$1" in
      --yes|-y) yes=1; shift ;;
      --prefix) prefix="$2"; shift 2 ;;
      --home) data_home="$2"; shift 2 ;;
      --no-hosts) hosts=0; shift ;;
      --no-open) open_browser=0; shift ;;
      --no-start) start=0; shift ;;
      --linger) linger=1; shift ;;
      --skip-build) skip_build=1; shift ;;
      --dry-run) dry=1; shift ;;
      -h|--help) sed -n '2,16p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; exit 0 ;;
      *) echo "Opção desconhecida: $1 (use --help)" >&2; exit 2 ;;
    esac
  done
}

# ---------- 1. requisitos

find_dotnet() {
  local candidate
  for candidate in "$(command -v dotnet 2>/dev/null || true)" "$HOME/.dotnet/dotnet"; do
    [[ -n "$candidate" && -x "$candidate" ]] || continue
    if "$candidate" --list-sdks 2>/dev/null | grep -q '^10\.'; then echo "$candidate"; return 0; fi
  done
  return 1
}

check_node() {
  local version major minor rest
  command -v node >/dev/null 2>&1 || die "Falta o Node.js 22.12 ou superior (para compilar a interface). Instale em https://nodejs.org e rode de novo."
  version="$(node -v | sed 's/^v//')"; major="${version%%.*}"; rest="${version#*.}"; minor="${rest%%.*}"
  (( major > 22 || (major == 22 && minor >= 12) )) \
    || die "O Node.js $version é antigo: o Noctua precisa da versão 22.12 ou superior. Atualize em https://nodejs.org e rode de novo."
}

ensure_dotnet() {
  find_dotnet >/dev/null && return 0
  warn "O SDK do .NET 10 não foi encontrado."
  confirm "Instalar o .NET 10 em ~/.dotnet (instalador oficial da Microsoft, sem sudo)?" s \
    || die "Instale o SDK do .NET 10 (https://dot.net) e rode de novo."
  local installer; installer="$(mktemp -t dotnet-install.XXXXXX)"
  run curl -fsSL https://dot.net/v1/dotnet-install.sh -o "$installer"
  run bash "$installer" --channel 10.0
  rm -f "$installer"
}

check_requirements() {
  say "Conferindo requisitos"
  if (( ! skip_build )); then
    check_node
    ensure_dotnet
  fi
  if [[ -x "$HOME/.dotnet/dotnet" ]]; then export DOTNET_ROOT="$HOME/.dotnet"; export PATH="$DOTNET_ROOT:$PATH"; fi

  command -v git >/dev/null 2>&1 || warn "O git não foi encontrado: espaços de trabalho de repositório não vão funcionar até instalá-lo."
  command -v claude >/dev/null 2>&1 \
    || warn "O Claude Code (comando 'claude') não foi encontrado. O Noctua instala e abre, mas só executa automações depois que você instalar o Claude Code e fizer login nele."
  command -v curl >/dev/null 2>&1 || warn "O curl não foi encontrado: não dá para confirmar que o Noctua subiu."
}

# ---------- 2. compilar

build_app() {
  if (( skip_build )); then
    [[ -d "$ROOT/dist/noctua" ]] || die "--skip-build, mas dist/noctua não existe. Rode sem --skip-build."
    return 0
  fi
  say "Compilando (interface e servidor; leva alguns minutos na primeira vez)"
  run "$UNIX_SCRIPTS/build.sh" --runtime "$rid" --self-contained
}

# ---------- 3. copiar para a pasta fixa (troca atômica: nunca fica meio instalado)

copy_app() {
  say "Copiando para $app"
  if (( dry )); then echo "[dry-run] parar o serviço e copiar dist/noctua para $app"; return 0; fi
  stop_service
  mkdir -p "$prefix"
  rm -rf "$prefix/app.new" "$prefix/app.old"
  cp -R "$ROOT/dist/noctua" "$prefix/app.new"
  if [[ -d "$app" ]]; then mv "$app" "$prefix/app.old"; fi
  mv "$prefix/app.new" "$app"
  rm -rf "$prefix/app.old"
  chmod +x "$app/ExtendFile.Noctua.Presentation"
}

# ---------- 4. iniciar com o sistema

register_service() {
  say "Registrando para iniciar com o sistema"
  local args=(--dir "$app" --home "$data_home")
  (( linger )) && args+=(--linger)
  (( start )) || args+=(--no-start)
  if (( dry )); then echo "[dry-run] scripts/unix/install-service.sh ${args[*]}"; return 0; fi
  "$UNIX_SCRIPTS/install-service.sh" "${args[@]}"
}

# ---------- 5. nome local

setup_hosts() {
  (( hosts )) || return 0
  say "Nome local $NOCTUA_NAME"
  if hosts_has_entry; then
    echo "  $HOSTS_FILE já tem o apelido."
  elif (( dry )); then
    echo "[dry-run] gravar '127.0.0.1 $NOCTUA_NAME $HOSTS_TAG' no $HOSTS_FILE (sudo)"
  elif confirm "Gravar '$NOCTUA_NAME' no $HOSTS_FILE (pede a senha de administrador; só aponta para esta máquina)?" s; then
    if hosts_add_entry; then echo "  Apelido gravado."
    else warn "Não consegui gravar no $HOSTS_FILE. Chrome, Edge e Firefox resolvem $NOCTUA_NAME sozinhos; para curl e Safari, adicione a linha '127.0.0.1 $NOCTUA_NAME'."; fi
  else
    echo "  Pulado. Chrome, Edge e Firefox resolvem $NOCTUA_NAME sozinhos."
  fi
}

# ---------- 6. conferir que subiu, resumir e abrir

wait_for_start() {
  (( start && ! dry )) || return 0
  command -v curl >/dev/null 2>&1 || return 0
  say "Aguardando o Noctua subir"
  local _
  for _ in $(seq 1 60); do
    curl -fsS -o /dev/null "http://127.0.0.1:$NOCTUA_PORT/api/v1/instance/status/public" 2>/dev/null && return 0
    sleep 1
  done
  warn "O Noctua não respondeu em 60 s. Veja os registros em $data_home/logs (service.err.log)."
}

print_summary() {
  echo
  say "Pronto"
  echo "  Acesse:       $NOCTUA_URL   (também http://127.0.0.1:$NOCTUA_PORT)"
  echo "  Dados:        $data_home"
  echo "  Registros:    $data_home/logs"
  echo "  Desinstalar:  ./uninstall.sh"
}

open_in_browser() {
  (( open_browser && start && ! dry )) || return 0
  if [[ "$os" == "macos" ]]; then open "$NOCTUA_URL" || true
  elif [[ -n "${DISPLAY:-}${WAYLAND_DISPLAY:-}" ]] && command -v xdg-open >/dev/null 2>&1; then xdg-open "$NOCTUA_URL" >/dev/null 2>&1 || true
  fi
}

main() {
  parse_args "$@"
  detect_platform
  [[ -n "$prefix" ]] || prefix="$default_prefix"
  app="$prefix/app"

  say "Noctua · $os ($rid)"
  echo "  aplicativo: $app"
  echo "  dados:      $data_home"
  echo "  endereço:   $NOCTUA_URL"

  check_requirements
  build_app
  copy_app
  register_service
  setup_hosts
  wait_for_start
  print_summary
  open_in_browser
}

main "$@"
