using ExtendFile.Noctua.BuildingBlocks.Common.Interfaces.Events;

namespace ExtendFile.Noctua.Infrastructure.Interceptor;

/// <summary>
/// Eventos coletados durante o SaveChanges, aguardando o commit para serem publicados.
/// Um por escopo (requisição ou execução de job).
/// </summary>
public class DomainEventsBuffer
{
    private readonly List<IDomainEvent> _pending = new();

    public void AddRange(IEnumerable<IDomainEvent> events) => _pending.AddRange(events);

    public IReadOnlyList<IDomainEvent> Drain()
    {
        var events = _pending.ToList();
        _pending.Clear();
        return events;
    }

    public void Discard() => _pending.Clear();
}
