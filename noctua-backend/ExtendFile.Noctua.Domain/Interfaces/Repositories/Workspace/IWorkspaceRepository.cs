using ExtendFile.Noctua.BuildingBlocks.Pagination;
using WorkspaceAggregate = ExtendFile.Noctua.Domain.Modules.Workspace.Aggregates.Workspace;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Workspace;

public interface IWorkspaceRepository
{
    /// <summary>Rastreado, para alterar ou excluir.</summary>
    Task<WorkspaceAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Sem distinção de maiúsculas. <paramref name="excludeId"/> ignora o próprio espaço numa edição.</summary>
    Task<bool> ExistsByNameAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default);

    Task<bool> ExistsByPathAsync(string canonicalPath, Guid? excludeId = null, CancellationToken cancellationToken = default);

    /// <summary>O espaço de trabalho já cadastrado para o caminho canônico, se houver.</summary>
    Task<WorkspaceAggregate?> GetByPathAsync(string canonicalPath, CancellationToken cancellationToken = default);

    Task AddAsync(WorkspaceAggregate workspace, CancellationToken cancellationToken = default);

    void Remove(WorkspaceAggregate workspace);

    /// <summary>Somente leitura, por nome.</summary>
    Task<PaginedResult<WorkspaceAggregate>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default);
}
