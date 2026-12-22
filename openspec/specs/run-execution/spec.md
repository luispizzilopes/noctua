# run-execution Specification

## Purpose
Define o ciclo de vida de uma execução de automação — da admissão ao estado final —, com fila, limite de concorrência, cancelamento, reexecução, recuperação após reinício e histórico consultável.

## Requirements

### Requirement: Estados da execução
O sistema SHALL manter cada execução em um dos estados Agendada, Na fila, Em andamento, Aguardando, Aguardando aprovação, Concluída, Concluída sem ação, Concluída com falhas, Falhou, Rejeitada, Cancelada, Expirada ou Pulada, e SHALL recusar qualquer transição não prevista; os sete últimos são finais e imutáveis.

#### Scenario: Transição inválida
- **WHEN** algo tenta mover uma execução Concluída para Em andamento
- **THEN** a transição é recusada com erro de transição inválida e o estado não muda

### Requirement: Versão fixa por execução
O sistema SHALL registrar em cada execução a versão da automação vigente na admissão e usar somente essa versão até o fim, mesmo que a automação seja alterada durante a execução (RN-A08, RN-A09).

#### Scenario: Edição durante execução
- **WHEN** a automação passa da versão 3 para a 4 enquanto uma execução da versão 3 está Aguardando
- **THEN** a execução continua com a definição da versão 3 e a próxima execução usa a 4

### Requirement: Política de sobreposição
O sistema SHALL aplicar a política de sobreposição da automação quando uma nova execução for admitida enquanto outra não final da mesma automação existir: **pular** registra a nova como Pulada com o motivo e sem tarefa, **enfileirar** coloca a nova na fila depois da anterior, **cancelar a anterior** cancela a existente e admite a nova (RN-G08, RN-G09).

#### Scenario: Pular
- **WHEN** um gatilho dispara com política "pular" e a execução anterior está Em andamento
- **THEN** uma execução Pulada é registrada no histórico com motivo "execução anterior em andamento" e nenhuma tarefa é criada

#### Scenario: Cancelar a anterior
- **WHEN** a política é "cancelar a anterior" e há uma execução Aguardando aprovação
- **THEN** a anterior termina Cancelada com motivo "substituída por nova execução" e a nova entra Na fila

### Requirement: Fila com prioridade
O sistema SHALL ordenar as execuções Na fila por prioridade da automação (alta, normal, baixa) e, dentro da mesma prioridade, pelo horário previsto (RN-L03).

#### Scenario: Alta prioridade chega depois
- **WHEN** há uma execução normal prevista para 01:00 na fila e chega uma alta prevista para 01:05
- **THEN** a de alta prioridade começa primeiro quando houver vaga

### Requirement: Limite de execuções simultâneas
O sistema SHALL manter no máximo o número configurado de execuções Em andamento ao mesmo tempo (padrão 2); as demais permanecem Na fila (RN-L01).

#### Scenario: Terceira execução
- **WHEN** duas execuções estão Em andamento com limite 2 e uma terceira chega à fila
- **THEN** a terceira fica Na fila até uma vaga liberar

### Requirement: Um escritor por espaço de trabalho
O sistema SHALL impedir que duas execuções rodem ao mesmo tempo etapas que escrevem no mesmo espaço de trabalho; a segunda espera na fila mesmo havendo vaga, sem perder a posição (RN-L02).

#### Scenario: Mesmo repositório
- **WHEN** a execução A está numa etapa de código em `kerdos` e a execução B chega a uma etapa que escreve em `kerdos` com vaga livre
- **THEN** B permanece Na fila até a etapa de A terminar, enquanto outras execuções podem usar a vaga

### Requirement: Avanço passo a passo
O sistema SHALL avançar cada execução executando uma única etapa (ou item de repetição) por vez e persistindo o resultado antes de decidir o próximo passo, devolvendo a execução à fila ou estacionando-a em espera.

#### Scenario: Duas etapas em sequência
- **WHEN** uma execução de "Pesquisa → Plano" termina a etapa Pesquisa
- **THEN** o resultado da Pesquisa fica salvo e a execução volta à fila para rodar Plano

### Requirement: Executar agora
O sistema SHALL permitir disparar manualmente uma automação Ativa, opcionalmente informando valores para as variáveis, que substituem os padrões apenas nessa execução.

#### Scenario: Variável sobrescrita
- **WHEN** o usuário executa agora com `app = "Kerdos Mobile"`
- **THEN** a execução registra o gatilho manual e usa esse valor no lugar do padrão

