using System.Collections.Concurrent;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Infrastructure.Services.Execution;

public class RunCancellationRegistry : IRunCancellationRegistry
{
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _sources = new();

    public CancellationToken Register(Guid runId, CancellationToken parent)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(parent);
        if (_sources.TryRemove(runId, out var previous))
            previous.Dispose();

        _sources[runId] = source;
        return source.Token;
    }

    public bool Cancel(Guid runId)
    {
        if (!_sources.TryGetValue(runId, out var source))
            return false;

        try
        {
            source.Cancel();
        }
        catch (ObjectDisposedException)
        {
            return false;
        }

        return true;
    }

    public void Unregister(Guid runId)
    {
        if (_sources.TryRemove(runId, out var source))
            source.Dispose();
    }
}
