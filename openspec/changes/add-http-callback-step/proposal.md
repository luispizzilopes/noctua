## Why

Muitos serviços (CI, geração de relatório, pagamento, IA de terceiros) não deixam consultar o resultado: avisam o fim chamando uma URL de volta (webhook). Hoje o Noctua não tem como pausar uma execução esperando essa chamada, nem como recebê-la com segurança, já que a instância só escuta `127.0.0.1`, exige token Bearer e valida o `Host` (RN-P09). Com um callback de uso único, a automação dispara o trabalho, espera o aviso e segue com o corpo recebido, sem polling e sem gastar uso.

Esta é a terceira de três changes (`add-http-sync-step`, `add-http-polling-step`, `add-http-callback-step`) e **depende da primeira** (requisição, segredos, destino e retorno) e da segunda (espera agendada, motivo do estado Aguardando, notificação de espera). É a de **maior risco de segurança**, porque abre uma rota de entrada fora do Bearer, e por isso vem por último.

## What Changes

- Novo tipo de ação **HTTP com callback**, sem Claude: gera um **token de uso único**, envia a requisição, e, aceita, a execução fica em **"Aguardando"** (motivo "chamada") até receber o callback. **O corpo do callback é o retorno da etapa** e a execução só segue depois dele.
- Marcadores `{callback.url}` e `{callback.token}` disponíveis na montagem da requisição; aviso ao salvar quando nenhum é usado.
- A resposta da requisição inicial só confere o critério de "aceita" e fica no histórico mascarada; **nunca é reenviada** pela espera (nem por prazo, reinício ou nova tentativa depois de aceita).
- **Rota de callback** `POST|PUT /api/v1/callbacks/{token}`: única rota fora do Bearer, validada só pelo token; resposta genérica e idêntica para token inválido, consumido, expirado ou cancelado; corpo até 1 MB; rate limit de 10 req/min por token e por IP; sem CORS; sem eco de dados.
- **`HostGuard`**: o host da **URL pública base** passa a ser aceito **somente** nessa rota.
- **URL pública base** nas configurações da instância (para túnel próprio); sem ela, `{callback.url}` aponta para o endereço local e a tela avisa que serviços externos não o alcançam, recomendando o polling.
- **Validação do remetente** opcional: segredo compartilhado em header ou assinatura HMAC-SHA256 do corpo.
- **Prazo** padrão 24 h (máx. 30 dias), ação ao vencer (expirar ou seguir com "sem resposta"), aviso 1 h antes e **prorrogação** manual.
- **Condição de falha** opcional sobre o corpo; corpo fora do schema falha a etapa com "retorno inválido".
- **Consumo atômico** do token: duas chamadas simultâneas retomam a execução uma única vez.
- **Callback manual** na tela da execução, para depuração, registrado com o usuário.
- Notificações para espera prestes a vencer, vencida e recebida; eventos em tempo real.
- O **assistente de automações** cria e edita a etapa de callback (RN-I13): prompt, guarda da proposta e catálogo com a presença da URL pública.
- Regras **RN-H29 a RN-H44**, mudança em `Fora de escopo.md` (webhook como gatilho continua fora; aguardar callback entra) e ADR.

## Capabilities

### New Capabilities
- `http-callback-step`: etapa com callback: token, requisição inicial, espera, rota de callback, validação do remetente, retorno, prazo e prorrogação, condição de falha, callback manual e repetição por item.

### Modified Capabilities
- `instance-access`: exceção de rota para o callback (fora do Bearer, validada pelo token) e `Host` público aceito só nela (requisitos `ADDED`).
- `instance-settings`: URL pública base e limites do callback (requisitos `ADDED`).
- `run-execution`: motivo "chamada" no estado Aguardando, vencimento de esperas e recuperação ao iniciar (requisitos `ADDED`).
- `step-execution`: a etapa com callback não gasta tentativas na espera e a requisição aceita não é reenviada (requisito `ADDED`).
- `data-retention`: retenção do corpo e dos cabeçalhos recebidos (requisito `ADDED`).
- `approval-policy`: a etapa com callback conta como efeito externo (requisito `ADDED`).
- `notifications`: avisos de espera de callback (requisito `ADDED`).
- `frontend-flow-editor`, `frontend-runs` e `frontend-settings`: editor, tela da execução com callback manual e URL pública (requisitos `ADDED`).

## Impact

- Regras: `Etapas HTTP.md` (RN-H29 a RN-H44), `Segurança da Instância Local.md`, `Fora de escopo.md`, `Execuções e retorno.md`, `Notificações.md`; novo ADR.
- Domain: `ActionType.HttpCallback`, value object `StepCallback`, entidade `CallbackWait` (hash do token, prazo, consumo, prorrogações), transições do `Run`.
- Application: `AwaitCallbackStep`, comandos de receber, prorrogar e simular callback, `CallbackSignatureVerifier`, derivação do token.
- Presentation: controller anônimo do callback, ajuste no `HostGuardMiddleware`, limite de corpo e rate limit, sem CORS; log sem o token.
- BackgroundJobs: job de vencimento e aviso (só envia commands).
- Persistência: tabela `CallbackWait`, colunas do callback na etapa, URL pública nas configurações, chave de derivação em `keys/`; migration.
- Frontend: editor, URL pública nas configurações e tela da execução.
- Depende de `add-http-sync-step`, `add-http-polling-step` e `add-typed-step-outputs`.

## Premissas

- Webhook como **gatilho** (iniciar uma automação por chamada externa) continua fora de escopo; só aguardar callback no meio do fluxo entra.
- O Noctua **não** embute nem gerencia túnel: o usuário monta o seu e informa a URL pública base.
- Token de uso único, **derivado** do `StepRunId` com uma chave local em `keys/` e guardado só como hash: as novas tentativas da requisição inicial reenviam o **mesmo** token (sem esperas órfãs) e a reexecução explícita da etapa gera outro, porque nasce um novo `StepRun`.
- O `Host` da URL pública é aceito só na rota de callback; todo o resto continua exigindo `127.0.0.1`, `localhost` ou `noctua.internal`.
- Corpo de callback inválido **falha a etapa** (o token já foi consumido e uma segunda chamada não é possível).
- Validação do remetente sem timestamp: o token de uso único já impede replay.
