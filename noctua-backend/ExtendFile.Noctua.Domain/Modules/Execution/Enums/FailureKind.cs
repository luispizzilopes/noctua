namespace ExtendFile.Noctua.Domain.Modules.Execution.Enums;

/// <summary>Natureza da falha de uma etapa: temporárias podem ter nova tentativa; as de configuração falham de imediato (RN-E06).</summary>
public enum FailureKind
{
    Temporary = 1,
    Configuration = 2,
    UsageLimit = 3,
    Interrupted = 4,

    /// <summary>A etapa passou do tempo máximo (RN-E05).</summary>
    Timeout = 5,

    /// <summary>O retorno não seguiu o formato pedido, mesmo depois das correções (RN-S13).</summary>
    InvalidOutput = 6,

    /// <summary>Falha que repetir não resolve (ex.: HTTP 403, resposta grande demais), mas que não é de configuração (RN-H06).</summary>
    Permanent = 7
}
