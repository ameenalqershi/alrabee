using AlRabee.Application.Organizations;
using AlRabee.Domain.Authorization;
using AlRabee.Domain.Organizations;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Audit;
using AlRabee.Infrastructure.Persistence.Records.Organizations;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Organizations;

public sealed class EfOrganizations(AlRabeeDbContext db, TimeProvider clock) : IOrganizations
{
    private Task<bool> Employer(Guid owner, CancellationToken ct) =>
        (from p in db.PublicAccounts.AsNoTracking()
         join u in db.Users.AsNoTracking() on p.UserId equals u.Id
         where p.UserId == owner && p.Kind == "Employer" && !p.Suspended && u.EmailConfirmed
         select p).AnyAsync(ct);

    private async Task LockUser(Guid id, CancellationToken ct) =>
        _ = await db.Users.FromSqlInterpolated($"SELECT * FROM recruitment.\"Users\" WHERE \"Id\" = {id} FOR UPDATE").AsNoTracking().ToListAsync(ct);

    private async Task<OrganizationRecord?> LockOrganization(Guid id, CancellationToken ct) =>
        (await db.Organizations.FromSqlInterpolated($"SELECT * FROM recruitment.\"Organizations\" WHERE \"Id\" = {id} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault();

    private Task<bool> Owns(Guid owner, Guid id, CancellationToken ct) =>
        db.Memberships.AnyAsync(m => m.UserId == owner && m.OrganizationId == id && m.Role == "Owner", ct);

    public async Task<IReadOnlyList<OrganizationSnapshot>?> ListOwnedAsync(Guid owner, CancellationToken ct)
    {
        if (!await Employer(owner, ct)) return null;
        var rows = await db.Organizations.AsNoTracking().Where(o => db.Memberships.Any(m =>
            m.UserId == owner && m.OrganizationId == o.Id && m.Role == "Owner"))
            .OrderBy(o => o.Id).Take(10).ToListAsync(ct);
        return rows.Select(Snapshot).ToArray();
    }

    public async Task<OrganizationResult> CreateAsync(Guid owner, OrganizationDetails details, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockUser(owner, ct);
        if (!await Employer(owner, ct)) return new(OrganizationOutcome.Forbidden);
        if (await db.Memberships.CountAsync(m => m.UserId == owner && m.Role == "Owner", ct) >= 10)
            return new(OrganizationOutcome.Quota);
        var row = new OrganizationRecord { Id = Guid.NewGuid(), Status = "Pending", Version = 1, CreatedAt = clock.GetUtcNow() };
        Apply(row, details);
        db.Organizations.Add(row);
        db.Memberships.Add(new MembershipRecord { OrganizationId = row.Id, UserId = owner, Role = "Owner", CreatedAt = row.CreatedAt });
        Audit(owner, row.Id, "Organization.Created");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(OrganizationOutcome.Saved, Snapshot(row));
    }

    public async Task<OrganizationResult> UpdateAsync(Guid owner, Guid id, long version, OrganizationDetails details, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockUser(owner, ct);
        if (!await Employer(owner, ct)) return new(OrganizationOutcome.Forbidden);
        if (!await Owns(owner, id, ct)) return new(OrganizationOutcome.NotFound);
        var row = await LockOrganization(id, ct);
        if (row is null) return new(OrganizationOutcome.NotFound);
        if (row.Version != version || version == long.MaxValue || row.Status == "Suspended") return new(OrganizationOutcome.Conflict);
        // Saving the form without a change must not hide a verified company's advertisements.
        if (Same(row, details)) return new(OrganizationOutcome.Saved, Snapshot(row));
        if (row.Status == "Verified") Decision(owner, row, "Pending", "Contact details changed; administrative re-verification required.");
        Apply(row, details);
        row.Status = "Pending";
        row.Version++;
        Audit(owner, row.Id, "Organization.Updated");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(OrganizationOutcome.Saved, Snapshot(row));
    }

    private async Task LockStaff(Guid actor, Guid session, CancellationToken ct)
    {
        await db.StaffAccounts.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffAccounts\" WHERE \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
        await db.StaffSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffSessions\" WHERE \"Id\" = {session} AND \"UserId\" = {actor} FOR UPDATE").AsNoTracking().ToListAsync(ct);
    }

    private async Task<bool> Staff(Guid actor, Guid session, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return await db.StaffAccounts.AnyAsync(a => a.UserId == actor && a.Enabled, ct) &&
            await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) &&
            !await db.PublicAccounts.AnyAsync(p => p.UserId == actor, ct) &&
            await db.StaffSessions.AnyAsync(s => s.UserId == actor && s.Id == session && s.RevokedAt == null && s.CreatedAt <= now && s.ExpiresAt > now, ct) &&
            await db.StaffPermissions.AnyAsync(p => p.UserId == actor && p.Permission == (int)StaffPermission.ReviewOrganizations, ct);
    }

