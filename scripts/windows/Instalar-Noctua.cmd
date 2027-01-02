@echo off
rem Instala o Noctua: baixa o instalador e os pacotes prontos. Nao precisa de Node, .NET nem de administrador.
powershell -NoProfile -ExecutionPolicy Bypass -Command "irm https://raw.githubusercontent.com/luispizzilopes/noctua/main/scripts/windows/get.ps1 | iex"
if errorlevel 1 echo Falhou. Veja a mensagem acima.
pause
