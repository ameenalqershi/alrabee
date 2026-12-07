using AlRabee.Domain.Common;

namespace AlRabee.UnitTests.Domain;

public sealed class ResultTests
{
    [Fact]
    public void Success_preserves_value_and_rejects_error_access()
    {
        var result = Result<int>.Success(0);
        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Equal(0, result.Value);
        Assert.Throws<InvalidOperationException>(() => result.Error);
    }

    [Fact]
    public void Failure_preserves_error_and_rejects_value_access()
    {
        var error = new Error("jobs.closed", "Job is closed.");
        var result = Result<string>.Failure(error);
        Assert.True(result.IsFailure);
        Assert.False(result.IsSuccess);
        Assert.Same(error, result.Error);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Success_cannot_contain_null() =>
        Assert.Throws<ArgumentNullException>(() => Result<string>.Success(null!));

    [Fact]
    public void Failure_cannot_contain_null() =>
        Assert.Throws<ArgumentNullException>(() => Result<int>.Failure(null!));

    [Theory]
    [InlineData(null, "message")]
    [InlineData("", "message")]
    [InlineData(" ", "message")]
    [InlineData("code", null)]
    [InlineData("code", "")]
    [InlineData("code", " ")]
    public void Error_requires_nonblank_code_and_message(string? code, string? message) =>
        Assert.ThrowsAny<ArgumentException>(() => new Error(code!, message!));

    [Fact]
    public void Error_has_value_equality()
    {
        Assert.Equal(new Error("a", "b"), new Error("a", "b"));
        Assert.NotEqual(new Error("a", "b"), new Error("a", "c"));
    }
}
