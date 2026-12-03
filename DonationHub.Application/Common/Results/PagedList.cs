using DonationHub.Application.Common.Abstractions;

namespace DonationHub.Application.Common.Results;

public static class Paging
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 50;
}

public sealed record PagedList<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public PagedList<TOut> Map<TOut>(Func<T, TOut> map) =>
        new(Items.Select(map).ToList(), Page, PageSize, TotalCount);
}

public static class PagedListQueryableExtensions
{
    public static async Task<PagedList<T>> ToPagedListAsync<T>(
        this IQueryable<T> source, IAsyncQueryExecutor executor, int page, int pageSize, CancellationToken ct)
    {
        var total = await executor.CountAsync(source, ct);
        if (total == 0)
            return new PagedList<T>([], page, pageSize, 0);

        var items = await executor.ToListAsync(source.Skip((page - 1) * pageSize).Take(pageSize), ct);
        return new PagedList<T>(items, page, pageSize, total);
    }
}