### Requirement: Execução de teste
O sistema SHALL permitir uma execução de teste manual de uma automação em Rascunho que passaria na validação de ativação exceto pela ausência de gatilhos; ela gera resultado normalmente, marcado como "teste", e não conta para suspensão por falhas (RN-A06).

#### Scenario: Teste de rascunho
- **WHEN** o usuário testa um Rascunho válido sem gatilhos
- **THEN** a execução roda, o resultado e a tarefa saem marcados como "teste" e a automação continua Rascunho

### Requirement: Cancelamento
O sistema SHALL permitir cancelar uma execução não final a qualquer momento: a etapa em curso é interrompida, nada do que já foi feito é desfeito e o resultado lista as alterações parciais (RN-E04).

#### Scenario: Cancelar durante etapa de código
- **WHEN** o usuário cancela uma execução enquanto a etapa de código altera arquivos
- **THEN** o processo da etapa é encerrado, a execução termina Cancelada e o resultado lista os arquivos já alterados e a branch criada

### Requirement: Pausar com execução em andamento
O sistema SHALL, ao pausar uma automação com execução não final, aplicar a escolha do usuário entre deixá-la terminar ou cancelá-la (RN-A07).

#### Scenario: Pausar cancelando
- **WHEN** o usuário pausa escolhendo cancelar a execução em andamento
- **THEN** a automação fica Pausada e a execução termina Cancelada

### Requirement: Reexecução
O sistema SHALL permitir reexecutar uma execução final do início ou a partir da etapa que falhou; a partir da falha, as saídas das etapas anteriores bem-sucedidas são reaproveitadas sem rodar o Claude de novo, e a nova execução usa a mesma versão da automação e referencia a original (RN-E08).

#### Scenario: Reexecutar da etapa que falhou
- **WHEN** a execução falhou na etapa Plano e o usuário reexecuta a partir dela
- **THEN** a nova execução começa em Plano usando a saída original da Pesquisa

### Requirement: Suspensão por falhas seguidas
O sistema SHALL passar a automação para "Suspensa por erro" quando o número configurado de execuções seguidas (padrão 5) terminar em Falhou; qualquer execução concluída zera a contagem, e execuções de teste, Rejeitadas, Canceladas, Expiradas e Puladas não alteram a contagem (RN-E07, RN-S23).

#### Scenario: Quinta falha seguida
- **WHEN** a quinta execução seguida de uma automação termina em Falhou
- **THEN** a automação fica Suspensa por erro e um evento de suspensão é emitido para notificação

### Requirement: Recuperação ao iniciar
O sistema SHALL, ao iniciar, reconstruir a fila a partir das execuções Na fila, marcar a etapa em curso das execuções que estavam Em andamento como falha temporária sujeita a nova tentativa, e manter as execuções em espera e aguardando aprovação no mesmo estado (RN-L08).

#### Scenario: Processo reiniciado durante etapa
- **WHEN** o Noctua reinicia enquanto uma etapa estava rodando e ainda há tentativas disponíveis
- **THEN** a etapa é marcada como falha temporária "interrompida" e a execução volta à fila para nova tentativa

### Requirement: Retomada após espera
O sistema SHALL devolver à fila, em até 30 segundos após o horário, toda execução Aguardando cujo horário de retomada já passou.

#### Scenario: Atraso de 30 min
- **WHEN** uma execução está Aguardando com retomada às 02:00
- **THEN** ela entra Na fila até 02:00:30

### Requirement: Histórico de execuções
O sistema SHALL guardar em cada execução: gatilho, versão da automação, horário previsto e real, se foi atrasada, se é teste, estado, motivo do estado final e o retorno de cada etapa; e SHALL listar o histórico com paginação e filtros por automação, estado, período e etiqueta da automação (RN-E09, RN-E10).

#### Scenario: Filtro por estado e período
- **WHEN** o usuário filtra execuções Falhou dos últimos 7 dias
- **THEN** apenas execuções com esse estado e horário real no período são devolvidas

### Requirement: Estado em tempo real
O sistema SHALL avisar a interface conectada a cada mudança de estado de execução e a cada mudança no número de execuções rodando e na fila.

#### Scenario: Execução começa
- **WHEN** uma execução passa de Na fila para Em andamento
- **THEN** a interface recebe o novo estado e a contagem atualizada da fila
