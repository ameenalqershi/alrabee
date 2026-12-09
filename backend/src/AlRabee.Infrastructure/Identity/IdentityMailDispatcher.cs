using System.Security.Cryptography;
using AlRabee.Application.Identity;
using AlRabee.Application.Identity.Recovery;
using AlRabee.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AlRabee.Infrastructure.Identity;

/// <summary>One bounded SMTP submission per transaction. SKIP LOCKED prevents simultaneous sends by replicas.
/// Ambiguous SMTP acknowledgement or database commit can still cause duplicate delivery of the same one-time token.</summary>
public sealed class IdentityMailDispatcher(AlRabeeDbContext db, IDataProtectionProvider protection,
    IEmailVerificationTokens tokens, IVerificationEmailSender verificationSender, IPasswordRecoverySender recoverySender,
    TimeProvider clock, ILogger<IdentityMailDispatcher> logger)
{
    public async Task<bool> DispatchOneAsync(bool recovery, CancellationToken ct = default)
    {
        db.ChangeTracker.Clear(); // Dedicated worker scope; never reuse tracked state across transactions.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow();
        if (recovery)
        {
            var row = (await db.PasswordRecoveries.FromSqlInterpolated($"SELECT * FROM recruitment.\"PasswordRecoveries\" WHERE \"PendingMail\" IS NOT NULL AND \"MailNextAttemptAt\" <= {now} ORDER BY \"MailNextAttemptAt\", \"UserId\" LIMIT 1 FOR UPDATE SKIP LOCKED").ToListAsync(ct)).SingleOrDefault();
            if (row is null) return false;
            var result = await AttemptAsync(true, row.UserId, row.Digest, row.IssuedAt, row.ExpiresAt, row.PendingMail!, row.MailAttempts, ct);
            row.PendingMail = result.Next is null ? null : row.PendingMail;
            row.MailNextAttemptAt = result.Next;
            row.MailAttempts = result.Attempts;
        }
        else
        {
            var row = (await db.EmailVerifications.FromSqlInterpolated($"SELECT * FROM recruitment.\"EmailVerifications\" WHERE \"PendingMail\" IS NOT NULL AND \"MailNextAttemptAt\" <= {now} ORDER BY \"MailNextAttemptAt\", \"UserId\" LIMIT 1 FOR UPDATE SKIP LOCKED").ToListAsync(ct)).SingleOrDefault();
            if (row is null) return false;
            var result = await AttemptAsync(false, row.UserId, row.Digest, row.IssuedAt, row.ExpiresAt, row.PendingMail!, row.MailAttempts, ct);
            row.PendingMail = result.Next is null ? null : row.PendingMail;
            row.MailNextAttemptAt = result.Next;
            row.MailAttempts = result.Attempts;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private async Task<(DateTimeOffset? Next, int Attempts)> AttemptAsync(bool recovery, Guid userId, string digest,
        DateTimeOffset issued, DateTimeOffset expires, string ciphertext, int attempts, CancellationToken ct)
    {
        if (clock.GetUtcNow() >= expires) return (null, 0);
        var recipient = await (from a in db.PublicAccounts.AsNoTracking()
                               join u in db.Users.AsNoTracking() on a.UserId equals u.Id
                               where a.UserId == userId && !a.Suspended && u.EmailConfirmed == recovery
                               select a.Email).SingleOrDefaultAsync(ct);
        if (recipient is null) return (null, 0);
        try
        {
            var secret = IdentityMailProtection.Unprotect(protection, recovery, userId, digest, ciphertext);
            if (!tokens.Matches(secret, digest, expires))
            {
                if (clock.GetUtcNow() < expires) logger.LogWarning("Identity mail payload did not match its current token.");
                return (null, 0);
            }
            var token = new IssuedVerificationToken(secret, digest, issued, expires);
            if (clock.GetUtcNow() >= expires) return (null, 0);
            var accepted = recovery ? await recoverySender.TrySendRecoveryAsync(recipient, token, ct)
                : await verificationSender.TrySendAsync(recipient, token, ct);
            AlRabee.Infrastructure.Operations.OperationsTelemetry.Record("identity-mail-delivery", accepted ? "success" : "failure", accepted ? 1 : 0, 0);
            if (accepted) return (null, 0);
        }
        catch (CryptographicException)
        {
            // A key restore may make the payload recoverable. Do not log user, ciphertext or secret.
            AlRabee.Infrastructure.Operations.OperationsTelemetry.Record("identity-mail-delivery", "failure", 0, 0);
            logger.LogWarning("Identity mail decryption failed; retry requires the original key ring.");
        }
        var now = clock.GetUtcNow();
        if (now >= expires) return (null, 0);
        attempts = Math.Min(attempts + 1, 100);
        var next = now.AddSeconds(Math.Min(300, 30 * (1 << Math.Min(attempts - 1, 4))));
        return (next < expires ? next : expires, attempts);
    }
}
