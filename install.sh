#!/usr/bin/env bash
# Instala o Noctua nesta máquina (macOS ou Linux): compila, copia para uma pasta fixa, registra para iniciar com o sistema,
# liga e abre no navegador. Rode de dentro do projeto baixado:   ./install.sh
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

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
NAME="noctua.localhost"
PORT=15000
URL="http://$NAME:$PORT"
HOSTS_TAG="# noctua"

yes=0; hosts=1; open_browser=1; start=1; linger=0; skip_build=0; dry=0
prefix=""; data_home="${NOCTUA_HOME:-$HOME/.noctua}"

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

say()  { printf '\033[1m==> %s\033[0m\n' "$*"; }
warn() { printf '\033[33maviso:\033[0m %s\n' "$*" >&2; }
die()  { printf '\033[31merro:\033[0m %s\n' "$*" >&2; exit 1; }
run()  { if (( dry )); then printf '[dry-run] %s\n' "$*"; else "$@"; fi; }

# Pergunta sim/não; sem terminal e sem --yes, a resposta é o padrão ($2: s ou n).
confirm() {
  (( yes )) && return 0
  local default="${2:-s}" answer
  if [[ ! -t 0 ]]; then [[ "$default" == "s" ]]; return; fi
  read -r -p "$1 [$([[ $default == s ]] && echo 'S/n' || echo 's/N')] " answer || true
  answer="${answer:-$default}"
  [[ "$answer" =~ ^[sSyY] ]]
}

# ---------- sistema
case "$(uname -s)" in
  Darwin) os="macos";  [[ -n "$prefix" ]] || prefix="$HOME/Library/Application Support/Noctua" ;;
  Linux)  os="linux";  [[ -n "$prefix" ]] || prefix="${XDG_DATA_HOME:-$HOME/.local/share}/noctua" ;;
  *) die "Sistema sem suporte neste script. No Windows use install.cmd (ou install.ps1)." ;;
esac
case "$(uname -m)" in
  arm64|aarch64) arch="arm64" ;;
  x86_64|amd64)  arch="x64" ;;
  *) die "Arquitetura sem suporte: $(uname -m)." ;;
esac
rid="$([[ $os == macos ]] && echo osx || echo linux)-$arch"
app="$prefix/app"

say "Noctua · $os ($rid)"
echo "  aplicativo: $app"
echo "  dados:      $data_home"
echo "  endereço:   $URL"

# ---------- requisitos
say "Conferindo requisitos"

node_ok=0
if command -v node >/dev/null 2>&1; then
  node_version="$(node -v | sed 's/^v//')"
  node_major="${node_version%%.*}"; rest="${node_version#*.}"; node_minor="${rest%%.*}"
  if (( node_major > 22 || (node_major == 22 && node_minor >= 12) )); then node_ok=1; fi
fi
(( skip_build )) && node_ok=1
(( node_ok )) || die "Falta o Node.js 22.12 ou superior (para compilar a interface). Instale em https://nodejs.org e rode de novo."

find_dotnet() {
  local candidate
  for candidate in "$(command -v dotnet 2>/dev/null || true)" "$HOME/.dotnet/dotnet"; do
    [[ -n "$candidate" && -x "$candidate" ]] || continue
    if "$candidate" --list-sdks 2>/dev/null | grep -q '^10\.'; then echo "$candidate"; return 0; fi
  done
  return 1
}

if (( ! skip_build )) && ! find_dotnet >/dev/null; then
  warn "O SDK do .NET 10 não foi encontrado."
  if confirm "Instalar o .NET 10 em ~/.dotnet (instalador oficial da Microsoft, sem sudo)?" s; then
    installer="$(mktemp -t dotnet-install.XXXXXX)"
    run curl -fsSL https://dot.net/v1/dotnet-install.sh -o "$installer"
    run bash "$installer" --channel 10.0
    rm -f "$installer"
  else
    die "Instale o SDK do .NET 10 (https://dot.net) e rode de novo."
  fi
fi
if [[ -x "$HOME/.dotnet/dotnet" ]]; then
  export DOTNET_ROOT="$HOME/.dotnet"; export PATH="$DOTNET_ROOT:$PATH"
fi

