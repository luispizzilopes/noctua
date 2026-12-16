using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ExtendFile.Noctua.Presentation.Hubs;

/// <summary>
/// Hub só de saída (<c>/hubs/noctua</c>), protegido pelo token local. Os eventos são enviados por
/// <see cref="SignalRRealtimeNotifier"/>; ações do usuário passam pela API REST.
/// </summary>
[Authorize]
public class NoctuaHub : Hub
{
    public const string Route = "/hubs/noctua";

    private readonly HubConnectionTracker _tracker;

    public NoctuaHub(HubConnectionTracker tracker)
    {
        _tracker = tracker;
    }

    public override Task OnConnectedAsync()
    {
        _tracker.Add(Context);
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _tracker.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
