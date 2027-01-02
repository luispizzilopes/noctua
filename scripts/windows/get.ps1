# Baixa o instalador do Noctua e o executa. Uso (PowerShell):
#   irm https://raw.githubusercontent.com/luispizzilopes/noctua/main/scripts/windows/get.ps1 | iex
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # a barra de progresso do PowerShell 5.1 deixa o download dezenas de vezes mais lento
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$tmp = Join-Path ([IO.Path]::GetTempPath()) "noctua-get-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    $zip = Join-Path $tmp 'src.zip'
    Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/luispizzilopes/noctua/archive/refs/heads/main.zip' -OutFile $zip
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $tmp)
    $src = Get-ChildItem $tmp -Directory | Select-Object -First 1
    # Um processo à parte com -ExecutionPolicy Bypass: a política padrão do Windows bloqueia scripts, e isso vale só para ele.
    $installer = Join-Path $src.FullName 'scripts\windows\install.ps1'
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $installer -Yes
    if ($LASTEXITCODE -ne 0) { throw "O instalador falhou (código $LASTEXITCODE)." }
}
finally { Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue }
