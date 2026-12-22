## 1. Regras e decisões

- [x] 1.1 Acrescentar RN-H16 a RN-H28 em `docs/02 - Regras de negócio/Etapas HTTP.md`; verificar que cada ID citado em `specs/` existe
- [x] 1.2 Documentar o motivo do estado Aguardando em `Execuções e retorno.md` e a vaga por consulta em `Limites e concorrência.md`; verificar os links
- [x] 1.3 Registrar o ADR "Polling como espera agendada pela fila" e atualizar `Motor de Execução.md`; verificar o `MOC Decisões`

## 2. Domínio

- [x] 2.1 `ActionType.HttpPolling` e value object `StepPolling` (requisição inicial opcional, consulta, condições, intervalo, backoff, prazo, máximo de consultas, falhas consecutivas, ação ao vencer); verificar construção válida e inválida (mínimo de 5 s, máximos de 7 dias e 1000)
- [x] 2.2 `PollEvaluator` (decisão, atraso com backoff e `Retry-After`, ordem falha→sucesso→continuar, campo ausente = falso); verificar por tabela
- [x] 2.3 Estado de espera da `StepRun` e `WaitReason` do `Run` com a transição "retomar consulta" atômica e recusa de consulta duplicada; verificar com teste de duas retomadas concorrentes
- [x] 2.4 Regra de "consultar agora" (409 em voo ou antes do intervalo mínimo); verificar por tabela
- [x] 2.5 Validação ao salvar e ativar (sucesso obrigatório, sem linguagem natural, `{requisicao.*}` só na consulta e com inicial definida, caminhos conferidos pelo `ContractChecker`); verificar com rascunho incompleto e referência indevida
- [x] 2.6 Incluir `ActionType.HttpPolling` no conjunto de efeitos externos e no `ActionTypeCatalog`; verificar que "seguir automaticamente" é recusado

## 3. Aplicação

- [x] 3.1 Desfecho `Esperar(próximaConsulta)` no pipeline e persistência atômica do estado da etapa; verificar com `StepPipelineUnitTests`
- [x] 3.2 `PollHttpStep`: fase inicial (envio, critério de aceita, resposta inicial mascarada até 64 KB) e fase de consulta (uma por passagem, reaproveitando `HttpRequestBuilder` e `IHttpStepClient`); verificar com servidor local em: conclui na N-ésima, falha por condição e 4xx na consulta
- [x] 3.3 Prazo, máximo de consultas e ação ao vencer (expirar ou seguir com `sem_resposta`); verificar os dois caminhos e o estado Expirada
- [x] 3.4 Falhas consecutivas (zera no sucesso, definitiva ao estourar, sem RN-E06 e sem reenviar a inicial); verificar com 5xx/429 intermitentes dentro e acima do limite e `Retry-After`
- [x] 3.5 Tempo máximo da etapa como timeout por passagem; verificar prazo de 2 h com tempo máximo de 30 min
- [x] 3.6 Comando `ResumePollCommand` e `PollNowCommand` (manual, registrado com o usuário, 409 nos casos de recusa); verificar consulta manual concorrente com a agendada
- [x] 3.7 Histórico: gravação de `StepPollAttempt`, poda para as 50 últimas mais a de sucesso e contador, mascaramento do resumo; verificar com 120 consultas e segredo ecoado
- [x] 3.8 Recuperação ao iniciar (consulta em voo vira falha consecutiva, vencidas entram na fila, inicial não reenviada); verificar com `RunRecoveryTests` estendidos
- [x] 3.9 Cancelamento, pausa e reexecução a partir da etapa (inicial reenviada, consultas do zero, aviso na confirmação); verificar os três casos
- [x] 3.10 Retorno da etapa (`status`, `cabecalhos`, `corpo`, `consultas`, `duracao_ms`, `sem_resposta`) com validação do schema tipado; verificar campo declarado ausente
- [x] 3.11 Repetição por item sequencial com espera própria e falha parcial (RN-S20); verificar 3 itens com consultas diferentes
- [x] 3.12 Exportação e importação da definição, sem histórico e sem valores de segredo; verificar round-trip
- [x] 3.13 Evento SignalR `poll-attempt` e endpoint `poll-now`; verificar a entrega ao hub após o commit

## 4. Infraestrutura e persistência

- [x] 4.1 `PollDueJob` (tick de 5 s, só envia commands, uma execução por vez por espera); verificar a retomada em até 5 s e que sem esperas o job não faz nada
- [x] 4.2 Migration `AddHttpPollingToSteps` com colunas, `WaitReason`, `StepPollAttempt` e índice do job; verificar em SQLite real com dados antigos e novos
- [x] 4.3 Retenção das consultas junto com os logs (mantém o contador); verificar com execução de 91 dias
- [x] 4.4 Garantir que a vaga de concorrência é liberada entre consultas (limite 1 e outra execução na fila); verificar com teste de integração

## 5. Frontend

- [x] 5.1 Tipo HTTP com polling no editor de fluxo, com as duas requisições reutilizando o editor da etapa HTTP; verificar a criação de uma etapa completa
- [x] 5.2 Campos de condições de sucesso e de falha, intervalo, backoff, prazo, máximo de consultas, falhas consecutivas e ação ao vencer, com ajuda e limites; verificar a mensagem de 2 s e 10 dias
- [x] 5.3 Sugestão e aviso de `{requisicao.*}` e aviso de prazo total em repetição; verificar na tela
- [x] 5.4 Tela da execução: motivo "consultando", próxima consulta com contagem regressiva, prazo restante, lista de consultas ao vivo e "Consultar agora"; verificar atualização sem recarregar e o botão desabilitado em voo
- [x] 5.5 Erros de API ligados aos campos com `extractApiError`; verificar intervalo abaixo do mínimo

## 6. Ponta a ponta

- [x] 6.1 Teste ponta a ponta com SQLite real, CLI falso e servidor HTTP local: inicial devolve id, consulta usa `{requisicao.corpo.id}`, conclui na 4ª consulta, etapa seguinte usa `{etapas.chave.corpo.campo}`; verificar que nunca chama o Claude real nem a internet
- [x] 6.2 Teste de reinício com polling pendente sem reenviar a inicial; verificar o contador do servidor de teste
- [x] 6.3 Teste de SSRF na consulta (redirect e DNS para IP privado no meio do polling); verificar a falha de configuração
- [x] 6.4 Rodar `openspec validate add-http-polling-step` e as suítes do backend e do frontend; verificar que tudo passa
