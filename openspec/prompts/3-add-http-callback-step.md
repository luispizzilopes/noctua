/opsx:propose add-http-callback-step

## Contexto
Esta é a **terceira de três changes** do conjunto de etapas HTTP (`add-http-sync-step`, `add-http-polling-step`, `add-http-callback-step`) e **depende da primeira**: reutilize o modelo de requisição, os segredos, o serviço de checagem de destino (SSRF), o critério de sucesso, o `IHttpStepClient` e o retorno tipado definidos em `add-http-sync-step`. **Não os redefina**; cite as regras RN-H dela. Reutilize também o que a `add-http-polling-step` definir para o estado "Aguardando", prazos e expiração, para os dois tipos se comportarem igual.

Quero o tipo de ação **HTTP com callback**: a etapa envia a requisição, que só inicia o trabalho no serviço externo, e a execução **fica aguardando uma chamada de volta (webhook)**. O **corpo do callback é o retorno da etapa**, e a execução só segue depois de recebê-lo.

Esta change é a de **maior risco de segurança** do conjunto, porque abre uma rota de entrada fora do token Bearer.

Leia antes de propor: as changes `add-http-sync-step` e `add-http-polling-step`, `docs/02 - Regras de negócio/Etapas e cascata.md`, `Execuções e retorno.md`, `Permissões e segurança.md`, `Limites e concorrência.md`, `docs/06 - Arquitetura/Segurança da Instância Local.md`, `Motor de Execução.md`, `docs/04 - Decisões/Fora de escopo.md` e o ADR-06. No código: o middleware `HostGuardMiddleware`, a autenticação por token Bearer, `StepExecutionPipeline` e o `Run`.

## Requisitos
**Fluxo**: gera o token e o endereço de callback → envia a requisição → se aceita, a execução passa a "Aguardando chamada" → recebe o callback → o corpo vira o retorno → só então a execução segue.

**Token e endereço**
- Token de **uso único**, aleatório (mínimo 32 bytes, base64url), guardado **só como hash**. O primeiro callback válido o consome; qualquer chamada seguinte recebe a resposta genérica de "token inválido", sem revelar que a espera existiu.
- Disponível já na montagem da requisição via `{callback.url}` e `{callback.token}`, para o usuário colocar no body ou header enviado ao serviço externo. Usar o marcador não é obrigatório (o serviço pode ter o callback configurado), mas a etapa **avisa ao salvar** quando nenhum for usado.

**Requisição inicial**
- Usa o modelo de requisição comum e o critério de "aceita" (ex.: 200/202). A resposta dela serve só para esse critério e fica no histórico, mascarada; **não** entra no retorno nem nos marcadores.
- **Nunca é reenviada** pela espera: nem pelo prazo, nem por reinício, nem por nova tentativa depois de aceita. Falha **antes** de aceita segue a nova tentativa da change base e **nunca** deixa uma espera pendente.

**Estado e prazo**
- Estado **"Aguardando chamada"** (ou o "Aguardando" com motivo "chamada", seguindo a decisão da change de polling). A execução sai da fila e **não ocupa slot de concorrência** enquanto espera.
- Prazo: padrão **24 h**, máximo **30 dias** (igual ao das aprovações). Ao vencer: **expirar** (padrão, reaproveitando "Expirada") ou **seguir** com resultado "sem resposta" (avaliar RN-S27). Aviso 1 h antes e prorrogação manual, como em RN-S09 e RN-S28.
- Persistência e reinício: a espera sobrevive a reinício (SQLite); ao subir, o `BackgroundService` reavalia as vencidas e só envia commands. Tempo via `IClock`.
- Cancelar ou pular a execução invalida o token. **Retomada (RN-E14)**: uma espera pendente continua esperando o mesmo callback, sem reenviar. Refazer a etapa de forma explícita gera uma **nova** requisição com **novo** token; o antigo nunca volta a valer. Descrever esse caso.

**Retorno** (RN-S12): o que chegou no callback: `corpo` (se JSON, acessível por `{etapas.chave.corpo.campo}`), `cabecalhos`, `query` e `recebido_em`, validados pelo schema tipado de `add-typed-step-outputs`. Corpo inválido: recomendar que a etapa **falhe** com "retorno inválido" (RN-S13), já que o token foi consumido.
- **Condição de falha** opcional sobre o corpo (ex.: `corpo.status == "failed"`) para a etapa falhar em vez de concluir.
- **Validação do remetente** opcional: segredo compartilhado em header, ou assinatura HMAC-SHA256 do corpo (propor header e formato, com comparação em tempo constante e janela de tempo contra replay).
- **Idempotência**: duas chamadas simultâneas com o mesmo token não podem retomar a execução duas vezes; resolver no agregado `Run`, com um único `CommitAsync` (ex.: consumo atômico do token).
- **Depuração**: na tela da execução em espera, mostrar o endereço de callback e uma ação **"Enviar callback manual"** com o corpo escolhido, registrada como "enviado manualmente por [usuário]".

