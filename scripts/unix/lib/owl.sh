# A coruja do instalador (macOS e Linux): ela vai sendo preenchida de baixo para cima conforme a instalação avança.
# Não é executável: use `source`. Compatível com o bash 3.2 do macOS.
#
# Quando há um aviso ou uma pergunta, a coruja para e some, a mensagem aparece, e ela volta a carregar de onde estava.
# Sem terminal (pipe, CI), com TERM=dumb, terminal pequeno ou --dry-run, nada disso liga e a saída é a de sempre.
#   NOCTUA_OWL=0   desliga a coruja
#   NOCTUA_OWL=1   liga mesmo sem terminal (testes)
#
# Uso: owl_init · owl_start · owl_step "texto" DE ATÉ [segundos] · owl_run comando… · owl_sleep s · owl_pause/owl_resume · owl_done

OWL_ENABLED=0       # decidido por owl_init
OWL_ACTIVE=0        # entre owl_start e owl_done
OWL_FINISHED=0      # owl_done já desenhou a coruja inteira
OWL_DRAWN=0         # o bloco está na tela agora
OWL_PAUSES=0        # pausas aninhadas (aviso dentro de pergunta)
OWL_PCT=0           # progresso em centésimos de porcento (0..10000)
OWL_TO=0            # fim da faixa da etapa atual, em porcento
OWL_EASE=33         # quantos quadros o progresso leva para andar ~63% do que falta
OWL_FRAME=0
OWL_LABEL=""
OWL_LOG=""
OWL_PID=""
OWL_UTF8=1
OWL_COLOR=1

# Metade esquerda de cada linha; a outra metade é o espelho. # corpo · O olho · v bico.
OWL_HALF=(
  " ##      "
  " ####    "
  " ########"
  "#########"
  "###OOO###"
  "###OOO###"
  "########v"
  "#########"
  "### # # #"
  "#########"
  " ########"
  "  #######"
  "    ## ##"
)
OWL_BAR_WIDTH=30
OWL_COLS=80
OWL_COLORS=8
OWL_SPIN=("⠋" "⠙" "⠹" "⠸" "⠼" "⠴" "⠦" "⠧" "⠇" "⠏")
OWL_ASCII_SPIN=("|" "/" "-" "\\")

