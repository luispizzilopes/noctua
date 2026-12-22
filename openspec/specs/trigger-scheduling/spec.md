# trigger-scheduling Specification

## Purpose
Faz as automações ativas dispararem sozinhas nos horários certos — no fuso configurado, respeitando vigência, horário de verão, máquina desligada e encadeamento entre automações.

## Requirements

### Requirement: Disparo de gatilhos vencidos
O sistema SHALL verificar os gatilhos de automações Ativas pelo menos a cada 30 segundos e admitir uma execução para cada ocorrência vencida, registrando o horário previsto e o gatilho que disparou.

#### Scenario: Horário fixo à 01:00
- **WHEN** uma automação ativa tem horário fixo 01:00 e o relógio passa de 01:00
- **THEN** uma execução é admitida até 01:00:30 com horário previsto 01:00

#### Scenario: Automação pausada
- **WHEN** a automação está Pausada no horário do gatilho
- **THEN** nenhuma execução é criada

### Requirement: Fuso e horário de verão
O sistema SHALL calcular as ocorrências no fuso da automação, ou da instância quando a automação não definir; num horário local inexistente (adiantamento do relógio) a execução ocorre no primeiro instante válido seguinte, e num horário local repetido (atraso do relógio) ocorre uma única vez, na primeira ocorrência (RN-G01).

#### Scenario: Horário que não existe
- **WHEN** o gatilho é 02:30 e nesse dia o relógio local pula de 02:00 para 03:00
- **THEN** a execução ocorre às 03:00 locais desse dia

#### Scenario: Horário repetido
- **WHEN** o gatilho é 01:30 e nesse dia o relógio local volta de 02:00 para 01:00
- **THEN** a automação roda uma única vez às 01:30

### Requirement: Tipos de gatilho
O sistema SHALL calcular ocorrências para: intervalo a cada X minutos, horas ou dias, opcionalmente limitado a uma janela de horário e dias da semana; horários fixos em dias da semana ou do mês; data única; e expressão cron.

#### Scenario: Intervalo com janela
- **WHEN** o gatilho é "a cada 2 h, das 08:00 às 20:00, em dias úteis"
- **THEN** as ocorrências de segunda são 08:00, 10:00, …, 20:00 e não há ocorrência no sábado

#### Scenario: Primeira segunda do mês por cron
- **WHEN** o gatilho é a expressão de "toda 1ª segunda do mês às 07:00"
- **THEN** as próximas ocorrências caem na primeira segunda de cada mês às 07:00

### Requirement: Próximas ocorrências
O sistema SHALL informar as próximas 5 ocorrências de uma automação considerando todos os seus gatilhos, a vigência e o fuso, ordenadas e sem repetição (RN-G02).

#### Scenario: Dois gatilhos
- **WHEN** a automação tem horários fixos 01:00 e 13:00 todos os dias
- **THEN** a consulta devolve as 5 próximas ocorrências intercaladas em ordem, com o fuso usado

### Requirement: Vigência do gatilho
O sistema SHALL não disparar um gatilho antes da data de início, depois da data de fim ou depois de atingir o número máximo de execuções; o gatilho de data única SHALL se desativar depois de disparar (RN-G04).

#### Scenario: Máximo de execuções
- **WHEN** um gatilho com máximo de 3 execuções já disparou 3 vezes
- **THEN** ele não dispara mais e as próximas ocorrências deixam de considerá-lo

### Requirement: Execuções perdidas
O sistema SHALL detectar ocorrências que não foram disparadas porque a instância estava parada e aplicar a política da automação: **ignorar** (nenhuma execução), **executar uma vez ao voltar** (uma execução para a ocorrência mais recente) ou **executar todas as perdidas** (uma por ocorrência, até 10, as mais recentes) (RN-G05).

#### Scenario: Executar uma vez
- **WHEN** a máquina ficou desligada durante as ocorrências de 01:00, 03:00 e 05:00 e a política é "executar uma vez"
- **THEN** ao voltar é admitida uma única execução com horário previsto 05:00

#### Scenario: Executar todas acima do limite
- **WHEN** foram perdidas 15 ocorrências e a política é "executar todas"
- **THEN** são admitidas as 10 mais recentes, em ordem cronológica

### Requirement: Execução atrasada
O sistema SHALL marcar como "atrasada" toda execução admitida mais de 2 minutos depois do horário previsto, guardando o horário previsto e o real (RN-G06).

#### Scenario: Recuperada ao ligar
- **WHEN** a ocorrência de 01:00 é executada às 07:40 ao ligar a máquina
- **THEN** a execução aparece como atrasada com previsto 01:00 e real 07:40

### Requirement: Aviso de perdas recorrentes
O sistema SHALL emitir um aviso quando um gatilho tiver 3 ocorrências perdidas seguidas, indicando que o horário costuma cair com a máquina desligada; o contador zera quando uma ocorrência é disparada no horário (RN-G07).

#### Scenario: Terceira perda seguida
- **WHEN** o gatilho de 03:00 é perdido pela terceira vez seguida
- **THEN** é emitido o evento de execuções perdidas por máquina desligada para essa automação

### Requirement: Gatilho encadeado
O sistema SHALL, quando uma execução não de teste de uma automação terminar, admitir uma execução de cada automação Ativa com gatilho encadeado a ela cuja condição opcional seja verdadeira — por estado final da origem ou por campo do resultado final —, disponibilizando o resultado da origem como `{origem.resumo}`, `{origem.estado}` e `{origem.campos.<nome>}`.

#### Scenario: Ao terminar com algo encontrado
- **WHEN** "Pesquisa" termina Concluída com `encontrou = true` e "Plano" tem gatilho encadeado com condição `encontrou = true`
- **THEN** uma execução de "Plano" é admitida com gatilho encadeado e acesso a `{origem.resumo}`

#### Scenario: Condição falsa
- **WHEN** "Pesquisa" termina "Concluída sem ação"
- **THEN** nenhuma execução de "Plano" é admitida
