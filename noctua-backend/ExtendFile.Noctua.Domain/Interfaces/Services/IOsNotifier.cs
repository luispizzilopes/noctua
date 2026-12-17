namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>
/// Alerta nativo do sistema operacional da própria máquina (RN-N11). Nada sai da máquina: é só o aviso local do macOS ou do Linux.
/// Falha em exibir o alerta nunca é erro de quem chama.
/// </summary>
public interface IOsNotifier
{
    Task NotifyAsync(string title, string message, CancellationToken cancellationToken = default);
}
