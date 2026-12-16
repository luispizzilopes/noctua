using ExtendFile.Noctua.BuildingBlocks.Common.Interfaces.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ExtendFile.Noctua.Infrastructure.Interceptor;

/// <summary>
/// Recolhe os domain events dos agregados rastreados no início do SaveChanges.
/// A publicação acontece no <see cref="UnitOfWork.UnitOfWork"/> só depois do commit,
/// para que handlers vejam os dados gravados e possam fazer o próprio commit.
/// </summary>
public class DomainEventsPublishInterceptor : SaveChangesInterceptor
{
    private readonly DomainEventsBuffer _buffer;

    public DomainEventsPublishInterceptor(DomainEventsBuffer buffer)
    {
        _buffer = buffer;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        CollectDomainEvents(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        CollectDomainEvents(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        _buffer.Discard();
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _buffer.Discard();
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void CollectDomainEvents(DbContext? dbContext)
    {
        if (dbContext is null)
            return;

        var entitiesWithEvents = dbContext.ChangeTracker
            .Entries<IHasDomainEvent>()
            .Where(e => e.Entity.DomainEvents.Any())
            .Select(e => e.Entity)
            .ToList();

        _buffer.AddRange(entitiesWithEvents.SelectMany(e => e.DomainEvents));
        entitiesWithEvents.ForEach(e => e.ClearDomainEvents());
    }
}
