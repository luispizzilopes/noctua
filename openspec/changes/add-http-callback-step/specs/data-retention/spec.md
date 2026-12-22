## ADDED Requirements

### Requirement: Retenção do corpo recebido no callback
O sistema SHALL apagar o corpo e os headers recebidos no callback junto com o log completo da execução, e SHALL manter sem prazo os campos declarados do retorno, o resumo da etapa e o hash do token apenas enquanto a espera existir (RN-E11, RN-H42).

#### Scenario: Execução antiga
- **WHEN** a limpeza roda para uma execução de 91 dias com callback
- **THEN** o corpo recebido é apagado e o resultado da etapa continua visível
