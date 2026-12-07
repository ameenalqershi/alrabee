using AlRabee.Application.Contracts.Idempotency;
using AlRabee.Application.Contracts.Validation;

namespace AlRabee.UnitTests.Application.Contracts;

public sealed class RequestValueTests
{
    [Theory]
    [InlineData("abc")]
    [InlineData("A-Z_9.~")]
    public void Valid_idempotency_key_preserves_exact_case(string raw) =>
        Assert.Equal(raw, IdempotencyKey.Create(raw).Value.Value);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" leading")]
    [InlineData("a,b")]
    [InlineData("a\r\nb")]
    [InlineData("مفتاح")]
    public void Reject_invalid_idempotency_key(string? raw) =>
        Assert.Equal("idempotency.invalid_key", IdempotencyKey.Create(raw).Error.Code);

    [Fact]
    public void Key_length_boundary()
    {
        Assert.True(IdempotencyKey.Create(new string('a', 128)).IsSuccess);
        Assert.True(IdempotencyKey.Create(new string('a', 129)).IsFailure);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    [InlineData("  مهندس برمجيات  ", "مهندس برمجيات")]
    public void Optional_filter_preserves_unicode_and_trims(string? raw, string? expected) =>
        Assert.Equal(expected, OptionalFilter.Create(raw).Value.Value);

    [Fact]
    public void Filter_rejects_controls_and_excess_length()
    {
        Assert.True(OptionalFilter.Create(new string('x', 200)).IsSuccess);
        Assert.True(OptionalFilter.Create(new string('x', 201)).IsFailure);
        Assert.Equal("filter.invalid", OptionalFilter.Create("a\nb").Error.Code);
        Assert.Equal("filter.invalid", OptionalFilter.Create("\tvalue").Error.Code);
        Assert.Equal("filter.invalid", OptionalFilter.Create("\r\n").Error.Code);
    }
}
