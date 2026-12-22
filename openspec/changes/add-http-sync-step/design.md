## Context

A etapa de E-mail (RN-D14) já abriu o caminho de uma etapa sem LLM: o `StepSpec` carrega um value object próprio (`StepEmail`), o `SendEmailStep` é o primeiro passo da cadeia do `StepExecutionPipeline` e encerra a etapa, e os demais passos devolvem `null` para esse tipo. A etapa HTTP segue o mesmo molde. Motivação e escopo em `proposal.md`; requisitos em `specs/http-step`.

Restrições que moldam a solução:
- A instância é local e a automação roda sem ninguém olhando; a URL e o body podem vir de marcadores alimentados por saída de LLM, então o destino precisa de política própria (SSRF).
- Segredos só existem em texto puro na memória, na hora do envio (RN-P10); tudo que é gravado passa pelo `ISecretMasker`.
- A change `add-typed-step-outputs` ainda não foi arquivada; o retorno desta etapa usa o `OutputSchema` dela, sem reimplementar validação.
- Esta change é a base de `add-http-polling-step` e `add-http-callback-step`: o que as duas vão reaproveitar precisa nascer como peça separada, e não dentro do passo do pipeline.

## Goals / Non-Goals

**Goals:** requisição determinística e barata (sem LLM); um único lugar que monta, envia, mascara e classifica a resposta; política de destino reutilizável; retorno que alimenta condições, repetição e marcadores como qualquer outra etapa.

**Non-Goals:** polling e callback (changes seguintes); multipart, OAuth, WebSocket/SSE, mTLS; cookies persistentes entre etapas; proxy configurável; coleções Postman/OpenAPI.

## Decisions

**1. `ActionType.Http` com value object `StepHttp` no `StepSpec`.** Mesmo molde do `StepEmail`: a definição da requisição vive na etapa e faz parte da definição versionada (RN-A08). Alternativa descartada: guardar a requisição na instrução da etapa como texto livre, por impedir validação ao salvar, mascaramento e exportação estruturada.

**2. Peças reutilizáveis separadas do passo do pipeline.** O `SendHttpStep` só orquestra; o trabalho fica em:
- `HttpRequestBuilder` (Application): resolve marcadores e segredos e devolve uma `HttpRequestMessageSpec` imutável, com a versão "para exibição" já mascarada. Reaproveitado pelo polling (consulta) e pelo callback (envio).
- `IHttpStepClient` (interface na Application, implementação em Infrastructure sobre `HttpClient`): recebe a spec e devolve um `HttpResponseSnapshot` (status, headers, corpo lido com limite, duração) ou um erro classificado. Não conhece etapa nem execução.
- `IDestinationGuard` (interface no Domain, implementação em Infrastructure): decide se um host e um endereço IP resolvido são permitidos. Reaproveitado nas duas changes seguintes e pela prévia.
- `HttpFailureClassifier` (Domain, puro): mapeia status e exceção para `Temporária`, `Definitiva` ou `Configuração`, e calcula a espera (`Retry-After`). Testável por tabela.

**3. Destino decidido na conexão, não só na URL.** O `HttpClient` usa um `SocketsHttpHandler` com `ConnectCallback` que resolve o DNS, consulta o `IDestinationGuard` para **cada endereço** e só então abre o socket no IP aprovado. Isso cobre DNS que resolve para IP privado, DNS rebinding entre a checagem e o uso, e redirects (que reabrem conexão pelo mesmo caminho). `AllowAutoRedirect` fica ligado com limite de 5, e o `RequestUri` de cada hop também passa pela checagem de esquema. Alternativa descartada: validar a URL antes e confiar no `HttpClient`, por deixar a janela de rebinding aberta.
- Bloqueados por padrão: loopback (127.0.0.0/8, ::1), privados (10/8, 172.16/12, 192.168/16, fc00::/7), link-local (169.254/16, fe80::/10, inclusive metadados de nuvem), CGNAT (100.64/10), `0.0.0.0` e IPv4 mapeado em IPv6 (normalizado antes de comparar).
- Allowlist por host (e porta opcional) nas configurações da instância (`instance-settings`), comparada com o host da URL, **e** o IP resolvido continua sendo conferido contra a allowlist: liberar `localhost:3000` libera só essa combinação. Editável só com o token local; automação importada não altera a lista.

**4. Segredos e mascaramento.** O `HttpRequestBuilder` pede ao `ISecretResolver` os valores só no envio e registra no `ISecretMasker` da execução. O que é gravado (log, histórico, erro, prévia) é sempre a versão mascarada: URL e query com segredo, headers sensíveis por nome (lista fixa + nomes contendo `token`, `secret`, `key`) mesmo quando o valor é digitado, e corpo da resposta. Mensagens de exceção do `HttpClient` passam pelo masker antes de virar `StepFailure`.

