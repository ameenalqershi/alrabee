using AlRabee.Domain.Common;

namespace AlRabee.Application.Contracts.Validation;

public sealed record OptionalFilter
{
    private OptionalFilter(string? value) => Value = value;
    public string? Value { get; }
    public const int MaximumLength = 200;

    public static Result<OptionalFilter> Create(string? raw)
    {
        if (raw is not null && raw.Any(char.IsControl))
            return Result<OptionalFilter>.Failure(new Error("filter.invalid", "Filter contains invalid characters or exceeds 200 characters."));
        var value = raw?.Trim();
        if (string.IsNullOrEmpty(value))
            return Result<OptionalFilter>.Success(new OptionalFilter((string?)null));
        if (value.Length > MaximumLength)
            return Result<OptionalFilter>.Failure(new Error("filter.invalid", "Filter contains invalid characters or exceeds 200 characters."));
        return Result<OptionalFilter>.Success(new OptionalFilter(value));
    }
}
