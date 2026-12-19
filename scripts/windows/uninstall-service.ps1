<#
.SYNOPSIS
Remove a tarefa agendada do Noctua instalada por scripts\windows\install-service.ps1.

.DESCRIPTION
Não apaga a pasta de dados (~\.noctua): bancos, logs e segredos continuam onde estão.

.PARAMETER NoStop
Só remove a tarefa; não encerra o Noctua que estiver rodando.
#>
[CmdletBinding()]
param([switch]$NoStop)

$ErrorActionPreference = 'Stop'
$TaskName = 'Noctua'

$task = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
if (-not $task) {
    Write-Output "A tarefa agendada '$TaskName' não estava instalada."
    return
}

if (-not $NoStop -and $task.State -eq 'Running') { Stop-ScheduledTask -TaskName $TaskName }
Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false
Write-Output "Tarefa agendada '$TaskName' removida. A pasta de dados foi mantida."
