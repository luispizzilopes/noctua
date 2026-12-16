using ExtendFile.Noctua.BuildingBlocks.Pagination;
using SecretAggregate = ExtendFile.Noctua.Domain.Modules.Secret.Aggregates.Secret;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Secret;

public interface ISecretRepository
{
    /// <summary>Rastreado, para alterar ou excluir.</summary>
    Task<SecretAggregate?> GetByNameAsync(string name, CancellationToken cancellationToken = default);

    Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura; nomes inexistentes simplesmente não voltam.</summary>
    Task<IReadOnlyList<SecretAggregate>> GetByNamesAsync(IReadOnlyCollection<string> names, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura, todos os segredos (usado para montar o mascaramento).</summary>
    Task<IReadOnlyList<SecretAggregate>> GetAllAsync(CancellationToken cancellationToken = default);

    Task AddAsync(SecretAggregate secret, CancellationToken cancellationToken = default);

    void Remove(SecretAggregate secret);

    /// <summary>Somente leitura, por nome.</summary>
    Task<PaginedResult<SecretAggregate>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default);
}
