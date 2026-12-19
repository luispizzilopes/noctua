# Noctua — Backend

API local e motor de execução do [Noctua](../docs/00%20-%20Início.md), em .NET 10. Processo único em `127.0.0.1:15000`: serve a API `/api/v1`, o hub SignalR `/hubs/noctua` e, no pacote final, o frontend (`wwwroot`).

## Requisitos

- .NET SDK 10 (`global.json`). Instalação sem sudo: `curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 10.0`, depois `export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH"`.
- `claude` (Claude Code) instalado e autenticado, para executar automações. O servidor sobe sem ele.
- Git, para as etapas que trabalham em repositórios.

## Rodar

```bash
dotnet tool restore
dotnet run --project ExtendFile.Noctua.Presentation
```

Para subir backend e frontend juntos: `../scripts/unix/dev.sh` (Windows: `..\scripts\windows\dev.ps1`). Instalação e início com o sistema em cada plataforma: [Plataformas](../docs/02%20-%20Regras%20de%20neg%C3%B3cio/Plataformas.md).

O perfil de desenvolvimento define `ASPNETCORE_ENVIRONMENT=Development`; nele o Swagger fica em `/swagger`.

## Acesso

Toda rota exige `Authorization: Bearer nct_...`, exceto `POST /api/v1/instance/setup` e `GET /api/v1/instance/status/public`. A interface obtém o token sozinha (`POST /api/v1/instance/session`). Pelo terminal:

```bash
# Primeira vez: gera o token (mostrado uma única vez; guarde-o)
curl -X POST http://127.0.0.1:15000/api/v1/instance/setup
curl -H "Authorization: Bearer nct_..." http://127.0.0.1:15000/api/v1/instance/status
```

Para apagar todos os tokens: `dotnet run --project ExtendFile.Noctua.Presentation -- --reset-token`.

## Configuração

`appsettings.json`:

| Chave | Padrão | Uso |
| --- | --- | --- |
| `Noctua:Port` | `15000` | Porta do Kestrel (sempre em `127.0.0.1`). |
| `Claude:BinaryPath` | `claude` | Executável do Claude Code. |
| `Jobs:*Enabled` | `true` | Liga e desliga cada job (`RunWorkerEnabled`, `SchedulerEnabled`, `RecoveryEnabled`, `ApprovalExpirationEnabled`, `NotificationDigestEnabled`, `RetentionCleanupEnabled`). |
| `Jobs:*IntervalSeconds` | 30 / 60 / 60 / 3600 | Intervalos do agendador, da expiração de aprovações, do resumo de notificações e da limpeza de retenção. |

Variável de ambiente `NOCTUA_HOME`: pasta de dados (padrão `~/.noctua`). Nela ficam `noctua.db`, `logs/`, `tmp/`, `worktrees/` e `keys/`.

```bash
NOCTUA_HOME=/caminho dotnet run --project ExtendFile.Noctua.Presentation
```

As migrations são aplicadas ao iniciar. Para criar uma nova: `dotnet ef migrations add <Nome> --project ExtendFile.Noctua.Infrastructure --startup-project ExtendFile.Noctua.Infrastructure`.

## Testes

```bash
dotnet test ExtendFile.Noctua.sln
```

Os testes usam SQLite real em arquivo temporário e um `claude` falso; nenhum chama o Claude de verdade.

Arquitetura, camadas e convenções: [CLAUDE.md](CLAUDE.md) e [`docs/06 - Arquitetura/`](../docs/06%20-%20Arquitetura/MOC%20Arquitetura.md).
