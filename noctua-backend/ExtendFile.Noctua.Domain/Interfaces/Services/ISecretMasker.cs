namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>
/// Esconde valores de segredos em qualquer texto que vá para log, resultado, tarefa ou notificação (RN-P10).
/// Uma instância guarda os valores já decifrados em memória; crie uma por execução com
/// <see cref="ISecretMaskerFactory"/> e descarte-a no fim.
/// </summary>
public interface ISecretMasker
{
    public const string Replacement = "••••";

    string Mask(string? text);
}

public interface ISecretMaskerFactory
{
    /// <summary>Carrega os valores atuais do cofre. Segredos ilegíveis são ignorados.</summary>
    Task<ISecretMasker> CreateAsync(CancellationToken cancellationToken = default);
}
