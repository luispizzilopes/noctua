## Context

Os eventos de domínio já existem: `RunFinished`, `ApprovalRequested`, `ApprovalExpiringSoon`, `ApprovalResolved`, `AutomationSuspended`, `UsageLimitReached`, `ActionBlocked`, `ModelFallbackUsed`, `MissedRunsDetected`, `PullRequestOpened`, `BudgetReached` (este último em `add-usage-and-retention`). Ver `docs/02 - Regras de negócio/Notificações.md` e `docs/06 - Arquitetura/Tempo Real.md`.

## Goals / Non-Goals

**Goals:** um único ponto que transforma eventos em notificações (`NotificationPublisher`), regras de ruído testáveis, alertas locais.

**Non-Goals:** canais externos (fora de escopo); a interface dos avisos (frontend); retenção de 30 dias (em `add-usage-and-retention`).

## Decisions

- **`NotificationPublisher` (Application)** recebe um `NotificationDraft` dos EventHandlers e aplica, em ordem: preferência da automação (descarta tipo desligado), agrupamento (atualiza existente), silêncio (instância e automação → `Alert = false`), gravação, publicação no hub e, se `Alert` e nenhuma conexão no hub e opção ligada, `IOsNotifier`.
- **Catálogo de tipos** (`NotificationCatalog`) com prioridade, padrão e ações, para não espalhar a tabela.
- **Agrupamento** por `GroupKey = tipo + automação`, olhando a notificação não lida mais recente do grupo com `FirstAt` há menos de 1 h.
- **Resolução automática**: EventHandler de `ApprovalResolved`, `RunFinished` (para reexecução) e `AutomationActivated` resolve notificações com o mesmo `SubjectRef`.
- **Conexões no hub**: `IRealtimeNotifier.HasConnectedClients` mantido pelo hub (`OnConnected`/`OnDisconnected`).
- **Alertas do SO**: `MacOsNotifier` via `osascript -e 'display notification ...'` com argumentos escapados; `LinuxNotifier` via `notify-send`; `NullOsNotifier` nas demais plataformas.
- **`NotificationDigestJob`** a cada 1 min envia `BuildDigestCommand`: cria resumo de fim de silêncio quando o período acabou e ainda não foi gerado, e o resumo diário no horário (registro do último gerado evita duplicar).

## Risks / Trade-offs

- [Muitos eventos de bloqueio por execução] → agrupamento + prioridade média.
- [osascript pede permissão de notificações no macOS na primeira vez] → documentado no README.

## Migration Plan

Migration `AddNotifications` cria `Notifications` e `NotificationPreferences` e colunas de silêncio da automação (`MutedUntil`).
