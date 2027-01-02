<#
.SYNOPSIS
Instala o Noctua nesta máquina (Windows): compila, copia para uma pasta fixa, registra para iniciar com o Windows, liga e abre
no navegador. Rode da raiz do projeto baixado:   .\install.cmd

.DESCRIPTION
O Noctua escuta só em 127.0.0.1:15000 e usa o `claude` instalado e autenticado por você. Não exige administrador, a não ser que
você aceite gravar o apelido noctua.internal no arquivo hosts (o Windows pede a confirmação do UAC).

.PARAMETER Prefix
Onde o aplicativo fica (padrão: %LOCALAPPDATA%\Noctua).

.PARAMETER DataHome
Pasta de dados (padrão: $env:NOCTUA_HOME ou ~\.noctua; bancos, segredos e logs).

.PARAMETER Yes
Responde "sim" a tudo (instala o .NET se faltar, grava o apelido no hosts).

.PARAMETER NoHosts
Não grava noctua.internal no hosts (sem ele, use http://127.0.0.1:porta).

.PARAMETER NoOpen
Não abre o navegador no fim.

.PARAMETER NoStart
Instala, mas não liga agora (começa no próximo logon).

.PARAMETER Build
Compila a partir do código (exige Node 22.12+ e SDK do .NET 10). O padrão é baixar o pacote pronto, que não exige nada disso.

.PARAMETER Version
Versão do pacote a baixar (padrão: a última release).

.PARAMETER Package
Instala a partir de um pacote .zip local, sem baixar.

.PARAMETER SkipBuild
Usa o dist\noctua já gerado.

.PARAMETER DryRun
Só mostra o que seria feito.

.NOTES
A coruja que enche enquanto instala só aparece num console; `$env:NOCTUA_OWL = '0'` a desliga.
#>
[CmdletBinding()]
param(
    [string]$Prefix,
    [string]$DataHome,
    [switch]$Yes,
    [switch]$NoHosts,
    [switch]$NoOpen,
    [switch]$NoStart,
    [switch]$Build,
    [string]$Version,
    [string]$Package,
    [switch]$SkipBuild,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # a barra de progresso do PowerShell 5.1 deixa o download dezenas de vezes mais lento
$Repo = 'luispizzilopes/noctua'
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
    if ($DryRun) { Write-Info '[dry-run] baixar https://dot.net/v1/dotnet-install.ps1 e rodar com -Channel 10.0'; return }
    Say 'Instalando o .NET 10'
    Invoke-Owl -Description 'a instalação do .NET 10' -ArgumentList @() -Block {
        $installer = Join-Path ([IO.Path]::GetTempPath()) 'dotnet-install.ps1'
        Invoke-WebRequest -UseBasicParsing -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $installer
        & $installer -Channel 10.0
        Remove-Item -Force $installer
    }
}

# Relê o PATH do sistema e do usuário: programas recém-instalados só aparecem nele para quem abrir um terminal novo.
function Update-SessionPath {
    $env:PATH = ([Environment]::GetEnvironmentVariable('Path', 'Machine'), [Environment]::GetEnvironmentVariable('Path', 'User') | Where-Object { $_ }) -join ';'
}

function Install-Git {
    Warn 'O Git for Windows não foi encontrado. O Claude Code precisa dele para executar comandos nos passos.'
    if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
        Warn 'Instale o Git em https://git-scm.com/download/win (o "winget" não existe neste Windows).'; return
    }
    if (-not (Confirm-Step 'Instalar o Git for Windows agora (o Windows pode pedir confirmação de administrador)?')) { return }
    if ($DryRun) { Write-Info '[dry-run] winget install Git.Git'; return }
    Say 'Instalando o Git for Windows'
    Suspend-Owl   # o instalador pode abrir a janela do UAC
    try { & winget install --id Git.Git -e --silent --accept-package-agreements --accept-source-agreements | Out-Null }
    catch { }
    Resume-Owl
    Update-SessionPath
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { Warn 'Não consegui instalar o Git. Instale em https://git-scm.com/download/win.' }
}

function Install-ClaudeCode {
    Warn "O Claude Code (comando 'claude') não foi encontrado."
    if (-not (Confirm-Step 'Instalar o Claude Code agora (instalador oficial da Anthropic, sem administrador)?')) { return }
    if ($DryRun) { Write-Info '[dry-run] irm https://claude.ai/install.ps1 | iex'; return }
    Say 'Instalando o Claude Code'
    try {
        Invoke-Owl -Description 'a instalação do Claude Code' -ArgumentList @() -Block {
            $ProgressPreference = 'SilentlyContinue'
            Invoke-RestMethod -UseBasicParsing 'https://claude.ai/install.ps1' | Invoke-Expression
        }
    }
    catch { Warn 'Não consegui instalar o Claude Code. Instale em https://claude.com/claude-code.' }
    Update-SessionPath
    $localBin = Join-Path $env:USERPROFILE '.local\bin'
    if (-not (Get-Command claude -ErrorAction SilentlyContinue) -and (Test-Path (Join-Path $localBin 'claude.exe'))) { $env:PATH = "$localBin;$env:PATH" }
}

