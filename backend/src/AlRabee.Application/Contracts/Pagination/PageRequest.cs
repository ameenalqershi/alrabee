using AlRabee.Domain.Common;

namespace AlRabee.Application.Contracts.Pagination;

public sealed class PageRequest
{
    public const int DefaultSize = 20;
    public const int MaximumSize = 100;
    public const int MaximumPage = 100_000;

    private PageRequest(int page, int size) => (Page, Size) = (page, size);

    public int Page { get; }
    public int Size { get; }
    public int Offset => (Page - 1) * Size;

    public static Result<PageRequest> Create(int? page = null, int? size = null)
    {
        var actualPage = page ?? 1;
        var actualSize = size ?? DefaultSize;
        if (actualPage is < 1 or > MaximumPage)
            return Result<PageRequest>.Failure(new Error("pagination.invalid_page", "Page must be between 1 and 100000."));
        if (actualSize is < 1 or > MaximumSize)
            return Result<PageRequest>.Failure(new Error("pagination.invalid_size", "Page size must be between 1 and 100."));
        return Result<PageRequest>.Success(new PageRequest(actualPage, actualSize));
    }
}
