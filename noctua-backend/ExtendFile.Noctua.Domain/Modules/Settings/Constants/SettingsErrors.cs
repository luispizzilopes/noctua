using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.Settings.Constants;

public static class SettingsErrors
{
    public static readonly Error InvalidTimeZone = Error.Validation(
        "Settings.TimeZone.Invalid",
        "Fuso horário inválido: informe um identificador IANA, como America/Sao_Paulo.");

    public static readonly Error MinIntervalMinutes = Error.Validation(
        "Settings.Limits.MinIntervalMinutes",
        $"O intervalo mínimo entre execuções deve ser de pelo menos {SettingsRanges.MinIntervalMinutesMin} minuto.");

    public static readonly Error MaxConcurrentRuns = Error.Validation(
        "Settings.Limits.MaxConcurrentRuns",
        $"O número de execuções simultâneas deve estar entre {SettingsRanges.MaxConcurrentRunsMin} e {SettingsRanges.MaxConcurrentRunsMax}.");

    public static readonly Error MaxRetries = Error.Validation(
        "Settings.Limits.MaxRetries",
        $"O número de novas tentativas deve estar entre {SettingsRanges.MaxRetriesMin} e {SettingsRanges.MaxRetriesMax}.");

    public static readonly Error FailuresToSuspend = Error.Validation(
        "Settings.Limits.FailuresToSuspend",
        $"O número de falhas seguidas para suspender deve ser de pelo menos {SettingsRanges.FailuresToSuspendMin}.");

    public static readonly Error MaxItemsPerRepeat = Error.Validation(
        "Settings.Limits.MaxItemsPerRepeat",
        $"O máximo de itens por repetição deve estar entre {SettingsRanges.MaxItemsPerRepeatMin} e {SettingsRanges.MaxItemsPerRepeatMax}.");

    public static readonly Error MaxRedoCount = Error.Validation(
        "Settings.Limits.MaxRedoCount",
        $"O número de refações após rejeição deve estar entre {SettingsRanges.MaxRedoCountMin} e {SettingsRanges.MaxRedoCountMax}.");

    public static readonly Error ApprovalDeadlineHours = Error.Validation(
        "Settings.Limits.ApprovalDeadlineHours",
        $"O prazo de aprovação deve estar entre {SettingsRanges.ApprovalDeadlineHoursMin} hora e 30 dias ({SettingsRanges.ApprovalDeadlineHoursMax} horas).");

    public static readonly Error LogRetentionDays = Error.Validation(
        "Settings.Retention.LogDays",
        $"A retenção de logs deve ser de pelo menos {SettingsRanges.RetentionDaysMin} dia.");

    public static readonly Error NotificationRetentionDays = Error.Validation(
        "Settings.Retention.NotificationDays",
        $"A retenção de notificações deve ser de pelo menos {SettingsRanges.RetentionDaysMin} dia.");

    public static readonly Error AuthorName = Error.Validation(
        "Settings.AuthorName",
        $"O nome do autor deve ter no máximo {SettingsRanges.AuthorNameMaxLength} caracteres.");

    public static readonly Error QuietHoursEmptyWindow = Error.Validation(
        "Settings.QuietHours.Window",
        "O início e o fim do horário de silêncio devem ser diferentes.");

    public static readonly Error DigestDestinationIncomplete = Error.Validation(
        "Settings.DailyDigest.Destination",
        "Informe o tipo e o identificador do destino do resumo diário, ou nenhum dos dois.");
}
