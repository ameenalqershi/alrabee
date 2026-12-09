using AlRabee.Application.Authorization;
using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Sessions;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Audit;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace AlRabee.Infrastructure.Authorization;

public sealed class EfStaffAuthentication(AlRabeeDbContext db, IPasswordCredentialService passwords,
    LoginTimingCredential dummy, IDataProtectionProvider protection, TimeProvider clock) : IStaffAuthentication
{
    internal const string SeedPurpose = "AlRabee.Staff.Totp.v1";

    public async Task<StaffGrant?> LoginAsync(string? email, string? password, string? code, CancellationToken ct = default)
    {
        var address = email?.Trim();
        if (string.IsNullOrEmpty(address) || address.Length > 254 || password is null || password.Length is < 12 or > 128) return null;
        var normalized = address.ToUpperInvariant();
        var found = await (from u in db.Users.AsNoTracking()
                           join s in db.StaffAccounts.AsNoTracking() on u.Id equals s.UserId
                           where u.NormalizedEmail == normalized && u.EmailConfirmed && s.Enabled &&
                               !db.PublicAccounts.Any(p => p.UserId == u.Id)
                           select s).SingleOrDefaultAsync(ct);
        var verified = passwords.Verify(password, found?.PasswordHash ?? dummy.Hash);
        if (found is null || verified == CredentialVerification.Invalid) return null;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var locked = (await db.StaffAccounts.FromSqlInterpolated(
            $"SELECT * FROM recruitment.\"StaffAccounts\" WHERE \"UserId\" = {found.UserId} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault();
        if (locked is null || !locked.Enabled || locked.PasswordHash != found.PasswordHash ||
            await db.PublicAccounts.AnyAsync(p => p.UserId == found.UserId, ct) ||
            !await db.Users.AnyAsync(u => u.Id == found.UserId && u.EmailConfirmed, ct)) return null;
        var now = clock.GetUtcNow();
        byte[] seed;
        try { seed = protection.CreateProtector(SeedPurpose).Unprotect(Convert.FromBase64String(locked.ProtectedTotpSeed)); }
        catch (Exception ex) when (ex is CryptographicException or FormatException) { return null; }
        long? step;
        try { step = TotpVerifier.Match(seed, code, now, locked.LastTotpStep); }
        finally { CryptographicOperations.ZeroMemory(seed); }
        if (step is null) return null;
        locked.LastTotpStep = step;
        if (verified == CredentialVerification.RequiresRehash) locked.PasswordHash = passwords.Hash(password);
        var token = StaffToken.Issue();
        var session = new StaffSessionRecord
        {
            Id = Guid.NewGuid(),
            UserId = locked.UserId,
            Digest = StaffToken.Digest(token)!,
            CreatedAt = now,
            ExpiresAt = now.Add(StaffSessionPolicy.Lifetime)
        };
        db.StaffSessions.Add(session);
        db.AuditEvents.Add(new AuditEventRecord { Id = Guid.NewGuid(), ActorUserId = locked.UserId, Action = "Staff.LoginMfa", TargetId = session.Id, OccurredAt = now });
        var grants = await Permissions(locked.UserId, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new StaffGrant(new StaffIdentity(locked.UserId, session.Id, session.ExpiresAt, grants), token);
    }

    public async Task<StaffIdentity?> AuthenticateAsync(string? token, CancellationToken ct = default)
    {
        var digest = StaffToken.Digest(token);
        if (digest is null) return null;
        var now = clock.GetUtcNow();
        var session = await (from s in db.StaffSessions.AsNoTracking()
                             join a in db.StaffAccounts.AsNoTracking() on s.UserId equals a.UserId
                             join u in db.Users.AsNoTracking() on a.UserId equals u.Id
                             where s.Digest == digest && s.RevokedAt == null && s.CreatedAt <= now &&
                                s.ExpiresAt > now && a.Enabled && u.EmailConfirmed &&
                                !db.PublicAccounts.Any(p => p.UserId == u.Id)
                             select s).SingleOrDefaultAsync(ct);
        return session is null ? null : new StaffIdentity(session.UserId, session.Id, session.ExpiresAt,
            await Permissions(session.UserId, ct));
    }

    public async Task<bool> LogoutAsync(string? token, CancellationToken ct = default)
    {
        var identity = await AuthenticateAsync(token, ct);
        if (identity is null) return false;
        var now = clock.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var count = await db.StaffSessions.Where(s => s.Id == identity.SessionId && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
        if (count != 1) return false;
        db.AuditEvents.Add(new AuditEventRecord
        {
            Id = Guid.NewGuid(),
            ActorUserId = identity.UserId,
            TargetId = identity.SessionId,
            Action = "Staff.Logout",
            OccurredAt = now
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private async Task<IReadOnlyList<StaffPermission>> Permissions(Guid id, CancellationToken ct) =>
        (await db.StaffPermissions.AsNoTracking().Where(x => x.UserId == id).Select(x => x.Permission).ToListAsync(ct))
            .Where(x => Enum.IsDefined((StaffPermission)x)).Select(x => (StaffPermission)x).ToArray();
}
