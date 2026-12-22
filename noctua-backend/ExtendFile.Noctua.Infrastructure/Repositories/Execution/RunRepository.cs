using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Execution;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Organization.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Execution;

public class RunRepository : IRunRepository
{
    private readonly AppDbContext _context;

    public RunRepository(AppDbContext context)
    {
        _context = context;
    }

    private static readonly RunState[] NonFinal =
        [RunState.Scheduled, RunState.Queued, RunState.Running, RunState.Waiting, RunState.AwaitingApproval];

    private DbSet<Run> Runs => _context.Set<Run>();

    public Task<Run?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Runs.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(Run run, CancellationToken cancellationToken = default)
        => await Runs.AddAsync(run, cancellationToken);

    public async Task<PaginedResult<Run>> ListAsync(RunFilter filter, PaginationParams pagination, CancellationToken cancellationToken = default)
    {
        var query = Runs.AsNoTracking();

        if (filter.AutomationId is { } automationId)
            query = query.Where(x => x.AutomationId == automationId);
        if (filter.State is { } state)
            query = query.Where(x => x.State == state);
        if (filter.From is { } from)
            query = query.Where(x => (x.StartedAtUtc ?? x.CreatedAtUtc) >= from);
        if (filter.To is { } to)
            query = query.Where(x => (x.StartedAtUtc ?? x.CreatedAtUtc) < to);

        if (!string.IsNullOrWhiteSpace(filter.Tag))
        {
            var tag = TagName.Normalize(filter.Tag);
            var automationIds = _context.Set<AutomationAggregate>().AsNoTracking()
                .Where(a => a.Tags.Any(t => t.Tag.NormalizedName == tag)).Select(a => a.Id);
            query = query.Where(x => automationIds.Contains(x.AutomationId));
        }

        if (filter.FolderId is { } folderId)
        {
            var folderIds = await _context.ResolveFolderIdsAsync(folderId, filter.IncludeSubfolders, cancellationToken);
            var inFolder = _context.Set<AutomationAggregate>().AsNoTracking()
                .Where(a => a.FolderId != null && folderIds.Contains(a.FolderId.Value)).Select(a => a.Id);
            query = query.Where(x => inFolder.Contains(x.AutomationId));
        }

        return await query.OrderByDescending(x => x.StartedAtUtc ?? x.CreatedAtUtc).ThenByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .ToPaginedResultAsync(pagination, cancellationToken);
    }

    public async Task<IReadOnlyList<Run>> ListActiveByAutomationAsync(Guid automationId, bool includeTests, CancellationToken cancellationToken = default)
        => await Runs.Where(x => x.AutomationId == automationId && NonFinal.Contains(x.State) && (includeTests || !x.IsTest))
            .OrderBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Run>> ListByStateAsync(RunState state, CancellationToken cancellationToken = default)
        => await Runs.Where(x => x.State == state).OrderBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Run>> ListWaitingDueAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
        => await Runs.Where(x => x.State == RunState.Waiting && x.ResumeAtUtc != null && x.ResumeAtUtc <= nowUtc && x.WaitReason != WaitReason.Polling && x.WaitReason != WaitReason.Callback)
            .OrderBy(x => x.ResumeAtUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListPollDueIdsAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
        => await Runs.AsNoTracking().Where(x => x.WaitReason == WaitReason.Polling && x.State == RunState.Waiting && x.ResumeAtUtc != null && x.ResumeAtUtc <= nowUtc)
            .OrderBy(x => x.ResumeAtUtc).Select(x => x.Id).ToListAsync(cancellationToken);

    public Task<Run?> GetByCallbackTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default)
        => Runs.FirstOrDefaultAsync(x => x.CallbackWaits.Any(w => w.TokenHash == tokenHash), cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListCallbackWaitingIdsAsync(DateTime upToUtc, CancellationToken cancellationToken = default)
        => await Runs.AsNoTracking().Where(x => x.WaitReason == WaitReason.Callback && x.State == RunState.Waiting && x.ResumeAtUtc != null && x.ResumeAtUtc <= upToUtc)
            .OrderBy(x => x.ResumeAtUtc).Select(x => x.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<RunState>> GetRecentOutcomesAsync(Guid automationId, int count, CancellationToken cancellationToken = default)
        => await Runs.AsNoTracking()
            .Where(x => x.AutomationId == automationId && !x.IsTest
                        && (x.State == RunState.Completed || x.State == RunState.CompletedWithoutAction
                            || x.State == RunState.CompletedWithFailures || x.State == RunState.Failed))
            .OrderByDescending(x => x.FinishedAtUtc).ThenByDescending(x => x.CreatedAtUtc)
            .Take(count).Select(x => x.State).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Run>> ListFinishedSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken = default)
        => await Runs.Where(x => !NonFinal.Contains(x.State) && x.FinishedAtUtc != null && x.FinishedAtUtc >= sinceUtc)
            .OrderBy(x => x.FinishedAtUtc).ToListAsync(cancellationToken);

    public Task<int> CountForBudgetAsync(Guid automationId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default)
        => Runs.AsNoTracking().CountAsync(
            x => x.AutomationId == automationId && !x.IsTest && x.State != RunState.Skipped && x.ScheduledAtUtc >= fromUtc && x.ScheduledAtUtc < toUtc,
            cancellationToken);

    public async Task<decimal> SumCostAsync(Guid automationId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default)
    {
        // O consumo de cada etapa mora no JSON dos detalhes: traz só eles e soma aqui (o volume é de uma pessoa).
        var details = await Runs.AsNoTracking()
            .Where(x => x.AutomationId == automationId && !x.IsTest && x.ScheduledAtUtc >= fromUtc && x.ScheduledAtUtc < toUtc)
            .SelectMany(x => x.StepRuns).Select(s => s.Details)
            .ToListAsync(cancellationToken);

        return details.Sum(d => d?.Usage?.CostUsd ?? 0m);
    }

    public async Task<IReadOnlyList<Run>> ListSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken = default)
        => await Runs.AsNoTracking()
            .Where(x => (x.FinishedAtUtc ?? x.StartedAtUtc ?? x.CreatedAtUtc) >= sinceUtc)
            .OrderBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Run>> ListPurgeableAsync(DateTime finishedBeforeUtc, int take, CancellationToken cancellationToken = default)
        => await Runs.Where(x => !NonFinal.Contains(x.State) && x.FinishedAtUtc != null && x.FinishedAtUtc < finishedBeforeUtc && x.LogPurgedAtUtc == null)
            .OrderBy(x => x.FinishedAtUtc).Take(take).ToListAsync(cancellationToken);

    public async Task<IReadOnlySet<Guid>> GetNonFinalIdsAsync(IReadOnlyCollection<Guid> runIds, CancellationToken cancellationToken = default)
        => (await Runs.AsNoTracking().Where(x => runIds.Contains(x.Id) && NonFinal.Contains(x.State)).Select(x => x.Id).ToListAsync(cancellationToken)).ToHashSet();

    public Task<int> CountByStateAsync(RunState state, CancellationToken cancellationToken = default)
        => Runs.AsNoTracking().CountAsync(x => x.State == state, cancellationToken);
}
