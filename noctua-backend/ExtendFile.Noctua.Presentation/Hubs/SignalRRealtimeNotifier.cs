using ExtendFile.Noctua.Application.Interfaces.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace ExtendFile.Noctua.Presentation.Hubs;

public class SignalRRealtimeNotifier : IRealtimeNotifier
{
    private readonly IHubContext<NoctuaHub> _hubContext;
    private readonly HubConnectionTracker _tracker;

    public SignalRRealtimeNotifier(IHubContext<NoctuaHub> hubContext, HubConnectionTracker tracker)
    {
        _hubContext = hubContext;
        _tracker = tracker;
    }

    public bool HasConnectedClients => _tracker.Count > 0;

    public Task PublishAsync(string eventName, object payload, CancellationToken cancellationToken = default)
        => _hubContext.Clients.All.SendAsync(eventName, payload, cancellationToken);

    public Task DisconnectAllAsync(CancellationToken cancellationToken = default)
    {
        _tracker.AbortAll();
        return Task.CompletedTask;
    }
}
