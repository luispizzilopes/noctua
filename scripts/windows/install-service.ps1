<#
.SYNOPSIS
Registra o Noctua para iniciar com o Windows e reiniciar se cair (RN-L07).

.DESCRIPTION
Cria a tarefa agendada "Noctua", executada ao fazer logon com o usuário que instalou (para usar o `claude` autenticado dele).
Não exige administrador. Rodar de novo atualiza a tarefa, sem duplicar. O Noctua só acessa 127.0.0.1:15000.
Equivale ao scripts/unix/install-service.sh do macOS e do Linux.

.PARAMETER Dir
Pasta da publicação (padrão: dist\noctua; gere com scripts\windows\build.ps1).

.PARAMETER Exec
Executável publicado (padrão: Dir\ExtendFile.Noctua.Presentation.exe).

.PARAMETER Dll
Em vez do executável, roda `dotnet ARQUIVO` (padrão se não houver .exe em Dir).

.PARAMETER DataHome
Pasta de dados do Noctua (padrão: $env:NOCTUA_HOME ou ~\.noctua).

.PARAMETER NoStart
Só cria a tarefa; não inicia o Noctua agora.

.PARAMETER DryRun
Só mostra o que seria criado.
#>
[CmdletBinding()]
param(
    [string]$Dir,
    [string]$Exec,
    [string]$Dll,
    [string]$DataHome,
    [switch]$NoStart,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'

$TaskName = 'Noctua'
$Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $Dir) { $Dir = Join-Path $Root 'dist\noctua' }
if (-not $DataHome) {
    $DataHome = if ($env:NOCTUA_HOME) { $env:NOCTUA_HOME } else { Join-Path $env:USERPROFILE '.noctua' }
}

# --- o que a tarefa executa
$program = $null
if ($Dll) {
    $dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
    if (-not $dotnet) { throw 'O .NET não foi encontrado: instale-o ou use -Exec com a publicação autocontida.' }
    $program = @($dotnet, (Resolve-Path $Dll).Path)
}
else {
    if (-not $Exec) { $Exec = Join-Path $Dir 'ExtendFile.Noctua.Presentation.exe' }
    $dllInDir = Join-Path $Dir 'ExtendFile.Noctua.Presentation.dll'
    if (Test-Path $Exec) {
        $program = @((Resolve-Path $Exec).Path)
    }
    elseif (Test-Path $dllInDir) {
        $dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
        if (-not $dotnet) { throw "O .NET não foi encontrado para rodar $dllInDir." }
        $program = @($dotnet, (Resolve-Path $dllInDir).Path)
    }
    else {
        throw "Não achei o Noctua publicado em $Dir. Gere com: scripts\windows\build.ps1"
    }
}

$workdir = Split-Path -Parent $program[-1]

function ConvertTo-PsLiteral([string]$Text) { "'" + $Text.Replace("'", "''") + "'" }

# A tarefa não define variáveis de ambiente: um iniciador as define e abre o Noctua. Ele herda o PATH do usuário no logon,
# então acha o `claude`, o `git` e o `gh`.
$launcher = Join-Path $DataHome 'start-noctua.ps1'
$argumentList = ($program | Select-Object -Skip 1 | ForEach-Object { ConvertTo-PsLiteral $_ }) -join ', '
$launcherText = @(
    '# Gerado por scripts\windows\install-service.ps1: não edite à mão.',
    "`$env:NOCTUA_HOME = $(ConvertTo-PsLiteral $DataHome)",
    "`$env:ASPNETCORE_URLS = 'http://127.0.0.1:15000'",
    "Set-Location -LiteralPath $(ConvertTo-PsLiteral $workdir)",
    $(if ($argumentList) { "& $(ConvertTo-PsLiteral $program[0]) $argumentList" } else { "& $(ConvertTo-PsLiteral $program[0])" })
) -join "`r`n"

$user = "$env:USERDOMAIN\$env:USERNAME"
$psArguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$launcher`""

if ($DryRun) {
    Write-Output "# Tarefa agendada '$TaskName' (ao fazer logon, usuário $user, reinicia se cair)"
    Write-Output "# powershell.exe $psArguments"
    Write-Output "# $launcher"
    Write-Output $launcherText
    return
}

New-Item -ItemType Directory -Force -Path $DataHome, (Join-Path $DataHome 'logs') | Out-Null
Set-Content -LiteralPath $launcher -Value $launcherText -Encoding UTF8

$action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument $psArguments
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $user
$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet `
    -RestartCount 999 -RestartInterval (New-TimeSpan -Minutes 1) `
    -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew `
    -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable

# -Force atualiza a tarefa existente, sem duplicar.
Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Principal $principal -Settings $settings `
    -Description 'Noctua: orquestrador local de automações com o Claude Code' -Force | Out-Null
Write-Output "Tarefa agendada '$TaskName' gravada (inicia ao fazer logon)."

if ($NoStart) {
    Write-Output '(-NoStart: o Noctua não foi iniciado; ele começa no próximo logon.)'
    return
}

# Se já houver uma instância rodando desta tarefa, reinicia para pegar a configuração nova.
if ((Get-ScheduledTask -TaskName $TaskName).State -eq 'Running') { Stop-ScheduledTask -TaskName $TaskName }
Start-ScheduledTask -TaskName $TaskName
Write-Output 'O Noctua está rodando e passa a iniciar no logon. Acesse http://127.0.0.1:15000'
Write-Output 'Dica: o Claude Code no Windows precisa do Git for Windows (git-scm.com) para executar comandos nos passos.'
