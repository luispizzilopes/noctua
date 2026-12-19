#!/usr/bin/env bash
# Registra o Noctua como serviço do usuário, para iniciar com o sistema e reiniciar se cair (RN-L07):
#   macOS → agente do launchd  (~/Library/LaunchAgents/dev.noctua.plist)
#   Linux → systemd de usuário (~/.config/systemd/user/noctua.service)
#
# Uso: scripts/unix/install-service.sh [--dir DIR] [--exec ARQUIVO | --dll ARQUIVO] [--home DIR]
#                                 [--linger] [--no-start] [--dry-run]
#   --dir DIR      pasta da publicação (padrão: dist/noctua; gere com
#                  `dotnet publish noctua-backend/ExtendFile.Noctua.Presentation -c Release -o dist/noctua`)
#   --exec ARQ     executável publicado (padrão: DIR/ExtendFile.Noctua.Presentation)
#   --dll ARQ      em vez do executável, roda `dotnet ARQ` (padrão se não houver executável em DIR)
#   --home DIR     pasta de dados do Noctua (padrão: $NOCTUA_HOME ou ~/.noctua; é a mesma que o serviço usa)
#   --linger       Linux: `loginctl enable-linger`, para o serviço iniciar no boot mesmo sem login (pede permissão)
#   --no-start     só grava os arquivos; não chama launchctl/systemctl
#   --dry-run      só mostra o que seria gravado
#
# O serviço só acessa 127.0.0.1:15000 e usa o `claude` do PATH de quem instalou. NOCTUA_SERVICE_OS=macos|linux força o formato (testes).
set -euo pipefail

LABEL="dev.noctua"
UNIT="noctua"
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"

dir="$ROOT/dist/noctua"; exec_file=""; dll_file=""; data_home="${NOCTUA_HOME:-$HOME/.noctua}"
linger=0; start=1; dry=0

while [[ $# -gt 0 ]]; do
  case "$1" in
    --dir) dir="$2"; shift 2 ;;
    --exec) exec_file="$2"; shift 2 ;;
    --dll) dll_file="$2"; shift 2 ;;
    --home) data_home="$2"; shift 2 ;;
    --linger) linger=1; shift ;;
    --no-start) start=0; shift ;;
    --dry-run) dry=1; shift ;;
    -h|--help) sed -n '2,20p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'; exit 0 ;;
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

# --- o que o serviço executa
program=()
if [[ -n "$dll_file" ]]; then
  dotnet_bin="$(command -v dotnet || true)"; [[ -z "$dotnet_bin" && -x "$HOME/.dotnet/dotnet" ]] && dotnet_bin="$HOME/.dotnet/dotnet"
  [[ -z "$dotnet_bin" ]] && { echo "O .NET não foi encontrado: instale-o ou use --exec com a publicação autocontida." >&2; exit 1; }
  program=("$dotnet_bin" "$dll_file")
else
  [[ -z "$exec_file" ]] && exec_file="$dir/ExtendFile.Noctua.Presentation"
  if [[ -x "$exec_file" ]]; then
    program=("$exec_file")
  elif [[ -f "$dir/ExtendFile.Noctua.Presentation.dll" ]]; then
    dotnet_bin="$(command -v dotnet || true)"; [[ -z "$dotnet_bin" && -x "$HOME/.dotnet/dotnet" ]] && dotnet_bin="$HOME/.dotnet/dotnet"
    [[ -z "$dotnet_bin" ]] && { echo "O .NET não foi encontrado para rodar $dir/ExtendFile.Noctua.Presentation.dll." >&2; exit 1; }
    program=("$dotnet_bin" "$dir/ExtendFile.Noctua.Presentation.dll")
  else
    echo "Não achei o Noctua publicado em $dir." >&2
    echo "Gere com: dotnet publish noctua-backend/ExtendFile.Noctua.Presentation -c Release -o dist/noctua" >&2
    exit 1
  fi
fi

