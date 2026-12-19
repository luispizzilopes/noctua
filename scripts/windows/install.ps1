<#
.SYNOPSIS
Instala o Noctua nesta máquina (Windows): compila, copia para uma pasta fixa, registra para iniciar com o Windows, liga e abre
no navegador. Rode da raiz do projeto baixado:   .\install.cmd

.DESCRIPTION
O Noctua escuta só em 127.0.0.1:15000 e usa o `claude` instalado e autenticado por você. Não exige administrador, a não ser que
você aceite gravar o apelido noctua.localhost no arquivo hosts (o Windows pede a confirmação do UAC).

.PARAMETER Prefix
Onde o aplicativo fica (padrão: %LOCALAPPDATA%\Noctua).

.PARAMETER DataHome
Pasta de dados (padrão: $env:NOCTUA_HOME ou ~\.noctua; bancos, segredos e logs).

.PARAMETER Yes
Responde "sim" a tudo (instala o .NET se faltar, grava o apelido no hosts).

.PARAMETER NoHosts
Não grava noctua.localhost no hosts (Chrome, Edge e Firefox resolvem *.localhost sozinhos).

.PARAMETER NoOpen
Não abre o navegador no fim.

.PARAMETER NoStart
Instala, mas não liga agora (começa no próximo logon).

.PARAMETER SkipBuild
Usa o dist\noctua já gerado.

.PARAMETER DryRun
Só mostra o que seria feito.
#>
[CmdletBinding()]
param(
    [string]$Prefix,
    [string]$DataHome,
    [switch]$Yes,
    [switch]$NoHosts,
    [switch]$NoOpen,
    [switch]$NoStart,
    [switch]$SkipBuild,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\common.ps1')

# ---------- 1. requisitos

function Test-NodeVersion {
    if (-not (Get-Command node -ErrorAction SilentlyContinue)) { return $false }
    return [Version]((& node -v).TrimStart('v')) -ge [Version]'22.12.0'
}

function Test-DotnetSdk10 {
    $candidates = @((Get-Command dotnet -ErrorAction SilentlyContinue).Source, (Join-Path $env:USERPROFILE '.dotnet\dotnet.exe')) |
        Where-Object { $_ -and (Test-Path $_) }
    foreach ($candidate in $candidates) {
        if ((& $candidate --list-sdks 2>$null) -match '^10\.') { return $true }
    }
    return $false
}

function Install-Dotnet {
    Warn 'O SDK do .NET 10 não foi encontrado.'
    if (-not (Confirm-Step 'Instalar o .NET 10 em ~\.dotnet (instalador oficial da Microsoft, sem administrador)?')) {
        Fail 'Instale o SDK do .NET 10 (https://dot.net) e rode de novo.'
    }
    if ($DryRun) { Write-Output '[dry-run] baixar https://dot.net/v1/dotnet-install.ps1 e rodar com -Channel 10.0'; return }
    $installer = Join-Path ([IO.Path]::GetTempPath()) 'dotnet-install.ps1'
    Invoke-WebRequest -UseBasicParsing -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $installer
    & $installer -Channel 10.0
    Remove-Item -Force $installer
}

function Assert-Requirements {
    Say 'Conferindo requisitos'
    if (-not $SkipBuild) {
        if (-not (Test-NodeVersion)) { Fail 'Falta o Node.js 22.12 ou superior (para compilar a interface). Instale em https://nodejs.org e rode de novo.' }
        if (-not (Test-DotnetSdk10)) { Install-Dotnet }
    }
    $dotnetHome = Join-Path $env:USERPROFILE '.dotnet'
    if (Test-Path (Join-Path $dotnetHome 'dotnet.exe')) {
        $env:DOTNET_ROOT = $dotnetHome
        $env:PATH = "$dotnetHome;$env:PATH"
    }

    if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
        Warn 'O Git for Windows não foi encontrado (git-scm.com). O Claude Code precisa dele para executar comandos nos passos, e repositórios só funcionam com ele. O Noctua instala, mas esses recursos ficam bloqueados até você instalá-lo.'
    }
    if (-not (Get-Command claude -ErrorAction SilentlyContinue)) {
        Warn "O Claude Code (comando 'claude') não foi encontrado. O Noctua instala e abre, mas só executa automações depois que você instalar o Claude Code e fizer login nele."
    }
}

# ---------- 2. compilar

function Invoke-Build {
    if ($SkipBuild) {
        if (-not (Test-Path (Join-Path $Root 'dist\noctua'))) { Fail '-SkipBuild, mas dist\noctua não existe. Rode sem -SkipBuild.' }
        return
    }
    Say 'Compilando (interface e servidor; leva alguns minutos na primeira vez)'
    if ($DryRun) { Write-Output "[dry-run] scripts\windows\build.ps1 -Runtime $Rid -SelfContained"; return }
    & (Join-Path $WindowsScripts 'build.ps1') -Runtime $Rid -SelfContained
}

