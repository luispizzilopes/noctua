using ExtendFile.Noctua.Application.Common;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.EventHandlers;

/// <summary>Avisa a interface de cada consulta de polling, depois do commit: a lista da tela da execução cresce sem recarregar (RN-H24).</summary>
public class PollAttemptRecordedEventHandler : INotificationHandler<PollAttemptRecorded>
{
    private readonly IRealtimeNotifier _realtime;

    public PollAttemptRecordedEventHandler(IRealtimeNotifier realtime)
    {
        _realtime = realtime;
    }

    public Task Handle(PollAttemptRecorded notification, CancellationToken cancellationToken)
        => _realtime.PublishAsync(
            RealtimeEvents.PollAttempt,
            new
            {
                notification.RunId,
                notification.AutomationId,
                notification.StepKey,
                notification.StepRunId,
                notification.Number,
                notification.HttpStatus,
                Result = notification.Result.ToString(),
                notification.NextPollAtUtc
            },
            cancellationToken);
}
