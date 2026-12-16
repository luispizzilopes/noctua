## Why

As execuções acontecem sem o usuário olhando; ele precisa saber quando algo exige ação (aprovação, falha, suspensão, limite de uso) sem ser inundado por avisos de rotina. Todas as notificações são locais, geradas e exibidas pelo próprio Noctua (RN-N01 a RN-N12; canais externos fora de escopo).

## What Changes

- Agregado `Notification` com tipo, prioridade, título, mensagem, automação de origem, data, atalho e ação opcional (RN-N02, RN-N04).
- Mapeamento dos eventos do motor para os 12 tipos da tabela de [[Notificações]], com prioridade e padrão ligado/desligado.
- Central: listar com filtros, contador de não lidas, marcar lida uma ou todas (RN-N01, RN-N03).
- Notificações acionáveis (aprovar, rejeitar, reexecutar, abrir configuração, reativar, liberar permissão, executar agora) resolvidas após a ação, inclusive quando a pendência é resolvida por outro caminho (RN-N04).
- Preferências por automação: ligar/desligar tipos, sem poder desligar prioridade alta (RN-N06); silenciar automação por período (RN-N09).
- Agrupamento de eventos iguais em 1 h com contador (RN-N07).
- Horário de silêncio com resumo ao fim do período (RN-N08).
- Indicação de alerta na tela para prioridade alta e média (RN-N10) e alertas nativos do sistema operacional opcionais quando a interface está fechada (RN-N11).
- Resumo diário opcional na central e, se configurado, como tarefa (RN-N12).

## Capabilities

### New Capabilities
- `notifications`: geração, agrupamento, silêncio, central, ações e alertas locais das notificações.

### Modified Capabilities
(nenhuma)

## Impact

- Domain/Application: módulo `Notification`, `NotificationPreferences` na automação, EventHandlers dos eventos de execução, automação e modelo.
- Infrastructure: `IOsNotifier` com `MacOsNotifier` (osascript) e `LinuxNotifier` (notify-send).
- BackgroundJobs: `NotificationDigestJob` (1 min).
- API: `NotificationController`; hub `NotificationCreated` e `NotificationsRead`.
- Depende de `add-result-delivery` e `add-trigger-scheduling` (eventos de perdas).
