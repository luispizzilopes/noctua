using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using RunAggregate = ExtendFile.Noctua.Domain.Modules.Execution.Aggregates.Run;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Execution;

/// <param name="From">Início do período, comparado ao horário real (início; sem início, a criação).</param>
/// <param name="To">Fim do período (exclusivo).</param>
/// <param name="Tag">Etiqueta da automação.</param>
/// <param name="FolderId">Pasta da automação (RN-A22); com <paramref name="IncludeSubfolders"/>, também as subpastas.</param>
public sealed record RunFilter(
    Guid? AutomationId = null, RunState? State = null, DateTime? From = null, DateTime? To = null, string? Tag = null,
    Guid? FolderId = null, bool IncludeSubfolders = true);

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

    /// <summary>Os ids das esperas de polling cuja próxima consulta já venceu (RN-H23); consulta indexada por <c>(WaitReason, ResumeAtUtc)</c>.</summary>
    Task<IReadOnlyList<Guid>> ListPollDueIdsAsync(DateTime nowUtc, CancellationToken cancellationToken = default);

    /// <summary>
    /// Rastreada: a execução que tem uma espera de callback com o hash do token, ou nula (RN-H36). O hash é único; quem chama não distingue
    /// "inexistente" de "já consumida", e nunca recebe o token.
    /// </summary>
    Task<RunAggregate?> GetByCallbackTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    /// <summary>Os ids das execuções esperando callback cujo prazo vence até <paramref name="upToUtc"/> (para vencer e avisar, RN-H32, RN-H43).</summary>
    Task<IReadOnlyList<Guid>> ListCallbackWaitingIdsAsync(DateTime upToUtc, CancellationToken cancellationToken = default);

    /// <summary>As últimas execuções que contam para a suspensão por falhas (RN-E07), da mais recente à mais antiga; testes ficam de fora.</summary>
    Task<IReadOnlyList<RunState>> GetRecentOutcomesAsync(Guid automationId, int count, CancellationToken cancellationToken = default);

    /// <summary>Rastreadas: execuções que terminaram (qualquer estado final) a partir do instante dado, para reprocessar entregas faltantes.</summary>
    Task<IReadOnlyList<RunAggregate>> ListFinishedSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken = default);

    /// <summary>Quantas execuções contam para o máximo diário: não de teste e não Puladas, com horário previsto no período (RN-L05).</summary>
    Task<int> CountForBudgetAsync(Guid automationId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default);

    /// <summary>Custo estimado acumulado pelas etapas das execuções não de teste da automação com horário previsto no período (RN-L05).</summary>
    Task<decimal> SumCostAsync(Guid automationId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura, com as etapas: execuções que terminaram (ou começaram, se ainda não terminaram) a partir do instante dado. Alimenta consumo e painel.</summary>
    Task<IReadOnlyList<RunAggregate>> ListSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken = default);

    /// <summary>Rastreadas: execuções finais terminadas antes do instante dado cujo log ainda não foi apagado, as mais antigas primeiro (RN-E11).</summary>
    Task<IReadOnlyList<RunAggregate>> ListPurgeableAsync(DateTime finishedBeforeUtc, int take, CancellationToken cancellationToken = default);

    /// <summary>Dos ids dados, os de execuções que ainda não terminaram (ou que não existem mais não entram).</summary>
    Task<IReadOnlySet<Guid>> GetNonFinalIdsAsync(IReadOnlyCollection<Guid> runIds, CancellationToken cancellationToken = default);

    Task<int> CountByStateAsync(RunState state, CancellationToken cancellationToken = default);
}
