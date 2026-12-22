using ExtendFile.Noctua.Domain.Interfaces.Repositories.Organization;
using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Organization;

public class FolderRepository : IFolderRepository
{
    private readonly AppDbContext _context;

    public FolderRepository(AppDbContext context)
    {
        _context = context;
    }

    private DbSet<Folder> Folders => _context.Set<Folder>();

    public Task<Folder?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Folders.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<Folder?> GetByPathAsync(string path, CancellationToken cancellationToken = default)
        => Folders.FirstOrDefaultAsync(x => x.Path == path, cancellationToken);

    public async Task<IReadOnlyList<Folder>> ListAllAsync(CancellationToken cancellationToken = default)
        => await Folders.OrderBy(x => x.Depth).ThenBy(x => x.Name).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Folder>> ListDescendantsAsync(Folder folder, CancellationToken cancellationToken = default)
    {
        return await Folders.DescendantsOf(folder.Path).OrderBy(x => x.Depth).ThenBy(x => x.Name).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ListSiblingNamesAsync(Guid? parentId, Guid? excludeId = null, CancellationToken cancellationToken = default)
        => await Folders.AsNoTracking()
            .Where(x => x.ParentId == parentId && (excludeId == null || x.Id != excludeId))
            .Select(x => x.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ResolveIdsAsync(Guid folderId, bool includeSubfolders, CancellationToken cancellationToken = default)
        => await _context.ResolveFolderIdsAsync(folderId, includeSubfolders, cancellationToken);

    public async Task AddAsync(Folder folder, CancellationToken cancellationToken = default)
        => await Folders.AddAsync(folder, cancellationToken);

    public void Remove(Folder folder) => Folders.Remove(folder);
}
