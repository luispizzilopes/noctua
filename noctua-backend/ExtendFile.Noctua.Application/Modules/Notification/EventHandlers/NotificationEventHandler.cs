using ExtendFile.Noctua.Application.Modules.Notification.Services;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using ExtendFile.Noctua.Domain.Modules.Notification.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Notification.Enums;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Notification.EventHandlers;

/// <summary>
/// Transforma os eventos do motor nos 12 tipos de notificação (RN-N02) e resolve as acionáveis quando a pendência some por outro
/// caminho (RN-N04). Nunca derruba quem publicou o evento: falha aqui só é registrada.
/// </summary>
public class NotificationEventHandler :
    INotificationHandler<ApprovalRequested>,
    INotificationHandler<ApprovalExpiringSoon>,
    INotificationHandler<ApprovalResolved>,
    INotificationHandler<CallbackExpiringSoon>,
    INotificationHandler<CallbackExpired>,
    INotificationHandler<CallbackReceived>,
    INotificationHandler<CallbackExtended>,
    INotificationHandler<RunFinished>,
    INotificationHandler<RunQueued>,
    INotificationHandler<AutomationFailureThresholdReached>,
    INotificationHandler<AutomationActivated>,
    INotificationHandler<UsageLimitReached>,
    INotificationHandler<ActionBlocked>,
    INotificationHandler<ModelSwitched>,
    INotificationHandler<MissedRunsDetected>,
    INotificationHandler<PullRequestOpened>,
    INotificationHandler<BudgetReached>
{
    public static string ApprovalSubject(Guid runId) => $"approval:{runId:N}";
    public static string RunSubject(Guid runId) => $"run:{runId:N}";
    public static string CallbackSubject(Guid runId) => $"callback:{runId:N}";
    public static string SuspensionSubject(Guid automationId) => $"suspended:{automationId:N}";

    private readonly NotificationPublisher _publisher;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILoggerManager _logger;

    public NotificationEventHandler(NotificationPublisher publisher, IUnitOfWork unitOfWork, ILoggerManager logger)
    {
        _publisher = publisher;
        _unitOfWork = unitOfWork;
        _logger = logger.ForContext<NotificationEventHandler>();
    }

    // ---------- notificações novas

    public Task Handle(ApprovalRequested e, CancellationToken cancellationToken)
        => PublishAsync(e.AutomationId, e.RunId, name => new NotificationDraft(
            NotificationType.ApprovalPending, "Aprovação pendente",
            $"\"{name}\" precisa da sua aprovação antes de \"{e.NextStepKey}\" (até {e.ExpiresAtUtc:dd/MM HH:mm} UTC).",
            e.AutomationId, name, e.RunId, ApprovalSubject(e.RunId)), cancellationToken);

    public Task Handle(ApprovalExpiringSoon e, CancellationToken cancellationToken)
        => PublishAsync(e.AutomationId, e.RunId, name => new NotificationDraft(
            NotificationType.ApprovalExpiring, "Aprovação expira em 1 h",
            $"A aprovação de \"{name}\" expira às {e.ExpiresAtUtc:dd/MM HH:mm} UTC.",
            e.AutomationId, name, e.RunId, ApprovalSubject(e.RunId)), cancellationToken);

    // ---------- callback (RN-H43)

    public Task Handle(CallbackExpiringSoon e, CancellationToken cancellationToken)
        => PublishAsync(e.AutomationId, e.RunId, name => new NotificationDraft(
            NotificationType.CallbackExpiring, "Callback expira em 1 h",
            $"\"{name}\" ainda espera o callback da etapa \"{e.StepKey}\" e o prazo termina às {e.ExpiresAtUtc:dd/MM HH:mm} UTC. Prorrogue se o serviço ainda não chamou.",
            e.AutomationId, name, e.RunId, CallbackSubject(e.RunId)), cancellationToken);

    public async Task Handle(CallbackExpired e, CancellationToken cancellationToken)
    {
        await GuardAsync(() => _publisher.ResolveSubjectAsync(CallbackSubject(e.RunId), cancellationToken), e);
        await PublishAsync(e.AutomationId, e.RunId, name => new NotificationDraft(
            NotificationType.CallbackExpiring, "Callback não chegou no prazo",
            e.Followed
                ? $"\"{name}\": o callback da etapa \"{e.StepKey}\" não chegou no prazo e a execução seguiu sem resposta."
                : $"\"{name}\": o callback da etapa \"{e.StepKey}\" não chegou no prazo e a execução expirou.",
            e.AutomationId, name, e.RunId), cancellationToken);
    }

    /// <summary>Chegou o callback ou o usuário prorrogou: o aviso de vencimento deixa de valer (RN-N04).</summary>
    public Task Handle(CallbackReceived e, CancellationToken cancellationToken)
        => GuardAsync(() => _publisher.ResolveSubjectAsync(CallbackSubject(e.RunId), cancellationToken), e);

    public Task Handle(CallbackExtended e, CancellationToken cancellationToken)
        => GuardAsync(() => _publisher.ResolveSubjectAsync(CallbackSubject(e.RunId), cancellationToken), e);

    public async Task Handle(RunFinished e, CancellationToken cancellationToken)
    {
        // Aprovação que ficou para trás (rejeitada, expirada, cancelada): nada mais a decidir (RN-N04).
        await GuardAsync(() => _publisher.ResolveSubjectAsync(ApprovalSubject(e.RunId), cancellationToken), e);
        await GuardAsync(() => _publisher.ResolveSubjectAsync(CallbackSubject(e.RunId), cancellationToken), e);

        // Teste e execução que nem chegou a rodar (pulada, cancelada, rejeitada, expirada) não geram aviso.
        if (e.IsTest)
            return;

        var (type, title) = e.State switch
        {
            RunState.Failed => (NotificationType.RunFailed, "Execução falhou"),
            RunState.CompletedWithFailures => (NotificationType.RunFailed, "Execução concluída com falhas"),
            RunState.Completed => (NotificationType.RunCompleted, "Execução concluída"),
            RunState.CompletedWithoutAction => (NotificationType.RunCompletedWithoutAction, "Execução concluída sem ação"),
            _ => (default(NotificationType?), string.Empty)
        };
        if (type is not { } kind)
            return;

        var reason = await ReasonOfAsync(e.RunId, cancellationToken);
        await PublishAsync(e.AutomationId, e.RunId, name => new NotificationDraft(
            kind, title, reason is null ? $"\"{name}\" terminou." : $"\"{name}\": {reason}",
            e.AutomationId, name, e.RunId, kind == NotificationType.RunFailed ? RunSubject(e.RunId) : null), cancellationToken);
    }

    public Task Handle(AutomationFailureThresholdReached e, CancellationToken cancellationToken)
        => PublishAsync(e.AutomationId, null, name => new NotificationDraft(
            NotificationType.AutomationSuspended, "Automação suspensa por erro",
            $"\"{name}\" foi suspensa depois de {e.Failures} falhas seguidas. Revise e reative.",
            e.AutomationId, name, null, SuspensionSubject(e.AutomationId)), cancellationToken);

    public Task Handle(UsageLimitReached e, CancellationToken cancellationToken)
        => PublishAsync(e.AutomationId, e.RunId, name => new NotificationDraft(
            NotificationType.UsageLimitReached, "Limite de uso atingido",
            e.ReleaseAtUtc is { } release
                ? $"O Claude Code atingiu o limite de uso. As execuções voltam a rodar às {release:dd/MM HH:mm} UTC."
                : "O Claude Code atingiu o limite de uso. As execuções ficam pausadas até a liberação.",
            e.AutomationId, name, e.RunId), cancellationToken);

    public Task Handle(ActionBlocked e, CancellationToken cancellationToken)
        => PublishAsync(e.AutomationId, e.RunId, name => new NotificationDraft(
            NotificationType.ActionBlocked, "Ação bloqueada por permissão",
            $"\"{name}\" tentou usar {e.Tool}{(e.Target is null ? "" : $" ({e.Target})")} na etapa \"{e.StepKey}\" e a permissão negou.",
            e.AutomationId, name, e.RunId), cancellationToken);

    public Task Handle(ModelSwitched e, CancellationToken cancellationToken)
        => PublishAsync(e.AutomationId, e.RunId, name => new NotificationDraft(
            NotificationType.ModelUnavailable, "Modelo trocado pelo reserva",
            $"\"{name}\": o modelo {e.FromModel} não estava disponível; a etapa \"{e.StepKey}\" rodou com {e.ToModel}.",
            e.AutomationId, name, e.RunId), cancellationToken);

    public Task Handle(MissedRunsDetected e, CancellationToken cancellationToken)
        => PublishAsync(e.AutomationId, null, name => new NotificationDraft(
            NotificationType.MissedRuns, "Execuções perdidas: máquina desligada",
            $"\"{name}\" perdeu {e.ConsecutiveMisses} horários seguidos: esse horário costuma cair com a máquina desligada.",
            e.AutomationId, name, null), cancellationToken);

    public Task Handle(PullRequestOpened e, CancellationToken cancellationToken)
        => PublishAsync(e.AutomationId, e.RunId, name => new NotificationDraft(
            NotificationType.PullRequestOpened, "PR aberto", $"\"{name}\" abriu um PR: {e.Url}", e.AutomationId, name, e.RunId), cancellationToken);

    /// <summary>Orçamento atingido (RN-L05): o evento sai uma vez por automação e período, então a notificação também.</summary>
    public async Task Handle(BudgetReached e, CancellationToken cancellationToken)
    {
        await GuardAsync(async () =>
        {
            var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(e.AutomationId, cancellationToken);
            var name = automation?.Name ?? "Automação removida";
            var message = e.Period == BudgetPeriod.Daily
                ? $"\"{name}\" chegou ao máximo de {automation?.MaxRunsPerDay} execução(ões) por dia. Novas execuções ficam puladas até amanhã."
                : $"\"{name}\" chegou ao custo máximo de US$ {automation?.MaxCostPerMonth:0.00} no mês. Novas execuções ficam puladas até o mês que vem.";

            await _publisher.PublishAsync(new NotificationDraft(
                NotificationType.BudgetReached, "Orçamento atingido", message, e.AutomationId, name, null, $"budget:{e.AutomationId:N}:{e.PeriodKey}"), cancellationToken);
        }, e);
    }

    // ---------- resolução (RN-N04)

    public Task Handle(ApprovalResolved e, CancellationToken cancellationToken)
        => GuardAsync(() => _publisher.ResolveSubjectAsync(ApprovalSubject(e.RunId), cancellationToken), e);

    public async Task Handle(AutomationActivated e, CancellationToken cancellationToken)
        => await GuardAsync(() => _publisher.ResolveSubjectAsync(SuspensionSubject(e.AutomationId), cancellationToken), e);

    /// <summary>Reexecutar a execução que falhou resolve o aviso dela, venha a reexecução da notificação, da tarefa ou da tela de execuções.</summary>
    public async Task Handle(RunQueued e, CancellationToken cancellationToken)
    {
        await GuardAsync(async () =>
        {
            var run = await _unitOfWork.RunRepository.GetByIdAsync(e.RunId, cancellationToken);
            if (run?.RerunOfId is { } original)
                await _publisher.ResolveSubjectAsync(RunSubject(original), cancellationToken);
        }, e);
    }

    // ---------- apoio

    private async Task PublishAsync(Guid automationId, Guid? runId, Func<string, NotificationDraft> draft, CancellationToken cancellationToken)
    {
        await GuardAsync(async () =>
        {
            var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(automationId, cancellationToken);
            await _publisher.PublishAsync(draft(automation?.Name ?? "Automação removida"), cancellationToken);
        }, runId);
    }

    private async Task<string?> ReasonOfAsync(Guid runId, CancellationToken cancellationToken)
        => (await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken))?.Reason;

    private async Task GuardAsync(Func<Task> action, object? context)
    {
        try
        {
            await action();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Falha ao gerar a notificação de {Evento}.", context?.ToString() ?? "evento");
        }
    }
}
