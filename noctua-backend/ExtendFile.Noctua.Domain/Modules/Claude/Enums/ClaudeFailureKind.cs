namespace ExtendFile.Noctua.Domain.Modules.Claude.Enums;

public enum ClaudeFailureKind
{
    // ---- Configuração: tentar de novo não adianta (RN-E06)
    CliNotFound = 1,
    NotAuthenticated = 2,
    ModelNotFound = 3,
    InvalidArguments = 4,
    InsufficientCredit = 5,
    MaxTurnsReached = 6,

    // ---- Temporárias: vale esperar e tentar de novo (RN-E06)
    UsageLimit = 20,
    RateLimited = 21,
    Network = 22,
    ModelUnavailable = 23,

    // ---- Nem uma coisa nem outra
    Timeout = 40,
    Cancelled = 41,

    /// <summary>Não reconhecida: tratada como temporária, mas com uma única nova tentativa.</summary>
    Unknown = 99
}
