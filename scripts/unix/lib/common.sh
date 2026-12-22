# Funções e constantes compartilhadas pelos scripts de macOS e Linux (scripts/unix). Não é executável: use `source`.
#
# Quem carrega define antes, se quiser, estas opções (0 ou 1): yes (responder "sim" a tudo) e dry (só mostrar o que faria).

NOCTUA_NAME="noctua.internal"     # nome local fixo da instância (RN-O10)
NOCTUA_PORT=15000
NOCTUA_URL="http://$NOCTUA_NAME:$NOCTUA_PORT"
HOSTS_FILE="/etc/hosts"
HOSTS_TAG="# noctua"               # marca a linha como nossa: é só ela que o desinstalador remove
SERVICE_LABEL="dev.noctua"         # launchd
SERVICE_UNIT="noctua"              # systemd de usuário

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
UNIX_SCRIPTS="$ROOT/scripts/unix"

yes="${yes:-0}"
dry="${dry:-0}"

# A coruja do instalador (lib/owl.sh): com ela na tela, cada mensagem a pausa, aparece limpa e a coruja volta a carregar.
source "$(dirname "${BASH_SOURCE[0]}")/owl.sh"

say()  { if (( OWL_ACTIVE )); then owl_label "$*"; else printf '\033[1m==> %s\033[0m\n' "$*"; fi; }
# Título de uma etapa: com a coruja, vira o texto dela e a faixa de progresso (DE e ATÉ em %, SEGUNDOS é o tempo típico).
step() { if (( OWL_ACTIVE )); then owl_step "$@"; else say "$1"; fi; }
info() { owl_pause; printf '%s\n' "$*"; owl_resume; }
warn() { owl_pause; printf '\033[33maviso:\033[0m %s\n' "$*" >&2; owl_resume; }
die()  { owl_pause; printf '\033[31merro:\033[0m %s\n' "$*" >&2; exit 1; }
run()  { if (( dry )); then info "[dry-run] $*"; else owl_run "$@"; fi; }

# Lê UMA tecla (sem precisar de Enter) e a devolve; teclas especiais viram vazio. Alguns terminais mandam o Enter do teclado
# numérico como uma sequência de escape (ESC O M): ler a linha inteira travaria; aqui a sequência é descartada.
read_key() {
  local key="" junk=""
  IFS= read -r -s -n 1 key || true
  if [[ "$key" == $'\e' ]]; then
    IFS= read -r -s -t 1 -n 8 junk || true
    key=""
  fi
  printf '%s' "$key"
}

# Pergunta sim/não com uma tecla. Com --yes responde sim; sem terminal, vale o padrão ($2: s ou n); Enter e teclas
# desconhecidas também valem o padrão. Com a coruja na tela, ela para enquanto a pergunta está aberta.
confirm() {
  (( yes )) && return 0
  local status=0
  owl_pause
  ask_yes_no "$@" || status=$?
  owl_resume
  return "$status"
}

ask_yes_no() {
  local default="${2:-s}" answer
  if [[ ! -t 0 ]]; then [[ "$default" == "s" ]]; return; fi
  printf '%s [%s] ' "$1" "$([[ $default == s ]] && echo 'S/n' || echo 's/N')"
  answer="$(read_key)"
  echo "$answer"
  case "$answer" in
    [sSyY]) return 0 ;;
    [nN]) return 1 ;;
    *) [[ "$default" == "s" ]] ;;
  esac
}

# Define: os (macos|linux), arch (arm64|x64), rid (osx-arm64, linux-x64...), default_prefix.
detect_platform() {
  case "$(uname -s)" in
    Darwin) os="macos"; default_prefix="$HOME/Library/Application Support/Noctua" ;;
    Linux)  os="linux"; default_prefix="${XDG_DATA_HOME:-$HOME/.local/share}/noctua" ;;
    *) die "Sistema sem suporte neste script. No Windows use install.cmd." ;;
  esac
  case "$(uname -m)" in
    arm64|aarch64) arch="arm64" ;;
    x86_64|amd64)  arch="x64" ;;
    *) die "Arquitetura sem suporte: $(uname -m)." ;;
  esac
  rid="$([[ $os == macos ]] && echo osx || echo linux)-$arch"
}

# Para o serviço do Noctua, se houver (antes de trocar os arquivos).
stop_service() {
  if [[ "$os" == "macos" ]]; then launchctl bootout "gui/$(id -u)/$SERVICE_LABEL" 2>/dev/null || true
  else systemctl --user stop "$SERVICE_UNIT" 2>/dev/null || true; fi
}

# ---------- apelido no arquivo hosts

hosts_has_entry() {
  grep -Eq "^[[:space:]]*127\.0\.0\.1[[:space:]]+([^#]*[[:space:]])?${NOCTUA_NAME//./\\.}([[:space:]]|\$)" "$HOSTS_FILE" 2>/dev/null
}

# Endereço para mostrar e abrir: o nome só existe se o hosts o aponta para cá.
access_url() {
  if hosts_has_entry; then echo "$NOCTUA_URL"; else echo "http://127.0.0.1:$NOCTUA_PORT"; fi
}

hosts_has_own_entry() {
  grep -Eq "^127\.0\.0\.1[[:space:]]+${NOCTUA_NAME//./\\.}[[:space:]]+$HOSTS_TAG\$" "$HOSTS_FILE" 2>/dev/null
}

hosts_add_entry() {
  printf '127.0.0.1 %s %s\n' "$NOCTUA_NAME" "$HOSTS_TAG" | sudo tee -a "$HOSTS_FILE" >/dev/null
}

# Remove só a linha que nós gravamos (com a marca), nunca outras entradas da pessoa.
hosts_remove_own_entry() {
  local tmp; tmp="$(mktemp -t noctua-hosts.XXXXXX)"
  grep -Ev "^127\.0\.0\.1[[:space:]]+${NOCTUA_NAME//./\\.}[[:space:]]+$HOSTS_TAG\$" "$HOSTS_FILE" > "$tmp" || true
  local status=0
  sudo cp "$tmp" "$HOSTS_FILE" || status=$?
  rm -f "$tmp"
  return "$status"
}
