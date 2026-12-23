using ErrorOr;
using ExtendFile.Noctua.Application.Common;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Application.Modules.Automation.Commands.ResumeAutomation;
using ExtendFile.Noctua.Application.Modules.Callback.Commands;
using ExtendFile.Noctua.Application.Modules.Callback.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ApproveStep;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RejectStep;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RerunRun;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Notification.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Notification.Constants;
using ExtendFile.Noctua.Domain.Modules.Notification.Enums;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Notification.Commands;

public record MarkNotificationReadCommand(Guid Id) : IRequest<ErrorOr<NotificationResponse>>;

public record MarkAllNotificationsReadCommand : IRequest<ErrorOr<UnreadCountResponse>>;

/// <summary>Exclui uma notificação da central (RN-N13). Não mexe no que ela avisava: a aprovação, a execução e a automação continuam como estão.</summary>
public record DeleteNotificationCommand(Guid Id) : IRequest<ErrorOr<UnreadCountResponse>>;

/// <summary>Exclui todas as notificações da central, sem olhar filtros (RN-N13).</summary>
public record DeleteAllNotificationsCommand : IRequest<ErrorOr<UnreadCountResponse>>;

public record UpdateNotificationPreferencesCommand(Guid AutomationId, UpdateNotificationPreferencesRequest Request) : IRequest<ErrorOr<NotificationSettingsResponse>>;

public record MuteAutomationNotificationsCommand(Guid AutomationId, MuteNotificationsRequest Request) : IRequest<ErrorOr<NotificationSettingsResponse>>;

/// <summary>Executa a ação da notificação pelas mesmas regras da ação feita em outra tela e a resolve (RN-N04).</summary>
public record ResolveNotificationActionCommand(Guid Id, NotificationAction Action, ResolveActionRequest Request) : IRequest<ErrorOr<NotificationResponse>>;

public class MuteAutomationNotificationsCommandValidator : AbstractValidator<MuteAutomationNotificationsCommand>
{
    public MuteAutomationNotificationsCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Informe por quanto tempo silenciar.");
        RuleFor(x => x.Request.Mode).IsInEnum().WithMessage("Escolha 1 hora, 1 dia, até reativar, ou desligue o silêncio.")
            .When(x => x.Request is not null);
    }
}

public class UpdateNotificationPreferencesCommandValidator : AbstractValidator<UpdateNotificationPreferencesCommand>
{
    public UpdateNotificationPreferencesCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Informe as preferências.");
        RuleFor(x => x.Request.Preferences).NotNull().WithMessage("Informe as preferências.").When(x => x.Request is not null);
    }
}

