using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Infrastructure.Extensions;

internal static class FolderQueries
{
    /// <summary>
    /// As subpastas em qualquer nível, pelo caminho materializado: tudo que começa com <c>caminho/</c>. Usa uma faixa
    /// (<c>/</c> é seguido por <c>0</c> na tabela de caracteres) em vez de LIKE, que não usaria o índice do caminho com ESCAPE
    /// e exigiria escapar % e _ nos nomes.
    /// </summary>
    public static IQueryable<Folder> DescendantsOf(this IQueryable<Folder> folders, string path)
    {
        var from = path + Folder.Separator;
        var to = path + (char)(Folder.Separator + 1);
        return folders.Where(f => f.Path.CompareTo(from) >= 0 && f.Path.CompareTo(to) < 0);
    }

    /// <summary>
    /// Ids da pasta e, se pedido, de todas as subpastas. Vazio quando a pasta não existe, o que faz o filtro não devolver nada.
    /// </summary>
    public static async Task<List<Guid>> ResolveFolderIdsAsync(
        this AppDbContext context, Guid folderId, bool includeSubfolders, CancellationToken cancellationToken)
    {
        var path = await context.Set<Folder>().AsNoTracking().Where(f => f.Id == folderId).Select(f => f.Path).FirstOrDefaultAsync(cancellationToken);
        if (path is null)
            return [];
        if (!includeSubfolders)
            return [folderId];

        var descendants = await context.Set<Folder>().AsNoTracking().DescendantsOf(path).Select(f => f.Id).ToListAsync(cancellationToken);
        return descendants.Prepend(folderId).ToList();
    }
}
