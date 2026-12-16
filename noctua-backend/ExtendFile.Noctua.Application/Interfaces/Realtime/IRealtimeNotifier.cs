namespace ExtendFile.Noctua.Application.Interfaces.Realtime;

/// <summary>
/// Empurra eventos para a interface conectada ao hub <c>/hubs/noctua</c>.
/// O hub é só de saída: ações do usuário sempre passam pela API REST.
/// </summary>
public interface IRealtimeNotifier
{
    Task PublishAsync(string eventName, object payload, CancellationToken cancellationToken = default);

    /// <summary>
    /// Derruba todas as conexões abertas. Usado quando o token de acesso é trocado: quem
    /// conectou com o token antigo precisa reconectar com o novo.
    /// </summary>
    Task DisconnectAllAsync(CancellationToken cancellationToken = default);
}
