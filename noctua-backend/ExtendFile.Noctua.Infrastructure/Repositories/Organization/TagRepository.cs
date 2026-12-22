using ExtendFile.Noctua.Domain.Interfaces.Repositories.Organization;
using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Organization;

public class TagRepository : ITagRepository
{
    private readonly AppDbContext _context;

    public TagRepository(AppDbContext context)
    {
        _context = context;
    }

    private DbSet<Tag> Tags => _context.Set<Tag>();

    public Task<Tag?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Tags.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<Tag?> GetByNormalizedNameAsync(string normalizedName, CancellationToken cancellationToken = default)
        => (await GetByNormalizedNamesAsync([normalizedName], cancellationToken)).FirstOrDefault();

    public async Task<IReadOnlyList<Tag>> GetByNormalizedNamesAsync(IReadOnlyCollection<string> normalizedNames, CancellationToken cancellationToken = default)
    {
        if (normalizedNames.Count == 0)
            return [];

        var stored = await Tags.Where(x => normalizedNames.Contains(x.NormalizedName)).ToListAsync(cancellationToken);
        // Etiquetas acrescentadas nesta operação e ainda não gravadas também contam: duas automações do mesmo pacote usam a mesma.
        var pending = Tags.Local.Where(x => normalizedNames.Contains(x.NormalizedName) && stored.All(s => s.Id != x.Id));
        return stored.Concat(pending).ToList();
    }

    public async Task<IReadOnlyList<TagUsage>> ListWithUsageAsync(CancellationToken cancellationToken = default)
    {
        var tags = await Tags.AsNoTracking().ToListAsync(cancellationToken);
        var counts = await _context.Set<AutomationAggregate>().AsNoTracking()
            .Where(a => a.DeletedAtUtc == null)
            .SelectMany(a => a.Tags)
            .GroupBy(t => t.TagId)
            .Select(g => new { TagId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TagId, x => x.Count, cancellationToken);

        return tags.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ThenBy(t => t.Name, StringComparer.Ordinal)
            .Select(t => new TagUsage(t, counts.GetValueOrDefault(t.Id))).ToList();
    }

    public async Task AddAsync(Tag tag, CancellationToken cancellationToken = default)
        => await Tags.AddAsync(tag, cancellationToken);

    public void Remove(Tag tag) => Tags.Remove(tag);
}
