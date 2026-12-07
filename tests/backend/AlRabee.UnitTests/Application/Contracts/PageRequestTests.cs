using AlRabee.Application.Contracts.Pagination;

namespace AlRabee.UnitTests.Application.Contracts;

public sealed class PageRequestTests
{
    [Fact]
    public void Defaults_are_first_page_and_twenty_items()
    {
        var result = PageRequest.Create();
        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.Page);
        Assert.Equal(20, result.Value.Size);
        Assert.Equal(0, result.Value.Offset);
    }

    [Theory]
    [InlineData(2, 20, 20)]
    [InlineData(1, 1, 0)]
    [InlineData(100000, 100, 9999900)]
    public void Valid_bounds_and_offset(int page, int size, int offset)
    {
        var result = PageRequest.Create(page, size);
        Assert.True(result.IsSuccess);
        Assert.Equal(offset, result.Value.Offset);
    }

    [Theory]
    [InlineData(0, 20, "pagination.invalid_page")]
    [InlineData(-1, 20, "pagination.invalid_page")]
    [InlineData(int.MaxValue, 20, "pagination.invalid_page")]
    [InlineData(1, 0, "pagination.invalid_size")]
    [InlineData(1, -1, "pagination.invalid_size")]
    [InlineData(1, 101, "pagination.invalid_size")]
    public void Invalid_values_are_explicit_errors(int page, int size, string code)
    {
        var result = PageRequest.Create(page, size);
        Assert.True(result.IsFailure);
        Assert.Equal(code, result.Error.Code);
    }

    [Theory]
    [InlineData(0L, 0L, false)]
    [InlineData(20L, 1L, false)]
    [InlineData(21L, 2L, true)]
    [InlineData(long.MaxValue, 461168601842738791L, true)]
    public void Response_page_count_avoids_overflow(long count, long pages, bool next)
    {
        var result = new PagedResponse<int>([], PageRequest.Create().Value, count);
        Assert.Equal(pages, result.TotalPages);
        Assert.Equal(next, result.HasNextPage);
    }

    [Fact]
    public void Response_preserves_snapshot_and_rejects_impossible_size()
    {
        var items = new List<int> { 1, 2 };
        var request = PageRequest.Create(1, 2).Value;
        var response = new PagedResponse<int>(items, request, 2);
        items.Add(3);
        Assert.Equal(new[] { 1, 2 }, response.Items);
        Assert.Throws<ArgumentException>(() => new PagedResponse<int>(items, request, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PagedResponse<int>([], request, -1));
        Assert.Throws<ArgumentNullException>(() => new PagedResponse<int>(null!, request, 0));
        Assert.Throws<ArgumentNullException>(() => new PagedResponse<int>([], null!, 0));
    }
}
