<#
.SYNOPSIS
Gera o pacote de um único processo: backend publicado com o frontend em wwwroot (ADR-04).

.PARAMETER Runtime
Identificador do sistema de destino (win-x64, win-arm64, osx-arm64, osx-x64, linux-x64, linux-arm64). Padrão: o da máquina.

.PARAMETER SelfContained
Publica sem exigir o .NET instalado na máquina de destino.

.PARAMETER Zip
Também gera dist\noctua-RID.zip.

.EXAMPLE
scripts\windows\build.ps1 -Runtime win-x64 -SelfContained   # dist\noctua
#>
[CmdletBinding()]
param(
    [string]$Runtime,
    [switch]$SelfContained,
    [switch]$Zip
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$Out = Join-Path $Root 'dist\noctua'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

function Invoke-Checked([scriptblock]$Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "Falhou (código $LASTEXITCODE): $Command" }
}

Write-Output '==> Frontend'
Push-Location (Join-Path $Root 'noctua-frontend')
try {
    Invoke-Checked { npm ci }
    Invoke-Checked { npm run build }
}
finally { Pop-Location }

Write-Output '==> Backend'
if (Test-Path $Out) { Remove-Item -Recurse -Force $Out }
$publish = @('publish', (Join-Path $Root 'noctua-backend\ExtendFile.Noctua.Presentation'), '-c', 'Release', '-o', $Out)
if ($Runtime) { $publish += @('-r', $Runtime) }
if ($SelfContained) { $publish += @('--self-contained', 'true') } else { $publish += @('--self-contained', 'false') }
Invoke-Checked { dotnet @publish }

Write-Output '==> Copiando o frontend para wwwroot'
$wwwroot = Join-Path $Out 'wwwroot'
if (Test-Path $wwwroot) { Remove-Item -Recurse -Force $wwwroot }
Copy-Item -Recurse (Join-Path $Root 'noctua-frontend\dist') $wwwroot

if ($Zip) {
    $zipName = 'noctua-' + $(if ($Runtime) { $Runtime } else { 'local' }) + '.zip'
    $zipPath = Join-Path $Root "dist\$zipName"
    if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
    Compress-Archive -Path $Out -DestinationPath $zipPath
    Write-Output "Pacote: $zipPath"
}

Write-Output "Pronto: $Out"
