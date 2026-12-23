namespace ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Enums;

public enum AssistantMessageRole
{
    User = 1,
    Assistant = 2
}

/// <summary>Estado de uma proposta do assistente (RN-I16). <c>Applied</c> nunca volta a <c>Pending</c> (RN-I17).</summary>
public enum ProposalState
{
    None = 0,
    Pending = 1,

    /// <summary>Reivindicada por uma confirmação em andamento; só existe enquanto a aplicação roda.</summary>
    Applying = 2,
    Applied = 3,
    Discarded = 4,
    Superseded = 5
}
