using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Execution;

public interface IRunTaskLinkRepository
{
    /// <summary>Rastreado.</summary>
    Task<RunTaskLink?> FindAsync(Guid runId, string linkKey, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura: os vínculos de uma execução.</summary>
    Task<IReadOnlyList<RunTaskLink>> ListByRunAsync(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura: a tarefa foi criada por alguma execução? (para achar a execução a partir da tarefa)</summary>
    Task<RunTaskLink?> FindByTaskAsync(TaskKind kind, Guid taskId, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura: as execuções ligadas à tarefa (a que a criou e as disparadas a partir dela).</summary>
    Task<IReadOnlyList<RunTaskLink>> ListByTaskAsync(TaskKind kind, Guid taskId, CancellationToken cancellationToken = default);

    Task AddAsync(RunTaskLink link, CancellationToken cancellationToken = default);

    void Remove(RunTaskLink link);
}
