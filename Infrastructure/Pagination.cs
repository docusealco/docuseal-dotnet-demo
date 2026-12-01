using Microsoft.EntityFrameworkCore;

namespace EsignatureDemo.Infrastructure;

public static class Pagination
{
    public const int PageSize = 10;

    // The last page whose offset still fits in an int.
    public const int MaxPage = int.MaxValue / PageSize;

    public static async Task<(List<T> Rows, bool HasNextPage)> ToPageAsync<T>(this IQueryable<T> query, int page, CancellationToken cancellationToken)
    {
        var rows = await query.Skip((page - 1) * PageSize).Take(PageSize + 1).ToListAsync(cancellationToken);
        var hasNextPage = rows.Count > PageSize;

        return (rows.Take(PageSize).ToList(), hasNextPage);
    }
}