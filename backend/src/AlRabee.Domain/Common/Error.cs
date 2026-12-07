namespace AlRabee.Domain.Common;

/// <summary>A stable, non-sensitive domain error code and public description.</summary>
public sealed record Error
{
    public string Code { get; }
    public string Message { get; }

    public Error(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Code = code;
        Message = message;
    }
}
