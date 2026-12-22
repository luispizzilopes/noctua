# data-retention Specification

## Purpose
Mantém o uso de disco da instância sob controle apagando dados detalhados antigos, sem perder resumos, resultados finais e pendências que o usuário ainda precisa resolver.

## Requirements

### Requirement: Retenção de logs e artefatos
O sistema SHALL apagar, ao menos uma vez por hora, o log completo, os artefatos copiados e quaisquer sobras de pastas temporárias e cópias de trabalho de execuções finalizadas há mais tempo que a retenção configurada (padrão 90 dias), mantendo sem prazo o registro da execução, o resultado final e o resumo de cada etapa (RN-E11).

#### Scenario: Execução de 91 dias
- **WHEN** a limpeza roda e existe execução finalizada há 91 dias
- **THEN** o arquivo de log e os artefatos dela são apagados e o histórico ainda mostra estado, resumos e resultado final

#### Scenario: Consulta de log apagado
- **WHEN** o usuário pede o log dessa execução
- **THEN** a resposta informa que o log completo expirou pela retenção

### Requirement: Retenção de notificações
O sistema SHALL apagar notificações com mais tempo que a retenção configurada (padrão 30 dias), exceto acionáveis não resolvidas, que permanecem enquanto a pendência existir (RN-N05).

#### Scenario: Aprovação antiga pendente
- **WHEN** a limpeza roda e há uma notificação acionável de 40 dias ainda não resolvida
- **THEN** ela é mantida

### Requirement: Execuções em andamento intocadas
O sistema SHALL nunca apagar dados de execuções não finais, qualquer que seja a idade.

#### Scenario: Aprovação esperando há muito tempo
- **WHEN** uma execução Aguardando aprovação tem mais de 90 dias
- **THEN** seu log e artefatos são mantidos
