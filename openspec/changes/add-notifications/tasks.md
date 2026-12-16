## 1. Domínio

- [ ] 1.1 Agregado `Notification` (tipo, prioridade, conteúdo, ações, contador, lida, resolvida) e `NotificationCatalog` com os 12 tipos; verificar com testes de padrões e prioridades
- [ ] 1.2 `NotificationPreferences` por automação (alta não desligável) e `MutedUntil`; verificar 400 ao desligar alta
- [ ] 1.3 Migration `AddNotifications`; verificar em SQLite real

## 2. Publicação

- [ ] 2.1 `NotificationPublisher` com preferência, agrupamento de 1 h, silêncio da instância e da automação; verificar com testes usando `FakeClock`
- [ ] 2.2 EventHandlers para todos os eventos de origem; verificar com teste de integração que cada evento gera o tipo certo
- [ ] 2.3 Resolução automática de acionáveis por `SubjectRef`; verificar com aprovação feita pelo cartão

## 3. Central e ações

- [ ] 3.1 Queries List (filtros) e GetUnreadCount; commands MarkRead, MarkAllRead, Mute; verificar com testes de integração
- [ ] 3.2 `ResolveActionCommand` delegando às ações existentes (aprovar, rejeitar, reexecutar, reativar, executar agora); verificar que as regras de cada ação são respeitadas
- [ ] 3.3 `NotificationController` e eventos `NotificationCreated` (com `alert`) e `NotificationsRead` no hub; verificar com cliente SignalR de teste

## 4. Alertas e resumos

- [ ] 4.1 `IOsNotifier` com macOS, Linux e nulo, acionado só sem conexões no hub; verificar com notifier falso e teste manual no macOS
- [ ] 4.2 `NotificationDigestJob` + `BuildDigestCommand` (fim do silêncio e resumo diário com tarefa opcional); verificar com `FakeClock` que não duplica
