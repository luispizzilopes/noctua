## Why

Toda etapa do Noctua passa pelo Claude Code, com a única exceção da etapa de E-mail (RN-D14). Para falar com um serviço externo (disparar um build, consultar uma API, enviar dados a um sistema), o usuário hoje precisa pedir ao Claude para rodar `curl` com a permissão "Executar comandos": gasta uso da assinatura, depende do modelo montar a chamada certa e deixa a requisição fora de qualquer contrato (segredo, retorno tipado, política de nova tentativa). Uma etapa HTTP nativa, sem LLM, torna a chamada determinística, barata e verificável.

Esta é a primeira de três changes (`add-http-sync-step`, `add-http-polling-step`, `add-http-callback-step`). Ela entrega o caso síncrono e a **base compartilhada** que as outras duas reaproveitam.

## What Changes

- Novo tipo de ação **HTTP** (`ActionType`), que não chama o Claude: não usa perfil de modelo, espaço de trabalho nem permissões, e uma automação só com etapas HTTP ativa mesmo sem o Claude Code pronto.
- **Modelo de requisição** reutilizável: método, URL, headers, query params e body (JSON, texto ou `x-www-form-urlencoded`), com os marcadores de qualquer instrução (RN-S02) e `{segredos.NOME}` resolvido só na hora do envio e mascarado (RN-P10).
- **Padrões e limites**: timeout 30 s (máx. 5 min), até 5 redirects, resposta de até 5 MB, TLS validado (com opção explícita e avisada de desligar por etapa).
- **Critério de sucesso** configurável (padrão 2xx).
- **Nova tentativa** (RN-E06): repete timeout, rede, 5xx e 429 (respeitando `Retry-After`); 4xx e erro de configuração não repetem; POST e PATCH não repetem por padrão, com opção por etapa e `Idempotency-Key` estável entre as tentativas.
- **Retorno** padronizado: `status`, `cabecalhos`, `corpo` (campos do JSON acessíveis por `{etapas.chave.corpo.campo}`) e `duracao_ms`, mais campos extraídos declarados pelo usuário e validados pelo schema tipado de `add-typed-step-outputs`.
- **Proteção contra SSRF** como serviço próprio: bloqueia por padrão loopback, redes privadas, link-local e metadados de nuvem, conferindo o IP depois do DNS e a cada redirect; só `http` e `https`; allowlist de hosts nas configurações da instância.
- **Efeito externo**: a etapa HTTP entra no resumo de efeitos da aprovação (RN-S29) e não pode ser destino de "seguir automaticamente" (RN-S26/RN-S27).
- **Prévia** "Testar requisição" na edição, com dados de exemplo, sem salvar e com request e response mascarados.
- Exportação e importação levam a definição; valores de segredo nunca viajam e a importação bloqueia só a ativação enquanto faltar segredo.
- Regras novas **RN-H** em `docs/02 - Regras de negócio/Etapas HTTP.md` e ADR do tipo de etapa sem LLM e da política de destino.

## Capabilities

### New Capabilities
- `http-step`: etapa HTTP síncrona: modelo de requisição, segredos, limites, critério de sucesso, nova tentativa, retorno tipado, política de destino (SSRF) e prévia.

### Modified Capabilities
- `step-execution`: o novo tipo de ação roda fora do Claude e entra no ciclo de tentativas, tempo máximo e log da etapa (requisitos `ADDED`).
- `secrets`: `{segredos.NOME}` também é resolvido em headers, query e body da etapa HTTP, com mascaramento do histórico e dos headers sensíveis (requisito `ADDED`).
- `approval-policy`: a etapa HTTP conta como efeito externo (resumo de efeitos e bloqueio de "seguir automaticamente") (requisitos `ADDED`).
- `automation-portability`: a definição HTTP viaja na exportação e a importação deixa referências de segredo pendentes (requisito `ADDED`).
- `frontend-flow-editor`: tipo novo no editor de fluxo, com editor de requisição e "Testar requisição" (requisito `ADDED`).

## Impact

- Regras: novo `Etapas HTTP.md` (RN-H); ajustes em `Etapas e cascata.md` (tabela de tipos de ação) e `Execuções e retorno.md`; `Registro de decisões` e novo ADR.
- Domain: `ActionType.Http`, value objects `HttpRequestSpec` e `HttpResponseSnapshot`, extensão do `StepSpec`/`Step`.
- Application: passo de pipeline que executa a requisição, sem passar pelo `IClaudeCodeRunner`; validação no `CommandValidator` e na ativação (RN-A05); montagem do resumo de efeitos.
- Infrastructure: `IHttpStepClient` (sobre `HttpClient`) e serviço de checagem de destino (`IDestinationGuard`), reutilizáveis pelas changes seguintes; configuração da allowlist nas configurações da instância.
- Persistência: migration das colunas da etapa HTTP.
- Frontend: editor de requisição, seletor de segredos e prévia, seguindo `Page → Hook → Service → api.ts`.
- Depende de `add-typed-step-outputs` para os campos de retorno tipados; compartilha o contrato de segredos com `secrets`.

## Premissas

- Multipart, upload, OAuth, WebSocket/SSE e mTLS ficam fora; polling e callback são as próximas changes.
- O corpo bruto da resposta **não** é guardado por padrão: só os campos declarados e um resumo mascarado (até 500 caracteres) no histórico, para limitar dados pessoais e volume; o usuário pode ligar o armazenamento do corpo por etapa, com o limite e a retenção de `data-retention`.
- A allowlist de hosts é da **instância** (configurações), não por automação: o destino é uma decisão de segurança da pessoa que roda a instância, e uma automação importada não pode ampliá-la sozinha.
- O tipo roda no mesmo `StepExecutionPipeline`, com um passo próprio, para herdar log, mascaramento, cancelamento e tempo real.
