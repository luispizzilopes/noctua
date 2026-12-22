namespace ExtendFile.Noctua.Domain.Modules.Execution.Enums;

/// <summary>Resposta a um pedido de aprovação (RN-S08, RN-S22 a RN-S25).</summary>
public enum ApprovalDecision
{
    Pending = 1,
    Approved = 2,
    RejectedEnd = 3,
    RejectedRedo = 4,
    Expired = 5,

    /// <summary>O prazo venceu e a política da ligação mandou seguir (RN-S26).</summary>
    AutoApproved = 6
}

public enum ItemRunState
{
    Pending = 1,
    Running = 2,
    Succeeded = 3,
    Failed = 4,

    /// <summary>Passou do máximo de itens da repetição (RN-S18).</summary>
    NotProcessed = 5
}