## Ponto crítico de segurança e alcance (decisão de design obrigatória)
A instância escuta só em `127.0.0.1:15000`, exige token Bearer e o `HostGuardMiddleware` só aceita `127.0.0.1`, `localhost` e `noctua.internal` (RN-P09). Um serviço externo **não alcança** esse endereço. A proposta deve:
1. Dizer com clareza que o callback funciona, sem exposição, para processos da mesma máquina (scripts, serviços locais, Docker) e testes com `curl`. Para serviços externos, o usuário monta um túnel próprio (ngrok, Cloudflare Tunnel, Tailscale Funnel) e informa uma **URL pública base** nas configurações da instância, usada para montar `{callback.url}`. O Noctua **não** embute nem gerencia túnel. Sem URL pública, `{callback.url}` aponta para o endereço local e a tela avisa que serviços externos não o alcançam, **recomendando o tipo com polling** quando o serviço tiver endpoint de status.
2. Definir a **exceção mínima de rota**: só `POST/PUT` em `/api/v1/callbacks/{token}` (ou nome melhor) fica fora do Bearer e do `HostGuard`, validando só o token da espera; o resto continua exigindo Bearer. Cuidar de: `HostGuard` e DNS rebinding para essa rota (o `Host` público precisa ser aceito, mas só nela), CORS fechado, limite de corpo (padrão **1 MB**), rate limit (padrão **10 req/min por token** e por IP), nenhum eco de dados na resposta, e resposta com tempo constante para token válido ou não.
3. Registrar como essa exceção convive com RN-P09 e com a nota "quem alcança 127.0.0.1 consegue um token" (`/instance/session`): a rota pública **não** pode permitir emitir token de sessão nem acessar nada além da espera.
4. **Dados sensíveis**: corpo e headers recebidos podem ter dados pessoais; definir retenção (`data-retention`), mascaramento e se o corpo bruto é guardado ou só os campos declarados.
5. Atualizar `Fora de escopo.md`: webhook como **gatilho** (iniciar automação por chamada externa) continua fora; aguardar callback no meio do fluxo entra. Registrar em um ADR.

## Integrações
- Repetição por item (RN-S17, RN-S18): cada item tem a **própria espera e o próprio token**; como as repetições são sequenciais, cada uma espera o callback da anterior. Descrever o prazo total (ex.: 5 itens × 24 h) e como a tela o mostra.
- **Permissões e "sem restrições"** (RN-S27): "seguir automaticamente" na expiração de aprovação não pode apontar para esta etapa (já tratado na change base); incluí-la no resumo de efeitos (RN-S29).
- Condições, ramificações, opcional, atraso e aprovação funcionam sem mudança.
- Exportação/importação (ADR-09): a definição viaja; **tokens de callback e a URL pública nunca viajam**; segredos seguem a regra da change base.
- Assistente de automações: decidir se cria etapas com callback; se criar, nunca recebe tokens.
- Tempo real e notificações: eventos SignalR "aguardando chamada" e "chamada recebida"; notificação quando a espera está para vencer e quando vence.
- Frontend: tipo novo no editor de fluxo, reutilizando o editor de requisição; prazo, ação ao vencer, validação do remetente, condição de falha, URL pública nas configurações da instância, endereço de callback com botão copiar, e o estado "Aguardando chamada" na tela da execução com "Enviar callback manual".

## Fora de escopo
Webhook como gatilho de início de automação; gerenciar ou embutir túnel; combinar callback e polling na mesma etapa; callback com resposta personalizada ao remetente; reenvio do callback ou token reutilizável.

## Entregáveis
- `proposal.md`, `design.md`, `tasks.md` e specs em `openspec/changes/add-http-callback-step/`. Capability nova `http-callback-step`, com deltas em `run-execution`, `instance-access`, `instance-settings`, `data-retention` e `frontend-flow-editor`.
- Regras novas **RN-H** (continuando a numeração) em `docs/02 - Regras de negócio/Etapas HTTP.md`; atualizar `Segurança da Instância Local.md`, `Fora de escopo.md` e `Execuções e retorno.md`; novo ADR.
- `design.md`: modelo de domínio (entidade da espera, onde vive o hash do token, transições do `Run`), fluxo do callback de ponta a ponta, o consumo atômico do token, a exceção de rota e as alternativas descartadas (token reutilizável, túnel embutido).
- Backend conforme o CLAUDE.md: Clean Architecture/CQRS, regra nos agregados, `ErrorOr<T>`, mensagens em português, `IClock`, repositórios via `IUnitOfWork`; job só envia commands.
- **Testes** (servidor HTTP local em porta efêmera, SQLite real, sem Claude nem internet): callback conclui a etapa; callbacks **concorrentes** com o mesmo token (só um vence); token reutilizado; token inválido e token de outra espera, com resposta idêntica; expiração (expirar e seguir); reinício com espera pendente sem reenviar a requisição; falha da requisição inicial sem deixar espera; cancelamento invalida o token; corpo inválido; corpo acima do limite; rate limit; HMAC válido, inválido e replay; rota de callback sem Bearer e **todas as outras continuam exigindo Bearer**; `Host` não permitido fora da rota de callback; segredo mascarado; importação sem token; repetição por item com espera; callback manual registrado.

## Perguntas em aberto (responda com recomendação na proposta, sem parar para perguntar)
1. O `Host` público (da URL pública base) é aceito só na rota de callback ou em outro escopo?
2. Corpo do callback inválido falha a etapa ou mantém a espera aberta? (recomendação inicial: falha)
