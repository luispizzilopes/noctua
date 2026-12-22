# Noctua — Backend

API local do Noctua em .NET 10 (C#). Mesmo padrão do Kerdos: **Clean Architecture + DDD + CQRS**. Roda como processo único em `127.0.0.1:15000`, com SQLite local e jobs em `BackgroundService`.

Documentação completa no vault: `../docs/00 - Início.md`. Arquitetura: `../docs/06 - Arquitetura/`. Estrutura de pastas: `../docs/07 - Estrutura de Pastas/Backend.md`. Planejamento: `../openspec/ordem-de-execucao.md`.

## Comandos

```bash
# SDK: .NET 10 (global.json). Se o `dotnet` do PATH for mais antigo:
export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH"

dotnet build ExtendFile.Noctua.sln
dotnet test ExtendFile.Noctua.sln
dotnet run --project ExtendFile.Noctua.Presentation      # ou ../scripts/unix/dev.sh

# Migrations (dotnet-ef é ferramenta local: dotnet tool restore)
dotnet ef migrations add <Nome> --project ExtendFile.Noctua.Infrastructure --startup-project ExtendFile.Noctua.Infrastructure
```

As migrations são aplicadas automaticamente ao iniciar.

## Camadas

```
Presentation ─┐
BackgroundJobs ┴→ Application → Domain → BuildingBlocks
Infrastructure ─────────────→ Domain
CrossCutting (IoC) → Application, Infrastructure, BackgroundJobs
```

| Projeto | Conteúdo |
| --- | --- |
| `BuildingBlocks` | `Entity<TId>`, `AggregateRoot<TId>` (com `Version`), `ValueObject`, `IDomainEvent`, paginação |
| `Domain` | Agregados, regras (RN-*), interfaces de repositórios e serviços (`IClock`, `IUnitOfWork`, `ILoggerManager`) |
| `Application` | Commands/Queries, handlers finos, UseCases, validators, behaviors, `IRealtimeNotifier` |
| `Infrastructure` | `AppDbContext` (SQLite), `UnitOfWork`, interceptor de eventos, `NoctuaPaths`, `SystemClock`, logger |
| `BackgroundJobs` | Jobs que só enviam commands ao MediatR |
| `CrossCutting` | Registro de DI |
| `Presentation` | Host, controllers V1, hub `/hubs/noctua`, middlewares, Swagger (só em Development) |
| `Tests` | Domain, Application, Infrastructure, Integration |

## Regras

- Fluxo: `Controller/Job → IMediator.Send → Validation → Logging → RetryOnConcurrency → Handler → UseCase → IUnitOfWork`.
- Handler só delega ao UseCase. Regra de negócio fica no agregado; validação de entrada no `CommandValidator`.
- `ErrorOr<T>` para erros de negócio, nunca exceção. Controllers usam `result.ToActionResult(this)` → `ProblemDetails` com `code`.
- Um `CommitAsync` por operação. Domain events são publicados **depois** do commit.
- Concorrência otimista: todo `AggregateRoot` tem `Version`, incrementada no `SaveChanges`. Conflito → `RetryOnConcurrencyBehavior` repete até 3 vezes e depois responde 409.
- Tempo só por `IClock`. `DateTime.Now`/`UtcNow` quebram o build (`BannedSymbols.txt`). UTC no banco; datas voltam com `Kind = Utc`.
- Kestrel ouve só em `127.0.0.1`. Nada de CORS liberado (não existe `AddCors`/`UseCors`).
- **Acesso (RN-P09):** toda rota exige `Authorization: Bearer nct_...` (`AuthorizeFilter` global). Exceções, com `[AllowAnonymous]` explícito: `POST /instance/setup` (também com `[LocalOriginOnly]`) e `GET /instance/status/public`. O hub aceita `access_token` na query, só em `/hubs`. O token fica guardado só como hash SHA-256 e é conferido no banco a cada requisição.
- `HostGuardMiddleware` recusa `Host` diferente de `127.0.0.1:<porta>`/`localhost:<porta>` (DNS rebinding). No Vite, o proxy usa `changeOrigin: true`.
- Sem token no navegador? A interface pede um sozinha (`POST /instance/session`). Para apagar todos: `dotnet run --project ExtendFile.Noctua.Presentation -- --reset-token` (vale na hora, sem reiniciar).
- **Espaços de trabalho (RN-P01/P02):** só entram pastas absolutas, existentes e fora de `SensitivePathPolicy` (pasta pessoal, raiz, ancestrais da pasta pessoal, credenciais, sistema, pasta de dados). A checagem roda no caminho digitado e no canônico (links resolvidos por componente, `IPathResolver`); o caminho guardado é o canônico e é único.
- **Segredos (RN-P10):** o texto puro só existe dentro de `ISecretProtector`/`ISecretResolver`; nenhuma resposta da API devolve valor, nem cifrado. Tudo que vai para log, resultado, tarefa ou notificação passa por `ISecretMaskerFactory.CreateAsync()` → `Mask(...)`. Referências `{segredos.NOME}` resolvem com `ISecretResolver` a cada execução, sem cache. As chaves ficam em `keys/` (700), fora do banco.
- Configurações globais (fuso, limites, retenções, silêncio, resumo diário): outros módulos leem `IUnitOfWork.InstanceSettingsRepository.GetSnapshotAsync()` (cache imutável); só `UpdateSettings` usa `GetAsync()` para alterar.
- **Claude Code (ADR-05):** só por `IClaudeCodeRunner` (adaptador do `claude` CLI). A instrução vai **sempre por stdin** (carrega segredos resolvidos; argumento aparece em `ps`) e o stdin é sempre fechado. Nada de automação vira opção do CLI (valida-se modelo, ferramentas e integrações no `ClaudeCommandBuilder`). Nunca `--dangerously-skip-permissions` fora do modo "sem restrições". Falhas (tempo esgotado, cancelamento, erro do CLI) chegam como `ClaudeError` no fim do stream, não como exceção; classificam-se por campos estruturados (`is_error`, `api_error_status`, `error` do assistente) antes do texto, porque o CLI devolve `subtype: "success"` até em erro. O status do ambiente nunca expõe chave, e-mail nem organização (só o booleano `loggedIn` é lido de `claude auth status`).
- **Exportar e importar (RN-A12 a RN-A16, ADR-09):** arquivo `.noctua.json` com `formatVersion`; ids viram nomes, espaços de trabalho e segredos viram pendências (`AutomationPendency`), e nunca entram segredos, histórico, tarefas nem ids. A importação é em duas fases sem estado no servidor: `analyze` não grava nada e devolve o resumo e o `analysisHash` (SHA-256 do arquivo); `confirm` exige o mesmo arquivo e hash e grava tudo em **um** commit. Automação importada entra como Rascunho e não ativa com pendência; o modo "sem restrições" não é importado. `PortabilityImporter.PlanAsync` serve às duas fases: sem decisões só sinaliza conflitos.
- **Motor de execução (ADR-06):** `Run` é uma máquina de estados persistida; só muda por métodos do agregado (`Queue`, `Start`, `BeginStep`/`CompleteStep`, `WaitUntil`, `Finish`, `Cancel`, `Skip`, `MarkInterrupted`). `AdvanceRunCommand` executa **uma** etapa por vez: abre a passagem (commit curto), roda `IStepExecutor` sem nada pendente e grava o resultado num segundo commit que, em colisão de versão, repete só a gravação, nunca a etapa. A execução usa sempre a versão da automação registrada na admissão (`RunDefinitionLoader`); só o teste de um Rascunho guarda o próprio snapshot. Toda origem de execução entra por `RunAdmissionService` (sobreposição, versão, fila). A fila em memória (`IRunQueue`) é alimentada pelo evento `RunQueued` e esvaziada pelo `RunWorkerJob`, que respeita o limite simultâneo (lido a cada volta), um escritor por espaço (`IWorkspaceLock`, por etapa) e uma execução por automação. Cancelar execução rodando só marca o pedido e sinaliza `IRunCancellationRegistry` depois do commit. Jobs são ligados por `Jobs:*Enabled` (os testes os desligam e chamam os commands).
- **E-mail (RN-D01 a RN-D20):** a conta SMTP guarda a senha como os segredos (`ISecretProtector`, nunca devolvida pela API). O envio é só por `IEmailSender` (MailKit), nunca direto no handler. `AutomationEmail` (um por automação, fora da definição versionada) dispara no `RunFinished` por `AutomationEmailEventHandler`, depois do commit da execução: falha de SMTP só grava `LastError` na configuração, nunca muda a execução. Conteúdo = modelo **ou** mensagem simples; marcadores por `EmailRenderer` (HTML escapa os valores; segredo nunca resolve) e o texto final passa por `ISecretMaskerFactory`. Falha de SMTP vira `502` (`Email.SendFailed`). Etapa de e-mail (`ActionType.Email`, `StepDocument.Email`): `SendEmailStep` é o 1º passo do pipeline e encerra a etapa sem Claude; mensagem simples = instrução (vocabulário de `InstructionRenderer`, sem segredos), modelo = vocabulário de `EmailRenderer`; conta/destinatários incompletos só bloqueiam a ativação; exporta/importa por nome (o e-mail do fim da execução também, em `definition.email`, gravado no commit da importação). O assistente cria os dois: recebe só os nomes das contas/modelos (`AssistantEmailCatalog`) e o `ProposalGuard` recusa nome inexistente. Nos testes, `RunEngineKit.Email` (`RecordingEmailSender`) troca o SMTP; o `MailKitEmailSender` real é testado contra `FakeSmtpServer` (TCP local).
- **Etapa HTTP (RN-H01 a RN-H15, ADR-12):** `ActionType.Http` + `StepHttp` (coluna JSON `Http`, como o e-mail); `SendHttpStep` roda logo depois do e-mail e encerra a etapa sem Claude. O trabalho está em peças reutilizáveis (polling e callback as usarão): `HttpRequestBuilder` (marcadores e `{segredos.NOME}` só no envio, com versão mascarada para exibição; a URL aceita `{etapas.chave.corpo.id}` descendo no JSON), `IHttpStepClient` (interface no Domain, `HttpStepClient` no Infrastructure) e `IDestinationGuard`/`DestinationRules` (SSRF). O destino é decidido **na conexão**: o `ConnectCallback` do `SocketsHttpHandler` consulta o guarda para cada IP resolvido (loopback, privados, link-local/metadados, CGNAT, IPv4 mapeado em IPv6), e os redirects (até 5) são seguidos à mão, cada um conferido; não há proxy. A allowlist é da instância (`InstanceSettings.HttpHostAllowlist`, `GET/PUT /settings/http-hosts`); automação importada nunca a amplia. `HttpFailureClassifier` (Domain, puro) separa temporária (timeout, rede, 5xx, 429 com `Retry-After`), definitiva (`FailureKind.Permanent`) e configuração; POST/PATCH não repetem sem `RetryNonIdempotent`, e então levam um `Idempotency-Key` estável por execução+etapa+item. O retorno é `status`, `cabecalhos`, `corpo`, `duracao_ms`, `conteudo` e os campos declarados (lidos de `corpo.<nome>`); o `corpo` só é guardado com `StoreBody` ou se outra etapa o cita. Headers sensíveis (`HttpHeaderPolicy`) e segredos saem como `••••` em log, histórico e prévia. A prévia (`POST /http-steps/preview`) não cria execução e exige `confirmed` fora de GET. Em teste use `LocalHttpServer` (porta efêmera) e o cliente real; nunca a internet. O assistente cria e edita etapas HTTP (RN-I13): recebe só nomes de segredos e hosts liberados (`AssistantEmailCatalog`, blocos `<segredos_cadastrados>` e `<hosts_http_permitidos>`), e o `ProposalGuard.CheckHttp` recusa segredo inexistente e credencial escrita em URL, header/parâmetro sensível ou body. Formato de exportação na versão 3.
- **Pastas, etiquetas e lote (RN-A17 a RN-A22):** `Folder` (até 3 níveis, `Path` materializado, nome único por pai; `Rename`/`Move`/`LiftChildren` recalculam os descendentes que o chamador passa) e `Tag` (`TagName` é o único ponto de normalização: sem diferenciar caixa, 30 caracteres) são agregados; `Automation.Tags` liga por `TagId` e `FolderId` é nulo na raiz. `TagResolver` liga os nomes digitados às etiquetas cadastradas (via `AuthoringRules.Tags`); etiqueta nova só é gravada junto da automação que a usa. O filtro "pasta com subpastas" é uma faixa sobre `Path` (`FolderQueries.DescendantsOf`), nunca LIKE. `BulkAutomationCommand` (`POST /automations/bulk`) devolve um resultado por automação (`Done`/`Skipped`/`Failed`) e faz um só `CommitAsync`; pausar nunca cancela execuções, não há exclusão em lote, mover não gera versão e etiquetar em automação já ativada gera (`AutomationVersioning`). Excluir pasta sobe automações e subpastas para o pai. A importação nunca move automação que já existe. A migration `AddFoldersAndTags` converte as etiquetas antigas e `TagNormalizationRepair` ajusta os nomes acentuados na inicialização.
- Mensagens de erro e validação em português.

## Testes

- SQLite real em arquivo temporário (`TempDirectory`, `TestDbContext`, `NoctuaWebApplicationFactory`). Nunca mockar o banco.
- **Nunca o `claude` real em teste**: `FakeClaude.Create(temp, options)` instala um executável .NET (projeto `ExtendFile.Noctua.Tests.FakeCli`, o mesmo no Windows, macOS e Linux; `FakeGh` usa o mesmo) que reproduz fixtures de `Tests/Fixtures/ClaudeCode` e registra argumentos, stdin, pasta e ambiente em arquivos ao lado dele; o comportamento vem de um `fake.json`. A fábrica de integração usa um binário inexistente por padrão. O `Hook` das etapas é um script bash (no Windows, o do Git for Windows). Teste que mata processo confere pids (processos `--noctua-fake-sleep` restantes = 0) e deve limpar no `finally`. Pastas temporárias são removidas com `RobustDirectory` (objetos do `.git` são somente leitura no Windows).
- Git real em pasta temporária (`GitTestHelper`), nunca mockado; chaves reais do Data Protection em pasta temporária; troca de serviços por teste com `new NoctuaWebApplicationFactory { ConfigureServices = ... }` (ex.: verificadores de uso falsos).
- `FakeClock` para tempo. Nunca chamar o Claude real (CLI falso com fixtures de stream-json).
- Endpoints usados só nos testes ficam em `Tests/Support/TestEndpoints.cs`.
- Testes de API usam `factory.CreateAuthenticatedClientAsync()` (faz a configuração inicial uma vez e envia o token). O host dos clientes é `127.0.0.1:15000`, que o Host guard aceita; para o hub, `HubClient.Build(factory, token)`.
