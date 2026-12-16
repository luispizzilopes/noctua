using ExtendFile.Noctua.Domain.Interfaces.Repositories.Instance;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Settings;

namespace ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

public interface IUnitOfWork
{
    IInstanceSettingsRepository InstanceSettingsRepository { get; }
    IAccessTokenRepository AccessTokenRepository { get; }

    /// <summary>
    /// Grava todas as alterações da operação de uma só vez e, depois do commit,
    /// publica os domain events dos agregados alterados.
    /// </summary>
    Task<int> CommitAsync(CancellationToken cancellationToken = default);
}
