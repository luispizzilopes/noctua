# frontend-flow-editor Specification

## Purpose
Editor visual do fluxo em cascata de uma automação: etapas, ligações, condições, repetição, atrasos, aprovações e configuração de cada etapa.

## Requirements

### Requirement: Canvas do fluxo
O sistema SHALL exibir o fluxo como grafo de etapas e ligações, permitir adicionar, mover, remover e ligar etapas, e destacar ligações ou etapas inválidas devolvidas pela API (RN-S01, RN-S04 a RN-S10).

#### Scenario: Ligar etapas
- **WHEN** o usuário arrasta da saída de uma etapa até outra
- **THEN** uma ligação é criada e fica salva com a automação

#### Scenario: Ciclo
- **WHEN** a ligação criaria um ciclo e a API a recusa
- **THEN** a mensagem é exibida e a ligação não permanece

### Requirement: Painel da etapa
O sistema SHALL permitir editar da etapa: nome, tipo, instrução com variáveis, modelo, permissões (leitura, escrita, comandos, sites), retorno esperado, tempo máximo e tentativas (RN-S02, RN-S03, RN-S12, RN-S13, RN-P04).

#### Scenario: Permissão fora do padrão
- **WHEN** o usuário libera um comando ou site além do padrão
- **THEN** a etapa mostra a marca de permissão ampliada

### Requirement: Condições, ramificação, repetição e atraso
O sistema SHALL permitir definir condição por ligação, ramificações, repetição por item, atraso e estado final, e mostrar cada recurso no nó correspondente (RN-S14 a RN-S25).

#### Scenario: Repetição por item
- **WHEN** o usuário liga a repetição por item numa etapa
- **THEN** o nó exibe o indicador de repetição e a etapa seguinte recebe a lista de itens

### Requirement: Aprovação
O sistema SHALL permitir marcar uma etapa como aprovação humana, com prazo e comportamento ao expirar.

#### Scenario: Etapa de aprovação
- **WHEN** o usuário configura aprovação com prazo de 24 h
- **THEN** o nó mostra o prazo e as saídas "aprovada" e "rejeitada"

### Requirement: Salvar o fluxo
O sistema SHALL salvar posições e conteúdo do fluxo junto com a automação e permitir desfazer a última alteração local antes de salvar.

#### Scenario: Desfazer
- **WHEN** o usuário remove uma etapa por engano e desfaz
- **THEN** a etapa e suas ligações voltam
