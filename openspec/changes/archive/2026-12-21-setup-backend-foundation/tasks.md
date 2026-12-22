## 1. Solução e projetos

- [x] 1.1 Criar `noctua-backend/ExtendFile.Noctua.sln` com os oito projetos e as referências da regra de dependência; verificar com `dotnet build` sem erros
- [x] 1.2 Adicionar `Directory.Build.props` (net10.0, Nullable, TreatWarningsAsErrors) e `Directory.Packages.props`; verificar que todos os projetos herdam as propriedades no build
- [x] 1.3 Adicionar `BannedApiAnalyzers` proibindo `DateTime.Now`/`DateTime.UtcNow`/`DateTimeOffset.Now`; verificar que um uso proposital quebra o build
- [x] 1.4 Criar `noctua-backend/CLAUDE.md` e `README.md` resumindo camadas e comandos; verificar que os links para o vault estão corretos

## 2. BuildingBlocks

- [x] 2.1 Implementar `Entity<TId>`, `AggregateRoot<TId>` (lista de eventos), `ValueObject`, `IDomainEvent`, `IHasDomainEvent`; verificar com testes de igualdade e de coleta de eventos
- [x] 2.2 Implementar `PaginationParams` (padrão 20, máximo 100) e `PaginedResult<T>`; verificar com teste de limites

## 3. Domain e serviços transversais

- [x] 3.1 Declarar `IClock`, `IUnitOfWork` e `ILoggerManager` no Domain; verificar que o Domain não referencia nenhum pacote de infraestrutura
- [x] 3.2 Implementar `SystemClock` e `NoctuaPaths` (`~/.noctua` ou `NOCTUA_HOME`, criação das subpastas); verificar com teste usando pasta temporária

## 4. Persistência

- [x] 4.1 Criar `AppDbContext` com SQLite em `NoctuaPaths.Database`, WAL e `busy_timeout`; verificar que o arquivo é criado na pasta de dados
- [x] 4.2 Implementar `UnitOfWork` com `CommitAsync` e coluna de versão incrementada para concorrência otimista; verificar com teste de conflito em SQLite real
- [x] 4.3 Implementar `DomainEventsPublishInterceptor`; verificar com teste que um evento de um agregado de teste chega ao handler após o commit
- [x] 4.4 Aplicar migrations ao iniciar e criar a migration inicial; verificar subindo a aplicação com banco vazio e com banco existente

## 5. Application e pipeline CQRS

- [x] 5.1 Registrar MediatR, FluentValidation e `IUseCase<TRequest,TResponse>`; verificar que um comando de exemplo é resolvido pelo container
- [x] 5.2 Implementar `ValidationBehavior` (retorna `Error.Validation` com mensagens em português), `LoggingBehavior` e `RetryOnConcurrencyBehavior` (3 tentativas); verificar com testes de Application para cada behavior

## 6. Presentation

- [x] 6.1 Configurar Kestrel em `127.0.0.1:15000`, Serilog, Swagger (só em desenvolvimento) e fallback SPA fora de `/api` e `/hubs`; verificar que `curl` no IP externo falha e em `127.0.0.1` responde
- [x] 6.2 Implementar `ErrorMiddleware` (500 com `ProblemDetails`) e `ActionResultExtension.ToActionResult` (400/404/409); verificar com teste de integração
- [x] 6.3 Mapear `NoctuaHub` vazio em `/hubs/noctua` e `IRealtimeNotifier` com implementação SignalR; verificar que um cliente de teste conecta
- [x] 6.4 Criar `InstanceController` com `GET /api/v1/instance/health` passando pelo pipeline completo; verificar com teste de integração

## 7. Testes e scripts

- [x] 7.1 Criar `TestFactories`, `FakeClock` e `IntegrationTestFixture` (TestServer + SQLite em arquivo temporário, `NOCTUA_HOME` temporário); verificar que `dotnet test` roda verde
- [x] 7.2 Criar `scripts/dev.sh` subindo `dotnet watch` do backend; verificar que o health responde após o script
