## Context

Não existe código ainda. O vault fixa o padrão do Kerdos (Clean Architecture + DDD + CQRS) e as adaptações locais: SQLite em vez de PostgreSQL/Redis (ADR-03), processo único servindo API e frontend (ADR-04), `ErrorOr` em vez de exceções (ADR-02). Ver `docs/06 - Arquitetura/Backend - Camadas.md` e `docs/07 - Estrutura de Pastas/Backend.md`.

## Goals / Non-Goals

**Goals:**
- Esqueleto compilável com os oito projetos e referências corretas.
- Caminho completo de uma requisição (controller → MediatR → behaviors → handler → use case → UoW) exercitado por um teste de integração.
- Infra de testes pronta para as próximas mudanças.

**Non-Goals:**
- Autenticação por token local e Host guard (ficam em `add-local-instance-access`).
- Qualquer agregado de negócio.
- Instalação como serviço do SO (`install-service.sh`) e build com frontend embutido — tratados depois, junto com o frontend.

## Decisions

- **.NET 10 (LTS atual)** com `Nullable` e `TreatWarningsAsErrors` habilitados via `Directory.Build.props`. O vault deixa a versão "a confirmar"; .NET 10 é a LTS vigente em dez/2026. Alternativa: .NET 9 (STS, suporte termina antes).
- **Central Package Management** (`Directory.Packages.props`) para manter versões alinhadas entre projetos.
- **`AppDbContext` único** com `IEntityTypeConfiguration` por agregado em `Infrastructure/Configuration`. Cada mudança posterior adiciona as suas configurações e uma migration nomeada pela mudança.
- **Domain events publicados depois do commit**: o `DomainEventsPublishInterceptor` só recolhe os eventos no `SavingChanges` para um `DomainEventsBuffer` do escopo; o `UnitOfWork.CommitAsync` publica via MediatR `IPublisher` depois que o `SaveChanges` termina (e descarta se falhar). Diferente do Kerdos, que publica antes de gravar: assim handlers veem os dados gravados e podem fazer o próprio commit sem reentrar no `SaveChanges`.
- **`RowVersion` no SQLite**: SQLite não tem `rowversion`; usa-se uma coluna `Version` (long) incrementada em `SaveChanges` e marcada `IsConcurrencyToken`. `RetryOnConcurrencyBehavior` captura `DbUpdateConcurrencyException`, recarrega e repete até 3 vezes.
- **SQLite em WAL** (`PRAGMA journal_mode=WAL`, `busy_timeout=5000`) para leituras concorrentes com o worker de execução.
- **`IClock`** no Domain, `SystemClock` na Infrastructure; `FakeClock` nos testes. Proibir `DateTime.Now`/`UtcNow` com analisador (`BannedApiAnalyzers`).
- **Kestrel** configurado por código para `IPAddress.Loopback:15000`; porta alterável por `appsettings.json` mas sempre em loopback.
- **Fallback SPA**: `MapFallbackToFile("index.html")` só fora de `/api` e `/hubs`.

## Risks / Trade-offs

- [SQLite com escrita concorrente do worker e da API] → WAL + `busy_timeout` + transações curtas; o volume é de uma pessoa.
- [Publicar eventos após o commit pode perder efeitos se o processo cair entre commit e handler] → aceito na versão inicial; os jobs de recuperação (`add-run-engine`) reconstroem estados críticos a partir do banco.
- [Banir `DateTime.Now` por analisador pode atrapalhar bibliotecas] → o banimento vale só para os projetos do Noctua.

## Migration Plan

Primeira versão; não há dados a migrar. A migration inicial cria apenas a tabela de histórico do EF.
