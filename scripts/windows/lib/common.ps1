# Funções e constantes compartilhadas pelos scripts de Windows (scripts\windows). Não é executável: use `. lib\common.ps1`.
#
# Quem carrega define antes, se quiser, estas opções: $Yes (responder "sim" a tudo) e $DryRun (só mostrar o que faria).

$NoctuaName = 'noctua.internal'    # nome local fixo da instância (RN-O10)
$NoctuaPort = 15000
$NoctuaUrl = "http://${NoctuaName}:$NoctuaPort"
$HostsFile = Join-Path $env:SystemRoot 'System32\drivers\etc\hosts'
$HostsTag = '# noctua'              # marca a linha como nossa: é só ela que o desinstalador remove
$HostsOwnPattern = '^\s*127\.0\.0\.1\s+noctua\.internal\s+# noctua\s*$'
$HostsAnyPattern = '^\s*127\.0\.0\.1\s+([^#]*\s)?noctua\.internal(\s|$)'

# lib -> windows -> scripts -> raiz do projeto
$Root = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
$WindowsScripts = Join-Path $Root 'scripts\windows'

function Say([string]$Text) { Write-Host "==> $Text" -ForegroundColor Cyan }
function Warn([string]$Text) { Write-Warning $Text }
function Fail([string]$Text) { throw $Text }

# Pergunta sim/não. Com -Yes responde sim; sem terminal interativo, vale o padrão.
function Confirm-Step([string]$Question, [bool]$Default = $true) {
    if ($Yes) { return $true }
    if (-not [Environment]::UserInteractive -or [Console]::IsInputRedirected) { return $Default }
    $hint = if ($Default) { 'S/n' } else { 's/N' }
    $answer = Read-Host "$Question [$hint]"
    if ([string]::IsNullOrWhiteSpace($answer)) { return $Default }
    return $answer -match '^[sSyY]'
}

# Define $Rid (win-x64 ou win-arm64).
function Get-Platform {
    if (-not $IsWindows -and $PSVersionTable.PSEdition -eq 'Core') { Fail 'Este script é para Windows. No macOS e no Linux use ./install.sh.' }
    $arch = switch ($env:PROCESSOR_ARCHITECTURE) {
        'ARM64' { 'arm64' }
        'AMD64' { 'x64' }
        default { Fail "Arquitetura sem suporte: $env:PROCESSOR_ARCHITECTURE." }
    }
    $script:Rid = "win-$arch"
}

function Get-DefaultPrefix { Join-Path $env:LOCALAPPDATA 'Noctua' }
function Get-DefaultDataHome { if ($env:NOCTUA_HOME) { $env:NOCTUA_HOME } else { Join-Path $env:USERPROFILE '.noctua' } }

# Encerra o Noctua que ainda estiver rodando a partir de $AppPath: o executável em uso trava a troca e a remoção dos arquivos.
function Stop-NoctuaProcess([string]$AppPath) {
    Get-Process -Name 'ExtendFile.Noctua.Presentation' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($AppPath, [StringComparison]::OrdinalIgnoreCase) } |
        Stop-Process -Force
    Start-Sleep -Milliseconds 500
}

# ---------- apelido no arquivo hosts (o Windows pede a confirmação do administrador)

function Test-HostsEntry { (Test-Path $HostsFile) -and [bool](Select-String -Path $HostsFile -Pattern $HostsAnyPattern -Quiet) }
# Endereço para mostrar e abrir: o nome só existe se o hosts o aponta para cá.
function Get-AccessUrl { if (Test-HostsEntry) { $NoctuaUrl } else { "http://127.0.0.1:$NoctuaPort" } }
function Test-OwnHostsEntry { (Test-Path $HostsFile) -and [bool](Select-String -Path $HostsFile -Pattern $HostsOwnPattern -Quiet) }

function Invoke-Elevated([string]$Command) {
    $isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    if ($isAdmin) { Invoke-Expression $Command }
    else { Start-Process -FilePath 'powershell.exe' -Verb RunAs -Wait -ArgumentList '-NoProfile', '-Command', $Command }
}

function Add-HostsEntry {
    $line = "127.0.0.1 $NoctuaName $HostsTag"
    Invoke-Elevated "Add-Content -LiteralPath '$HostsFile' -Value '$line' -Encoding ASCII"
}

# Remove só a linha que nós gravamos (com a marca), nunca outras entradas da pessoa.
function Remove-HostsEntry {
    Invoke-Elevated "(Get-Content -LiteralPath '$HostsFile') | Where-Object { `$_ -notmatch '$HostsOwnPattern' } | Set-Content -LiteralPath '$HostsFile' -Encoding ASCII"
}
