<#
.SYNOPSIS
Instala o Noctua nesta máquina (Windows): compila, copia para uma pasta fixa, registra para iniciar com o Windows, liga e abre
no navegador. Rode de dentro do projeto baixado:   .\install.cmd   (ou   .\install.ps1)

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

$Root = $PSScriptRoot
$Name = 'noctua.localhost'
$Port = 15000
$Url = "http://${Name}:$Port"
$HostsTag = '# noctua'
$HostsFile = Join-Path $env:SystemRoot 'System32\drivers\etc\hosts'

function Say([string]$Text) { Write-Host "==> $Text" -ForegroundColor Cyan }
function Warn([string]$Text) { Write-Warning $Text }
function Fail([string]$Text) { throw $Text }

# Pergunta sim/não; sem terminal interativo e sem -Yes, vale o padrão.
function Confirm-Step([string]$Question, [bool]$Default = $true) {
    if ($Yes) { return $true }
    if (-not [Environment]::UserInteractive -or [Console]::IsInputRedirected) { return $Default }
    $hint = if ($Default) { 'S/n' } else { 's/N' }
    $answer = Read-Host "$Question [$hint]"
    if ([string]::IsNullOrWhiteSpace($answer)) { return $Default }
    return $answer -match '^[sSyY]'
}

function Invoke-Checked([scriptblock]$Command, [string]$Description) {
    & $Command
    if ($LASTEXITCODE -ne 0) { Fail "Falhou: $Description (código $LASTEXITCODE)." }
}

# ---------- sistema
if (-not $IsWindows -and $PSVersionTable.PSEdition -eq 'Core') { Fail 'Este script é para Windows. No macOS e no Linux use ./install.sh.' }
$arch = switch ($env:PROCESSOR_ARCHITECTURE) { 'ARM64' { 'arm64' } 'AMD64' { 'x64' } default { Fail "Arquitetura sem suporte: $env:PROCESSOR_ARCHITECTURE." } }
$rid = "win-$arch"
if (-not $Prefix) { $Prefix = Join-Path $env:LOCALAPPDATA 'Noctua' }
if (-not $DataHome) { $DataHome = if ($env:NOCTUA_HOME) { $env:NOCTUA_HOME } else { Join-Path $env:USERPROFILE '.noctua' } }
$App = Join-Path $Prefix 'app'

Say "Noctua · Windows ($rid)"
Write-Output "  aplicativo: $App"
Write-Output "  dados:      $DataHome"
Write-Output "  endereço:   $Url"

# ---------- requisitos
Say 'Conferindo requisitos'

if (-not $SkipBuild) {
    $node = Get-Command node -ErrorAction SilentlyContinue
    $nodeOk = $false
    if ($node) {
        $version = [Version]((& node -v).TrimStart('v'))
        $nodeOk = $version -ge [Version]'22.12.0'
    }
    if (-not $nodeOk) { Fail 'Falta o Node.js 22.12 ou superior (para compilar a interface). Instale em https://nodejs.org e rode de novo.' }

    function Test-DotnetSdk10 {
        $candidates = @((Get-Command dotnet -ErrorAction SilentlyContinue).Source, (Join-Path $env:USERPROFILE '.dotnet\dotnet.exe')) | Where-Object { $_ -and (Test-Path $_) }
        foreach ($candidate in $candidates) {
            if ((& $candidate --list-sdks 2>$null) -match '^10\.') { return $true }
        }
        return $false
    }

    if (-not (Test-DotnetSdk10)) {
        Warn 'O SDK do .NET 10 não foi encontrado.'
        if (Confirm-Step 'Instalar o .NET 10 em ~\.dotnet (instalador oficial da Microsoft, sem administrador)?') {
            if ($DryRun) {
                Write-Output '[dry-run] baixar https://dot.net/v1/dotnet-install.ps1 e rodar com -Channel 10.0'
            }
            else {
                $installer = Join-Path ([IO.Path]::GetTempPath()) 'dotnet-install.ps1'
                Invoke-WebRequest -UseBasicParsing -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $installer
                & $installer -Channel 10.0
                Remove-Item -Force $installer
            }
        }
        else { Fail 'Instale o SDK do .NET 10 (https://dot.net) e rode de novo.' }
    }
    $dotnetHome = Join-Path $env:USERPROFILE '.dotnet'
    if (Test-Path (Join-Path $dotnetHome 'dotnet.exe')) {
        $env:DOTNET_ROOT = $dotnetHome
        $env:PATH = "$dotnetHome;$env:PATH"
    }
}

if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    Warn 'O Git for Windows não foi encontrado (git-scm.com). O Claude Code precisa dele para executar comandos nos passos, e repositórios só funcionam com ele. O Noctua instala, mas esses recursos ficam bloqueados até você instalá-lo.'
}
if (-not (Get-Command claude -ErrorAction SilentlyContinue)) {
    Warn "O Claude Code (comando 'claude') não foi encontrado. O Noctua instala e abre, mas só executa automações depois que você instalar o Claude Code e fizer login nele."
}

