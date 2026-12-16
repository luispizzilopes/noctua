using ExtendFile.Noctua.Application.Interfaces.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace ExtendFile.Noctua.Presentation.Hubs;

public class SignalRRealtimeNotifier : IRealtimeNotifier
{
    private readonly IHubContext<NoctuaHub> _hubContext;

    public SignalRRealtimeNotifier(IHubContext<NoctuaHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task PublishAsync(string eventName, object payload, CancellationToken cancellationToken = default)
        => _hubContext.Clients.All.SendAsync(eventName, payload, cancellationToken);
}
