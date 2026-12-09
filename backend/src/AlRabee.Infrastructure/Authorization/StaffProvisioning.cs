using System.Security.Cryptography;
using AlRabee.Application.Identity;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Audit;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Authorization;

/// <summary>Offline trusted operator only. Never expose through public registration.</summary>
public sealed class StaffProvisioning(AlRabeeDbContext db, IPasswordCredentialService passwords,
    IDataProtectionProvider protection, TimeProvider clock)
{
    public async Task<Guid> CreateAsync(string email, string name, string password, byte[] seed, string enrollmentCode,
        IReadOnlyCollection<StaffPermission> permissions, CancellationToken ct = default)
    {
        var details = RegistrationRules.Validate(email, name, "Candidate", password);
        var now = clock.GetUtcNow();
        var step = TotpVerifier.Match(seed, enrollmentCode, now, null);
        if (details.IsFailure || step is null || permissions.Count == 0 || permissions.Any(x => !Enum.IsDefined(x)))
            throw new ArgumentException("Invalid staff enrollment data.");
        var id = Guid.NewGuid();
        var protectedSeed = Convert.ToBase64String(protection.CreateProtector(EfStaffAuthentication.SeedPurpose).Protect(seed));
        db.Users.Add(new UserRecord
        {
            Id = id,
            NormalizedEmail = details.Value.NormalizedEmail,
            DisplayName = details.Value.DisplayName,
            EmailConfirmed = true,
            CreatedAt = now
        });
        db.StaffAccounts.Add(new StaffAccountRecord
        {
            UserId = id,
            PasswordHash = passwords.Hash(password),
            ProtectedTotpSeed = protectedSeed,
            LastTotpStep = step,
            Enabled = true
        });
        db.StaffPermissions.AddRange(permissions.Distinct().Select(p => new StaffPermissionRecord { UserId = id, Permission = (int)p }));
        db.AuditEvents.Add(new AuditEventRecord { Id = Guid.NewGuid(), Action = "Staff.ProvisionedByOperator", TargetId = id, OccurredAt = now });
        await db.SaveChangesAsync(ct);
        return id;
    }
}
