# A coruja do instalador (Windows): ela vai sendo preenchida de baixo para cima conforme a instalação avança. Não é executável:
# use `. lib\owl.ps1` (o common.ps1 já faz isso).
#
# Quando há um aviso ou uma pergunta, a coruja para e some, a mensagem aparece, e ela volta a carregar de onde estava.
# Sem console (saída redirecionada, ISE), janela pequena ou -DryRun, nada disso liga e a saída é a de sempre.
#   $env:NOCTUA_OWL = '0'   desliga a coruja
#   $env:NOCTUA_OWL = '1'   liga mesmo sem console (testes)
#
# Uso: Initialize-Owl · Start-Owl · Set-OwlStep 'texto' DE ATE [segundos] · Invoke-Owl {…} · Wait-Owl s · Suspend-Owl/Resume-Owl · Complete-Owl

$script:OwlEnabled = $false   # decidido por Initialize-Owl
$script:OwlActive = $false    # entre Start-Owl e Complete-Owl
$script:OwlFinished = $false  # Complete-Owl já desenhou a coruja inteira
$script:OwlDrawn = $false     # o bloco está na tela agora
$script:OwlPauses = 0         # pausas aninhadas (aviso dentro de pergunta)
$script:OwlTop = 0            # linha do console onde o bloco começa
$script:OwlPct = 0            # progresso em centésimos de porcento (0..10000)
$script:OwlTo = 0             # fim da faixa da etapa atual, em porcento
$script:OwlEase = 33          # quantos quadros o progresso leva para andar ~63% do que falta
$script:OwlFrame = 0
$script:OwlLabel = ''
$script:OwlUnicode = $false
$script:OwlNormal = [ConsoleColor]::Gray
$script:OwlBarWidth = 30

# Metade esquerda de cada linha; a outra metade é o espelho. # corpo · O olho · v bico.
$script:OwlHalf = @(
    ' ##      ',
    ' ####    ',
    ' ########',
    '#########',
    '###OOO###',
    '###OOO###',
    '########v',
    '#########',
    '### # # #',
    '#########',
    ' ########',
    '  #######',
    '    ## ##'
)
$script:OwlRows = @()
foreach ($half in $script:OwlHalf) {
    $chars = $half.ToCharArray()
    [Array]::Reverse($chars)
    $script:OwlRows += ($half + (-join $chars))
}
$script:OwlHeight = $script:OwlRows.Count + 2   # a coruja, a barra e o texto

# BASE: quantas células existem nas linhas de baixo; a coruja enche de baixo para cima.
$script:OwlCount = New-Object 'int[]' $script:OwlRows.Count
$script:OwlBase = New-Object 'int[]' $script:OwlRows.Count
$script:OwlTotal = 0
for ($r = $script:OwlRows.Count - 1; $r -ge 0; $r--) {
    $cells = @($script:OwlRows[$r].ToCharArray() | Where-Object { $_ -ne ' ' }).Count
    $script:OwlCount[$r] = $cells
    $script:OwlBase[$r] = $script:OwlTotal
    $script:OwlTotal += $cells
}

