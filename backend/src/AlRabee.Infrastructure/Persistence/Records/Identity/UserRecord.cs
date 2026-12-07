namespace AlRabee.Infrastructure.Persistence.Records.Identity;

public sealed class UserRecord
{
    public Guid Id { get; set; }
    public string NormalizedEmail { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? PasswordHash { get; set; }
    public bool EmailConfirmed { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
