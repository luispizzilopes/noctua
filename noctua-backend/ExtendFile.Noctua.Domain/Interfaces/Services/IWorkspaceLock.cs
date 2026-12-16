namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>Um escritor por espaço de trabalho (RN-L02): a trava dura uma etapa, não a execução inteira.</summary>
public interface IWorkspaceLock
{
    /// <summary>O espaço está livre, ou já é da própria execução.</summary>
    bool IsFree(Guid workspaceId, Guid runId);

    bool TryAcquire(Guid workspaceId, Guid runId);

    void Release(Guid workspaceId, Guid runId);
}
