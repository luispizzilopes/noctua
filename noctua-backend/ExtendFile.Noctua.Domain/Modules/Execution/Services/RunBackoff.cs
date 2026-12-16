namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <summary>Espera entre tentativas de uma falha temporária: 1, 2, 4, 8… minutos, no máximo 30 (RN-E06).</summary>
public static class RunBackoff
{
    public static readonly TimeSpan Max = TimeSpan.FromMinutes(30);

    /// <param name="failedAttempts">Quantas tentativas já falharam (1 = a primeira acabou de falhar).</param>
    public static TimeSpan After(int failedAttempts)
    {
        var exponent = Math.Clamp(failedAttempts - 1, 0, 10);
        var wait = TimeSpan.FromMinutes(Math.Pow(2, exponent));
        return wait > Max ? Max : wait;
    }
}
