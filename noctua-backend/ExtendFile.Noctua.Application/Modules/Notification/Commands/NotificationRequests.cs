using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Domain.Modules.Notification.Enums;

namespace ExtendFile.Noctua.Application.Modules.Notification.Commands;

/// <param name="RejectMode">Ao rejeitar: encerrar (padrão) ou pedir para refazer.</param>
/// <param name="Comment">Comentário da rejeição (obrigatório para refazer).</param>
public record ResolveActionRequest(RejectMode? RejectMode = null, string? Comment = null);

/// <param name="Preferences">Tipo → ligado. Só os tipos de prioridade média e baixa podem ser desligados (RN-N06).</param>
public record UpdateNotificationPreferencesRequest(Dictionary<NotificationType, bool> Preferences);

public record MuteNotificationsRequest(NotificationMuteMode Mode);
