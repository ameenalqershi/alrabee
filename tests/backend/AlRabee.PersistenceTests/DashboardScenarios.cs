using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Metrics;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Identity;
using AlRabee.Infrastructure.Persistence.Records.Organizations;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AlRabee.PersistenceTests;

internal static class DashboardScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, Guid app, Guid candidate, Guid candidateSession, Guid employer, Guid employerSession, Guid staff, Guid staffSession, DateTimeOffset now)
    {
        await using var db = new AlRabeeDbContext(options);
        var org = await db.Applications.Where(a => a.Id == app).Select(a => a.OrganizationId).SingleAsync();
        var otherOrg = Guid.NewGuid();
        db.Organizations.Add(new OrganizationRecord { Id = otherOrg, Name = "Synthetic isolated employer", Status = "Verified", CreatedAt = now });
        db.Memberships.Add(new MembershipRecord { UserId = employer, OrganizationId = org, Role = "Owner", CreatedAt = now });
        await db.SaveChangesAsync();
        var capture = new CommandCapture();
        var observed = new DbContextOptionsBuilder<AlRabeeDbContext>(options).AddInterceptors(capture).Options;
        await using var context = new AlRabeeDbContext(observed);
        var svc = new EfRecruitmentDashboard(context, new FixedClock(now));
        Assert.Null(await svc.EmployerAsync(candidate, candidateSession, org, default));
        Assert.Null(await svc.EmployerAsync(employer, candidateSession, org, default));
        Assert.Null(await svc.EmployerAsync(employer, employerSession, otherOrg, default));
        Assert.Null(await svc.EmployerAsync(employer, employerSession, Guid.NewGuid(), default));
        capture.Commands.Clear();
        var own = (await svc.EmployerAsync(employer, employerSession, org, default))!;
        Assert.Equal(11, own.Staffing.Total);
        Assert.Equal(9, own.Staffing.Approved);
        Assert.Equal(1, own.Staffing.Submitted);
        Assert.Equal(1, own.Staffing.Cancelled);
        Assert.Equal(own.Staffing, (await svc.EmployerAsync(employer, employerSession, null, default))!.Staffing);
        Assert.NotEmpty(capture.Commands);
        Assert.All(capture.Commands, sql =>
        {
            Assert.DoesNotContain("\"Applications\"", sql);
            Assert.DoesNotContain("\"Documents\"", sql);
            Assert.DoesNotContain("\"Jobs\"", sql);
            Assert.DoesNotContain("\"Profiles\"", sql);
            Assert.DoesNotContain("\"ApplicationEvaluations\"", sql);
            Assert.DoesNotContain("\"Interviews\"", sql);
        });
        Assert.Null(await svc.StaffAsync(employer, employerSession, org, default));
        Assert.Null(await svc.StaffAsync(staff, staffSession, org, default));
        foreach (var permission in new[] { StaffPermission.ReviewStaffing, StaffPermission.PublishJob, StaffPermission.CoordinateInterviews })
        {
            db.StaffPermissions.Add(new StaffPermissionRecord { UserId = staff, Permission = (int)permission });
            await db.SaveChangesAsync();
            if (permission != StaffPermission.CoordinateInterviews)
                Assert.Null(await svc.StaffAsync(staff, staffSession, org, default));
        }
        var dashboard = (await svc.StaffAsync(staff, staffSession, org, default))!;
        Assert.Equal(own.Staffing, dashboard.Staffing);
        Assert.Equal(11, dashboard.Advertisements.Total);
        Assert.Equal(1, dashboard.Advertisements.Draft);
        Assert.Equal(1, dashboard.Advertisements.Pending);
        Assert.Equal(7, dashboard.Advertisements.Published);
        Assert.Equal(1, dashboard.Advertisements.Closed);
        Assert.Equal(1, dashboard.Advertisements.Rejected);
        Assert.Equal(3, dashboard.Advertisements.PubliclyVisible);
        Assert.Equal(1, dashboard.Applications.Total);
        Assert.Equal(1, dashboard.Applications.Review);
        Assert.Equal(0, dashboard.Applications.Interview);
        Assert.Equal(0, dashboard.Interviews.Total);
        Assert.Equal(0, (await svc.StaffAsync(staff, staffSession, otherOrg, default))!.Applications.Total);
        Assert.True((await svc.StaffAsync(staff, staffSession, null, default))!.Staffing.Total >= own.Staffing.Total);
        Assert.Null(await svc.StaffAsync(staff, Guid.NewGuid(), org, default));
        await db.StaffPermissions.Where(p => p.UserId == staff && p.Permission == (int)StaffPermission.CoordinateInterviews).ExecuteDeleteAsync();
        Assert.Null(await svc.StaffAsync(staff, staffSession, org, default));
        await db.Memberships.Where(m => m.UserId == employer && m.OrganizationId == org).ExecuteDeleteAsync();
        Assert.Null(await svc.EmployerAsync(employer, employerSession, org, default));
        Assert.Equal(0, (await svc.EmployerAsync(employer, employerSession, null, default))!.Staffing.Total);
    }
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
    private sealed class CommandCapture : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        { Commands.Add(command.CommandText); return base.ReaderExecutingAsync(command, eventData, result, cancellationToken); }
    }
}
