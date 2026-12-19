@echo off
rem Abre scripts\windows\uninstall.ps1 sem precisar liberar a execucao de scripts do PowerShell.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\windows\uninstall.ps1" %*
if errorlevel 1 (
  echo.
  echo Falhou. Veja a mensagem acima.
)
if "%~1"=="" pause
