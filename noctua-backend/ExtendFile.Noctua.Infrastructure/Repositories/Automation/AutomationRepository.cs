using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Automation;
using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Organization.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;
using AutomationStatus = ExtendFile.Noctua.Domain.Modules.Automation.Enums.AutomationStatus;
using TriggerType = ExtendFile.Noctua.Domain.Modules.Automation.Enums.TriggerType;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Automation;

public class AutomationRepository : IAutomationRepository
{
    private readonly AppDbContext _context;

    public AutomationRepository(AppDbContext context)
    {
        _context = context;
    }

    // Etapas, ligações, gatilhos, etiquetas e colunas de entrada são owned: o EF os carrega junto com a automação.
    public Task<AutomationAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _context.Set<AutomationAggregate>().FirstOrDefaultAsync(x => x.Id == id && x.DeletedAtUtc == null, cancellationToken);

    public Task<AutomationAggregate?> GetByNameAsync(string name, CancellationToken cancellationToken = default)
        => _context.Set<AutomationAggregate>().FirstOrDefaultAsync(x => x.Name == name && x.DeletedAtUtc == null, cancellationToken);

    public Task<bool> ExistsByNameAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default)
        => _context.Set<AutomationAggregate>().AsNoTracking()
            .AnyAsync(x => x.Name == name && x.DeletedAtUtc == null && (excludeId == null || x.Id != excludeId), cancellationToken);

    public async Task AddAsync(AutomationAggregate automation, CancellationToken cancellationToken = default)
        => await _context.Set<AutomationAggregate>().AddAsync(automation, cancellationToken);

    public void Remove(AutomationAggregate automation) => _context.Set<AutomationAggregate>().Remove(automation);

    public async Task<PaginedResult<AutomationAggregate>> ListAsync(
        AutomationFilter filter, PaginationParams pagination, CancellationToken cancellationToken = default)
    {
        var query = _context.Set<AutomationAggregate>().AsNoTracking().Where(x => x.DeletedAtUtc == null);

        if (filter.Status is { } status)
            query = query.Where(x => x.Status == status);

        if (!string.IsNullOrWhiteSpace(filter.Tag))
        {
            var tag = TagName.Normalize(filter.Tag);
            query = query.Where(x => x.Tags.Any(t => t.Tag.NormalizedName == tag));
        }

        if (filter.Unfiled)
            query = query.Where(x => x.FolderId == null);
        else if (filter.FolderId is { } folderId)
        {
            var ids = await _context.ResolveFolderIdsAsync(folderId, filter.IncludeSubfolders, cancellationToken);
            query = query.Where(x => x.FolderId != null && ids.Contains(x.FolderId.Value));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = "%" + filter.Search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(x => EF.Functions.Like(x.Name, pattern, "\\"));
        }

        return await query.OrderBy(x => x.Name).ThenBy(x => x.Id).ToPaginedResultAsync(pagination, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, ChainNode>> GetChainGraphAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _context.Set<AutomationAggregate>().AsNoTracking()
            .Where(x => x.DeletedAtUtc == null && x.Status != AutomationStatus.Archived)
            .Select(x => new
            {
                x.Id,
                x.Name,
                Sources = x.Triggers.Where(t => t.SourceAutomationId != null).Select(t => t.SourceAutomationId!.Value).ToList()
            })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(r => r.Id, r => new ChainNode(r.Name, r.Sources));
    }

    public async Task<IReadOnlyList<AutomationAggregate>> ListActiveScheduledAsync(CancellationToken cancellationToken = default)
        => await _context.Set<AutomationAggregate>()
            .Where(x => x.DeletedAtUtc == null && x.Status == AutomationStatus.Active
                        && x.Triggers.Any(t => t.Type != TriggerType.Manual && t.Type != TriggerType.Chained))
            .OrderBy(x => x.Name).ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AutomationAggregate>> ListActiveChainedFromAsync(Guid sourceAutomationId, CancellationToken cancellationToken = default)
        => await _context.Set<AutomationAggregate>()
            .Where(x => x.DeletedAtUtc == null && x.Status == AutomationStatus.Active
                        && x.Triggers.Any(t => t.Type == TriggerType.Chained && t.SourceAutomationId == sourceAutomationId))
            .OrderBy(x => x.Name).ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

    public Task<bool> AnyActiveAsync(CancellationToken cancellationToken = default)
        => _context.Set<AutomationAggregate>().AsNoTracking().AnyAsync(x => x.DeletedAtUtc == null && x.Status == AutomationStatus.Active, cancellationToken);

    public async Task<IReadOnlyList<AutomationAggregate>> GetManyByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
        => ids.Count == 0
            ? []
            : await _context.Set<AutomationAggregate>().Where(x => ids.Contains(x.Id) && x.DeletedAtUtc == null)
                .OrderBy(x => x.Name).ThenBy(x => x.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AutomationAggregate>> ListByFolderAsync(Guid folderId, bool includeSubfolders, CancellationToken cancellationToken = default)
    {
        var ids = await _context.ResolveFolderIdsAsync(folderId, includeSubfolders, cancellationToken);

        return await _context.Set<AutomationAggregate>()
            .Where(x => x.DeletedAtUtc == null && x.FolderId != null && ids.Contains(x.FolderId.Value))
            .OrderBy(x => x.Name).ThenBy(x => x.Id).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AutomationAggregate>> ListByTagAsync(Guid tagId, CancellationToken cancellationToken = default)
        => await _context.Set<AutomationAggregate>()
            .Where(x => x.DeletedAtUtc == null && x.Tags.Any(t => t.TagId == tagId))
            .OrderBy(x => x.Name).ThenBy(x => x.Id).ToListAsync(cancellationToken);

    public async Task<FolderCounts> CountByFolderAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _context.Set<AutomationAggregate>().AsNoTracking()
            .Where(x => x.DeletedAtUtc == null)
            .GroupBy(x => x.FolderId)
            .Select(g => new { Folder = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return new FolderCounts(
            rows.Where(r => r.Folder != null).ToDictionary(r => r.Folder!.Value, r => r.Count),
            rows.Where(r => r.Folder == null).Sum(r => r.Count));
    }

    public async Task AddVersionAsync(AutomationVersion version, CancellationToken cancellationToken = default)
        => await _context.Set<AutomationVersion>().AddAsync(version, cancellationToken);

    public async Task<IReadOnlyList<AutomationVersion>> ListVersionsAsync(Guid automationId, CancellationToken cancellationToken = default)
        => await _context.Set<AutomationVersion>().AsNoTracking()
            .Where(x => x.AutomationId == automationId)
            .OrderByDescending(x => x.Number)
            .ToListAsync(cancellationToken);

    public Task<AutomationVersion?> GetVersionAsync(Guid automationId, int number, CancellationToken cancellationToken = default)
        => _context.Set<AutomationVersion>().AsNoTracking()
            .FirstOrDefaultAsync(x => x.AutomationId == automationId && x.Number == number, cancellationToken);
}
