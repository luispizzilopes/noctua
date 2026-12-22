namespace ExtendFile.Noctua.Domain.Modules.Notification.Enums;

/// <summary>Os 12 tipos de notificação (tabela de Notificações) mais os dois resumos que o próprio Noctua gera.</summary>
public enum NotificationType
{
    ApprovalPending = 1,
    RunFailed = 2,
    AutomationSuspended = 3,
    UsageLimitReached = 4,
    ActionBlocked = 5,
    ModelUnavailable = 6,
    MissedRuns = 7,
    PullRequestOpened = 8,
    ApprovalExpiring = 9,
    RunCompleted = 10,
    RunCompletedWithoutAction = 11,
    BudgetReached = 12,

    /// <summary>A espera de um callback vence em 1 h ou venceu sem chamada (RN-H43).</summary>
    CallbackExpiring = 13,

    /// <summary>Resumo do que chegou durante o horário de silêncio (RN-N08).</summary>
    QuietSummary = 20,

    /// <summary>Resumo diário opcional (RN-N12).</summary>
    DailySummary = 21
}

/// <summary>Alta: exige ação ou é grave, nunca pode ser desligada. Média: informa algo que merece atenção. Baixa: rotina (RN-N06).</summary>
public enum NotificationPriority
{
    High = 1,
    Medium = 2,
    Low = 3
}

/// <summary>Ações que uma notificação oferece (RN-N04). As executáveis passam pelas mesmas regras da ação feita em outra tela.</summary>
public enum NotificationAction
{
    Approve = 1,
    Reject = 2,
    Rerun = 3,
    Reactivate = 4,
    RunNow = 5,

    /// <summary>Só navega: a tela de configuração da automação.</summary>
    OpenSettings = 6,

    /// <summary>Só navega: a permissão da etapa que teve a ação bloqueada.</summary>
    GrantPermission = 7,

    /// <summary>Prorroga a espera de um callback (RN-H43, RN-S28).</summary>
    ExtendCallback = 8
}

/// <summary>Para onde o atalho da notificação leva.</summary>
public enum NotificationLinkKind
{
    None = 0,
    Run = 1,
    RunLog = 2,
    Automation = 3
}

/// <summary>Por quanto tempo as notificações de uma automação ficam sem alerta (RN-N09).</summary>
public enum NotificationMuteMode
{
    /// <summary>Volta a alertar.</summary>
    Off = 0,
    OneHour = 1,
    OneDay = 2,
    UntilReactivated = 3
}
