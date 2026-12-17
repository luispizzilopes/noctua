using ExtendFile.Noctua.Domain.Interfaces.Repositories.Execution;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Execution;

public class RunTaskLinkRepository : IRunTaskLinkRepository
{
    private readonly AppDbContext _context;

    public RunTaskLinkRepository(AppDbContext context)
    {
        _context = context;
    }

    private DbSet<RunTaskLink> Links => _context.Set<RunTaskLink>();

    public Task<RunTaskLink?> FindAsync(Guid runId, string linkKey, CancellationToken cancellationToken = default)
        => Links.FirstOrDefaultAsync(x => x.RunId == runId && x.LinkKey == linkKey, cancellationToken);

    public async Task<IReadOnlyList<RunTaskLink>> ListByRunAsync(Guid runId, CancellationToken cancellationToken = default)
        => await Links.AsNoTracking().Where(x => x.RunId == runId).OrderBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken);

    public Task<RunTaskLink?> FindByTaskAsync(TaskKind kind, Guid taskId, CancellationToken cancellationToken = default)
        => Links.AsNoTracking().Where(x => x.TaskKind == kind && x.TaskId == taskId).OrderBy(x => x.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<RunTaskLink>> ListByTaskAsync(TaskKind kind, Guid taskId, CancellationToken cancellationToken = default)
        => await Links.AsNoTracking().Where(x => x.TaskKind == kind && x.TaskId == taskId).OrderBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task AddAsync(RunTaskLink link, CancellationToken cancellationToken = default)
        => await Links.AddAsync(link, cancellationToken);

    public void Remove(RunTaskLink link) => Links.Remove(link);
}
