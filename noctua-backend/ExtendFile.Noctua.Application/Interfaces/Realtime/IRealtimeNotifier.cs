namespace ExtendFile.Noctua.Application.Interfaces.Realtime;

/// <summary>
/// Empurra eventos para a interface conectada ao hub <c>/hubs/noctua</c>.
/// O hub é só de saída: ações do usuário sempre passam pela API REST.
/// </summary>
public interface IRealtimeNotifier
{
    /// <summary>Há alguma tela conectada ao hub agora? Sem nenhuma, os alertas importantes vão para o sistema operacional (RN-N11).</summary>
    bool HasConnectedClients { get; }

    Task PublishAsync(string eventName, object payload, CancellationToken cancellationToken = default);

    /// <summary>
    /// Derruba todas as conexões abertas. Usado quando o token de acesso é trocado: quem
    /// conectou com o token antigo precisa reconectar com o novo.
    /// </summary>
    Task DisconnectAllAsync(CancellationToken cancellationToken = default);
}
