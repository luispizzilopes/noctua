## Context

A instância escuta só em `127.0.0.1`, exige Bearer em toda a API, valida o `Host` (`HostGuardMiddleware`: `127.0.0.1`, `localhost`, `noctua.internal`) e fecha o CORS (RN-P09). Um serviço externo não alcança isso. O único caminho sem expor a instância inteira é uma **rota mínima** para o callback, protegida por um token de uso único, que o usuário alcança por um túnel próprio. Motivação em `proposal.md`; requisitos em `specs/http-callback-step`.

Reaproveita de `add-http-sync-step` o `HttpRequestBuilder`, o `IHttpStepClient`, o `IDestinationGuard` e o retorno tipado, e de `add-http-polling-step` o desfecho `Esperar`, o `WaitReason` do `Run` e o padrão de job que só envia commands.

## Goals / Non-Goals

**Goals:** esperar sem prender vaga nem processo; consumo único e atômico; rota pública com superfície mínima e sem vazamento de informação; token nunca em claro no banco nem em logs; funcionar igual para chamada local e por túnel.

**Non-Goals:** webhook como gatilho de início de automação; embutir ou gerenciar túnel; resposta personalizada ao remetente; token reutilizável; combinar com polling; replay de callbacks já consumidos.

## Decisions

**1. Token derivado, hash guardado.** `token = base64url(HMAC-SHA256(callbackKey, stepRunId))` com `callbackKey` de 32 bytes aleatórios em `keys/` (mesma pasta e proteção das chaves de segredos). No banco fica só `SHA-256(token)` na `CallbackWait`. A derivação existe porque a requisição inicial pode ser repetida (RN-E06) e o texto do token precisa ser o **mesmo** nas tentativas, sem ser guardado: o `StepRunId` mais a chave o recriam. Etapa refeita ganha outro `StepRunId` e, portanto, outro token. Alternativa descartada: token aleatório gerado a cada tentativa (esperas órfãs e dois tokens válidos); e token aleatório guardado cifrado (o valor em claro existiria em disco). Perdendo `keys/`, as esperas pendentes ficam inalcançáveis e expiram; é o mesmo trade-off dos segredos.

**2. Entidade `CallbackWait`.** Campos: `Id`, `RunId`, `StepRunId`, `TokenHash` (índice único), `Status` (`Pending`, `Consumed`, `Expired`, `Cancelled`), `ExpiresAt`, `Extensions`, `WarnedAt`, `ConsumedAt`, `Payload` (corpo e headers mascarados, conforme RN-H42), `ReceivedManually`. A criação acontece **antes** de enviar a requisição inicial, no mesmo commit que marca a fase da etapa, para que um callback rapidíssimo (que chega antes de a resposta inicial voltar) encontre a espera. Nesse caso, o callback é aceito e guardado, mas a execução só vira "retomável" quando a etapa registra a requisição como **aceita**; se a inicial for recusada, a espera é cancelada e o payload descartado.

**3. Consumo atômico no banco.** O consumo é um `UPDATE CallbackWait SET Status='Consumed', ConsumedAt=@now, Payload=@p WHERE TokenHash=@h AND Status='Pending' AND ExpiresAt>@now`, e só quem afeta **1 linha** segue para retomar a execução, no mesmo `CommitAsync` (transição do `Run` Aguardando→Na fila). SQLite serializa escritores, então duas chamadas simultâneas resolvem por quem altera a linha primeiro, sem lock aplicativo. Cancelamento e expiração usam o mesmo `WHERE Status='Pending'`, e o `Run` só muda de estado se a `CallbackWait` mudou: o consistente vence na transação. Alternativa descartada: lock em memória, por falhar com mais de um processo e com reinício.

**4. Comparação do token sem vazar tempo.** O handler calcula o `SHA-256` do token recebido e busca por índice único; não há comparação byte a byte do token em claro. Ausência de linha e linha não-`Pending` seguem o mesmo caminho de código e devolvem a mesma resposta e o mesmo conjunto de headers.

**5. Rota mínima, isolada.** `CallbackController` com `[AllowAnonymous]`, só `POST` e `PUT` em `/api/v1/callbacks/{token}` (outros métodos devolvem a resposta genérica de rejeição), sem política de CORS (nenhum header `Access-Control-*`, `OPTIONS` sem resposta especial), `[RequestSizeLimit]` do limite de corpo da instância (1 MB padrão) e resposta `202` sem corpo ou `404` genérico para qualquer rejeição. Não usa os filtros que ecoam erros de validação. O pipeline marca a rota por endpoint metadata (atributo `PublicCallbackEndpoint`), e a autenticação por token Bearer a deixa passar **só** quando esse atributo está presente; o teste de arquitetura lista as rotas anônimas e falha se aparecer qualquer outra além da configuração inicial, da sessão e do callback.

**6. `HostGuard` com escopo.** O middleware passa a aceitar, além dos hosts locais, o host da URL pública base **somente** quando o endpoint tem o atributo de callback. Qualquer outro endpoint continua só com os três hosts locais. O host público é lido das configurações com cache curto, invalidado ao salvar. Isso mantém a defesa contra DNS rebinding para tudo o que dá acesso ao Noctua: um atacante que aponte um nome para `127.0.0.1` só alcança a rota que exige o token.

**7. Rate limit e limites.** `RateLimiter` do ASP.NET com duas janelas fixas: por **hash do token** (10/min) e por IP de origem (60/min), em memória. Atrás de túnel o IP é o do túnel, então o limite por token é o que protege a espera e o por IP é um teto grosseiro; o `X-Forwarded-For` **não** é confiado (decisão explícita). Chamadas com token inexistente também consomem a cota do IP. Excesso devolve `429` genérico. Alternativa descartada: bloquear o token após N falhas, por permitir que um terceiro o inutilize com uma chamada ruim.

