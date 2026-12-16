using ExtendFile.Noctua.Domain.Exceptions;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Interceptor;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Infrastructure.UnitOfWork;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private readonly DomainEventsBuffer _domainEvents;
    private readonly IPublisher _publisher;

    public UnitOfWork(AppDbContext context, DomainEventsBuffer domainEvents, IPublisher publisher)
    {
        _context = context;
        _domainEvents = domainEvents;
        _publisher = publisher;
    }

    public async Task<int> CommitAsync(CancellationToken cancellationToken = default)
    {
        int affected;
        try
        {
            affected = await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            var entities = string.Join(", ", ex.Entries.Select(entry => $"{entry.Metadata.ClrType.Name}:{entry.State}"));
            // Descarta o estado obsoleto para que a nova tentativa recarregue do banco.
            _context.ChangeTracker.Clear();
            throw new ConcurrencyConflictException($"O registro foi alterado por outra operação concorrente. Entidades: {entities}", ex);
        }

        foreach (var domainEvent in _domainEvents.Drain())
            await _publisher.Publish(domainEvent, cancellationToken);

        return affected;
    }
}
