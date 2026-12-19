---
tipo: adr
numero: 11
status: aceita
tags: [adr]
---
# ADR-11 — Iniciar com o sistema no Windows por tarefa agendada

> [!info] Status: aceita

## Contexto
No macOS e no Linux o Noctua inicia com o sistema por um agente do usuário (`launchd`, `systemd --user`). O Claude Code usa a conta autenticada **do usuário**, então o Noctua precisa rodar como ele. O Windows precisa de um equivalente (RN-L07, RN-O09).

## Decisão
- **Tarefa agendada ao fazer logon** (`Register-ScheduledTask`), com o usuário que instalou, nível limitado, reinício automático e sem limite de tempo. Não exige administrador. Um iniciador gerado (`start-noctua.ps1`, na pasta de dados) define `NOCTUA_HOME` e `ASPNETCORE_URLS` e abre o Noctua herdando o `PATH` do usuário.
- **Detecção no backend** por `schtasks /Query /XML`, informando o mecanismo "tarefa agendada" e se está habilitada.
- **Scripts PowerShell** em `scripts/windows/` (`install-service.ps1`, `uninstall-service.ps1`, `build.ps1`, `dev.ps1`) paralelos aos `.sh`, que ficam como estão.
- **`.cmd` do npm desembrulhado**, nunca por `cmd.exe`: os argumentos incluem o prompt de sistema com texto livre.

## Alternativas descartadas
- **Windows Service:** roda como `LocalSystem` por padrão e não enxerga o `claude` autenticado do usuário; exigiria senha ou conta dedicada e administrador.
- **Pasta Inicializar / chave `Run` do registro:** sem política de reinício e sem consulta simples do estado.
- **Instalador MSI/MSIX:** adiado; um `.zip` autocontido atende a primeira versão.

## Consequências
- O Noctua só inicia depois do logon; sem sessão aberta não roda (documentado, e o alerta de horários perdidos continua valendo).
- Suporte exige Git for Windows (Claude Code) e `LongPathsEnabled`; o estado da instância avisa quando faltam.
