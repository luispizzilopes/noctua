## ADDED Requirements

### Requirement: Espera de callback não gasta tentativas
O sistema SHALL não contar a espera por callback no tempo máximo da etapa nem nas novas tentativas (RN-E05, RN-E06), SHALL aplicar o tempo máximo apenas à requisição inicial, e SHALL não repetir a requisição inicial depois de aceita (RN-H31).

#### Scenario: Prazo maior que o tempo máximo
- **WHEN** o tempo máximo da etapa é 30 min e o prazo do callback é 24 h
- **THEN** a espera dura até 24 h sem estourar o tempo máximo

#### Scenario: Falha após o callback
- **WHEN** o callback chega com corpo fora do schema
- **THEN** a etapa falha como definitiva, sem nova tentativa
