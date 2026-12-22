## ADDED Requirements

### Requirement: Etapa que não passa pelo Claude
O sistema SHALL executar uma etapa de tipo HTTP sem invocar o Claude Code, sem consumir uso da assinatura e sem registrar modelo, e SHALL manter para ela o ciclo comum de uma etapa: tempo máximo, novas tentativas para falhas temporárias, cancelamento, log com mascaramento e acompanhamento em tempo real (RN-H01, RN-E05, RN-E06).

#### Scenario: Consumo
- **WHEN** uma etapa HTTP conclui
- **THEN** o resultado da execução não registra modelo nem consumo de uso para ela

#### Scenario: Tempo máximo
- **WHEN** a etapa HTTP passa do tempo máximo da etapa
- **THEN** a requisição é interrompida e a etapa falha por tempo esgotado

#### Scenario: Cancelamento
- **WHEN** o usuário cancela a execução durante a requisição
- **THEN** a requisição em andamento é abortada e a etapa termina como cancelada

#### Scenario: Log da requisição
- **WHEN** a etapa HTTP roda
- **THEN** o log completo registra método, host, caminho sem segredos, status, duração e tentativa, com mascaramento