function Initialize-Owl {
    $script:OwlEnabled = $false
    $mode = "$env:NOCTUA_OWL".ToLowerInvariant()
    if ($mode -in @('0', 'no', 'off', 'false')) { return }

    $forced = $mode -in @('1', 'yes', 'on', 'true')
    if (-not $forced) {
        if ([Console]::IsOutputRedirected) { return }
        if ($Host.Name -ne 'ConsoleHost') { return }
        if ($DryRun) { return }
        try {
            if ([Console]::WindowWidth -lt 44 -or [Console]::WindowHeight -lt ($script:OwlHeight + 6)) { return }
        }
        catch { return }
    }

    # Blocos e círculos só onde a fonte costuma ter: Windows Terminal e PowerShell 7+. No console clássico, ASCII.
    $script:OwlUnicode = [bool]($env:WT_SESSION -or $PSVersionTable.PSVersion.Major -ge 7)
    if ($script:OwlUnicode) {
        try { [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false } catch { $script:OwlUnicode = $false }
    }
    try { $script:OwlNormal = [Console]::ForegroundColor } catch { return }
    $script:OwlEnabled = $true
}

# ---------- desenho

function Get-OwlGlyphs {
    if ($script:OwlUnicode) {
        $edge = if ($script:OwlFrame % 2) { [string][char]0x2593 } else { [string][char]0x2592 }   # ▓ ▒ na frente do preenchimento
        return @{
            BodyOn = [string][char]0x2588; BodyOff = [string][char]0x2591; Edge = $edge                  # █ ░
            EyeOn = [string][char]0x25CF; EyeOff = [string][char]0x25CB                                 # ● ○
            BeakOn = [string][char]0x25BC; BeakOff = [string][char]0x25BD                               # ▼ ▽
            Full = [string][char]0x2588; Empty = [string][char]0x2591
            Spin = @(0x280B, 0x2819, 0x2839, 0x2838, 0x283C, 0x2834, 0x2826, 0x2827, 0x2807, 0x280F | ForEach-Object { [string][char]$_ })
            Done = [string][char]0x2713
            Ellipsis = [string][char]0x2026
        }
    }
    return @{
        BodyOn = '#'; BodyOff = '.'; Edge = '+'; EyeOn = 'O'; EyeOff = 'o'; BeakOn = 'v'; BeakOff = '.'
        Full = '#'; Empty = '.'; Spin = @('|', '/', '-', '\'); Done = 'ok'; Ellipsis = '...'
    }
}

# Escreve o texto na cor dada.
function Write-OwlRun([string]$Text, [ConsoleColor]$Color) {
    if ($Text.Length -eq 0) { return }
    [Console]::ForegroundColor = $Color
    [Console]::Write($Text)
}

function Show-Owl {
    if (-not $script:OwlActive -or $script:OwlPauses -gt 0) { return }
    try {
        $width = [Console]::WindowWidth
        if (-not $script:OwlDrawn) {
            # Reserva as linhas (rola a janela se faltar espaço) e descobre onde o bloco começa.
            [Console]::Write(("`n" * $script:OwlHeight))
            $script:OwlTop = [Math]::Max(0, [Console]::CursorTop - $script:OwlHeight)
            $script:OwlDrawn = $true
            [Console]::CursorVisible = $false
        }

        $g = Get-OwlGlyphs
        $amber = [ConsoleColor]::DarkYellow
        $bright = [ConsoleColor]::Yellow
        $dim = [ConsoleColor]::DarkGray
        $filled = [int][Math]::Floor($script:OwlPct * $script:OwlTotal / 10000)

        for ($r = 0; $r -lt $script:OwlRows.Count; $r++) {
            $row = $script:OwlRows[$r]
            $inRow = [Math]::Max(0, [Math]::Min($script:OwlCount[$r], $filled - $script:OwlBase[$r]))
            # a linha em andamento: a primeira célula vazia dela cintila na frente do preenchimento
            $edgeRow = ($filled -ge $script:OwlBase[$r]) -and ($filled -lt ($script:OwlBase[$r] + $script:OwlCount[$r]))
            [Console]::SetCursorPosition(0, $script:OwlTop + $r)

            $text = New-Object System.Text.StringBuilder
            [void]$text.Append('  ')
            $current = $script:OwlNormal
            $k = 0
            for ($i = 0; $i -lt $row.Length; $i++) {
                $c = $row[$i]
                if ($c -eq ' ') { $glyph = ' '; $color = $script:OwlNormal }
                else {
                    $on = $k -lt $inRow
                    switch ($c) {
                        '#' {
                            if ($on) { $glyph = $g.BodyOn; $color = $amber }
                            elseif ($edgeRow -and $k -eq $inRow) { $glyph = $g.Edge; $color = $bright }
                            else { $glyph = $g.BodyOff; $color = $dim }
                        }
                        'O' { if ($on) { $glyph = $g.EyeOn; $color = $bright } else { $glyph = $g.EyeOff; $color = $dim } }
                        default { if ($on) { $glyph = $g.BeakOn; $color = $bright } else { $glyph = $g.BeakOff; $color = $dim } }
                    }
                    $k++
                }
                if ($color -ne $current) {
                    Write-OwlRun $text.ToString() $current
                    [void]$text.Clear()
                    $current = $color
                }
                [void]$text.Append($glyph)
            }
            Write-OwlRun $text.ToString() $current
            Write-OwlRun (' ' * [Math]::Max(0, $width - 1 - (2 + $row.Length))) $script:OwlNormal
        }

        # barra
        $barFilled = [int][Math]::Floor($script:OwlPct * $script:OwlBarWidth / 10000)
        [Console]::SetCursorPosition(0, $script:OwlTop + $script:OwlRows.Count)
        Write-OwlRun '  ' $script:OwlNormal
        Write-OwlRun ($g.Full * $barFilled) $amber
        Write-OwlRun ($g.Empty * ($script:OwlBarWidth - $barFilled)) $dim
        $percent = ' {0,3}%' -f [int][Math]::Floor($script:OwlPct / 100)
        Write-OwlRun $percent $script:OwlNormal
        Write-OwlRun (' ' * [Math]::Max(0, $width - 1 - (2 + $script:OwlBarWidth + $percent.Length))) $script:OwlNormal

        # texto: cabe numa linha só, senão o redesenho (que volta um número fixo de linhas) sairia do lugar
        $spin = if ($script:OwlFinished) { $g.Done } else { $g.Spin[$script:OwlFrame % $g.Spin.Count] }
        $room = $width - 6 - $spin.Length
        $label = $script:OwlLabel
        if ($label.Length -gt $room) { $label = $label.Substring(0, [Math]::Max(0, $room - $g.Ellipsis.Length)) + $g.Ellipsis }
        [Console]::SetCursorPosition(0, $script:OwlTop + $script:OwlRows.Count + 1)
        Write-OwlRun '  ' $script:OwlNormal
        Write-OwlRun $spin $amber
        Write-OwlRun " $label" $script:OwlNormal
        Write-OwlRun (' ' * [Math]::Max(0, $width - 1 - (3 + $spin.Length + $label.Length))) $script:OwlNormal

        [Console]::SetCursorPosition(0, $script:OwlTop + $script:OwlHeight)
        [Console]::ForegroundColor = $script:OwlNormal
    }
    catch {
        # O console mudou de um jeito que não dá para acompanhar (janela redimensionada, por exemplo): segue sem a coruja.
        $script:OwlActive = $false
        $script:OwlDrawn = $false
        try { [Console]::CursorVisible = $true; [Console]::ForegroundColor = $script:OwlNormal } catch { }
    }
}

# ---------- ciclo de vida

function Start-Owl {
    if (-not $script:OwlEnabled) { return }
    $script:OwlActive = $true
    $script:OwlFinished = $false
    $script:OwlPct = 0
    $script:OwlFrame = 0
    $script:OwlLabel = ''
    Show-Owl
}

# Para a coruja: apaga o bloco para a mensagem aparecer limpa. Pausas aninhadas só valem na última.
function Suspend-Owl {
    if (-not $script:OwlActive) { return }
    $script:OwlPauses++
    if ($script:OwlPauses -ne 1) { return }
    try {
        if ($script:OwlDrawn) {
            $blank = ' ' * ([Console]::WindowWidth - 1)
            for ($r = 0; $r -lt $script:OwlHeight; $r++) {
                [Console]::SetCursorPosition(0, $script:OwlTop + $r)
                [Console]::Write($blank)
            }
            [Console]::SetCursorPosition(0, $script:OwlTop)
            $script:OwlDrawn = $false
        }
        [Console]::CursorVisible = $true
    }
    catch { }
}

# Retoma de onde estava, logo abaixo da mensagem.
function Resume-Owl {
    if (-not $script:OwlActive -or $script:OwlPauses -le 0) { return }
    $script:OwlPauses--
    if ($script:OwlPauses -ne 0) { return }
    Show-Owl
}

# Nova etapa: o texto e a faixa de progresso (de DE% até ATE%) que ela ocupa. Dentro da faixa o progresso anda sozinho, devagar,
# em direção ao fim (SEGUNDOS é mais ou menos o tempo que a etapa costuma levar); ao terminar, a próxima etapa salta para o
# começo da faixa dela.
function Set-OwlStep([string]$Label, [int]$From, [int]$To, [int]$Seconds = 5) {
    if (-not $script:OwlActive) { return }
    $script:OwlLabel = $Label
    $script:OwlTo = $To
    $script:OwlEase = [Math]::Max(1, [int]($Seconds * 1000 / 150))
    if ($script:OwlPct -lt $From * 100) { $script:OwlPct = $From * 100 }
    Show-Owl
}

function Set-OwlLabel([string]$Label) {
    if (-not $script:OwlActive) { return }
    $script:OwlLabel = $Label
    Show-Owl
}

# Um quadro da animação: o progresso anda um pouco em direção ao fim da faixa (nunca chega: quem termina a etapa é quem a pediu).
function Step-Owl {
    $target = $script:OwlTo * 100 - 100
    if ($target -gt $script:OwlPct) { $script:OwlPct += [int][Math]::Floor(($target - $script:OwlPct) / $script:OwlEase) }
    $script:OwlFrame++
    Show-Owl
}

# Roda um bloco com a coruja carregando. Ele vai para outro processo (Start-Job): passe o que ele usa em -ArgumentList, e a saída
# só aparece se ele falhar. Sem coruja, roda direto.
function Invoke-Owl([scriptblock]$Block, [object[]]$ArgumentList = @(), [string]$Description = 'a etapa') {
    if (-not $script:OwlActive -or $script:OwlPauses -gt 0) { & $Block @ArgumentList; return }

    $job = Start-Job -ScriptBlock $Block -ArgumentList $ArgumentList
    try {
        while ($job.State -eq 'Running' -or $job.State -eq 'NotStarted') {
            Step-Owl
            Start-Sleep -Milliseconds 150
        }
        $output = @(Receive-Job -Job $job -ErrorAction SilentlyContinue 2>&1 | ForEach-Object { "$_" })
        $reason = $null
        if ($job.ChildJobs.Count -gt 0) { $reason = $job.ChildJobs[0].JobStateInfo.Reason }
        if ($job.State -ne 'Completed') {
            Suspend-Owl
            Write-Host "Falhou: $Description" -ForegroundColor Red
            $output | Select-Object -Last 25 | ForEach-Object { Write-Host $_ }
            if ($reason) { Write-Host $reason.Message }
            Resume-Owl
            throw "Falhou: $Description."
        }
    }
    finally { Remove-Job -Job $job -Force -ErrorAction SilentlyContinue }
}

# Espera N segundos inteiros, com a coruja se mexendo.
function Wait-Owl([int]$Seconds) {
    if (-not $script:OwlActive -or $script:OwlPauses -gt 0) { Start-Sleep -Seconds $Seconds; return }
    $frames = [int]($Seconds * 1000 / 150)
    for ($i = 0; $i -lt $frames; $i++) { Step-Owl; Start-Sleep -Milliseconds 150 }
}

# Termina: a coruja fica inteira na tela e o que vier depois é escrito abaixo dela.
function Complete-Owl {
    if (-not $script:OwlActive) { return }
    $script:OwlPct = 10000
    $script:OwlLabel = 'Pronto'
    $script:OwlFinished = $true
    Show-Owl
    $script:OwlActive = $false
    try { [Console]::CursorVisible = $true } catch { }
}

# Interrompe sem terminar (erro, Ctrl+C): apaga a coruja e devolve o cursor, para a mensagem de erro aparecer limpa.
function Stop-Owl {
    if (-not $script:OwlActive) { return }
    try {
        if ($script:OwlDrawn) {
            $blank = ' ' * ([Console]::WindowWidth - 1)
            for ($r = 0; $r -lt $script:OwlHeight; $r++) {
                [Console]::SetCursorPosition(0, $script:OwlTop + $r)
                [Console]::Write($blank)
            }
            [Console]::SetCursorPosition(0, $script:OwlTop)
        }
        [Console]::CursorVisible = $true
        [Console]::ForegroundColor = $script:OwlNormal
    }
    catch { }
    $script:OwlDrawn = $false
    $script:OwlActive = $false
}