OWL_ROWS=(); OWL_COUNT=(); OWL_BASE=(); OWL_TOTAL=0
owl_build_template() {
  local half row i len mirrored r count acc=0
  for half in "${OWL_HALF[@]}"; do
    mirrored=""; len=${#half}
    for (( i = len - 1; i >= 0; i-- )); do mirrored="$mirrored${half:$i:1}"; done
    OWL_ROWS[${#OWL_ROWS[@]}]="$half$mirrored"
  done
  OWL_HEIGHT=$(( ${#OWL_ROWS[@]} + 2 ))   # a coruja, a barra e o texto
  # BASE: quantas células existem nas linhas de baixo; a coruja enche de baixo para cima.
  for (( r = ${#OWL_ROWS[@]} - 1; r >= 0; r-- )); do
    row="${OWL_ROWS[$r]}"; count=0
    for (( i = 0; i < ${#row}; i++ )); do [[ "${row:$i:1}" != " " ]] && count=$(( count + 1 )); done
    OWL_COUNT[$r]=$count; OWL_BASE[$r]=$acc; acc=$(( acc + count ))
  done
  OWL_TOTAL=$acc
}
owl_build_template

owl_init() {
  OWL_ENABLED=0
  local mode="${NOCTUA_OWL:-auto}" cols lines locale="${LC_ALL:-${LC_CTYPE:-${LANG:-}}}"
  cols="$(tput cols 2>/dev/null || echo 80)"; lines="$(tput lines 2>/dev/null || echo 24)"
  [[ "$cols" =~ ^[0-9]+$ ]] && OWL_COLS=$cols
  OWL_COLORS="$(tput colors 2>/dev/null || echo 8)"; [[ "$OWL_COLORS" =~ ^[0-9]+$ ]] || OWL_COLORS=8
  case "$mode" in 0|no|off|false) return 0 ;; esac

  if [[ "$mode" != 1 && "$mode" != yes && "$mode" != on && "$mode" != true ]]; then
    [[ -t 1 && -t 2 ]] || return 0
    [[ "${TERM:-dumb}" != "dumb" ]] || return 0
    (( ${dry:-0} )) && return 0
    (( cols >= 44 && lines >= OWL_HEIGHT + 6 )) || return 0
  fi

  case "$locale" in *[Uu][Tt][Ff]-8*|*[Uu][Tt][Ff]8*) OWL_UTF8=1 ;; *) OWL_UTF8=0 ;; esac
  [[ -z "${NO_COLOR:-}" ]] || OWL_COLOR=0
  OWL_ENABLED=1
}

# ---------- desenho

owl_paint() {  # owl_paint CÓDIGO  → o que muda a cor (nada, sem cor)
  (( OWL_COLOR )) && OWL_OUT="$OWL_OUT"$'\033['"$1"'m'
  return 0
}

owl_frame() {
  OWL_OUT=""
  local amber='38;5;179' dim='38;5;240' bright='1;38;5;221' reset='0'
  if (( OWL_COLORS < 256 )); then amber='33'; dim='2'; bright='1;33'; fi

  local body_on body_off body_edge eye_on eye_off beak_on beak_off
  if (( OWL_UTF8 )); then
    body_on="█"; body_off="░"; eye_on="●"; eye_off="○"; beak_on="▼"; beak_off="▽"
    if (( OWL_FRAME % 2 )); then body_edge="▓"; else body_edge="▒"; fi
  else
    body_on="#"; body_off="."; eye_on="O"; eye_off="o"; beak_on="v"; beak_off="."; body_edge="+"
  fi

  local filled=$(( OWL_PCT * OWL_TOTAL / 10000 )) r row i c k f in_row edge_row glyph color last_color
  for (( r = 0; r < ${#OWL_ROWS[@]}; r++ )); do
    row="${OWL_ROWS[$r]}"; in_row=$(( filled - OWL_BASE[r] ))
    (( in_row < 0 )) && in_row=0
    (( in_row > OWL_COUNT[r] )) && in_row=${OWL_COUNT[$r]}
    # a linha em andamento: a primeira célula vazia dela cintila na frente do preenchimento
    edge_row=0; (( filled >= OWL_BASE[r] && filled < OWL_BASE[r] + OWL_COUNT[r] )) && edge_row=1
    OWL_OUT="$OWL_OUT  "; k=0; last_color=""
    for (( i = 0; i < ${#row}; i++ )); do
      c="${row:$i:1}"
      if [[ "$c" == " " ]]; then OWL_OUT="$OWL_OUT "; continue; fi
      f=0; (( k < in_row )) && f=1
      case "$c" in
        "#")
          if (( f )); then glyph="$body_on"; color="$amber"
          elif (( edge_row && k == in_row )); then glyph="$body_edge"; color="$bright"
          else glyph="$body_off"; color="$dim"; fi ;;
        "O") if (( f )); then glyph="$eye_on"; color="$bright"; else glyph="$eye_off"; color="$dim"; fi ;;
        *)   if (( f )); then glyph="$beak_on"; color="$bright"; else glyph="$beak_off"; color="$dim"; fi ;;
      esac
      k=$(( k + 1 ))
      if [[ "$color" != "$last_color" ]]; then owl_paint "$color"; last_color="$color"; fi
      OWL_OUT="$OWL_OUT$glyph"
    done
    owl_paint "$reset"; OWL_OUT="$OWL_OUT"$'\033[K\n'
  done

  # barra e texto
  local pct=$(( OWL_PCT / 100 )) bar_filled=$(( OWL_PCT * OWL_BAR_WIDTH / 10000 )) bar="" j
  local full="█" empty="░"; (( OWL_UTF8 )) || { full="#"; empty="."; }
  for (( j = 0; j < OWL_BAR_WIDTH; j++ )); do
    if (( j < bar_filled )); then bar="$bar$full"; else bar="$bar$empty"; fi
  done
  local spin
  if (( OWL_FINISHED )); then spin="✓"; (( OWL_UTF8 )) || spin="ok"
  elif (( OWL_UTF8 )); then spin="${OWL_SPIN[$(( OWL_FRAME % ${#OWL_SPIN[@]} ))]}"
  else spin="${OWL_ASCII_SPIN[$(( OWL_FRAME % ${#OWL_ASCII_SPIN[@]} ))]}"; fi

  OWL_OUT="$OWL_OUT  "; owl_paint "$amber"; OWL_OUT="$OWL_OUT$bar"; owl_paint "$reset"
  OWL_OUT="$OWL_OUT$(printf ' %3d%%' "$pct")"$'\033[K\n'
  OWL_OUT="$OWL_OUT  "; owl_paint "$amber"; OWL_OUT="$OWL_OUT$spin"; owl_paint "$reset"
  # O texto cabe numa linha só: se quebrasse, o redesenho (que sobe um número fixo de linhas) sairia do lugar.
  local label="$OWL_LABEL" room=$(( OWL_COLS - 6 ))
  (( ${#label} > room )) && label="${label:0:$(( room - 1 ))}…"
  OWL_OUT="$OWL_OUT $label"$'\033[K\n'
}

owl_draw() {
  (( OWL_ACTIVE && OWL_PAUSES == 0 )) || return 0
  owl_frame
  if (( OWL_DRAWN )); then printf '\033[%dA\r' "$OWL_HEIGHT"; fi
  printf '%s' "$OWL_OUT"
  OWL_DRAWN=1
}

# ---------- ciclo de vida

owl_start() {
  (( OWL_ENABLED )) || return 0
  OWL_ACTIVE=1; OWL_PCT=0; OWL_FRAME=0; OWL_LABEL=""
  OWL_LOG="$(mktemp -t noctua-install.XXXXXX)"
  trap owl_cleanup EXIT
  trap 'owl_cleanup; exit 130' INT
  trap 'owl_cleanup; exit 143' TERM
  printf '\033[?25l'
  owl_draw
}

owl_cleanup() {
  local status=$?
  if [[ -n "$OWL_PID" ]] && kill -0 "$OWL_PID" 2>/dev/null; then kill "$OWL_PID" 2>/dev/null || true; fi
  OWL_PID=""
  if (( OWL_ENABLED )); then printf '\033[?25h'; fi
  [[ -n "$OWL_LOG" && $status -eq 0 ]] && rm -f "$OWL_LOG"
  return 0
}

# Para a coruja: apaga o bloco para a mensagem aparecer limpa. Pausas aninhadas só valem na última.
owl_pause() {
  (( OWL_ACTIVE )) || return 0
  OWL_PAUSES=$(( OWL_PAUSES + 1 ))
  (( OWL_PAUSES == 1 )) || return 0
  if (( OWL_DRAWN )); then printf '\033[%dA\r\033[J' "$OWL_HEIGHT"; OWL_DRAWN=0; fi
  printf '\033[?25h'
}

# Retoma de onde estava, logo abaixo da mensagem.
owl_resume() {
  (( OWL_ACTIVE && OWL_PAUSES > 0 )) || return 0
  OWL_PAUSES=$(( OWL_PAUSES - 1 ))
  (( OWL_PAUSES == 0 )) || return 0
  printf '\033[?25l'
  owl_draw
}

# Nova etapa: o texto e a faixa de progresso (de DE% até ATÉ%) que ela ocupa. Dentro da faixa o progresso anda sozinho,
# devagar, em direção ao fim (SEGUNDOS é mais ou menos o tempo que a etapa costuma levar); ao terminar, a próxima etapa
# salta para o começo da faixa dela.
owl_step() {
  (( OWL_ACTIVE )) || return 0
  OWL_LABEL="$1"; OWL_TO="$3"; OWL_EASE=$(( ${4:-5} * 1000 / 150 ))
  (( OWL_EASE >= 1 )) || OWL_EASE=1
  (( OWL_PCT >= $2 * 100 )) || OWL_PCT=$(( $2 * 100 ))
  owl_draw
}

owl_label() {
  (( OWL_ACTIVE )) || return 0
  OWL_LABEL="$1"
  owl_draw
}

# Um quadro da animação: o progresso anda um pouco em direção ao fim da faixa (nunca chega: quem termina a etapa é quem a pediu).
owl_tick() {
  local target=$(( OWL_TO * 100 - 100 ))
  (( target > OWL_PCT )) && OWL_PCT=$(( OWL_PCT + (target - OWL_PCT) / OWL_EASE ))
  OWL_FRAME=$(( OWL_FRAME + 1 ))
  owl_draw
}

# Roda um comando com a coruja carregando. A saída dele vai para um arquivo e só aparece se ele falhar. Sem coruja, roda direto.
owl_run() {
  if (( ! OWL_ACTIVE || OWL_PAUSES > 0 )); then "$@"; return; fi
  local status=0
  : > "$OWL_LOG"
  "$@" >"$OWL_LOG" 2>&1 </dev/null &
  OWL_PID=$!
  while kill -0 "$OWL_PID" 2>/dev/null; do
    owl_tick
    sleep 0.15
  done
  wait "$OWL_PID" || status=$?
  OWL_PID=""
  if (( status != 0 )); then
    owl_pause
    printf '\033[31merro:\033[0m falhou (código %d): %s\n' "$status" "$*" >&2
    tail -n 25 "$OWL_LOG" >&2
    printf 'Registro completo: %s\n' "$OWL_LOG" >&2
    owl_resume
  fi
  return "$status"
}

# Espera N segundos inteiros, com a coruja se mexendo.
owl_sleep() {
  if (( ! OWL_ACTIVE || OWL_PAUSES > 0 )); then sleep "$1"; return; fi
  local i n=$(( $1 * 1000 / 150 ))
  for (( i = 0; i < n; i++ )); do owl_tick; sleep 0.15; done
}

# Termina: a coruja fica inteira na tela e o que vier depois é impresso abaixo dela.
owl_done() {
  (( OWL_ACTIVE )) || return 0
  OWL_PCT=10000; OWL_LABEL="Pronto"; OWL_FINISHED=1
  owl_draw
  OWL_ACTIVE=0
  printf '\033[?25h'
  rm -f "$OWL_LOG"
}
