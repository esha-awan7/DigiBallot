using Microsoft.EntityFrameworkCore;

namespace DigiBallot.Web.Models.Common;

/// <summary>Paging information used by the shared _Pager partial view.</summary>
public interface IPagedList
{
    int Page { get; }
    int PageSize { get; }
    int TotalCount { get; }
    int TotalPages { get; }
    bool HasPrevious { get; }
    bool HasNext { get; }
}

/// <summary>One page of a larger list (decision D14: 50,000 voters are never loaded at once).</summary>
public sealed class PagedList<T> : IPagedList
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public PagedList(IReadOnlyList<T> items, int page, int pageSize, int totalCount)
    {
        Items = items;
        Page = page;
        PageSize = pageSize;
        TotalCount = totalCount;
    }

    public IReadOnlyList<T> Items { get; }
    public int Page { get; }
    public int PageSize { get; }
    public int TotalCount { get; }
    public int TotalPages => TotalCount == 0 ? 1 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;

    /// <summary>Runs one COUNT and one OFFSET/FETCH query against an ordered query.</summary>
    public static async Task<PagedList<T>> CreateAsync(
        IQueryable<T> orderedQuery,
        int page,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var total = await orderedQuery.CountAsync(cancellationToken);
        var lastPage = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, lastPage);

        var items = await orderedQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedList<T>(items, page, pageSize, total);
    }
}
