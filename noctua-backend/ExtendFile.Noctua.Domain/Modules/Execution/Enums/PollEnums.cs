namespace ExtendFile.Noctua.Domain.Modules.Execution.Enums;

/// <summary>Por que uma execução está Aguardando (só para exibição e para o job escolher o que retomar).</summary>
public enum WaitReason
{
    /// <summary>Atraso entre etapas, horário de início ou espera de nova tentativa.</summary>
    Delay = 1,
    Approval = 2,

    /// <summary>Entre duas consultas de uma etapa de polling (RN-H23).</summary>
    Polling = 3,

    /// <summary>Esperando o serviço chamar de volta o endereço de uma etapa HTTP com callback (RN-H32).</summary>
    Callback = 4
}

public enum PollPhase
{
    Initial = 1,
    Polling = 2
}

/// <summary>O que a avaliação de uma consulta decidiu (RN-H24).</summary>
public enum PollAttemptResult
{
    NoDecision = 1,
    Success = 2,
    Failure = 3,
    Error = 4
}

/// <summary>Em que pé está a espera de um callback (RN-H30, RN-H38).</summary>
public enum CallbackStatus
{
    Pending = 1,
    Consumed = 2,
    Expired = 3,
    Cancelled = 4
}
