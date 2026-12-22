## ADDED Requirements

### Requirement: Retenção do histórico de consultas
O sistema SHALL apagar o histórico detalhado das consultas de polling junto com o log completo da execução, mantendo sem prazo o contador de consultas e o resultado da etapa (RN-E11, RN-H24).

#### Scenario: Execução de 91 dias
- **WHEN** a limpeza roda e a execução com polling tem 91 dias
- **THEN** as consultas detalhadas são apagadas e o resultado da etapa continua mostrando o total de consultas
