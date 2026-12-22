## Why

Muitas APIs de trabalho longo (relatório, renderização, exportação, build) respondem na hora com um identificador e só informam o fim em um endpoint de status. A etapa HTTP síncrona (`add-http-sync-step`) não cobre isso: ou a automação conclui antes do trabalho terminar, ou o usuário pede ao Claude para repetir `curl` e gasta uso da assinatura. Quando o serviço nem oferece webhook, ou a instância não é alcançável de fora (RN-P09), consultar até concluir é o único jeito, e não exige abrir nenhuma porta.

Esta é a segunda de três changes (`add-http-sync-step`, `add-http-polling-step`, `add-http-callback-step`) e **depende da primeira**: reaproveita o modelo de requisição, os segredos, a política de destino (SSRF), o critério de sucesso e o retorno tipado. Vem antes do callback porque não acrescenta nenhuma rota de entrada.

## What Changes

- Novo tipo de ação **HTTP com polling**, sem Claude: envia uma requisição inicial (opcional) e depois uma **requisição de consulta** repetida até uma condição de sucesso ou de falha ser verdadeira. O retorno é a resposta da consulta que satisfez o sucesso, mais `consultas` e `duracao_ms`.
- A resposta da requisição inicial só serve para montar a consulta (`{requisicao.corpo.id}`) e fica no histórico, mascarada; **nunca é reenviada** por causa da espera.
- **Condições** de falha (opcional) e de sucesso (obrigatória) sobre o status e os campos do corpo JSON, na linguagem de condições existente (RN-S05), sem pergunta em linguagem natural.
- **Intervalo** padrão 30 s (mín. 5 s, máx. 1 h), backoff fixo ou exponencial (fator 2, teto 10 min); **prazo** padrão 1 h (máx. 7 dias); **máximo de consultas** padrão 200 (máx. 1000); timeout de 30 s por consulta; **5 falhas consecutivas** de consulta toleradas.
- Ao vencer prazo ou número de consultas: **expirar** (padrão, estado "Expirada") ou **seguir** com resultado "sem resposta".
- A execução fica **Aguardando**, com motivo "consultando" e a próxima consulta prevista, **sai da fila e não ocupa vaga de concorrência** entre uma consulta e outra, e sobrevive a reinício.
- **Histórico das consultas** em tabela própria (horário, status, duração e resumo mascarado, sem corpo bruto): últimas 50 mais a que satisfez a condição; o restante vira contador.
- Ação **"Consultar agora"** na tela da execução, registrada como manual, sem consulta sobreposta.
- Evento em tempo real a cada consulta; tela da execução com a lista das consultas e a próxima prevista.
- Regras novas **RN-H16 a RN-H28**, continuando `Etapas HTTP.md`, e ajustes nos documentos de estados e concorrência.

## Capabilities

### New Capabilities
- `http-polling-step`: etapa de polling: fluxo, condições, intervalo e backoff, prazo e limites, falhas de consulta, histórico, "Consultar agora", retorno, retomada e repetição por item.

### Modified Capabilities
- `run-execution`: o estado Aguardando ganha o motivo "consultando", a retomada de consultas em até 5 s e a recuperação ao iniciar (requisitos `ADDED`).
- `step-execution`: consultas não contam como novas tentativas da etapa; o tempo máximo da etapa vale por consulta, e o prazo do polling vale para o conjunto (requisitos `ADDED`).
- `data-retention`: o histórico das consultas segue a retenção dos logs da execução (requisito `ADDED`).
- `approval-policy`: a etapa de polling conta como efeito externo (requisito `ADDED`).
- `frontend-flow-editor`: tipo novo no editor de fluxo (requisito `ADDED`).
- `frontend-runs`: a tela da execução mostra as consultas e a próxima prevista, com "Consultar agora" (requisito `ADDED`).

## Impact

- Regras: `Etapas HTTP.md` (RN-H16 a RN-H28), `Execuções e retorno.md` (motivo do estado Aguardando), `Limites e concorrência.md`, `Motor de Execução.md`; ADR do polling como espera agendada pela fila.
- Domain: `ActionType.HttpPolling`, value object `StepPolling`, estado de espera da `StepRun` (fase, consultas, falhas consecutivas, prazo, próxima consulta), `PollEvaluator` puro e transições do `Run`.
- Application: passo de pipeline `PollHttpStep` (uma consulta por passagem), comandos "consultar agora" e retomada de consulta, evento de tempo real.
- BackgroundJobs: job de consultas vencidas (só envia commands) com tick menor que o de atrasos.
- Persistência: colunas de espera na `StepRun` e tabela `StepPollAttempt`; migration.
- Frontend: editor de polling e lista de consultas na execução.
- Depende de `add-http-sync-step` (requisição, segredos, destino, retorno) e de `add-typed-step-outputs` (campos tipados).

## Premissas

- Combinar polling e callback na mesma etapa, condição em linguagem natural e consultas em paralelo ficam fora.
- A falha de consulta não passa pela nova tentativa da etapa (RN-E06): repetir a etapa reenviaria a requisição inicial. O limite de falhas consecutivas **é** a política de repetição das consultas; ao estourar, a etapa falha de forma definitiva. Só a requisição **inicial** segue RN-E06.
- O motivo "consultando" é um campo do `StepRun` (a espera é da etapa), exposto no resumo da execução; o estado de `Run` continua sendo "Aguardando".
