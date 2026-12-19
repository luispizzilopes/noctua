<#
.SYNOPSIS
Remove o Noctua instalado por install.ps1: para e tira do início do Windows, apaga o aplicativo e o apelido do arquivo hosts.

.DESCRIPTION
Os dados (~\.noctua: banco, segredos, logs) ficam, a não ser que você peça -Purge.

.PARAMETER Purge
Também apaga a pasta de dados (pede confirmação; não tem volta).

.PARAMETER Yes
Responde "sim" a tudo.

.PARAMETER KeepHosts
Não remove o apelido do arquivo hosts.

.PARAMETER DryRun
Só mostra o que seria feito.
#>
[CmdletBinding()]
param(
    [string]$Prefix,
    [string]$DataHome,
    [switch]$Purge,
    [switch]$Yes,
    [switch]$KeepHosts,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'

$Root = $PSScriptRoot
$Name = 'noctua.localhost'
$HostsFile = Join-Path $env:SystemRoot 'System32\drivers\etc\hosts'
if (-not $Prefix) { $Prefix = Join-Path $env:LOCALAPPDATA 'Noctua' }
if (-not $DataHome) { $DataHome = if ($env:NOCTUA_HOME) { $env:NOCTUA_HOME } else { Join-Path $env:USERPROFILE '.noctua' } }

function Say([string]$Text) { Write-Host "==> $Text" -ForegroundColor Cyan }
function Confirm-Step([string]$Question) {
    if ($Yes) { return $true }
    if (-not [Environment]::UserInteractive -or [Console]::IsInputRedirected) { return $false }
    return (Read-Host "$Question [s/N]") -match '^[sSyY]'
}

Say 'Parando e removendo o início automático'
if ($DryRun) { Write-Output '[dry-run] scripts\uninstall-service.ps1' }
else {
    & (Join-Path $Root 'scripts\uninstall-service.ps1')
    # O executável em uso trava a remoção da pasta.
    Get-Process -Name 'ExtendFile.Noctua.Presentation' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($Prefix, [StringComparison]::OrdinalIgnoreCase) } |
        Stop-Process -Force
    Start-Sleep -Milliseconds 500
}

Say "Removendo o aplicativo ($Prefix)"
if (Test-Path $Prefix) {
    if ($DryRun) { Write-Output "[dry-run] remover $Prefix" } else { Remove-Item -Recurse -Force $Prefix }
}
else { Write-Output '  (não estava instalado)' }

$pattern = '^\s*127\.0\.0\.1\s+noctua\.localhost\s+# noctua\s*$'
if (-not $KeepHosts -and (Test-Path $HostsFile) -and (Select-String -Path $HostsFile -Pattern $pattern -Quiet)) {
    Say "Removendo $Name do arquivo hosts"
    if ($DryRun) { Write-Output '[dry-run] remover a linha do arquivo hosts (administrador)' }
    else {
        $command = "(Get-Content -LiteralPath '$HostsFile') | Where-Object { `$_ -notmatch '$pattern' } | Set-Content -LiteralPath '$HostsFile' -Encoding ASCII"
        $isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
        try {
            if ($isAdmin) { Invoke-Expression $command }
            else { Start-Process -FilePath 'powershell.exe' -Verb RunAs -Wait -ArgumentList '-NoProfile', '-Command', $command }
        }
        catch { Write-Warning "Não consegui editar o arquivo hosts: $($_.Exception.Message)" }
        if (Select-String -Path $HostsFile -Pattern $pattern -Quiet) { Write-Warning "Remova a linha '127.0.0.1 $Name # noctua' do arquivo hosts à mão." }
    }
}

if ($Purge) {
    if ((Test-Path $DataHome) -and (Confirm-Step "Apagar TODOS os dados em $DataHome (automações, histórico, segredos)? Isto não tem volta.")) {
        Say 'Apagando os dados'
        if ($DryRun) { Write-Output "[dry-run] remover $DataHome" } else { Remove-Item -Recurse -Force $DataHome }
    }
    else { Write-Output "  Dados mantidos em $DataHome." }
}
else { Write-Output "Dados mantidos em $DataHome (use -Purge para apagar)." }
Say 'Noctua removido'