# ---------- 3. copiar para a pasta fixa (troca em duas etapas: nunca fica meio instalado)

function Copy-App {
    Say "Copiando para $App"
    if ($DryRun) { Write-Output "[dry-run] parar a tarefa e o processo, copiar dist\noctua para $App"; return }

    if (Get-ScheduledTask -TaskName 'Noctua' -ErrorAction SilentlyContinue) { Stop-ScheduledTask -TaskName 'Noctua' -ErrorAction SilentlyContinue }
    Stop-NoctuaProcess $App

    New-Item -ItemType Directory -Force -Path $Prefix | Out-Null
    $new = Join-Path $Prefix 'app.new'
    $old = Join-Path $Prefix 'app.old'
    foreach ($leftover in $new, $old) { if (Test-Path $leftover) { Remove-Item -Recurse -Force $leftover } }
    Copy-Item -Recurse (Join-Path $Root 'dist\noctua') $new
    if (Test-Path $App) { Move-Item $App $old }
    Move-Item $new $App
    if (Test-Path $old) { Remove-Item -Recurse -Force $old }
}

# ---------- 4. iniciar com o sistema

function Register-Autostart {
    Say 'Registrando para iniciar com o Windows'
    $serviceArgs = @{ Dir = $App; DataHome = $DataHome }
    if ($NoStart) { $serviceArgs.NoStart = $true }
    if ($DryRun) { Write-Output "[dry-run] scripts\windows\install-service.ps1 -Dir $App -DataHome $DataHome"; return }
    & (Join-Path $WindowsScripts 'install-service.ps1') @serviceArgs
}

# ---------- 5. nome local

function Enable-LocalName {
    if ($NoHosts) { return }
    Say "Nome local $NoctuaName"
    if (Test-HostsEntry) { Write-Output '  O arquivo hosts já tem o apelido.'; return }
    if ($DryRun) { Write-Output "[dry-run] gravar '127.0.0.1 $NoctuaName $HostsTag' no arquivo hosts (pede confirmação do administrador)"; return }
    if (-not (Confirm-Step "Gravar '$NoctuaName' no arquivo hosts (o Windows pede confirmação de administrador; só aponta para esta máquina)?")) {
        Write-Output "  Pulado. Chrome, Edge e Firefox resolvem $NoctuaName sozinhos."
        return
    }
    try { Add-HostsEntry } catch { Warn "Não consegui gravar no arquivo hosts: $($_.Exception.Message)" }
    if (Test-HostsEntry) { Write-Output '  Apelido gravado.' }
    else { Warn "O apelido não foi gravado. Chrome, Edge e Firefox resolvem $NoctuaName sozinhos; para outros programas, adicione a linha '127.0.0.1 $NoctuaName' ao arquivo hosts." }
}

# ---------- 6. conferir que subiu, resumir e abrir

function Wait-ForStart {
    if ($NoStart -or $DryRun) { return }
    Say 'Aguardando o Noctua subir'
    for ($i = 0; $i -lt 60; $i++) {
        try {
            $response = Invoke-WebRequest -UseBasicParsing -Uri "http://127.0.0.1:$NoctuaPort/api/v1/instance/status/public" -TimeoutSec 2
            if ($response.StatusCode -eq 200) { return }
        }
        catch { Start-Sleep -Seconds 1 }
    }
    Warn "O Noctua não respondeu em 60 s. Veja os registros em $DataHome\logs."
}

function Write-Summary {
    Write-Output ''
    Say 'Pronto'
    Write-Output "  Acesse:       $NoctuaUrl   (também http://127.0.0.1:$NoctuaPort)"
    Write-Output "  Dados:        $DataHome"
    Write-Output "  Registros:    $DataHome\logs"
    Write-Output '  Desinstalar:  .\uninstall.cmd'
}

function Main {
    Get-Platform
    if (-not $Prefix) { $script:Prefix = Get-DefaultPrefix }
    if (-not $DataHome) { $script:DataHome = Get-DefaultDataHome }
    $script:App = Join-Path $Prefix 'app'

    Say "Noctua · Windows ($Rid)"
    Write-Output "  aplicativo: $App"
    Write-Output "  dados:      $DataHome"
    Write-Output "  endereço:   $NoctuaUrl"

    Assert-Requirements
    Invoke-Build
    Copy-App
    Register-Autostart
    Enable-LocalName
    Wait-ForStart
    Write-Summary

    if (-not $NoOpen -and -not $NoStart -and -not $DryRun) { Start-Process $NoctuaUrl }
}

Main
