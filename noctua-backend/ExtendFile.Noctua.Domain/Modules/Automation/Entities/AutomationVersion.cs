using ExtendFile.Noctua.BuildingBlocks.Common.Class.Base;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Entities;

/// <summary>
/// Versão imutável de uma automação (RN-A08): cópia completa da definição em JSON, com <c>snapshotSchema</c>.
/// Gerada por <c>Automation.RecordVersion</c>; nunca é alterada depois de criada.
/// </summary>
public class AutomationVersion : Entity<Guid>
{
    public Guid AutomationId { get; private set; }
    public int Number { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public string SnapshotJson { get; private set; } = string.Empty;

    private AutomationVersion() { }

    internal AutomationVersion(Guid automationId, int number, string snapshotJson, DateTime createdAtUtc) : base(Guid.NewGuid())
    {
        AutomationId = automationId;
        Number = number;
        SnapshotJson = snapshotJson;
        CreatedAtUtc = createdAtUtc;
    }
}
