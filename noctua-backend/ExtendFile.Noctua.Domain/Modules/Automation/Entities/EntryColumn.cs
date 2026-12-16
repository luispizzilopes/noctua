using ExtendFile.Noctua.Domain.Modules.Shared.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Entities;

/// <summary>Coluna de entrada do quadro de destino para um estado da execução (RN-K08).</summary>
public class EntryColumn
{
    public Guid Id { get; private set; }
    public TaskRunState State { get; private set; }
    public Guid ColumnId { get; private set; }

    private EntryColumn() { }

    internal EntryColumn(TaskRunState state, Guid columnId)
    {
        Id = Guid.NewGuid();
        State = state;
        ColumnId = columnId;
    }
}
