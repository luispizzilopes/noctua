## ADDED Requirements

### Requirement: Avisos da espera de callback
O sistema SHALL criar uma notificação quando a espera de callback faltar 1 hora para vencer e outra quando vencer, com a ação de prorrogar, e SHALL reenviar o aviso de 1 hora ao prorrogar o prazo (RN-H43, RN-S28).

#### Scenario: Aviso antecipado
- **WHEN** faltar 1 hora para o prazo de uma espera
- **THEN** a central mostra a notificação com o nome da automação e a ação "Prorrogar"

#### Scenario: Vencimento
- **WHEN** a espera vence com a ação expirar
- **THEN** a notificação informa que o callback não chegou no prazo
