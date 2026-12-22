# frontend-notifications-and-dashboard Specification

## Purpose
Mantém o usuário informado do que exige atenção (central, sino e avisos) e resume o estado da instância no Painel.

## Requirements

### Requirement: Sino e contador
O sistema SHALL mostrar no cabeçalho o número de notificações não lidas, atualizado por `NotificationCreated` e `NotificationsRead`, e um menu com as mais recentes (RN-N01, RN-N03).

#### Scenario: Nova notificação
- **WHEN** chega `NotificationCreated`
- **THEN** o contador aumenta sem recarregar

### Requirement: Avisos na tela
O sistema SHALL exibir aviso temporário na tela para notificações de prioridade alta e média marcadas com alerta, e não para as silenciadas (RN-N08, RN-N10).

#### Scenario: Durante o silêncio
- **WHEN** chega notificação sem alerta por horário de silêncio
- **THEN** ela entra na central sem aviso na tela

### Requirement: Central de notificações
O sistema SHALL listar notificações com paginação e filtros por tipo, prioridade, automação e lida/não lida, mostrar contador de agrupadas e permitir marcar uma ou todas como lidas (RN-N03, RN-N07).

#### Scenario: Marcar todas
- **WHEN** o usuário marca todas como lidas
- **THEN** o contador vai a zero e a lista reflete a mudança

### Requirement: Ações na notificação
O sistema SHALL oferecer as ações da notificação (aprovar, rejeitar, reexecutar, reativar, executar agora, abrir configuração) e, após a ação ou resolução por outro caminho, exibir a notificação como resolvida sem ações (RN-N04).

#### Scenario: Resolvida em outra tela
- **WHEN** a aprovação é feita pelo cartão
- **THEN** a notificação passa a resolvida sem os botões

### Requirement: Painel inicial
O sistema SHALL mostrar o resumo das últimas 24 h, execução em andamento, aprovações pendentes, próximas execuções, execuções recentes e consumo/orçamento por automação e modelo, atualizado ao vivo (RN-G02, RN-L05 a RN-L07, RN-N12).

#### Scenario: Aprovação pendente
- **WHEN** existe uma aprovação pendente
- **THEN** o Painel a exibe com botões de aprovar e rejeitar

#### Scenario: Orçamento atingido
- **WHEN** o consumo de uma automação chega ao orçamento
- **THEN** o Painel destaca a automação e o limite
