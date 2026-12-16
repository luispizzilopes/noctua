using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Infrastructure.Services.Execution;

public class InMemoryWorkspaceLock : IWorkspaceLock
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, Guid> _owners = [];

    public bool IsFree(Guid workspaceId, Guid runId)
    {
        lock (_gate)
            return !_owners.TryGetValue(workspaceId, out var owner) || owner == runId;
    }

    public bool TryAcquire(Guid workspaceId, Guid runId)
    {
        lock (_gate)
        {
            if (_owners.TryGetValue(workspaceId, out var owner))
                return owner == runId;

            _owners[workspaceId] = runId;
            return true;
        }
    }

    public void Release(Guid workspaceId, Guid runId)
    {
        lock (_gate)
        {
            if (_owners.TryGetValue(workspaceId, out var owner) && owner == runId)
                _owners.Remove(workspaceId);
        }
    }
}
