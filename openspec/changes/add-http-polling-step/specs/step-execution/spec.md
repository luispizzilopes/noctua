## ADDED Requirements

### Requirement: Consultas não são novas tentativas
O sistema SHALL tratar cada consulta de uma etapa de polling como uma passagem da mesma tentativa da etapa, sem consumir o número de novas tentativas (RN-E06), e SHALL aplicar o tempo máximo da etapa (RN-E05) a cada consulta isolada, enquanto o prazo do polling vale para o conjunto (RN-H21, RN-H22).

#### Scenario: Prazo maior que o tempo máximo
- **WHEN** a etapa tem tempo máximo de 30 min e prazo de polling de 2 h
- **THEN** a espera pode durar 2 h e cada consulta é interrompida só se passar do timeout da consulta

#### Scenario: Falha da requisição inicial
- **WHEN** a requisição inicial falha por timeout e ainda há tentativas
- **THEN** a etapa é tentada de novo, e nenhuma consulta foi enviada antes de a inicial ser aceita

#### Scenario: Falhas de consulta não reenviam a inicial
- **WHEN** cinco consultas consecutivas falham
- **THEN** a etapa falha de forma definitiva e a requisição inicial não é enviada de novo
