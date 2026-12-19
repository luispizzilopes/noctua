@echo off
rem Abre scripts\windows\install.ps1 sem precisar liberar a execucao de scripts do PowerShell.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\windows\install.ps1" %*
if errorlevel 1 (
  echo.
  echo Falhou. Veja a mensagem acima.
)
if "%~1"=="" pause
