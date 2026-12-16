namespace ExtendFile.Noctua.Domain.Exceptions;

/// <summary>
/// Falha técnica de concorrência otimista. Não é erro de negócio: o
/// RetryOnConcurrencyBehavior repete a operação e, esgotadas as tentativas, devolve 409.
/// </summary>
public class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException(string message, Exception innerException) : base(message, innerException) { }
}
