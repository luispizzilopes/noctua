## ADDED Requirements

### Requirement: Item Assistente na sidebar
O sistema SHALL exibir na sidebar o item "Assistente", que leva a `/assistant`, destacado como ativo em `/assistant` e `/assistant/:conversationId`.

#### Scenario: Navegar
- **WHEN** o usuário clica em "Assistente" na sidebar
- **THEN** a tela do Assistente abre e o item aparece ativo

#### Scenario: Conversa aberta
- **WHEN** o usuário abre uma conversa específica
- **THEN** o item "Assistente" continua ativo
