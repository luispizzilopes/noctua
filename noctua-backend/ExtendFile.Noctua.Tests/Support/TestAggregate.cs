using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.BuildingBlocks.Common.Interfaces.Events;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>Agregado mínimo para exercitar a infraestrutura antes de existirem agregados de negócio.</summary>
public class TestAggregate : AggregateRoot<Guid>
{
    public string Name { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }

    private TestAggregate() { }

    public static TestAggregate Create(string name, DateTime createdAt)
    {
        var aggregate = new TestAggregate { Id = Guid.NewGuid(), Name = name, CreatedAt = createdAt };
        aggregate.AddEvent(new TestAggregateCreated(aggregate.Id, name));
        return aggregate;
    }

    public void Rename(string name)
    {
        Name = name;
        AddEvent(new TestAggregateRenamed(Id, name));
    }
}

public record TestAggregateCreated(Guid Id, string Name) : IDomainEvent;

public record TestAggregateRenamed(Guid Id, string Name) : IDomainEvent;
