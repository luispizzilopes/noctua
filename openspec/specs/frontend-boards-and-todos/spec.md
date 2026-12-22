# frontend-boards-and-todos Specification

## Purpose
Interface dos destinos das automações: quadros Kanban e TODO lists, com tarefas manuais e automáticas.

## Requirements

### Requirement: Quadros e colunas
O sistema SHALL permitir criar, renomear e excluir quadros, e criar, renomear, reordenar e remover colunas, exibindo a recusa da API quando o quadro é destino de automação ativa (RN-K01, RN-K04).

#### Scenario: Excluir destino ativo
- **WHEN** o usuário exclui um quadro usado por automação ativa
- **THEN** a mensagem da API é exibida e o quadro continua

### Requirement: Cartões e arrastar e soltar
O sistema SHALL exibir cartões com título, resumo, estado da execução, etiquetas, data e artefatos, permitir criar cartões manuais e movê-los entre colunas e posições por arrastar e soltar, e atualizar ao vivo por `CardChanged` (RN-K07, RN-K09, RN-K12).

#### Scenario: Mover cartão
- **WHEN** o usuário solta um cartão em outra coluna
- **THEN** o cartão aparece na nova posição imediatamente e volta à origem com aviso se a API recusar

#### Scenario: Mudança de outra aba
- **WHEN** o sistema move um cartão por mudança de estado da execução
- **THEN** o quadro aberto mostra o cartão na nova coluna

### Requirement: Ações a partir da tarefa
O sistema SHALL oferecer na tarefa abrir a execução, reexecutar, aprovar, rejeitar e disparar outra automação usando a tarefa como entrada, mostrando só as ações disponíveis para ela (RN-K06, RN-K11).

#### Scenario: Aprovar no cartão
- **WHEN** o usuário aprova uma tarefa aguardando aprovação
- **THEN** o cartão atualiza o estado e as ações de aprovação somem

### Requirement: TODO lists
O sistema SHALL permitir criar e excluir listas, adicionar, editar, concluir, reordenar e remover itens, e atualizar ao vivo por `TodoItemChanged` (RN-K02, RN-K12).

#### Scenario: Concluir item
- **WHEN** o usuário marca um item como concluído
- **THEN** o item aparece concluído e o contador da lista é atualizado
