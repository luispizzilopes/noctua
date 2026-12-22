# run-resume-from-step Specification

## Purpose
Define como uma execução terminada pode ser retomada a partir de qualquer etapa do caminho que percorreu, reaproveitando as saídas anteriores. Estende `run-execution`.

## Requirements

### Requirement: Retomar de qualquer etapa percorrida
O sistema SHALL permitir reexecutar uma execução em estado final a partir de qualquer etapa que ela tenha percorrido, em qualquer estado final exceto Pulada, e SHALL recusar etapas que a execução original não alcançou (RN-E08, RN-E12).

#### Scenario: Plano ruim depois de pesquisa boa
- **WHEN** a execução terminou Concluída e o usuário retoma a partir de "Plano"
- **THEN** a nova execução começa em "Plano" usando a saída original da "Pesquisa"

#### Scenario: Etapa que não foi alcançada
- **WHEN** a execução terminou "Concluída sem ação" depois da Pesquisa e o usuário tenta retomar de "Plano"
- **THEN** o pedido é recusado, pois "Plano" não faz parte do caminho percorrido

#### Scenario: Execução ainda em andamento
- **WHEN** a execução está Em andamento, Na fila ou Aguardando
- **THEN** o pedido é recusado e o usuário é orientado a cancelar primeiro

### Requirement: Reaproveitamento de saídas sem consumo
O sistema SHALL copiar para a nova execução as saídas das etapas anteriores do caminho percorrido, marcadas como reutilizadas e com referência à execução de origem, sem chamar o Claude e sem registrar consumo (RN-E13, RN-S04).

#### Scenario: Referência a etapa reutilizada
- **WHEN** a instrução do "Plano" usa `{etapas.pesquisa.resumo}` e a Pesquisa foi reutilizada
- **THEN** o Claude recebe o resumo original da Pesquisa

#### Scenario: Ramos
- **WHEN** a execução original passou por "Pesquisa → Registrar ideia" e o usuário retoma de "Registrar ideia"
- **THEN** só as saídas das etapas desse caminho ficam disponíveis

### Requirement: Ajustes apenas para a nova execução
O sistema SHALL permitir informar, ao retomar, uma instrução alternativa para a etapa de partida e novos valores para variáveis, valendo só para a nova execução, sem criar versão da automação, e SHALL registrá-los como parte da origem (RN-E13, RN-A08).

#### Scenario: Instrução ajustada
- **WHEN** o usuário retoma "Plano" com a instrução "foque em acessibilidade"
- **THEN** a nova execução usa essa instrução e a automação continua com a original

#### Scenario: Registro dos ajustes
- **WHEN** a nova execução termina
- **THEN** o histórico mostra os ajustes usados e a etapa de partida

### Requirement: Origem registrada e efeitos externos já feitos
O sistema SHALL guardar na nova execução a execução de origem, a etapa de partida e os ajustes, e SHALL listar, antes da confirmação, os artefatos com efeito externo das etapas reaproveitadas, como PRs abertos e arquivos alterados (RN-E14, RN-E09).

#### Scenario: PR já aberto
- **WHEN** o usuário retoma a partir de uma etapa posterior a "Abrir PR"
- **THEN** o diálogo informa que o PR já foi aberto e a nova execução o referencia como artefato reutilizado

### Requirement: Branch própria para etapa de código refeita
O sistema SHALL usar, ao refazer uma etapa de código, uma branch com sufixo de refação (`noctua/<automação>/<data>-<item>-r<N>`), sem alterar a branch da execução original (RN-S21).

#### Scenario: Refazer etapa de código
- **WHEN** a etapa "Implementar" é retomada pela segunda vez
- **THEN** a nova execução usa a branch com sufixo `-r2` e deixa a original intacta

### Requirement: Retomada em bloco de repetição
O sistema SHALL, quando a etapa escolhida estiver dentro de uma repetição por item, retomar no início do bloco e repetir todos os itens (RN-S17).

#### Scenario: Etapa dentro do bloco
- **WHEN** o usuário retoma a partir de uma etapa dentro do bloco "um PR por feature"
- **THEN** a nova execução começa no primeiro item do bloco

### Requirement: Contagem de falhas seguidas
O sistema SHALL tratar a execução retomada como uma execução comum para a suspensão por falhas seguidas, exceto quando for de teste (RN-E07).

#### Scenario: Retomada que falha
- **WHEN** uma execução retomada termina Falhou
- **THEN** ela entra na contagem de falhas seguidas da automação