    public async Task<IReadOnlyList<OrganizationSnapshot>?> ListForReviewAsync(Guid actor, Guid session, Guid? after, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockStaff(actor, session, ct);
        if (!await Staff(actor, session, ct)) return null;
        var query = db.Organizations.AsNoTracking();
        if (after is { } id) query = query.Where(o => o.Id.CompareTo(id) > 0);
        var rows = await query.OrderBy(o => o.Id).Take(50).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return rows.Select(Snapshot).ToArray();
    }

    public async Task<OrganizationResult> ReviewAsync(Guid actor, Guid session, Guid id, long version, string status, string reason, CancellationToken ct)
    {
        if (!OrganizationReviewPolicy.ValidReason(reason)) return new(OrganizationOutcome.Invalid);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockStaff(actor, session, ct);
        if (!await Staff(actor, session, ct)) return new(OrganizationOutcome.Forbidden);
        var row = await LockOrganization(id, ct);
        if (row is null) return new(OrganizationOutcome.NotFound);
        if (!await Staff(actor, session, ct)) return new(OrganizationOutcome.Forbidden);
        if (row.Version != version || version == long.MaxValue || !OrganizationReviewPolicy.Allows(row.Status, status))
            return new(OrganizationOutcome.Conflict);
        if (status == "Verified" && OrganizationDetails.Create(row.Name, row.ContactEmail, row.ContactPhone, row.City, row.Website, row.Sector, row.Summary, row.PublicListing).IsFailure)
            return new(OrganizationOutcome.Invalid);
        Decision(actor, row, status, reason.Trim());
        row.Status = status;
        row.Version++;
        Audit(actor, id, "Organization.Reviewed");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(OrganizationOutcome.Saved, Snapshot(row));
    }

    private void Decision(Guid actor, OrganizationRecord row, string next, string reason) =>
        db.Set<OrganizationReviewRecord>().Add(new OrganizationReviewRecord
        {
            Id = Guid.NewGuid(),
            ActorUserId = actor,
            OrganizationId = row.Id,
            FromStatus = row.Status,
            ToStatus = next,
            Reason = reason,
            OccurredAt = clock.GetUtcNow()
        });

    private void Audit(Guid actor, Guid id, string action) =>
        db.AuditEvents.Add(new AuditEventRecord
        {
            Id = Guid.NewGuid(),
            ActorUserId = actor,
            OrganizationId = id,
            TargetId = id,
            Action = action,
            OccurredAt = clock.GetUtcNow()
        });

    private static bool Same(OrganizationRecord row, OrganizationDetails details) =>
        row.Name == details.Name && row.ContactEmail == details.Email && row.ContactPhone == details.Phone &&
        row.City == details.City && row.Website == details.Website &&
        row.Sector == details.Sector && row.Summary == details.Summary && row.PublicListing == details.PublicListing;

    private static void Apply(OrganizationRecord row, OrganizationDetails details)
    {
        row.Name = details.Name; row.ContactEmail = details.Email; row.ContactPhone = details.Phone;
        row.City = details.City; row.Website = details.Website;
        row.Sector = details.Sector; row.Summary = details.Summary; row.PublicListing = details.PublicListing;
    }
    private static OrganizationSnapshot Snapshot(OrganizationRecord row) => new(row.Id, row.Name, row.Status,
        row.Version, row.ContactEmail, row.ContactPhone, row.City, row.Website, row.CreatedAt, row.Sector, row.Summary, row.PublicListing);
}
