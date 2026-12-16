---
tags: [noctua, visao, tecnico, rascunho]
status: substituído
---
# Ideias técnicas iniciais

> [!warning] Substituído
> Registro histórico da conversa inicial. A arquitetura definida está em [[MOC Arquitetura]]: backend .NET seguindo o padrão do Kerdos (não Node/Python) e instância local única (ver [[ADR-04 Processo único servindo API e frontend]]).

## Formato
- App local com **API + interface**, escutando só em `127.0.0.1:15000`.
- Instalado como serviço (launchd no macOS, systemd no Linux) para rodar em segundo plano; `pmset` para acordar o Mac.

## Componentes cogitados
```
UI (web) ──► API local
              ├─ Scheduler (gatilhos)
              ├─ Pipeline runner ──► spawn `claude -p ... --output-format stream-json`
              └─ Banco local (automações, execuções, logs, tarefas)
```

## Cuidados levantados
- Escutar em 127.0.0.1 não basta: usar token local, validar header `Host` (DNS rebinding) e restringir CORS — virou RN-P09.
- Permissões por etapa com `--allowedTools`, diretório de trabalho fixo, nunca `--dangerously-skip-permissions` sem isolamento — virou [[Permissões e segurança]].
- Guardar o stream JSON de cada execução para logs e consumo — virou [[Execuções e retorno]].
- Fila para evitar duas execuções no mesmo repositório — virou RN-L02.

## Stacks cogitadas
- Node/TypeScript (Fastify, node-cron, better-sqlite3, React/Vite)
- Python (FastAPI, APScheduler, SQLite)

## Alternativas de agendamento avaliadas
| Opção | Onde roda | Observação |
| --- | --- | --- |
| Agendamento nativo do Claude Code na nuvem | Nuvem da Anthropic | Não depende do Mac ligado |
| GitHub Actions + `claude-code-action` | Runner do GitHub | Bom para fluxos de PR |
| Instância local (escolhida) | Máquina do usuário | Controle total, open source |
