using AlRabee.Application.Directories;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Jobs;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.Infrastructure.Directories;

internal static class DirectoryText
{
    // ILIKE pattern with the user's text treated literally.
    public static string Contains(string value) =>
        "%" + value.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}

public sealed class EfPublicOrganizationDirectory(AlRabeeDbContext db, TimeProvider clock) : IPublicOrganizationDirectory
{
    private IQueryable<Persistence.Records.Organizations.OrganizationRecord> Listed() =>
        db.Organizations.AsNoTracking().Where(o => o.Status == "Verified" && o.PublicListing);

    public async Task<PublicOrganizationPage> ListAsync(string? query, string? city, Guid? after, int limit, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var rows = Listed();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var pattern = DirectoryText.Contains(query);
            rows = rows.Where(o => EF.Functions.ILike(o.Name, pattern, "\\") || (o.Sector != null && EF.Functions.ILike(o.Sector, pattern, "\\")));
        }
        if (!string.IsNullOrWhiteSpace(city))
        {
            var pattern = DirectoryText.Contains(city);
            rows = rows.Where(o => o.City != null && EF.Functions.ILike(o.City, pattern, "\\"));
        }
        if (after is { } id) rows = rows.Where(o => o.Id.CompareTo(id) > 0);
        var visible = PublicJobVisibility.At(db, now);
        var page = await rows.OrderBy(o => o.Id).Take(limit + 1)
            .Select(o => new PublicOrganizationSummary(o.Id, o.Name, o.City, o.Sector, o.Website, visible.Count(j => j.OrganizationId == o.Id)))
            .ToListAsync(ct);
        var more = page.Count > limit;
        if (more) page.RemoveAt(page.Count - 1);
        return new(page, more ? page[^1].Id : null);
    }

    public async Task<PublicOrganizationProfile?> ReadAsync(Guid id, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var row = await Listed().SingleOrDefaultAsync(o => o.Id == id, ct);
        if (row is null) return null;
        var jobs = await PublicJobVisibility.At(db, now).Where(j => j.OrganizationId == id)
            .OrderByDescending(j => j.PublishedAt).ThenByDescending(j => j.Id).Take(50)
            .Select(j => new PublicOrganizationJob(j.Id, j.Title, j.City, j.EmploymentType, j.WorkMode, j.PublishedAt!.Value))
            .ToListAsync(ct);
        return new(new PublicOrganizationSummary(row.Id, row.Name, row.City, row.Sector, row.Website, jobs.Count), row.Summary, jobs);
    }
}

