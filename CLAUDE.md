# Noctua

Orquestrador local e open source de automações com o Claude Code. Cada pessoa roda a própria instância em `http://127.0.0.1:15000` (também `http://noctua.localhost:15000`, RN-O10), usando o `claude` CLI que ela mesma instalou e autenticou. O Noctua **nunca** lê, pede ou guarda credenciais da conta Claude.

A documentação completa fica no vault Obsidian em `docs/` (comece por `docs/00 - Início.md`). Regras de negócio têm IDs `RN-*`; cite o ID em commits e PRs que implementam uma regra.

## Monorepo

```
noctua/
├── noctua-backend/    ← .NET, Clean Architecture + DDD + CQRS (padrão do Kerdos)
├── noctua-frontend/   ← React + TypeScript + Vite (padrão do Kerdos)
├── docs/              ← vault Obsidian (regras, arquitetura, ADRs)
├── prototipo/         ← esboço visual em HTML
├── openspec/          ← specs e mudanças
├── install.sh/.command/.cmd ← instalador (macOS/Linux e Windows); uninstall.* remove
└── scripts/           ← unix/ (macOS+Linux) e windows/: dev, build, instalador e serviço
```

Backend e frontend não compartilham código; o contrato é a API `/api/v1` e o hub SignalR `/hubs/noctua`. O build final é um único processo: o backend publicado com o frontend em `wwwroot`.

## Backend — resumo

Projetos `ExtendFile.Noctua.*`: BuildingBlocks, Domain, Application, Infrastructure, BackgroundJobs, CrossCutting, Presentation, Tests. Dependências sempre para dentro.

- `Controller/Job → IMediator.Send → Behaviors → Handler fino → UseCase → IUnitOfWork`
- Regras de negócio nos agregados (`Automation`, `Run`, `Board`, `TodoList`, `Notification`…); validação de entrada em `CommandValidator`.
- `ErrorOr<T>` para erros de negócio; nunca exceção.
- Repositórios só via `IUnitOfWork`; um `CommitAsync` por operação; domain events publicados no `SaveChanges`.
- Jobs são `BackgroundService` sem regra própria: só enviam commands.
- Integração com o Claude **apenas** por `IClaudeCodeRunner` (`claude -p --output-format stream-json`). Nunca `--dangerously-skip-permissions` fora do modo "sem restrições".
- Persistência local: SQLite em `~/.noctua/noctua.db` (ou `NOCTUA_HOME`), logs em `~/.noctua/logs/*.jsonl`.
- Tempo nunca via `DateTime.Now`: use `IClock`. UTC no banco.
- Mensagens em português.

Detalhes: `docs/06 - Arquitetura/`, `docs/07 - Estrutura de Pastas/Backend.md`, `docs/08 - Princípios e Boas Práticas/`.

## Frontend — resumo

`Page → Hook → Service → api.ts` (+ `realtime/hub.ts` para SignalR). Pages não chamam services; services são objetos literais sem estado; componentes com `<Nome>.styles.ts` (styled-components). Token local em `localStorage` (`noctua:token`). `extractApiError` em todo `catch`.

Detalhes: `docs/07 - Estrutura de Pastas/Frontend.md`, `docs/06 - Arquitetura/Frontend - Arquitetura.md`.

## Testes

Nunca mocke o banco em testes de integração (SQLite real em arquivo temporário) e nunca chame o Claude real em testes (use o CLI falso com fixtures de stream-json).
