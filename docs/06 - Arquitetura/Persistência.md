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
- **Pastas e etiquetas (RN-A17 a RN-A22).** `Folders` guarda o `Path` materializado (`Projetos/Kerdos`, índice único) para o filtro "pasta com subpastas" por faixa de caminho; `Tags` guarda `Name` e `NormalizedName` (índice único); `AutomationTags` liga a automação à etiqueta por `TagId`; `Automations.FolderId` é nulo na raiz (excluir uma pasta nunca exclui a automação).
- **Migration `AddFoldersAndTags`.** Antes, a etiqueta era só o texto `AutomationTags.Value` (único por automação, sem diferenciar maiúsculas). A migration cria uma etiqueta por grafia equivalente (`lower(trim(Value))`), com a grafia mais usada, e na dúvida a mais antiga, como nome, e religa as automações. Como o SQLite só minusculiza ASCII, a inicialização refaz a normalização dos nomes acentuados e junta os que ficarem iguais. **Reversão:** `dotnet ef database update 20261222020138_AddRunResume` devolve o texto de cada ligação em `Value`; pastas, cores e etiquetas sem automação se perdem.

Ver [[ADR-03 SQLite local em vez de PostgreSQL e Redis]].
