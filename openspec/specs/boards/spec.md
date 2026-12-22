# boards Specification

## Purpose
Permite ao usuário manter quadros Kanban próprios, com colunas e cartões, que servem de destino para os resultados das automações e para tarefas manuais.

## Requirements

### Requirement: Criação de quadro
O sistema SHALL permitir criar quantos quadros o usuário quiser, cada um com nome único e ao menos uma coluna; sem colunas informadas, o quadro nasce com "A fazer", "Para revisar", "Problemas" e "Concluído" (RN-K01).

#### Scenario: Quadro sem colunas informadas
- **WHEN** o usuário cria o quadro "Kerdos" sem informar colunas
- **THEN** o quadro é criado com as quatro colunas padrão nessa ordem

### Requirement: Gestão de colunas
O sistema SHALL permitir adicionar, renomear, reordenar e remover colunas, com nomes únicos dentro do quadro; a remoção exige que a coluna esteja vazia ou que seja informada uma coluna de destino para os cartões, e o quadro nunca fica sem colunas.

#### Scenario: Remover coluna com cartões
- **WHEN** o usuário remove "Problemas", que tem 3 cartões, indicando "A fazer" como destino
- **THEN** os 3 cartões passam para "A fazer" e a coluna é removida

#### Scenario: Remover a última coluna
- **WHEN** o usuário tenta remover a única coluna do quadro
- **THEN** a resposta é 409

#### Scenario: Coluna usada como entrada de automação
- **WHEN** o usuário remove uma coluna configurada como coluna de entrada de uma automação ativa
- **THEN** a resposta é 409 citando a automação

### Requirement: Conteúdo do cartão
O sistema SHALL guardar em cada cartão: título, resumo, estado da execução (quando houver), etiquetas, data, artefatos (links, arquivos, PRs) e vínculo opcional com a execução e a automação de origem (RN-K07).

#### Scenario: Cartão gerado por execução
- **WHEN** um cartão vinculado a uma execução é consultado
- **THEN** ele traz o identificador da execução para abrir o detalhe

### Requirement: Cartão manual
O sistema SHALL permitir criar, editar, arquivar e excluir cartões manualmente, sem vínculo com execução (RN-K12).

#### Scenario: Criar cartão manual
- **WHEN** o usuário cria o cartão "Revisar contrato" na coluna "A fazer"
- **THEN** o cartão aparece no topo da coluna sem vínculo com execução

### Requirement: Mover cartão
O sistema SHALL permitir mover um cartão para qualquer posição de qualquer coluna do mesmo quadro e SHALL marcar o cartão como "movido pelo usuário" quando o movimento for feito pelo usuário (base de RN-K09).

#### Scenario: Usuário move cartão de execução
- **WHEN** o usuário arrasta um cartão vinculado a execução de "Para revisar" para "Concluído"
- **THEN** o cartão fica em "Concluído" e passa a ser marcado como movido pelo usuário

### Requirement: Exclusão de quadro protegida
O sistema SHALL recusar com 409 a exclusão de um quadro enquanto alguma automação ativa apontar para ele (como destino padrão ou de etapa), citando as automações (RN-K04).

#### Scenario: Quadro em uso
- **WHEN** o usuário exclui o quadro "Kerdos", destino da automação ativa "Novas features do Kerdos"
- **THEN** a resposta é 409 citando a automação

### Requirement: Atualização em tempo real do quadro
O sistema SHALL avisar a interface conectada sempre que um cartão for criado, alterado, movido ou removido, por qualquer origem.

#### Scenario: Cartão criado por execução com a tela aberta
- **WHEN** uma execução cria um cartão enquanto o quadro está aberto
- **THEN** a interface recebe o evento de cartão alterado sem recarregar
