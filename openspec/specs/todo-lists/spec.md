# todo-lists Specification

## Purpose
Permite ao usuário manter TODO lists simples, com itens pendentes ou concluídos, como alternativa ao Kanban para receber resultados de automações e tarefas manuais.

## Requirements

### Requirement: Criação de lista
O sistema SHALL permitir criar quantas TODO lists o usuário quiser, cada uma com nome único (RN-K02).

#### Scenario: Nome repetido
- **WHEN** o usuário cria uma lista com nome já existente
- **THEN** a resposta é 409

### Requirement: Itens com dois estados
O sistema SHALL guardar em cada item o mesmo conteúdo de tarefa dos cartões (título, resumo, estado da execução, etiquetas, data, artefatos, vínculo opcional) e um estado que é apenas pendente ou concluído (RN-K02, RN-K07).

#### Scenario: Concluir item
- **WHEN** o usuário marca um item pendente como concluído
- **THEN** o item passa a concluído com a data de conclusão registrada

#### Scenario: Reabrir item
- **WHEN** o usuário desmarca um item concluído
- **THEN** o item volta a pendente

### Requirement: Item manual
O sistema SHALL permitir criar, editar, reordenar e excluir itens manualmente, sem vínculo com execução (RN-K12).

#### Scenario: Criar item manual
- **WHEN** o usuário adiciona "Atualizar README" à lista "Pessoal"
- **THEN** o item é criado pendente, sem vínculo com execução

### Requirement: Exclusão de lista protegida
O sistema SHALL recusar com 409 a exclusão de uma lista enquanto alguma automação ativa apontar para ela, citando as automações (RN-K04).

#### Scenario: Lista em uso
- **WHEN** o usuário exclui a lista destino da automação ativa "Atualizar planilha"
- **THEN** a resposta é 409 citando a automação

### Requirement: Atualização em tempo real da lista
O sistema SHALL avisar a interface conectada sempre que um item for criado, alterado, concluído, reaberto ou removido.

#### Scenario: Item concluído em outra aba
- **WHEN** o usuário conclui um item em uma aba
- **THEN** outra aba aberta na mesma lista recebe o evento e mostra o item concluído
