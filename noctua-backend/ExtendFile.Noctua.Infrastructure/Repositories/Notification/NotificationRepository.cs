using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Notification;
using ExtendFile.Noctua.Domain.Modules.Notification.Enums;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using NotificationAggregate = ExtendFile.Noctua.Domain.Modules.Notification.Aggregates.Notification;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Notification;

public class NotificationRepository : INotificationRepository
{
    private readonly AppDbContext _context;

    public NotificationRepository(AppDbContext context)
    {
        _context = context;
    }

    private DbSet<NotificationAggregate> Notifications => _context.Set<NotificationAggregate>();

    public Task<NotificationAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Notifications.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(NotificationAggregate notification, CancellationToken cancellationToken = default)
        => await Notifications.AddAsync(notification, cancellationToken);

    public Task<PaginedResult<NotificationAggregate>> ListAsync(
        NotificationFilter filter, PaginationParams pagination, CancellationToken cancellationToken = default)
    {
        var query = Notifications.AsNoTracking();

        if (filter.Type is { } type)
            query = query.Where(x => x.Type == type);
        if (filter.Priority is { } priority)
            query = query.Where(x => x.Priority == priority);
        if (filter.AutomationId is { } automationId)
            query = query.Where(x => x.AutomationId == automationId);
        if (filter.Read is { } read)
            query = read ? query.Where(x => x.ReadAtUtc != null) : query.Where(x => x.ReadAtUtc == null);

        return query.OrderByDescending(x => x.LastAtUtc).ThenByDescending(x => x.Id).ToPaginedResultAsync(pagination, cancellationToken);
    }

    public Task<int> CountUnreadAsync(CancellationToken cancellationToken = default)
        => Notifications.CountAsync(x => x.ReadAtUtc == null, cancellationToken);

    public Task<NotificationAggregate?> FindGroupableAsync(string groupKey, DateTime notBeforeUtc, CancellationToken cancellationToken = default)
        => Notifications
            .Where(x => x.GroupKey == groupKey && x.ReadAtUtc == null && x.ResolvedAtUtc == null && x.FirstAtUtc > notBeforeUtc)
            .OrderByDescending(x => x.LastAtUtc).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<NotificationAggregate>> ListUnreadAsync(CancellationToken cancellationToken = default)
        => await Notifications.Where(x => x.ReadAtUtc == null).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<NotificationAggregate>> ListAllAsync(CancellationToken cancellationToken = default)
        => await Notifications.ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<NotificationAggregate>> ListOpenBySubjectAsync(string subjectRef, CancellationToken cancellationToken = default)
        => await Notifications.Where(x => x.SubjectRef == subjectRef && x.ResolvedAtUtc == null).ToListAsync(cancellationToken);

    public Task<bool> AnyBySubjectAsync(string subjectRef, CancellationToken cancellationToken = default)
        => Notifications.AsNoTracking().AnyAsync(x => x.SubjectRef == subjectRef, cancellationToken);

    public async Task<IReadOnlyList<NotificationAggregate>> ListExpiredAsync(
        DateTime lastEventBeforeUtc, IReadOnlyCollection<NotificationType> keepWhileOpen, int take, CancellationToken cancellationToken = default)
        => await Notifications
            .Where(x => x.LastAtUtc < lastEventBeforeUtc && !(x.ResolvedAtUtc == null && keepWhileOpen.Contains(x.Type)))
            .OrderBy(x => x.LastAtUtc).Take(take).ToListAsync(cancellationToken);

    public void Remove(NotificationAggregate notification) => Notifications.Remove(notification);

    public async Task<IReadOnlyList<NotificationAggregate>> ListCreatedBetweenAsync(DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default)
        => await Notifications.AsNoTracking()
            .Where(x => x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < toUtc
                        && x.Type != NotificationType.QuietSummary && x.Type != NotificationType.DailySummary)
            .OrderBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
}
