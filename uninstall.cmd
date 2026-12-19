@echo off
rem Abre o uninstall.ps1 sem precisar liberar a execução de scripts do PowerShell.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1" %*
if errorlevel 1 (
  echo.
  echo Falhou. Veja a mensagem acima.
)
if "%~1"=="" pause
