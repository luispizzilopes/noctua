using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Automation;

/// <param name="Status">Só esse estado; nulo = qualquer (exceto excluídas, que nunca aparecem).</param>
/// <param name="Tag">Só automações com essa etiqueta (sem distinção de maiúsculas).</param>
/// <param name="Search">Texto contido no nome.</param>
/// <param name="FolderId">Só automações dessa pasta (RN-A22); com <paramref name="IncludeSubfolders"/>, também as das subpastas.</param>
/// <param name="Unfiled">Só as que estão na raiz, sem pasta.</param>
public sealed record AutomationFilter(
    AutomationStatus? Status = null, string? Tag = null, string? Search = null,
    Guid? FolderId = null, bool IncludeSubfolders = true, bool Unfiled = false);

public sealed record FolderCounts(IReadOnlyDictionary<Guid, int> ByFolder, int Unfiled);

public interface IAutomationRepository
{
    /// <summary>Rastreada, com etapas, ligações, gatilhos, etiquetas e colunas de entrada; só as não excluídas.</summary>
    Task<AutomationAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Rastreada, pelo nome (sem distinção de maiúsculas), só entre as não excluídas.</summary>
    Task<AutomationAggregate?> GetByNameAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Sem distinção de maiúsculas, entre as não excluídas. <paramref name="excludeId"/> ignora a própria automação numa edição.</summary>
    Task<bool> ExistsByNameAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default);

    Task AddAsync(AutomationAggregate automation, CancellationToken cancellationToken = default);

    void Remove(AutomationAggregate automation);

    /// <summary>Somente leitura, por nome.</summary>
    Task<PaginedResult<AutomationAggregate>> ListAsync(AutomationFilter filter, PaginationParams pagination, CancellationToken cancellationToken = default);

    /// <summary>Gatilhos encadeados de todas as automações não arquivadas e não excluídas (RN-S11).</summary>
    Task<IReadOnlyDictionary<Guid, ChainNode>> GetChainGraphAsync(CancellationToken cancellationToken = default);

    /// <summary>Rastreadas: automações Ativas (não excluídas) com algum gatilho que dispara por horário, para o tick do agendador.</summary>
    Task<IReadOnlyList<AutomationAggregate>> ListActiveScheduledAsync(CancellationToken cancellationToken = default);

    /// <summary>Rastreadas: automações Ativas com gatilho encadeado à automação <paramref name="sourceAutomationId"/> (RN-S11).</summary>
    Task<IReadOnlyList<AutomationAggregate>> ListActiveChainedFromAsync(Guid sourceAutomationId, CancellationToken cancellationToken = default);

    /// <summary>Existe alguma automação Ativa (não excluída)? Define se a falta de serviço do sistema vira alerta (RN-L07).</summary>
    Task<bool> AnyActiveAsync(CancellationToken cancellationToken = default);

    /// <summary>Rastreadas, as não excluídas com esses ids (ids desconhecidos são ignorados).</summary>
    Task<IReadOnlyList<AutomationAggregate>> GetManyByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>Rastreadas, as não excluídas dessa pasta e, se pedido, das subpastas, por nome.</summary>
    Task<IReadOnlyList<AutomationAggregate>> ListByFolderAsync(Guid folderId, bool includeSubfolders, CancellationToken cancellationToken = default);

    /// <summary>Rastreadas, as não excluídas que têm a etiqueta, por nome.</summary>
    Task<IReadOnlyList<AutomationAggregate>> ListByTagAsync(Guid tagId, CancellationToken cancellationToken = default);

    /// <summary>Quantas automações não excluídas há em cada pasta (só as dela, sem subpastas) e quantas estão na raiz.</summary>
    Task<FolderCounts> CountByFolderAsync(CancellationToken cancellationToken = default);

    Task AddVersionAsync(AutomationVersion version, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura, da mais nova para a mais antiga.</summary>
    Task<IReadOnlyList<AutomationVersion>> ListVersionsAsync(Guid automationId, CancellationToken cancellationToken = default);

    Task<AutomationVersion?> GetVersionAsync(Guid automationId, int number, CancellationToken cancellationToken = default);
}
