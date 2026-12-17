using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;

public enum TaskKind
{
    Card = 1,
    TodoItem = 2
}

/// <summary>
/// Vínculo entre uma execução e a tarefa que a entrega criou (cartão ou item), identificado por uma chave dentro da execução
/// ("run", "step:pesquisa:", "item:2", "approval:..."). É o que torna a entrega idempotente: reprocessar o mesmo evento acha o
/// vínculo e atualiza a tarefa em vez de criar outra (RN-K03).
/// </summary>
public class RunTaskLink : AggregateRoot<Guid>
{
    public Guid RunId { get; private set; }
    public Guid AutomationId { get; private set; }
    public string LinkKey { get; private set; } = string.Empty;
    public TaskKind TaskKind { get; private set; }
    public Guid TaskId { get; private set; }

    /// <summary>O quadro ou a lista em que a tarefa foi criada.</summary>
    public Guid ContainerId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private RunTaskLink() { }

    public static RunTaskLink Create(Guid runId, Guid automationId, string linkKey, TaskKind kind, Guid taskId, Guid containerId, DateTime nowUtc)
        => new()
        {
            Id = Guid.NewGuid(), RunId = runId, AutomationId = automationId, LinkKey = linkKey, TaskKind = kind,
            TaskId = taskId, ContainerId = containerId, CreatedAtUtc = nowUtc
        };
}