# ---------- compilar
if ($SkipBuild) {
    if (-not (Test-Path (Join-Path $Root 'dist\noctua'))) { Fail '-SkipBuild, mas dist\noctua não existe. Rode sem -SkipBuild.' }
}
else {
    Say 'Compilando (interface e servidor; leva alguns minutos na primeira vez)'
    if ($DryRun) { Write-Output "[dry-run] scripts\build.ps1 -Runtime $rid -SelfContained" }
    else { & (Join-Path $Root 'scripts\build.ps1') -Runtime $rid -SelfContained }
}

# ---------- copiar para a pasta fixa
Say "Copiando para $App"
if ($DryRun) {
    Write-Output "[dry-run] parar a tarefa e o processo, copiar dist\noctua para $App"
}
else {
    if (Get-ScheduledTask -TaskName 'Noctua' -ErrorAction SilentlyContinue) { Stop-ScheduledTask -TaskName 'Noctua' -ErrorAction SilentlyContinue }
    # O executável em uso trava a troca de arquivos: encerra o que ainda estiver rodando desta instalação.
    Get-Process -Name 'ExtendFile.Noctua.Presentation' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($App, [StringComparison]::OrdinalIgnoreCase) } |
        Stop-Process -Force
    Start-Sleep -Milliseconds 500

    New-Item -ItemType Directory -Force -Path $Prefix | Out-Null
    foreach ($leftover in 'app.new', 'app.old') {
        $path = Join-Path $Prefix $leftover
        if (Test-Path $path) { Remove-Item -Recurse -Force $path }
    }
    Copy-Item -Recurse (Join-Path $Root 'dist\noctua') (Join-Path $Prefix 'app.new')
    if (Test-Path $App) { Move-Item $App (Join-Path $Prefix 'app.old') }
    Move-Item (Join-Path $Prefix 'app.new') $App
    $old = Join-Path $Prefix 'app.old'
    if (Test-Path $old) { Remove-Item -Recurse -Force $old }
}

# ---------- iniciar com o sistema
Say 'Registrando para iniciar com o Windows'
$serviceArgs = @{ Dir = $App; DataHome = $DataHome }
if ($NoStart) { $serviceArgs.NoStart = $true }
if ($DryRun) { $serviceArgs.DryRun = $true }
if ($DryRun -and -not (Test-Path (Join-Path $App 'ExtendFile.Noctua.Presentation.exe'))) {
    Write-Output "[dry-run] scripts\install-service.ps1 -Dir $App -DataHome $DataHome"
}
else {
    & (Join-Path $Root 'scripts\install-service.ps1') @serviceArgs
}

# ---------- nome local
function Test-HostsEntry {
    if (-not (Test-Path $HostsFile)) { return $false }
    return [bool](Select-String -Path $HostsFile -Pattern '^\s*127\.0\.0\.1\s+([^#]*\s)?noctua\.localhost(\s|$)' -Quiet)
}

if (-not $NoHosts) {
    Say "Nome local $Name"
    if (Test-HostsEntry) { Write-Output '  O arquivo hosts já tem o apelido.' }
    elseif ($DryRun) { Write-Output "[dry-run] gravar '127.0.0.1 $Name $HostsTag' no arquivo hosts (pede confirmação do administrador)" }
    elseif (Confirm-Step "Gravar '$Name' no arquivo hosts (o Windows pede confirmação de administrador; só aponta para esta máquina)?") {
        $line = "127.0.0.1 $Name $HostsTag"
        $command = "Add-Content -LiteralPath '$HostsFile' -Value '$line' -Encoding ASCII"
        $isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
        try {
            if ($isAdmin) { Invoke-Expression $command }
            else { Start-Process -FilePath 'powershell.exe' -Verb RunAs -Wait -ArgumentList '-NoProfile', '-Command', $command }
        }
        catch { Warn "Não consegui gravar no arquivo hosts: $($_.Exception.Message)" }
        if (Test-HostsEntry) { Write-Output '  Apelido gravado.' }
        else { Warn "O apelido não foi gravado. Chrome, Edge e Firefox resolvem $Name sozinhos; para outros programas, adicione a linha '127.0.0.1 $Name' ao arquivo hosts." }
    }
    else { Write-Output "  Pulado. Chrome, Edge e Firefox resolvem $Name sozinhos." }
}

# ---------- conferir que subiu
if (-not $NoStart -and -not $DryRun) {
    Say 'Aguardando o Noctua subir'
    $up = $false
    for ($i = 0; $i -lt 60 -and -not $up; $i++) {
        try {
            $response = Invoke-WebRequest -UseBasicParsing -Uri "http://127.0.0.1:$Port/api/v1/instance/status/public" -TimeoutSec 2
            $up = $response.StatusCode -eq 200
        }
        catch { Start-Sleep -Seconds 1 }
    }
    if (-not $up) { Warn "O Noctua não respondeu em 60 s. Veja os registros em $DataHome\logs." }
}

Write-Output ''
Say 'Pronto'
Write-Output "  Acesse:       $Url   (também http://127.0.0.1:$Port)"
Write-Output "  Dados:        $DataHome"
Write-Output "  Registros:    $DataHome\logs"
Write-Output '  Desinstalar:  .\uninstall.cmd'

if (-not $NoOpen -and -not $NoStart -and -not $DryRun) { Start-Process $Url }
