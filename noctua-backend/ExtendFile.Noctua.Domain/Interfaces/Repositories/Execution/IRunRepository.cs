using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using RunAggregate = ExtendFile.Noctua.Domain.Modules.Execution.Aggregates.Run;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Execution;

/// <param name="From">Início do período, comparado ao horário real (início; sem início, a criação).</param>
/// <param name="To">Fim do período (exclusivo).</param>
/// <param name="Tag">Etiqueta da automação.</param>
public sealed record RunFilter(
    Guid? AutomationId = null, RunState? State = null, DateTime? From = null, DateTime? To = null, string? Tag = null);

public interface IRunRepository
{
    /// <summary>Rastreada, com as passagens pelas etapas.</summary>
    Task<RunAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(RunAggregate run, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura, da mais recente para a mais antiga.</summary>
    Task<PaginedResult<RunAggregate>> ListAsync(RunFilter filter, PaginationParams pagination, CancellationToken cancellationToken = default);

    /// <summary>Rastreadas: as execuções não finais da automação (opcionalmente só as que não são de teste).</summary>
    Task<IReadOnlyList<RunAggregate>> ListActiveByAutomationAsync(Guid automationId, bool includeTests, CancellationToken cancellationToken = default);

    /// <summary>Rastreadas, em ordem de criação.</summary>
    Task<IReadOnlyList<RunAggregate>> ListByStateAsync(RunState state, CancellationToken cancellationToken = default);

    /// <summary>Rastreadas: Aguardando com o horário de retomada já vencido.</summary>
    Task<IReadOnlyList<RunAggregate>> ListWaitingDueAsync(DateTime nowUtc, CancellationToken cancellationToken = default);

    /// <summary>As últimas execuções que contam para a suspensão por falhas (RN-E07), da mais recente à mais antiga; testes ficam de fora.</summary>
    Task<IReadOnlyList<RunState>> GetRecentOutcomesAsync(Guid automationId, int count, CancellationToken cancellationToken = default);

    /// <summary>Rastreadas: execuções que terminaram (qualquer estado final) a partir do instante dado, para reprocessar entregas faltantes.</summary>
    Task<IReadOnlyList<RunAggregate>> ListFinishedSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken = default);

    Task<int> CountByStateAsync(RunState state, CancellationToken cancellationToken = default);
}
