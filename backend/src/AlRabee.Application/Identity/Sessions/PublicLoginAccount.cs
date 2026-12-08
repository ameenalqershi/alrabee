namespace AlRabee.Application.Identity.Sessions;

public sealed class PublicLoginAccount(Guid userId, string kind, bool confirmed, string? passwordHash)
{
    public Guid UserId { get; } = userId;
    public string Kind { get; } = kind;
    public bool Confirmed { get; } = confirmed;
    public string? PasswordHash { get; } = passwordHash;
}
