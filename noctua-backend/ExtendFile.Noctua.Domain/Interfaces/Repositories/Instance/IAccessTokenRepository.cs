using ExtendFile.Noctua.Domain.Modules.Instance.Aggregates;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Instance;

public interface IAccessTokenRepository
{
    /// <summary>Token ativo (rastreado, para poder revogá-lo), ou nulo se a instância não foi configurada.</summary>
    Task<AccessToken?> GetActiveAsync(CancellationToken cancellationToken = default);

    Task<bool> ExistsActiveAsync(CancellationToken cancellationToken = default);

    Task AddAsync(AccessToken token, CancellationToken cancellationToken = default);

    /// <summary>Marca todos os tokens, ativos ou revogados, para exclusão no próximo commit.</summary>
    Task<int> RemoveAllAsync(CancellationToken cancellationToken = default);
}
