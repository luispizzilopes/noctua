@echo off
rem Abre o install.ps1 sem precisar liberar a execução de scripts do PowerShell.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" %*
if errorlevel 1 (
  echo.
  echo Falhou. Veja a mensagem acima.
)
if "%~1"=="" pause