public sealed class EfAdministrationDirectory(AlRabeeDbContext db, TimeProvider clock) : IAdministrationDirectory
{
    private async Task<bool> Staff(Guid actor, Guid session, StaffPermission permission, CancellationToken ct)
    {
        // Same fencing as other staff operations: lock the account and session rows, then re-read current grants.
        var staff = (await db.StaffAccounts.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffAccounts\" WHERE \"UserId\" = {actor} FOR SHARE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var auth = (await db.StaffSessions.FromSqlInterpolated($"SELECT * FROM recruitment.\"StaffSessions\" WHERE \"Id\" = {session} AND \"UserId\" = {actor} FOR SHARE").AsNoTracking().ToListAsync(ct)).SingleOrDefault();
        var now = clock.GetUtcNow();
        return staff is { Enabled: true } && auth is not null && auth.RevokedAt == null && auth.CreatedAt <= now && auth.ExpiresAt > now &&
            await db.Users.AnyAsync(u => u.Id == actor && u.EmailConfirmed, ct) && !await db.PublicAccounts.AnyAsync(p => p.UserId == actor, ct) &&
            await db.StaffPermissions.AnyAsync(p => p.UserId == actor && p.Permission == (int)permission, ct);
    }

    // Member-initialized so that EF Core can translate later filters on the projection.
    private sealed class AccountRow
    {
        public Guid UserId { get; init; }
        public string DisplayName { get; init; } = "";
        public string Email { get; init; } = "";
        public string Kind { get; init; } = "";
        public bool EmailConfirmed { get; init; }
        public bool Suspended { get; init; }
        public bool Erased { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
    }

    private IQueryable<AccountRow> Accounts() =>
        from p in db.PublicAccounts.AsNoTracking()
        join u in db.Users.AsNoTracking() on p.UserId equals u.Id
        select new AccountRow
        {
            UserId = p.UserId,
            DisplayName = u.DisplayName,
            Email = p.Email,
            Kind = p.Kind,
            EmailConfirmed = u.EmailConfirmed,
            Suspended = p.Suspended,
            Erased = p.Erased,
            CreatedAt = u.CreatedAt
        };

    // Erased accounts keep only their identifier and state in administrative views.
    private static StaffAccountSummary Summary(AccountRow a) => new(a.UserId, a.Erased ? "" : a.DisplayName, a.Erased ? null : a.Email,
        a.Kind, a.EmailConfirmed, a.Suspended, a.Erased, a.CreatedAt);

    public async Task<StaffAccountPage?> ListAccountsAsync(Guid actor, Guid session, string? query, string? kind, string? state, Guid? after,
        int limit, CancellationToken ct)
    {
        if (!DirectoryPolicy.ValidQuery(query) || !DirectoryPolicy.ValidKind(kind) || !DirectoryPolicy.ValidState(state) ||
            limit is < 1 or > 50 || after == Guid.Empty) return null;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Staff(actor, session, StaffPermission.ManageUsers, ct)) return null;
        var rows = Accounts();
        if (kind is not null) rows = rows.Where(a => a.Kind == kind);
        rows = state switch
        {
            "Active" => rows.Where(a => !a.Suspended && a.EmailConfirmed && !a.Erased),
            "Suspended" => rows.Where(a => a.Suspended),
            "Unconfirmed" => rows.Where(a => !a.EmailConfirmed),
            _ => rows
        };
        if (!string.IsNullOrWhiteSpace(query))
        {
            var text = query.Trim();
            if (Guid.TryParse(text, out var id)) rows = rows.Where(a => a.UserId == id);
            else
            {
                var pattern = DirectoryText.Contains(text);
                rows = rows.Where(a => !a.Erased && (EF.Functions.ILike(a.DisplayName, pattern, "\\") || EF.Functions.ILike(a.Email, pattern, "\\")));
            }
        }
        if (after is { } cursor) rows = rows.Where(a => a.UserId.CompareTo(cursor) > 0);
        var page = (await rows.OrderBy(a => a.UserId).Take(limit + 1).ToListAsync(ct)).Select(Summary).ToList();
        await tx.CommitAsync(ct);
        var more = page.Count > limit;
        if (more) page.RemoveAt(page.Count - 1);
        return new(page, more ? page[^1].UserId : null);
    }

    public async Task<StaffAccountDetail?> ReadAccountAsync(Guid actor, Guid session, Guid user, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Staff(actor, session, StaffPermission.ManageUsers, ct)) return null;
        var found = await Accounts().SingleOrDefaultAsync(a => a.UserId == user, ct);
        if (found is null) return null;
        var account = Summary(found);
        var row = await db.PublicAccounts.AsNoTracking().SingleAsync(a => a.UserId == user, ct);
        var organizations = await (from m in db.Memberships.AsNoTracking()
                                   join o in db.Organizations.AsNoTracking() on m.OrganizationId equals o.Id
                                   where m.UserId == user
                                   orderby o.Name
                                   select new StaffAccountOrganization(o.Id, o.Name, o.Status, m.Role)).Take(20).ToListAsync(ct);
        var applications = await db.Applications.CountAsync(a => a.CandidateId == user, ct);
        var staffing = await db.StaffingRequests.CountAsync(r => r.SubmittedByUserId == user, ct);
        await tx.CommitAsync(ct);
        return new(account, row.Erased ? null : row.PhoneNumber, row.ModerationRevision, organizations, applications, staffing);
    }

    public async Task<IReadOnlyList<StaffMemberSummary>?> ListStaffAsync(Guid actor, Guid session, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await Staff(actor, session, StaffPermission.ManageStaff, ct)) return null;
        var members = await (from s in db.StaffAccounts.AsNoTracking()
                             join u in db.Users.AsNoTracking() on s.UserId equals u.Id
                             orderby u.DisplayName, u.Id
                             select new { s.UserId, u.DisplayName, u.NormalizedEmail, s.Enabled, u.CreatedAt }).Take(200).ToListAsync(ct);
        var ids = members.Select(m => m.UserId).ToArray();
        var grants = await db.StaffPermissions.AsNoTracking().Where(p => ids.Contains(p.UserId)).ToListAsync(ct);
        var sessions = await db.StaffSessions.AsNoTracking().Where(s => ids.Contains(s.UserId))
            .GroupBy(s => s.UserId).Select(g => new { UserId = g.Key, Last = g.Max(s => s.CreatedAt) }).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return members.Select(m => new StaffMemberSummary(m.UserId, m.DisplayName, m.NormalizedEmail.ToLowerInvariant(), m.Enabled,
            grants.Where(g => g.UserId == m.UserId).Select(g => ((StaffPermission)g.Permission).ToString()).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            m.CreatedAt, sessions.SingleOrDefault(s => s.UserId == m.UserId)?.Last)).ToArray();
    }
}