# O launchd e o systemd começam com um PATH mínimo: leva o do instalador para o serviço achar o `claude` e o `git`.
service_path="$PATH"
workdir="$(dirname "${program[${#program[@]}-1]}")"

xml_escape() { local s="$1"; s="${s//&/&amp;}"; s="${s//</&lt;}"; s="${s//>/&gt;}"; printf '%s' "$s"; }

render_plist() {
  echo '<?xml version="1.0" encoding="UTF-8"?>'
  echo '<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">'
  echo '<plist version="1.0">'
  echo '<dict>'
  echo "  <key>Label</key><string>$LABEL</string>"
  echo '  <key>ProgramArguments</key>'
  echo '  <array>'
  for arg in "${program[@]}"; do echo "    <string>$(xml_escape "$arg")</string>"; done
  echo '  </array>'
  echo "  <key>WorkingDirectory</key><string>$(xml_escape "$workdir")</string>"
  echo '  <key>EnvironmentVariables</key>'
  echo '  <dict>'
  echo "    <key>NOCTUA_HOME</key><string>$(xml_escape "$data_home")</string>"
  echo "    <key>PATH</key><string>$(xml_escape "$service_path")</string>"
  echo '    <key>ASPNETCORE_URLS</key><string>http://127.0.0.1:15000</string>'
  echo '  </dict>'
  echo '  <key>RunAtLoad</key><true/>'
  echo '  <key>KeepAlive</key><true/>'
  echo "  <key>StandardOutPath</key><string>$(xml_escape "$data_home")/logs/service.out.log</string>"
  echo "  <key>StandardErrorPath</key><string>$(xml_escape "$data_home")/logs/service.err.log</string>"
  echo '</dict>'
  echo '</plist>'
}

# No systemd, % é especial e espaços exigem aspas.
unit_quote() { local s="${1//%/%%}"; printf '"%s"' "${s//\"/\\\"}"; }

render_unit() {
  local exec_line=""
  for arg in "${program[@]}"; do exec_line+="$(unit_quote "$arg") "; done
  echo '[Unit]'
  echo 'Description=Noctua — orquestrador local de automações com o Claude Code'
  echo 'After=network.target'
  echo
  echo '[Service]'
  echo "ExecStart=${exec_line% }"
  echo "WorkingDirectory=$(unit_quote "$workdir")"
  echo "Environment=$(unit_quote "NOCTUA_HOME=$data_home")"
  echo "Environment=$(unit_quote "PATH=$service_path")"
  echo 'Environment=ASPNETCORE_URLS=http://127.0.0.1:15000'
  echo 'Restart=on-failure'
  echo 'RestartSec=5'
  echo
  echo '[Install]'
  echo 'WantedBy=default.target'
}

if [[ "$os" == "macos" ]]; then
  target="$HOME/Library/LaunchAgents/$LABEL.plist"
  content="$(render_plist)"
else
  target="$HOME/.config/systemd/user/$UNIT.service"
  content="$(render_unit)"
fi

if (( dry )); then
  echo "# $target"
  echo "$content"
  exit 0
fi

mkdir -p "$(dirname "$target")" "$data_home/logs"
printf '%s\n' "$content" > "$target"
echo "Serviço gravado em $target"

if (( ! start )); then
  echo "(--no-start: nada foi carregado; o serviço começa no próximo login.)"
  exit 0
fi

if [[ "$os" == "macos" ]]; then
  uid="$(id -u)"
  launchctl bootout "gui/$uid/$LABEL" 2>/dev/null || true
  launchctl bootstrap "gui/$uid" "$target"
  launchctl enable "gui/$uid/$LABEL" || true
  echo "O Noctua está rodando e passa a iniciar no login. Acesse http://127.0.0.1:15000"
else
  systemctl --user daemon-reload
  systemctl --user enable --now "$UNIT"
  echo "O Noctua está rodando e passa a iniciar no login. Acesse http://127.0.0.1:15000"
  if (( linger )); then
    loginctl enable-linger "$USER" && echo "Linger ligado: o serviço também inicia no boot, sem precisar de login."
  else
    echo "Dica: sem login a sessão do usuário não existe e o serviço não inicia. Para iniciar no boot, rode de novo com --linger"
    echo "(equivale a: loginctl enable-linger $USER)."
  fi
fi
