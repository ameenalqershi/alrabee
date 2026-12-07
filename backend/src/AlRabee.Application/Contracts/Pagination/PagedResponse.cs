namespace AlRabee.Application.Contracts.Pagination;

public sealed class PagedResponse<T>
{
    public IReadOnlyList<T> Items { get; }
    public int Page { get; }
    public int PageSize { get; }
    public long TotalCount { get; }
    public long TotalPages => TotalCount / PageSize + (TotalCount % PageSize == 0 ? 0 : 1);
    public bool HasNextPage => Page < TotalPages;

    public PagedResponse(IEnumerable<T> items, PageRequest request, long totalCount)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfNegative(totalCount);
        var copy = items.Take(request.Size + 1).ToArray();
        if (copy.Length > request.Size)
            throw new ArgumentException("Result exceeds requested page size.", nameof(items));

        Items = Array.AsReadOnly(copy);
        Page = request.Page;
        PageSize = request.Size;
        TotalCount = totalCount;
    }
}
