namespace ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

public interface IUnitOfWork
{
    /// <summary>
    /// Grava todas as alterações da operação de uma só vez e, depois do commit,
    /// publica os domain events dos agregados alterados.
    /// </summary>
    Task<int> CommitAsync(CancellationToken cancellationToken = default);
}
