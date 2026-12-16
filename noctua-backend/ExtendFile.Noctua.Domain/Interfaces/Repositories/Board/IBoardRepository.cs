using ExtendFile.Noctua.BuildingBlocks.Pagination;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Board;

public interface IBoardRepository
{
    /// <summary>Rastreado, com as colunas, para alterar ou excluir.</summary>
    Task<BoardAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Rastreado, com as colunas, pelo nome (sem distinção de maiúsculas).</summary>
    Task<BoardAggregate?> GetByNameAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Sem distinção de maiúsculas. <paramref name="excludeId"/> ignora o próprio quadro numa edição.</summary>
    Task<bool> ExistsByNameAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default);

    Task AddAsync(BoardAggregate board, CancellationToken cancellationToken = default);

    void Remove(BoardAggregate board);

    /// <summary>Somente leitura, com as colunas, por nome.</summary>
    Task<PaginedResult<BoardAggregate>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default);
}
