using AlRabee.Domain.Common;

namespace AlRabee.Application.Contracts.Validation;

public sealed record OptionalFilter
{
    private OptionalFilter(string? value) => Value = value;
    public string? Value { get; }
    public const int MaximumLength = 200;

    public static Result<OptionalFilter> Create(string? raw)
    {
        var value = raw?.Trim();
        if (string.IsNullOrEmpty(value))
            return Result<OptionalFilter>.Success(new OptionalFilter(null));
        if (value.Length > MaximumLength || value.Any(char.IsControl))
            return Result<OptionalFilter>.Failure(new Error("filter.invalid", "Filter contains invalid characters or exceeds 200 characters."));
        return Result<OptionalFilter>.Success(new OptionalFilter(value));
    }
}
