## ADDED Requirements

### Requirement: Espera com motivo "consultando"
O sistema SHALL manter no estado Aguardando a execução cuja etapa de polling espera a próxima consulta, SHALL registrar o motivo "consultando" e a data prevista da próxima consulta, e SHALL devolver a execução à fila em até 5 segundos após esse horário, para a consulta (RN-H23).

#### Scenario: Retomada da consulta
- **WHEN** a próxima consulta está prevista para 10:00:37
- **THEN** a execução entra Na fila até 10:00:42

#### Scenario: Resumo da execução
- **WHEN** a execução espera a próxima consulta
- **THEN** o resumo mostra o estado Aguardando, o motivo "consultando" e o horário previsto

### Requirement: Recuperação de esperas de polling
O sistema SHALL, ao iniciar, manter as esperas de polling no estado Aguardando, SHALL colocar na fila as que já venceram e SHALL tratar a consulta que estava em andamento como falha consecutiva de consulta, sem reenviar a requisição inicial (RN-L08, RN-H23).

#### Scenario: Consulta interrompida
- **WHEN** o processo reinicia no meio de uma consulta
- **THEN** a consulta é registrada como interrompida e a próxima é agendada

### Requirement: Vaga de concorrência da consulta
O sistema SHALL ocupar uma vaga de execuções simultâneas somente enquanto uma consulta está em andamento e SHALL admitir a consulta pela fila comum, respeitando a prioridade (RN-H23).

#### Scenario: Fila cheia
- **WHEN** o limite de execuções simultâneas está ocupado quando uma consulta vence
- **THEN** a execução fica Na fila até haver vaga e a consulta é feita então