**5. Retorno e corpo bruto.** O retorno tem `status`, `cabecalhos`, `corpo` e `duracao_ms`. Corpo JSON é parseado e exposto por caminho; qualquer outro vira texto. Os campos declarados pelo usuário usam o `OutputSchema` de `add-typed-step-outputs` (se ainda não estiver disponível ao implementar, as tasks assumem os campos simples atuais de `ReturnField` e a migração é só trocar o tipo). Por padrão o histórico guarda só os campos declarados e um resumo mascarado de 500 caracteres; o corpo inteiro só quando a etapa liga `StoreBody`, com teto de 1 MB gravado (acima disso, truncado e marcado) e a retenção de `data-retention`.

**6. Nova tentativa.** A política de RN-E06 já existe no motor; a etapa HTTP só devolve o `StepOutcome` classificado. POST e PATCH ficam marcados `RetryUnsafe` por padrão (o pipeline não repete); com `RetryNonIdempotent = true`, a etapa gera uma `Idempotency-Key` derivada de `StepRunId` (estável entre as tentativas, diferente entre execuções) e a envia como header, salvo se o usuário já definiu um. 429 e 503 com `Retry-After` somam à espera crescente, respeitando um teto (padrão 10 min), acima do qual a etapa falha como temporária em vez de dormir.

**7. Estrutura persistida.** `StepHttp` guarda método, URL, headers (lista ordenada), query, body (tipo + texto), status aceitos, timeout, `VerifyTls`, `StoreBody`, `RetryNonIdempotent` e campos de retorno. Vai serializado como JSON em uma coluna da etapa (como o `StepEmail`), sem tabela filha, porque nunca é consultado por campo. A allowlist fica em `instance_settings`.

**8. Prévia sem execução.** `POST /api/v1/http-steps/preview` recebe a requisição, variáveis de exemplo e uma confirmação (obrigatória fora de GET), roda `HttpRequestBuilder` + `IHttpStepClient` com os mesmos limites e guard, e devolve request e response mascarados. Não cria `Run` nem grava histórico. Marcadores de etapas anteriores só resolvem com os valores de exemplo enviados.

**9. Validação ao salvar.** Entra no `CommandValidator` da automação e no validador de ativação (RN-A05): estrutura (método, esquema, nome de header, body em GET, status 100–599) bloqueia salvar; item incompleto (URL vazia, segredo inexistente) bloqueia só ativar. A referência `{etapas.x.corpo.campo}` é conferida pelo `ContractChecker` de `add-typed-step-outputs`; a etapa HTTP só declara seus campos de saída.

**10. Efeito externo.** O `ApprovalPolicy` já recusa "seguir automaticamente" para etapas com efeito; o conjunto passa a incluir `ActionType.Http` (constante única, não duas listas). O resumo de efeitos ganha método e host.

**11. RN-H e ADR.** Numeração em `Etapas HTTP.md`: H01 tipo sem Claude, H02 composição, H03 marcadores, H04 segredos, H05 limites e TLS, H06 critério de sucesso, H07 nova tentativa, H08 retorno, H09 corpo bruto, H10 destino, H11 allowlist, H12 headers sensíveis, H13 efeito externo, H14 prévia, H15 portabilidade. As changes seguintes continuam de H16. ADR novo: "Etapa HTTP sem LLM e política de destino".

## Risks / Trade-offs

- [SSRF por conexão contornada: IP literal, IPv4 em IPv6, rebinding] → checagem no `ConnectCallback` sobre o IP final de cada conexão, normalização de IPv6 mapeado, e testes dedicados (loopback, redirect, DNS para IP privado, `::ffff:127.0.0.1`).
- [Chamar `localhost` é caso de uso legítimo e a allowlist adiciona atrito] → mensagem de erro cita o host e aponta onde liberar; a lista é da instância, curta e visível.
- [Segredo vazar por mensagem de exceção ou eco do servidor] → masker em tudo que é gravado e teste com servidor que ecoa o valor.
- [Corpo guardado com dados pessoais] → desligado por padrão, com teto e retenção.
- [POST repetido por engano duplica efeito] → sem repetição por padrão; repetição exige opção explícita e usa chave de idempotência.
- [Validação de TLS desligada] → opção por etapa, com aviso na tela e no resumo de efeitos.
- [Dependência de `add-typed-step-outputs` ainda não arquivada] → a etapa usa a interface de schema; se atrasar, começa com campos simples e troca depois sem mudar o contrato externo.

## Migration Plan

Migration `AddHttpStepToSteps`: coluna JSON nula `Http` na tabela de etapas e `HttpHostAllowlist` nas configurações da instância. Sem dado existente a converter; automações antigas continuam iguais. Rollback: remover as colunas é seguro enquanto nenhuma automação usa o tipo; com uso, o rollback exige desativar as automações HTTP. O formato de exportação ganha `definition.steps[].http`; a versão do formato (ADR-09) sobe um número menor, e instâncias antigas rejeitam o tipo desconhecido com a mensagem de versão.

## Open Questions

- Armazenar o corpo bruto como arquivo no log da execução (`logs/*.jsonl`) ou na tabela do `StepRun`? Não muda as specs nem as tasks: a decisão fica para a implementação, seguindo o que `data-retention` já faz para logs.
- A allowlist aceita curingas de subdomínio (`*.interno.local`)? Fica para uma evolução, só se houver demanda; a primeira versão aceita host exato.