public class NotificationCommandHandlers :
    IRequestHandler<MarkNotificationReadCommand, ErrorOr<NotificationResponse>>,
    IRequestHandler<MarkAllNotificationsReadCommand, ErrorOr<UnreadCountResponse>>,
    IRequestHandler<DeleteNotificationCommand, ErrorOr<UnreadCountResponse>>,
    IRequestHandler<DeleteAllNotificationsCommand, ErrorOr<UnreadCountResponse>>,
    IRequestHandler<UpdateNotificationPreferencesCommand, ErrorOr<NotificationSettingsResponse>>,
    IRequestHandler<MuteAutomationNotificationsCommand, ErrorOr<NotificationSettingsResponse>>,
    IRequestHandler<ResolveNotificationActionCommand, ErrorOr<NotificationResponse>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly IRealtimeNotifier _realtime;
    private readonly IMediator _mediator;

    public NotificationCommandHandlers(IUnitOfWork unitOfWork, IClock clock, IRealtimeNotifier realtime, IMediator mediator)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _realtime = realtime;
        _mediator = mediator;
    }

    // ---------- lidas (RN-N03)

    public async Task<ErrorOr<NotificationResponse>> Handle(MarkNotificationReadCommand command, CancellationToken cancellationToken)
    {
        var notification = await _unitOfWork.NotificationRepository.GetByIdAsync(command.Id, cancellationToken);
        if (notification is null)
            return NotificationErrors.NotFound;

        notification.MarkRead(_clock.UtcNow);
        await _unitOfWork.CommitAsync(cancellationToken);
        await PublishReadAsync([notification.Id], all: false, cancellationToken);
        return NotificationResponse.From(notification);
    }

    public async Task<ErrorOr<UnreadCountResponse>> Handle(MarkAllNotificationsReadCommand command, CancellationToken cancellationToken)
    {
        var unread = await _unitOfWork.NotificationRepository.ListUnreadAsync(cancellationToken);
        var now = _clock.UtcNow;
        foreach (var notification in unread)
            notification.MarkRead(now);

        await _unitOfWork.CommitAsync(cancellationToken);
        await PublishReadAsync(unread.Select(n => n.Id).ToList(), all: true, cancellationToken);
        return new UnreadCountResponse(0);
    }

    /// <summary>Avisa as telas conectadas: lidas (as informadas, ou todas) e o contador atual (RN-N03).</summary>
    private async Task PublishReadAsync(IReadOnlyList<Guid> ids, bool all, CancellationToken cancellationToken)
        => await _realtime.PublishAsync(
            RealtimeEvents.NotificationsRead,
            new { Ids = ids, All = all, Unread = await _unitOfWork.NotificationRepository.CountUnreadAsync(cancellationToken) },
            cancellationToken);

    // ---------- exclusão (RN-N13)

    public async Task<ErrorOr<UnreadCountResponse>> Handle(DeleteNotificationCommand command, CancellationToken cancellationToken)
    {
        var notification = await _unitOfWork.NotificationRepository.GetByIdAsync(command.Id, cancellationToken);
        if (notification is null)
            return NotificationErrors.NotFound;

        _unitOfWork.NotificationRepository.Remove(notification);
        await _unitOfWork.CommitAsync(cancellationToken);
        return await PublishDeletedAsync([command.Id], all: false, cancellationToken);
    }

    public async Task<ErrorOr<UnreadCountResponse>> Handle(DeleteAllNotificationsCommand command, CancellationToken cancellationToken)
    {
        var everything = await _unitOfWork.NotificationRepository.ListAllAsync(cancellationToken);
        foreach (var notification in everything)
            _unitOfWork.NotificationRepository.Remove(notification);

        await _unitOfWork.CommitAsync(cancellationToken);
        return await PublishDeletedAsync(everything.Select(n => n.Id).ToList(), all: true, cancellationToken);
    }

    /// <summary>Avisa as telas conectadas: as excluídas (ou todas) e o contador atual.</summary>
    private async Task<UnreadCountResponse> PublishDeletedAsync(IReadOnlyList<Guid> ids, bool all, CancellationToken cancellationToken)
    {
        var unread = await _unitOfWork.NotificationRepository.CountUnreadAsync(cancellationToken);
        await _realtime.PublishAsync(RealtimeEvents.NotificationsDeleted, new { Ids = ids, All = all, Unread = unread }, cancellationToken);
        return new UnreadCountResponse(unread);
    }

    // ---------- preferências e silêncio por automação (RN-N06, RN-N09)

    public async Task<ErrorOr<NotificationSettingsResponse>> Handle(UpdateNotificationPreferencesCommand command, CancellationToken cancellationToken)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(command.AutomationId, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var now = _clock.UtcNow;
        var updated = automation.SetNotificationPreferences(command.Request.Preferences, now);
        if (updated.IsError)
            return updated.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return NotificationSettingsResponse.From(automation, now);
    }

    public async Task<ErrorOr<NotificationSettingsResponse>> Handle(MuteAutomationNotificationsCommand command, CancellationToken cancellationToken)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(command.AutomationId, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var now = _clock.UtcNow;
        automation.MuteNotifications(command.Request.Mode, now);
        await _unitOfWork.CommitAsync(cancellationToken);
        return NotificationSettingsResponse.From(automation, now);
    }

    // ---------- ações (RN-N04)

    public async Task<ErrorOr<NotificationResponse>> Handle(ResolveNotificationActionCommand command, CancellationToken cancellationToken)
    {
        var notification = await _unitOfWork.NotificationRepository.GetByIdAsync(command.Id, cancellationToken);
        if (notification is null)
            return NotificationErrors.NotFound;

        if (command.Action is NotificationAction.OpenSettings or NotificationAction.GrantPermission)
            return NotificationErrors.NavigationOnly;

        var allowed = notification.EnsureCanAct(command.Action);
        if (allowed.IsError)
            return allowed.Errors;

        // As regras de cada ação são as da própria ação: a notificação só a dispara.
        var result = await DispatchAsync(notification, command, cancellationToken);
        if (result.IsError)
            return result.Errors;

        // O comando acima pode ter resolvido a notificação por evento; recarrega o estado antes de marcar.
        var current = await _unitOfWork.NotificationRepository.GetByIdAsync(command.Id, cancellationToken) ?? notification;
        current.Resolve(_clock.UtcNow);
        await _unitOfWork.CommitAsync(cancellationToken);
        await _realtime.PublishAsync(RealtimeEvents.NotificationUpdated, NotificationResponse.From(current), cancellationToken);
        return NotificationResponse.From(current);
    }

    private async Task<ErrorOr<Success>> DispatchAsync(
        Domain.Modules.Notification.Aggregates.Notification notification, ResolveNotificationActionCommand command, CancellationToken cancellationToken)
    {
        switch (command.Action)
        {
            case NotificationAction.Approve or NotificationAction.Reject or NotificationAction.Rerun:
                if (notification.RunId is not { } runId)
                    return NotificationErrors.NoRun;

                var run = command.Action switch
                {
                    NotificationAction.Approve => await _mediator.Send(new ApproveStepCommand(runId, new ApproveRequest()), cancellationToken),
                    NotificationAction.Reject => await _mediator.Send(
                        new RejectStepCommand(runId, new RejectRequest(command.Request?.RejectMode ?? RejectMode.End, command.Request?.Comment)), cancellationToken),
                    _ => await _mediator.Send(new RerunRunCommand(runId, new RerunRequest()), cancellationToken)
                };
                return run.IsError ? run.Errors : Result.Success;

            case NotificationAction.ExtendCallback:
                if (notification.RunId is not { } callbackRun)
                    return NotificationErrors.NoRun;
                // O padrão da ação na notificação é mais 24 h; prazos diferentes a tela da execução permite (RN-H32).
                var extended = await _mediator.Send(new ExtendCallbackCommand(callbackRun, new ExtendCallbackRequest(24 * 60)), cancellationToken);
                return extended.IsError ? extended.Errors : Result.Success;

            case NotificationAction.Reactivate:
                if (notification.AutomationId is not { } toResume)
                    return NotificationErrors.NoAutomation;
                var resumed = await _mediator.Send(new ResumeAutomationCommand(toResume), cancellationToken);
                return resumed.IsError ? resumed.Errors : Result.Success;

            case NotificationAction.RunNow:
                if (notification.AutomationId is not { } toRun)
                    return NotificationErrors.NoAutomation;
                var started = await _mediator.Send(new RunNowCommand(toRun, new RunAutomationRequest()), cancellationToken);
                return started.IsError ? started.Errors : Result.Success;

            default:
                return NotificationErrors.ActionNotAvailable;
        }
    }
}
