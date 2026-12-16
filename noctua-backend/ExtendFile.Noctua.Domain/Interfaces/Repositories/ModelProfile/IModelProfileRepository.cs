using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ModelProfileAggregate = ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates.ModelProfile;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.ModelProfile;

public interface IModelProfileRepository
{
    /// <summary>Rastreado, para alterar ou excluir.</summary>
    Task<ModelProfileAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Rastreado, pelo nome (sem distinção de maiúsculas).</summary>
    Task<ModelProfileAggregate?> GetByNameAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Sem distinção de maiúsculas. <paramref name="excludeId"/> ignora o próprio perfil numa edição.</summary>
    Task<bool> ExistsByNameAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default);

    Task AddAsync(ModelProfileAggregate profile, CancellationToken cancellationToken = default);

    void Remove(ModelProfileAggregate profile);

    /// <summary>Somente leitura, por nome.</summary>
    Task<PaginedResult<ModelProfileAggregate>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default);
}
