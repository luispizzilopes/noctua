using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Modules.Notification.Enums;
using NotificationAggregate = ExtendFile.Noctua.Domain.Modules.Notification.Aggregates.Notification;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Notification;

/// <param name="Read">Nulo: todas; verdadeiro: só lidas; falso: só não lidas.</param>
public sealed record NotificationFilter(
    NotificationType? Type = null, NotificationPriority? Priority = null, Guid? AutomationId = null, bool? Read = null);

public interface INotificationRepository
{
    /// <summary>Rastreada.</summary>
    Task<NotificationAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(NotificationAggregate notification, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura, da mais recente (último evento) para a mais antiga.</summary>
    Task<PaginedResult<NotificationAggregate>> ListAsync(NotificationFilter filter, PaginationParams pagination, CancellationToken cancellationToken = default);

    Task<int> CountUnreadAsync(CancellationToken cancellationToken = default);

    /// <summary>Rastreada: a notificação aberta e não lida mais recente do grupo cujo primeiro evento ainda está na janela de agrupamento.</summary>
    Task<NotificationAggregate?> FindGroupableAsync(string groupKey, DateTime notBeforeUtc, CancellationToken cancellationToken = default);

    /// <summary>Rastreadas: as não lidas (para marcar todas).</summary>
    Task<IReadOnlyList<NotificationAggregate>> ListUnreadAsync(CancellationToken cancellationToken = default);

    /// <summary>Rastreadas: todas (para excluir tudo, RN-N13).</summary>
    Task<IReadOnlyList<NotificationAggregate>> ListAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Rastreadas: as abertas (não resolvidas) com esse assunto (RN-N04).</summary>
    Task<IReadOnlyList<NotificationAggregate>> ListOpenBySubjectAsync(string subjectRef, CancellationToken cancellationToken = default);

    /// <summary>Alguma notificação com esse assunto, resolvida ou não (evita gerar o mesmo resumo duas vezes).</summary>
    Task<bool> AnyBySubjectAsync(string subjectRef, CancellationToken cancellationToken = default);

    /// <summary>
    /// Rastreadas: as antigas para apagar (RN-N05). As dos tipos em <paramref name="keepWhileOpen"/> que ainda não foram
    /// resolvidas ficam: a pendência delas continua existindo.
    /// </summary>
    Task<IReadOnlyList<NotificationAggregate>> ListExpiredAsync(
        DateTime lastEventBeforeUtc, IReadOnlyCollection<NotificationType> keepWhileOpen, int take, CancellationToken cancellationToken = default);

    void Remove(NotificationAggregate notification);

    /// <summary>Somente leitura: as criadas no período, sem os próprios resumos.</summary>
    Task<IReadOnlyList<NotificationAggregate>> ListCreatedBetweenAsync(DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default);
}
