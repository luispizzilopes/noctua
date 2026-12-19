<#
.SYNOPSIS
Sobe o backend (dotnet watch em 127.0.0.1:15000) e, quando existir, o frontend (Vite).

.DESCRIPTION
Equivale ao scripts/unix/dev.sh. Ctrl+C encerra os dois com todos os processos filhos.
Para outra pasta de dados: $env:NOCTUA_HOME = 'C:\temp\x'; scripts\windows\dev.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$Backend = Join-Path $Root 'noctua-backend'
$Frontend = Join-Path $Root 'noctua-frontend'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

$processes = @()
try {
    $processes += Start-Process -FilePath 'dotnet' -WorkingDirectory $Backend -NoNewWindow -PassThru `
        -ArgumentList @('watch', '--project', 'ExtendFile.Noctua.Presentation', '--no-hot-reload', 'run')

    if (Test-Path (Join-Path $Frontend 'package.json')) {
        $npm = (Get-Command npm.cmd -ErrorAction Stop).Source
        $processes += Start-Process -FilePath $npm -WorkingDirectory $Frontend -NoNewWindow -PassThru -ArgumentList @('run', 'dev')
    }
    else {
        Write-Output 'noctua-frontend ainda não existe; subindo só o backend.'
    }

    Write-Output 'Backend: http://127.0.0.1:15000  (Swagger: /swagger)'
    Wait-Process -Id ($processes | ForEach-Object { $_.Id })
}
finally {
    # O dotnet watch cria vários níveis de processo: encerra a árvore inteira para nada ficar órfão na porta 15000.
    foreach ($process in $processes) {
        if ($process -and -not $process.HasExited) { & taskkill /PID $process.Id /T /F | Out-Null }
    }
}