function Assert-Requirements {
    Start-Step 'Conferindo requisitos' 0 10 20
    if ($Build -and -not $SkipBuild) {
        if (-not (Test-NodeVersion)) { Fail 'Falta o Node.js 22.12 ou superior (para compilar a interface). Instale em https://nodejs.org e rode de novo.' }
        if (-not (Test-DotnetSdk10)) { Install-Dotnet }
    }
    $dotnetHome = Join-Path $env:USERPROFILE '.dotnet'
    if (Test-Path (Join-Path $dotnetHome 'dotnet.exe')) {
        $env:DOTNET_ROOT = $dotnetHome
        $env:PATH = "$dotnetHome;$env:PATH"
    }

    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { Install-Git }
    if (-not (Get-Command claude -ErrorAction SilentlyContinue)) { Install-ClaudeCode }
    if (Get-Command claude -ErrorAction SilentlyContinue) {
        Write-Info "  Lembrete: para executar automações, abra o terminal, rode 'claude' e faça o login com a sua conta."
    }
    else { Warn 'Sem o Claude Code o Noctua abre, mas só executa automações depois que ele for instalado e autenticado.' }
}

# ---------- 2. obter o pacote: baixar o pronto (padrão) ou compilar

function Get-Package {
    $target = Join-Path $Root 'dist\noctua'
    $zip = $Package
    if (-not $zip) {
        $asset = "noctua-$Rid.zip"
        $url = if ($Version) { "https://github.com/$Repo/releases/download/$Version/$asset" } else { "https://github.com/$Repo/releases/latest/download/$asset" }
        Start-Step 'Baixando o Noctua' 10 60 30
        if ($DryRun) { Write-Info "[dry-run] baixar $url"; return }
        $zip = Join-Path ([IO.Path]::GetTempPath()) $asset
        try { Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $zip }
        catch { Fail "Não consegui baixar $url. Confira a internet ou use -Build (compila a partir do código)." }
    }
    elseif (-not (Test-Path $Package)) { Fail "O pacote '$Package' não existe." }

    Start-Step 'Extraindo' 60 75 8
    if ($DryRun) { Write-Info "[dry-run] extrair para $target"; return }
    if (Test-Path $target) { Remove-Item -Recurse -Force $target }
    Invoke-Owl -Description 'a extração do pacote' -ArgumentList @($zip, $target) -Block {
        param($Zip, $Target)
        # ZipFile é muito mais rápido que Expand-Archive, que leva minutos com milhares de arquivos.
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::ExtractToDirectory($Zip, $Target)
    }
    if (-not $Package) { Remove-Item -Force $zip -ErrorAction SilentlyContinue }
}

function Invoke-Build {
    if ($SkipBuild) {
        if (-not (Test-Path (Join-Path $Root 'dist\noctua'))) { Fail '-SkipBuild, mas dist\noctua não existe. Rode sem -SkipBuild.' }
        return
    }
    if (-not $Build) { Get-Package; return }
    Start-Step 'Compilando (leva alguns minutos na primeira vez)' 10 75 90
    if ($DryRun) { Write-Info "[dry-run] scripts\windows\build.ps1 -Runtime $Rid -SelfContained"; return }
    Invoke-Owl -Description 'a compilação' -ArgumentList @((Join-Path $WindowsScripts 'build.ps1'), $Rid) -Block {
        param($BuildScript, $Runtime)
        & $BuildScript -Runtime $Runtime -SelfContained
    }
}

# ---------- 3. copiar para a pasta fixa (troca em duas etapas: nunca fica meio instalado)

function Copy-App {
    Start-Step "Copiando para $App" 75 82 6
    if ($DryRun) { Write-Info "[dry-run] parar a tarefa e o processo, copiar dist\noctua para $App"; return }

    if (Get-ScheduledTask -TaskName 'Noctua' -ErrorAction SilentlyContinue) { Stop-ScheduledTask -TaskName 'Noctua' -ErrorAction SilentlyContinue }
    Stop-NoctuaProcess $App

    New-Item -ItemType Directory -Force -Path $Prefix | Out-Null
    $new = Join-Path $Prefix 'app.new'
    $old = Join-Path $Prefix 'app.old'
    foreach ($leftover in $new, $old) { if (Test-Path $leftover) { Remove-Item -Recurse -Force $leftover } }
    Invoke-Owl -Description 'a cópia dos arquivos' -ArgumentList @((Join-Path $Root 'dist\noctua'), $new) -Block {
        param($Source, $Target)
        Copy-Item -Recurse $Source $Target
    }
    if (Test-Path $App) { Move-Item $App $old }
    Move-Item $new $App
    if (Test-Path $old) { Remove-Item -Recurse -Force $old }
}