command -v git >/dev/null 2>&1 || warn "O git não foi encontrado: espaços de trabalho de repositório não vão funcionar até instalá-lo."
if ! command -v claude >/dev/null 2>&1; then
  warn "O Claude Code (comando 'claude') não foi encontrado. O Noctua instala e abre, mas só executa automações depois que você instalar o Claude Code e fizer login nele."
fi
command -v curl >/dev/null 2>&1 || warn "O curl não foi encontrado: não dá para confirmar que o Noctua subiu."

# ---------- compilar
if (( skip_build )); then
  [[ -d "$ROOT/dist/noctua" ]] || die "--skip-build, mas dist/noctua não existe. Rode sem --skip-build."
else
  say "Compilando (interface e servidor; leva alguns minutos na primeira vez)"
  run "$ROOT/scripts/build.sh" --runtime "$rid" --self-contained
fi

# ---------- copiar para a pasta fixa
say "Copiando para $app"
stop_service() {
  if [[ "$os" == "macos" ]]; then launchctl bootout "gui/$(id -u)/dev.noctua" 2>/dev/null || true
  else systemctl --user stop noctua 2>/dev/null || true; fi
}
if (( ! dry )); then
  stop_service
  mkdir -p "$prefix"
  rm -rf "$prefix/app.new" "$prefix/app.old"
  cp -R "$ROOT/dist/noctua" "$prefix/app.new"
  [[ -d "$app" ]] && mv "$app" "$prefix/app.old"
  mv "$prefix/app.new" "$app"
  rm -rf "$prefix/app.old"
  chmod +x "$app/ExtendFile.Noctua.Presentation"
else
  echo "[dry-run] parar o serviço, copiar dist/noctua para $app"
fi

# ---------- iniciar com o sistema
say "Registrando para iniciar com o sistema"
service_args=(--dir "$app" --home "$data_home")
(( linger )) && service_args+=(--linger)
(( start )) || service_args+=(--no-start)
if (( dry )); then
  echo "[dry-run] scripts/install-service.sh ${service_args[*]}"
else
  "$ROOT/scripts/install-service.sh" "${service_args[@]}"
fi

# ---------- nome local
hosts_has_entry() { grep -Eq "^[[:space:]]*127\.0\.0\.1[[:space:]]+([^#]*[[:space:]])?${NAME//./\\.}([[:space:]]|\$)" /etc/hosts 2>/dev/null; }
if (( hosts )); then
  say "Nome local $NAME"
  if hosts_has_entry; then
    echo "  /etc/hosts já tem o apelido."
  elif (( dry )); then
    echo "[dry-run] gravar '127.0.0.1 $NAME $HOSTS_TAG' no /etc/hosts (sudo)"
  elif confirm "Gravar '$NAME' no /etc/hosts (pede a senha de administrador; só aponta para esta máquina)?" s; then
    if printf '127.0.0.1 %s %s\n' "$NAME" "$HOSTS_TAG" | sudo tee -a /etc/hosts >/dev/null; then
      echo "  Apelido gravado."
    else
      warn "Não consegui gravar no /etc/hosts. Chrome, Edge e Firefox resolvem $NAME sozinhos; para curl e Safari, adicione a linha '127.0.0.1 $NAME' ao /etc/hosts."
    fi
  else
    echo "  Pulado. Chrome, Edge e Firefox resolvem $NAME sozinhos."
  fi
fi

# ---------- conferir que subiu
if (( start && ! dry )); then
  say "Aguardando o Noctua subir"
  up=0
  if command -v curl >/dev/null 2>&1; then
    for _ in $(seq 1 60); do
      if curl -fsS -o /dev/null "http://127.0.0.1:$PORT/api/v1/instance/status/public" 2>/dev/null; then up=1; break; fi
      sleep 1
    done
    (( up )) || warn "O Noctua não respondeu em 60 s. Veja os registros em $data_home/logs (service.err.log)."
  fi
fi

echo
say "Pronto"
echo "  Acesse:       $URL   (também http://127.0.0.1:$PORT)"
echo "  Dados:        $data_home"
echo "  Registros:    $data_home/logs"
echo "  Desinstalar:  ./uninstall.sh"

if (( open_browser && start && ! dry )); then
  if [[ "$os" == "macos" ]]; then open "$URL" || true
  elif [[ -n "${DISPLAY:-}${WAYLAND_DISPLAY:-}" ]] && command -v xdg-open >/dev/null 2>&1; then xdg-open "$URL" >/dev/null 2>&1 || true; fi
fi
