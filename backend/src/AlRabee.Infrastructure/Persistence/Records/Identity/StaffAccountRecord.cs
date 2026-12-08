namespace AlRabee.Infrastructure.Persistence.Records.Identity;

public sealed class StaffAccountRecord
{
    public Guid UserId { get; set; }
    public string PasswordHash { get; set; } = "";
    public string ProtectedTotpSeed { get; set; } = "";
    public long? LastTotpStep { get; set; }
    public bool Enabled { get; set; }
}
