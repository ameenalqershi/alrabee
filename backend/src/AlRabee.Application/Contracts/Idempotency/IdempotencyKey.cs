using AlRabee.Domain.Common;

namespace AlRabee.Application.Contracts.Idempotency;

/// <summary>Validates an opaque client key only. Persistence and replay semantics belong to the command handler.</summary>
public sealed record IdempotencyKey
{
    private IdempotencyKey(string value) => Value = value;
    public string Value { get; }
    public const int MaximumLength = 128;

    public static Result<IdempotencyKey> Create(string? raw)
    {
        if (string.IsNullOrEmpty(raw) || raw.Length > MaximumLength ||
            raw.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '_' or '-' or '~')))
            return Result<IdempotencyKey>.Failure(new Error("idempotency.invalid_key", "Use 1 to 128 ASCII letters, digits, dots, underscores, hyphens or tildes."));
        return Result<IdempotencyKey>.Success(new IdempotencyKey(raw));
    }
}
