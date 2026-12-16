using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

namespace ExtendFile.Noctua.Presentation.Hubs;

/// <summary>
/// Conexões abertas no hub. Uma conexão só pode ser derrubada pelo seu próprio contexto,
/// por isso eles ficam guardados aqui.
/// </summary>
public class HubConnectionTracker
{
    private readonly ConcurrentDictionary<string, HubCallerContext> _connections = new();

    public int Count => _connections.Count;

    public void Add(HubCallerContext context) => _connections[context.ConnectionId] = context;

    public void Remove(string connectionId) => _connections.TryRemove(connectionId, out _);

    public void AbortAll()
    {
        foreach (var connection in _connections.Values)
            connection.Abort();
    }
}
