# usage-budgets Specification

## Purpose
Protege o limite de uso da conta com orçamentos por automação e mostra ao usuário quanto cada automação e cada modelo consomem.

## Requirements

### Requirement: Máximo de execuções por dia
O sistema SHALL, quando a automação tiver máximo de execuções por dia, registrar como Pulada com motivo "orçamento atingido" toda nova execução além do máximo no dia corrente do fuso da automação, sem criar tarefa, até o início do dia seguinte (RN-L05).

#### Scenario: Quarta execução com máximo 3
- **WHEN** a automação com máximo de 3 execuções por dia já teve 3 execuções hoje e um gatilho dispara
- **THEN** a execução é registrada como Pulada com motivo "orçamento atingido"

#### Scenario: Dia seguinte
- **WHEN** chega a meia-noite no fuso da automação
- **THEN** a próxima execução é admitida normalmente

### Requirement: Custo máximo por mês
O sistema SHALL, quando a forma de acesso for chave de API e a automação tiver custo máximo mensal, pular as novas execuções depois que o custo estimado acumulado no mês atingir o máximo, até o início do mês seguinte; com acesso pela conta do Claude Code, o custo máximo é ignorado e a interface é informada (RN-L05).

#### Scenario: Orçamento mensal atingido
- **WHEN** a automação com máximo de US$ 10 acumulou US$ 10,20 no mês
- **THEN** novas execuções são puladas com motivo "orçamento atingido" até o dia 1 do mês seguinte

### Requirement: Aviso de orçamento atingido
O sistema SHALL emitir um único evento de orçamento atingido por automação e período quando o limite é alcançado.

#### Scenario: Várias execuções puladas
- **WHEN** três gatilhos disparam no mesmo dia depois de atingido o máximo diário
- **THEN** apenas um evento de orçamento atingido é emitido naquele dia

### Requirement: Execuções manuais e de teste
O sistema SHALL contar execuções manuais no máximo diário e SHALL não contar execuções de teste nem execuções Puladas.

#### Scenario: Teste não conta
- **WHEN** o usuário faz duas execuções de teste num rascunho com máximo 1 por dia
- **THEN** ambas rodam e o contador do dia continua zero

### Requirement: Painel de consumo
O sistema SHALL informar, para os últimos 7 e 30 dias, por automação e por modelo: número de execuções por estado, duração total, tokens de entrada e saída e, com chave de API, custo estimado (RN-L06).

#### Scenario: Consumo por modelo
- **WHEN** o usuário consulta os últimos 7 dias agrupados por modelo
- **THEN** cada modelo usado aparece com tokens, duração e número de etapas, incluindo trocas para o reserva
