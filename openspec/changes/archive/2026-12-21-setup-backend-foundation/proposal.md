## Why

O Noctua ainda não tem código: todo o backend descrito no vault (`docs/06 - Arquitetura`, `docs/07 - Estrutura de Pastas/Backend.md`) depende de uma solução .NET com as camadas, a persistência local e o pipeline de requisição do padrão Kerdos. Sem essa base, nenhuma regra de negócio (RN-*) pode ser implementada de forma consistente.

## What Changes

- Criar a solução `noctua-backend/ExtendFile.Noctua.sln` com os oito projetos `ExtendFile.Noctua.*` (BuildingBlocks, Domain, Application, Infrastructure, BackgroundJobs, CrossCutting, Presentation, Tests) e a regra de dependência para dentro.
- BuildingBlocks: `Entity<TId>`, `AggregateRoot<TId>`, `ValueObject`, `IDomainEvent`, `IHasDomainEvent`, `PaginedResult<T>`, `PaginationParams`.
- Persistência local: SQLite em `~/.noctua/noctua.db` (ou `NOCTUA_HOME`) via EF Core, `AppDbContext`, `IUnitOfWork` com um `CommitAsync` por operação, `DomainEventsPublishInterceptor`, migrations aplicadas ao iniciar, concorrência otimista por `RowVersion`.
- Pipeline CQRS: MediatR com `ValidationBehavior`, `LoggingBehavior`, `RetryOnConcurrencyBehavior`, `IUseCase`, convenção Handler fino → UseCase.
- Tratamento de erros: `ErrorOr<T>` até o HTTP (`ToActionResult`), `ErrorMiddleware` com `ProblemDetails`, mensagens em português.
- Serviços transversais: `IClock`/`SystemClock` (UTC), `NoctuaPaths`, logging estruturado (Serilog), `ILoggerManager`.
- Host ASP.NET Core ouvindo apenas em `127.0.0.1:15000`, rotas `/api/v1`, hub SignalR `/hubs/noctua` vazio (sem eventos ainda), fallback SPA para `wwwroot`, Swagger em desenvolvimento.
- Projeto de testes com `TestFactories`, `FakeClock` e fixture de integração com SQLite real em arquivo temporário.

## Capabilities

### New Capabilities
- `platform-foundation`: contrato transversal da API local — pasta de dados, inicialização do banco, formato de erros e de validação, paginação, tempo em UTC e escuta somente em loopback.

### Modified Capabilities
(nenhuma)

## Impact

- Novo diretório `noctua-backend/` e `scripts/dev.sh` (backend + frontend juntos).
- Dependências NuGet: EF Core SQLite, MediatR, FluentValidation, ErrorOr, Serilog, Asp.Versioning, Swashbuckle, xUnit (asserts nativos, como no Kerdos; FluentAssertions 8 passou a ter licença comercial).
- Base obrigatória de todas as demais mudanças do backend (`add-local-instance-access` em diante).