**8. Validação do remetente antes do consumo.** `CallbackSignatureVerifier` lê o corpo bruto (já limitado), resolve o segredo da etapa pelo cofre, e confere (a) valor do header compartilhado ou (b) HMAC-SHA256 hexadecimal do corpo (prefixo `sha256=` opcional), com `CryptographicOperations.FixedTimeEquals`. Falha → resposta genérica e **token não consumido**; o ataque com a URL vazada sem o segredo não consegue queimar a espera. Sem timestamp: o token de uso único já impede replay.

**9. Etapa em duas passagens.** `AwaitCallbackStep` (tipo `HttpCallback`): fase `Envio` (cria a `CallbackWait`, envia a inicial pelo `IHttpStepClient` e confere o critério de aceita) → desfecho `Esperar(expiraEm)`; fase `Recebido` (a execução voltou pela fila): lê o `Payload`, avalia a condição de falha, valida contra o schema e devolve o retorno ou a falha de "retorno inválido". O corpo vem do `Payload`, não da requisição, e a resposta inicial nunca sai do histórico.

**10. Vencimento e aviso.** `CallbackExpiryJob` (tick de 30 s, só envia commands) executa `ExpireCallbackCommand` para esperas vencidas e `WarnCallbackCommand` para as que faltam 1 h (`WarnedAt` evita repetição; a prorrogação o zera). A ação ao vencer é a da etapa: expirar (`Run` Expirada) ou seguir com `sem_resposta`. A prorrogação (`ExtendCallbackCommand`, 1 min a 30 dias, limite por etapa) altera `ExpiresAt` e `Extensions` na mesma transação.

**11. Callback manual.** `POST /api/v1/runs/{id}/steps/{stepRunId}/callback/simulate` (Bearer) usa o mesmo `ReceiveCallbackCommand`, com `Manual = true` e o usuário, dispensando a validação do remetente e **respeitando** o consumo único. A confirmação na tela mostra que ele consome o token de verdade.

**12. URL pública.** `InstanceSettings.PublicBaseUrl` (origem apenas; `https` salvo host local). `{callback.url}` = `PublicBaseUrl ?? endereço local` + `/api/v1/callbacks/{token}`. A tela avisa quando é local. O Noctua não testa a alcançabilidade externa nem gerencia túnel.

**13. Logs sem token.** O middleware de log reescreve o segmento `{token}` para `••••` antes de qualquer sink; erros, traces e a tela mostram só o caminho mascarado; o token em claro existe apenas na memória, no momento de montar a requisição inicial, e o `ISecretMasker` da execução o registra para mascarar qualquer eco.

**14. Efeito externo, repetição por item, exportação.** Mesmas regras das changes anteriores (efeito externo, itens em sequência com espera e token próprios, definição exportada por nome de segredo, sem token, hash nem URL pública).

**15. RN-H e ADR.** RN-H29 a RN-H44 em `Etapas HTTP.md` (tipo, token, requisição aceita, espera e prazo, retorno, condição de falha, remetente, rota, URL pública, consumo único, cancelamento/reexecução, manual, repetição, dados recebidos, notificações, log sem token). Atualizar `Segurança da Instância Local.md` (a exceção de rota e o `Host` público), `Fora de escopo.md` (webhook gatilho continua fora, aguardar callback entra) e criar o ADR "Callback de uso único com rota pública mínima".

## Risks / Trade-offs

- [Rota fora do Bearer amplia a superfície] → rota única marcada por atributo, token de 32 bytes de uso único, resposta idêntica, rate limit, limite de corpo, sem CORS, teste de arquitetura das rotas anônimas.
- [`Host` público abre caminho a DNS rebinding] → aceito só na rota de callback, que exige o token; todo o restante continua só com hosts locais.
- [URL de callback vazada permite forjar o resultado] → validação do remetente opcional (HMAC ou segredo) recomendada no editor; sem ela, o aviso explica o risco.
- [Callback chega antes de a requisição ser aceita] → a espera existe antes do envio e o payload fica guardado, descartado se a inicial for recusada.
- [Perda de `keys/` deixa esperas órfãs] → expiram pelo prazo e a etapa segue a ação ao vencer; documentado como nos segredos.
- [`X-Forwarded-For` não confiado deixa o limite por IP grosseiro atrás de túnel] → o limite por token protege a espera; decisão registrada.
- [Corpo recebido com dados pessoais] → só campos declarados e resumo mascarado por padrão, retenção dos logs.
- [Prazos longos acumulam esperas] → vaga liberada, prazo máximo de 30 dias e notificação antes de vencer.

## Migration Plan

Migration `AddHttpCallbackStep`: tabela `CallbackWait` com índice único em `TokenHash` e índice `(Status, ExpiresAt)` para o job, coluna `Callback` (JSON) na etapa, `PublicBaseUrl` e limites nas configurações da instância, e `WaitReason = Callback` reconhecido. A chave `callbackKey` é criada na primeira necessidade em `keys/`. Sem dado a converter. Rollback: remover colunas e tabela só sem esperas pendentes; com elas, cancelar as execuções antes. O formato de exportação ganha `definition.steps[].callback`, com a versão do formato subindo um número menor.

## Open Questions

- Guardar o corpo recebido no `Payload` da `CallbackWait` ou no log da execução? Não muda as specs nem as tasks; seguir a decisão equivalente da change `add-http-sync-step`.
- O aviso de 1 h antes é configurável por etapa? Fica fora; fixo em 1 h, como as aprovações.
