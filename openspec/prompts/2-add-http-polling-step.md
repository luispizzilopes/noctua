/opsx:propose add-http-polling-step

## Contexto
Esta é a **segunda de três changes** do conjunto de etapas HTTP (`add-http-sync-step`, `add-http-polling-step`, `add-http-callback-step`) e **depende da primeira**: reutilize o modelo de requisição, os segredos, o serviço de checagem de destino (SSRF), o critério de sucesso, o `IHttpStepClient` e o retorno tipado definidos em `add-http-sync-step`. **Não os redefina**; cite as regras RN-H dela.

Quero o tipo de ação **HTTP com polling**: a etapa envia uma requisição inicial (opcional) e depois **consulta repetidamente** um endpoint de status até uma condição de término ser verdadeira. A resposta da consulta que satisfez a condição é o retorno da etapa. Serve para APIs de job que só oferecem endpoint de status, e funciona **sem nenhuma exposição da instância** (só requisições de saída), ao contrário do callback.

Leia antes de propor: a change `add-http-sync-step` (proposal, design, specs), `docs/02 - Regras de negócio/Etapas e cascata.md`, `Execuções e retorno.md`, `Limites e concorrência.md`, `Gatilhos e agendamentos.md`, `docs/06 - Arquitetura/Motor de Execução.md` e o ADR-06 (execução passo a passo pela fila). No código: `StepExecutionPipeline`, o `Run`, os estados "Aguardando"/"Aguardando aprovação" e o `BackgroundService` que agenda atrasos de ligação (RN-S07).

## Requisitos
**Fluxo**: *(opcional)* envia a requisição inicial → a execução aguarda → a cada intervalo, envia a requisição de consulta → avalia as condições → conclui, falha ou continua até o prazo.

**Requisição inicial (opcional)**
- Usa o modelo de requisição comum e o critério de "aceita". A resposta fica disponível **só para montar a consulta** (ex.: `{requisicao.corpo.id}` na URL de status) e no histórico, mascarada. Sem requisição inicial, a etapa só consulta (ex.: esperar uma página ou arquivo ficar disponível).
- **Nunca é reenviada** por causa da espera (nem por reinício, prazo ou falha de consulta). Falha **antes** de aceita segue a nova tentativa da change base.

**Requisição de consulta**: o mesmo modelo de requisição, com os marcadores de qualquer instrução e `{requisicao.*}`.

**Condições**, avaliadas sobre cada resposta da consulta, nesta ordem:
1. **Falha** (opcional; ex.: `corpo.status == "failed"`) falha a etapa.
2. **Sucesso** (obrigatória ao salvar; ex.: `corpo.status == "done"`) conclui a etapa.
3. Nenhuma verdadeira: continua.
Usar a linguagem de condições existente (RN-S05) sobre status HTTP e campos do corpo JSON, **sem** a opção de pergunta em linguagem natural (não chama o Claude).

**Valores definidos (padrão / limites; configuráveis nas configurações da instância)**
- Intervalo entre consultas: padrão **30 s**, mínimo **5 s**, máximo 1 h. Backoff opcional: fixo (padrão) ou exponencial (fator 2, teto 10 min).
- Prazo total: padrão **1 h**, máximo **7 dias**. Número máximo de consultas: padrão **200**, máximo 1000.
- Timeout por consulta: **30 s**. A consulta seguinte só é agendada quando a anterior termina, medindo o intervalo a partir do fim (nunca duas em voo para a mesma espera).
- **Falhas consecutivas** de consulta (rede, timeout, 5xx, 429): limite de **5**. Dentro dele, a consulta seguinte tenta de novo (respeitando `Retry-After`); ao estourar, a etapa falha como temporária (RN-E06). Resposta com 4xx (exceto 429) é erro de configuração e falha a etapa de imediato.
- Ao vencer o prazo ou o número de consultas: **expirar** (padrão, reaproveitando "Expirada") ou **seguir** com resultado marcado "sem resposta". Avaliar aviso 1 h antes e prorrogação manual (RN-S09, RN-S28), e a interação com RN-S27.

**Estado e agendamento**
- Reutilizar o estado **"Aguardando"**, com um motivo ("consultando") e a **próxima consulta prevista** visíveis na tela, em vez de um estado novo. Justificar na proposta se algo impedir.
- A execução **sai da fila e não ocupa slot de concorrência** entre uma consulta e outra. O `BackgroundService` só envia commands; a consulta é um command com o agendamento no banco, para sobreviver a reinício. Tempo via `IClock`.
- Ao subir a instância, retoma as consultas pendentes (as vencidas são avaliadas na hora), sem repetir a requisição inicial.
- Cancelar ou pular a execução para as consultas. **Retomada (RN-E14)**: etapa em polling pendente continua consultando; refazer a etapa de forma explícita reenvia a requisição inicial e reinicia as consultas. Descrever isso na proposta.

