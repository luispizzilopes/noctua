using ExtendFile.Noctua.Application.Common;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Application.Modules.Notification.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Notification.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Notification.Enums;
using ExtendFile.Noctua.Domain.Modules.Notification.Services;
using NotificationAggregate = ExtendFile.Noctua.Domain.Modules.Notification.Aggregates.Notification;

namespace ExtendFile.Noctua.Application.Modules.Notification.Services;

/// <summary>
/// O único ponto que transforma um aviso em notificação. Aplica, nesta ordem: a preferência da automação (tipo desligado não gera),
/// o agrupamento de eventos iguais em 1 h (RN-N07), o silêncio da instância e da automação (que só tira o alerta, nunca o
/// registro, RN-N08/N09), a gravação, o aviso às telas conectadas (RN-N10) e, sem nenhuma tela conectada, o alerta do sistema
/// operacional (RN-N11).
/// </summary>
public class NotificationPublisher
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly IInstanceTimeZoneProvider _timeZones;
    private readonly IRealtimeNotifier _realtime;
    private readonly IOsNotifier _osNotifier;

    public NotificationPublisher(
        IUnitOfWork unitOfWork, IClock clock, IInstanceTimeZoneProvider timeZones, IRealtimeNotifier realtime, IOsNotifier osNotifier)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _timeZones = timeZones;
        _realtime = realtime;
        _osNotifier = osNotifier;
    }

    /// <returns>A notificação criada ou atualizada; nulo se a preferência da automação a descartou.</returns>
    public async Task<NotificationAggregate?> PublishAsync(NotificationDraft draft, CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var info = NotificationCatalog.Get(draft.Type);

        var automation = draft.AutomationId is { } id ? await _unitOfWork.AutomationRepository.GetByIdAsync(id, cancellationToken) : null;
        var enabled = automation?.IsNotificationEnabled(draft.Type) ?? (!info.Configurable || info.DefaultEnabled);
        if (!enabled)
            return null;

        // Evento igual da mesma automação dentro de 1 h: só soma ao contador, sem novo alerta (RN-N07).
        if (info.Groupable)
        {
            var group = await _unitOfWork.NotificationRepository.FindGroupableAsync(
                NotificationAggregate.GroupKeyOf(draft.Type, draft.AutomationId), now - NotificationAggregate.GroupingWindow, cancellationToken);
            if (group is not null)
            {
                group.AddOccurrence(draft.Message, now);
                await _unitOfWork.CommitAsync(cancellationToken);
                await _realtime.PublishAsync(RealtimeEvents.NotificationUpdated, NotificationResponse.From(group), cancellationToken);
                return group;
            }
        }

        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        var local = TimeZoneInfo.ConvertTimeFromUtc(now, await _timeZones.GetAsync(cancellationToken));
        var quiet = settings.QuietHours.Contains(TimeOnly.FromDateTime(local));
        var muted = automation?.AreNotificationsMuted(now) ?? false;
        var alert = info.Priority is NotificationPriority.High or NotificationPriority.Medium && !quiet && !muted;

        var notification = NotificationAggregate.Create(draft, alert, now);
        await _unitOfWork.NotificationRepository.AddAsync(notification, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        await _realtime.PublishAsync(RealtimeEvents.NotificationCreated, NotificationResponse.From(notification), cancellationToken);

        if (alert && settings.OsAlertsEnabled && !_realtime.HasConnectedClients)
            await _osNotifier.NotifyAsync(notification.Title, notification.Message, cancellationToken);

        return notification;
    }

    /// <summary>
    /// Resolve as notificações abertas desse assunto: a pendência foi tratada, pela própria notificação ou por outro caminho
    /// (um cartão, outra tela), e elas deixam de oferecer ações (RN-N04).
    /// </summary>
    public async Task ResolveSubjectAsync(string subjectRef, CancellationToken cancellationToken = default)
    {
        var open = await _unitOfWork.NotificationRepository.ListOpenBySubjectAsync(subjectRef, cancellationToken);
        if (open.Count == 0)
            return;

        var now = _clock.UtcNow;
        foreach (var notification in open)
            notification.Resolve(now);

        await _unitOfWork.CommitAsync(cancellationToken);
        foreach (var notification in open)
            await _realtime.PublishAsync(RealtimeEvents.NotificationUpdated, NotificationResponse.From(notification), cancellationToken);
    }
}
