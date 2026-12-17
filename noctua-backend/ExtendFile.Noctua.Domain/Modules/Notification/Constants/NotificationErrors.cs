using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Notification.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Notification.Constants;

public static class NotificationErrors
{
    public static readonly Error NotFound = Error.NotFound("Notification.NotFound", "Notificação não encontrada.");

    public static readonly Error AlreadyResolved = Error.Conflict(
        "Notification.AlreadyResolved", "Essa notificação já foi resolvida e não oferece mais ações.");

    public static readonly Error ActionNotAvailable = Error.Conflict(
        "Notification.ActionNotAvailable", "Essa ação não está disponível para essa notificação.");

    public static readonly Error NavigationOnly = Error.Validation(
        "action", "Essa ação só abre uma tela; use o atalho da notificação.");

    public static readonly Error NoRun = Error.Conflict(
        "Notification.NoRun", "Essa notificação não está ligada a uma execução.");

    public static readonly Error NoAutomation = Error.Conflict(
        "Notification.NoAutomation", "Essa notificação não está ligada a uma automação.");

    public static Error CannotDisable(NotificationType type) => Error.Validation(
        $"preferences.{type}", $"\"{type}\" é de prioridade alta e não pode ser desligada: só é possível silenciar a automação.");

    public static Error NotConfigurable(NotificationType type) => Error.Validation(
        $"preferences.{type}", $"\"{type}\" não é uma preferência da automação.");
}
