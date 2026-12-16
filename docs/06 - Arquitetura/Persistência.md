---
tipo: arquitetura
plataforma: backend
tags: [noctua, arquitetura, persistencia]
---
# Persistência

| O quê | Onde | Por quê |
| --- | --- | --- |
| Dados de negócio | SQLite `~/.noctua/noctua.db` via EF Core | Zero instalação; um arquivo por instância |
| Logs completos das execuções | `~/.noctua/logs/<runId>.jsonl` (`IRunLogStore`) | Volume alto, leitura sequencial, retenção de 90 dias (RN-E11) |
| Pastas temporárias de etapas | `~/.noctua/tmp/<runId>/` | Apagadas ao fim (RN-P03) |
| Worktrees de repositório | `~/.noctua/worktrees/` | Cópia isolada quando o repo tem alterações locais (RN-P07) |
| Chaves de proteção do cofre | `~/.noctua/keys/` (ASP.NET Data Protection) | Segredos cifrados no banco (RN-P10) |
| Configuração da instância | tabela `InstanceSettings` + `appsettings.json` | Porta, pasta de dados, nível de log |

- Pasta de dados configurável por `NOCTUA_HOME`.
- Mesmos padrões do Kerdos: `AppDbContext`, `IEntityTypeConfiguration` em `Configuration/`, `UnitOfWork`, `DomainEventsPublishInterceptor`, migrations aplicadas automaticamente ao iniciar.
- Versões de automação guardam um **snapshot JSON** do grafo (padrão Memento) — RN-A08 a RN-A10.
- Concorrência otimista por `RowVersion` nos agregados `Run` e `Automation`, com `RetryOnConcurrencyBehavior`.

Ver [[ADR-03 SQLite local em vez de PostgreSQL e Redis]].
