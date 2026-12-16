using ExtendFile.Noctua.BuildingBlocks.Pagination;
using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Infrastructure.Extensions;

public static class QueryableExtension
{
    public static async Task<PaginedResult<T>> ToPaginedResultAsync<T>(
        this IQueryable<T> query,
        PaginationParams pagination,
        CancellationToken cancellationToken = default)
    {
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip(pagination.Skip)
            .Take(pagination.FinalSize)
            .ToListAsync(cancellationToken);

        return new PaginedResult<T>
        {
            Items = items,
            TotalCount = totalCount,
            Page = pagination.FinalPage,
            PageSize = pagination.FinalSize
        };
    }
}