# ---------- 4. iniciar com o sistema

function Register-Autostart {
    Start-Step 'Registrando para iniciar com o Windows' 82 88 5
    $serviceArgs = @{ Dir = $App; DataHome = $DataHome }
    if ($NoStart) { $serviceArgs.NoStart = $true }
    if ($DryRun) { Write-Info "[dry-run] scripts\windows\install-service.ps1 -Dir $App -DataHome $DataHome"; return }
    Invoke-Owl -Description 'o registro para iniciar com o Windows' -ArgumentList @((Join-Path $WindowsScripts 'install-service.ps1'), $serviceArgs) -Block {
        param($Service, $Splat)
        & $Service @Splat
    }
}

# ---------- 5. nome local

function Enable-LocalName {
    if ($NoHosts) { return }
    Start-Step "Nome local $NoctuaName" 88 92 3
    if (Test-HostsEntry) { Write-Info '  O arquivo hosts já tem o apelido.'; return }
    if ($DryRun) { Write-Info "[dry-run] gravar '127.0.0.1 $NoctuaName $HostsTag' no arquivo hosts (pede confirmação do administrador)"; return }
    if (-not (Confirm-Step "Gravar '$NoctuaName' no arquivo hosts (o Windows pede confirmação de administrador; só aponta para esta máquina)?")) {
        Write-Info "  Pulado. Use http://127.0.0.1:$NoctuaPort."
        return
    }
    # O Windows pede a confirmação do administrador (UAC) numa janela à parte: a coruja fica parada até ela voltar.
    Suspend-Owl
    try { Add-HostsEntry } catch { Warn "Não consegui gravar no arquivo hosts: $($_.Exception.Message)" }
    if (Test-HostsEntry) { Write-Info '  Apelido gravado.' }
    else { Warn "O apelido não foi gravado. Adicione a linha '127.0.0.1 $NoctuaName' ao arquivo hosts para usar o nome; até lá, use http://127.0.0.1:$NoctuaPort." }
    Resume-Owl
}

# ---------- 6. conferir que subiu, resumir e abrir

function Wait-ForStart {
    if ($NoStart -or $DryRun) { return }
    Start-Step 'Aguardando o Noctua subir' 92 100 20
    for ($i = 0; $i -lt 60; $i++) {
        try {
            $response = Invoke-WebRequest -UseBasicParsing -Uri "http://127.0.0.1:$NoctuaPort/api/v1/instance/status/public" -TimeoutSec 2
            if ($response.StatusCode -eq 200) { return }
        }
        catch { Wait-Owl 1 }
    }
    Warn "O Noctua não respondeu em 60 s. Veja os registros em $DataHome\logs."
}

function Write-Summary {
    Complete-Owl   # a coruja fica inteira na tela; o resumo vem logo abaixo
    Write-Output ''
    Say 'Pronto'
    Write-Output "  Acesse:       $(Get-AccessUrl)   (também http://127.0.0.1:$NoctuaPort)"
    Write-Output "  Dados:        $DataHome"
    Write-Output "  Registros:    $DataHome\logs"
    Write-Output '  Desinstalar:  .\uninstall.cmd'
}

function Main {
    Get-Platform
    Initialize-Owl
    if (-not $Prefix) { $script:Prefix = Get-DefaultPrefix }
    if (-not $DataHome) { $script:DataHome = Get-DefaultDataHome }
    $script:App = Join-Path $Prefix 'app'

    Say "Noctua · Windows ($Rid)"
    Write-Output "  aplicativo: $App"
    Write-Output "  dados:      $DataHome"
    Write-Output "  endereço:   $(Get-AccessUrl)"

    Start-Owl
    try {
        Assert-Requirements
        Invoke-Build
        Copy-App
        Register-Autostart
        Enable-LocalName
        Wait-ForStart
    }
    catch { Stop-Owl; throw }   # o erro aparece limpo, sem a coruja por cima
    finally { try { [Console]::CursorVisible = $true } catch { } }
    Write-Summary

    if (-not $NoOpen -and -not $NoStart -and -not $DryRun) { Start-Process (Get-AccessUrl) }
}

Main
