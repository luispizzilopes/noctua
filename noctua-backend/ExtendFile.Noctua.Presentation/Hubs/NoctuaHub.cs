using Microsoft.AspNetCore.SignalR;

namespace ExtendFile.Noctua.Presentation.Hubs;

/// <summary>
/// Hub só de saída (<c>/hubs/noctua</c>). Os eventos são enviados por
/// <see cref="SignalRRealtimeNotifier"/>; ações do usuário passam pela API REST.
/// </summary>
public class NoctuaHub : Hub
{
    public const string Route = "/hubs/noctua";
}