**Histórico das consultas**
- Tabela própria (ex.: `StepPollAttempt`): execução, etapa, número, horário, status HTTP, duração e resumo **mascarado** (até 500 caracteres). Sem corpo bruto.
- Retenção: manter as **últimas 50** consultas por etapa da execução, além da que satisfez a condição; o restante é agregado em um contador. Segue a retenção da execução (`data-retention`).
- Ação **"Consultar agora"** na tela, registrada como manual; conta como consulta, respeita a regra de uma por vez e não reinicia o intervalo de forma que estoure o mínimo.

**Retorno** (RN-S12): resposta da última consulta (`status`, `cabecalhos`, `corpo`, acessíveis por `{etapas.chave.corpo.campo}`), mais `consultas` (quantidade) e `duracao_ms`, validado pelo schema tipado de `add-typed-step-outputs`.

## Segurança
- A checagem de SSRF da change base roda **a cada consulta** (o DNS pode mudar no meio do polling), inclusive nos redirects.
- Segredos e headers sensíveis mascarados no histórico e nos logs, como na change base.
- Limitar carga: o intervalo mínimo da instância impede polling agressivo contra o serviço externo, e `Retry-After`/429 aumentam o intervalo.
- Não cria rota nova nem exceção de Bearer; este tipo não altera a superfície de entrada da instância.

## Integrações
- Repetição por item (RN-S17, RN-S18): cada item faz o próprio polling, **sequencialmente**; descrever o prazo total resultante (ex.: 5 itens × prazo de 1 h) e como a tela o mostra.
- Condições e ramificações usam o retorno final. Opcional, atraso e aprovação funcionam sem mudança.
- Exportação/importação (ADR-09): a definição inteira (incluindo condições e limites) viaja; o histórico de consultas não.
- Assistente de automações: decidir se cria etapas de polling, na mesma regra da change base.
- Frontend: tipo novo no editor de fluxo, reutilizando o editor de requisição da change base; campos de intervalo, backoff, prazo, máximo de consultas e condições de sucesso/falha com ajuda; tela da execução com a lista das consultas e o botão "Consultar agora".
- Tempo real: evento SignalR a cada consulta registrada, para atualizar a tela sem polling do frontend.

## Fora de escopo
Callback (change seguinte); combinar polling e callback na mesma etapa ("o que chegar primeiro"); polling com condição em linguagem natural; consultas em paralelo.

## Entregáveis
- `proposal.md`, `design.md`, `tasks.md` e specs em `openspec/changes/add-http-polling-step/`. Capability nova `http-polling-step`, com deltas em `run-execution`, `step-execution`, `data-retention` e `frontend-flow-editor`.
- Regras novas **RN-H** (continuando a numeração da change base) em `docs/02 - Regras de negócio/Etapas HTTP.md`; atualizar `Execuções e retorno.md` (estado "Aguardando" com motivo) e `Limites e concorrência.md`.
- `design.md`: modelo de domínio (value object do polling, o agendamento da próxima consulta no `Run`), o fluxo de uma consulta de ponta a ponta, e as alternativas descartadas (estado novo, timer em memória, consulta em loop dentro de um job).
- Backend conforme o CLAUDE.md. Jobs só enviam commands, sem regra própria.
- **Testes** (servidor HTTP local em porta efêmera, SQLite real, sem Claude nem internet): conclui na N-ésima consulta; falha pela condição de falha; vence o prazo (expirar e seguir); vence o máximo de consultas; 5xx e 429 intermitentes dentro e acima do limite de falhas consecutivas; `Retry-After`; reinício da instância com polling pendente sem reenviar a requisição inicial; cancelamento para as consultas; consulta lenta sem sobreposição; "Consultar agora" concorrente com a agendada; SSRF por redirect e por DNS na consulta; segredo mascarado no histórico; retenção das últimas 50; repetição por item sequencial.

## Perguntas em aberto (responda com recomendação na proposta, sem parar para perguntar)
1. Os valores padrão acima são adequados ou algum deve mudar? Justifique qualquer mudança.
2. O motivo "consultando" é um campo do `Run` ou do `StepRun`?
