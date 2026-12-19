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
. (Join-Path $PSScriptRoot 'lib\common.ps1')

function Remove-Autostart {
    Say 'Parando e removendo o início automático'
    if ($DryRun) { Write-Output '[dry-run] scripts\windows\uninstall-service.ps1'; return }
    & (Join-Path $WindowsScripts 'uninstall-service.ps1')
    Stop-NoctuaProcess $Prefix
}

function Remove-App {
    Say "Removendo o aplicativo ($Prefix)"
    if (-not (Test-Path $Prefix)) { Write-Output '  (não estava instalado)'; return }
    if ($DryRun) { Write-Output "[dry-run] remover $Prefix" } else { Remove-Item -Recurse -Force $Prefix }
}

function Remove-LocalName {
    if ($KeepHosts -or -not (Test-OwnHostsEntry)) { return }
    Say "Removendo $NoctuaName do arquivo hosts"
    if ($DryRun) { Write-Output '[dry-run] remover a linha do arquivo hosts (administrador)'; return }
    try { Remove-HostsEntry } catch { Warn "Não consegui editar o arquivo hosts: $($_.Exception.Message)" }
    if (Test-OwnHostsEntry) { Warn "Remova a linha '127.0.0.1 $NoctuaName $HostsTag' do arquivo hosts à mão." }
}

function Remove-Data {
    if (-not $Purge) { Write-Output "Dados mantidos em $DataHome (use -Purge para apagar)."; return }
    if ((Test-Path $DataHome) -and (Confirm-Step "Apagar TODOS os dados em $DataHome (automações, histórico, segredos)? Isto não tem volta." $false)) {
        Say 'Apagando os dados'
        if ($DryRun) { Write-Output "[dry-run] remover $DataHome" } else { Remove-Item -Recurse -Force $DataHome }
    }
    else { Write-Output "  Dados mantidos em $DataHome." }
}

function Main {
    if (-not $Prefix) { $script:Prefix = Get-DefaultPrefix }
    if (-not $DataHome) { $script:DataHome = Get-DefaultDataHome }

    Remove-Autostart
    Remove-App
    Remove-LocalName
    Remove-Data
    Say 'Noctua removido'
}

Main
