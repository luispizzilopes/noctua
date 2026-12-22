namespace ExtendFile.Noctua.BackgroundJobs;

/// <summary>Liga e desliga os jobs (seção <c>Jobs</c>). Os testes de integração os desligam por padrão e chamam os commands direto.</summary>
public class BackgroundJobsSettings
{
    public const string SectionName = "Jobs";

    public bool RunWorkerEnabled { get; set; } = true;
    public bool SchedulerEnabled { get; set; } = true;
    public bool RecoveryEnabled { get; set; } = true;
    public bool ApprovalExpirationEnabled { get; set; } = true;
    public bool PollDueEnabled { get; set; } = true;
    public bool CallbackExpiryEnabled { get; set; } = true;
    public bool NotificationDigestEnabled { get; set; } = true;
    public bool RetentionCleanupEnabled { get; set; } = true;

    /// <summary>Intervalo do <see cref="Execution.SchedulerJob"/> (RN-G01: a cada 30 s).</summary>
    public int SchedulerIntervalSeconds { get; set; } = 30;

    /// <summary>Intervalo do <see cref="Execution.ApprovalExpirationJob"/> (RN-S09: a cada 1 min).</summary>
    public int ApprovalExpirationIntervalSeconds { get; set; } = 60;

    /// <summary>Intervalo do <see cref="Execution.PollDueJob"/> (RN-H23: a cada 5 s).</summary>
    public int PollDueIntervalSeconds { get; set; } = 5;

    /// <summary>Intervalo do <see cref="Execution.CallbackExpiryJob"/> (RN-H32: o vencimento sai em até 30 s).</summary>
    public int CallbackExpiryIntervalSeconds { get; set; } = 30;

    /// <summary>Intervalo do <see cref="Execution.NotificationDigestJob"/> (RN-N08, RN-N12: a cada 1 min).</summary>
    public int NotificationDigestIntervalSeconds { get; set; } = 60;

    /// <summary>Intervalo do <see cref="Execution.RetentionCleanupJob"/> (RN-E11: de hora em hora).</summary>
    public int RetentionCleanupIntervalSeconds { get; set; } = 3600;
}
