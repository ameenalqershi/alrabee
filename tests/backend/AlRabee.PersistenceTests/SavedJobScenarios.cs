using AlRabee.Application.Jobs;
using AlRabee.Infrastructure.Jobs;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.PersistenceTests;

internal static class SavedJobScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, Guid[] visible, Guid hidden, DateTimeOffset now)
    {
        await using var db = new AlRabeeDbContext(options);
        async Task<Guid> Find(string email) => await db.Users.Where(u => u.NormalizedEmail == email).Select(u => u.Id).SingleAsync();
        var owner = await Find("PROFILE-OWNER@EXAMPLE.INVALID");
        var other = await Find("PROFILE-OTHER@EXAMPLE.INVALID");
        var employer = await Find("PROFILE-EMPLOYER@EXAMPLE.INVALID");
        var clock = new FixedClock(now);
        async Task<SavedJobOutcome> Save(Guid user, Guid job)
        {
            await using var context = new AlRabeeDbContext(options);
            return await new EfSavedJobs(context, clock).SaveAsync(user, job, default);
        }
        var saved = new EfSavedJobs(db, clock);
        Assert.Equal(SavedJobOutcome.Forbidden, await Save(employer, visible[0]));
        Assert.Equal(SavedJobOutcome.NotFound, await Save(owner, hidden));
        Assert.Equal(SavedJobOutcome.NotFound, await Save(owner, Guid.NewGuid()));
        var race = await Task.WhenAll(Save(owner, visible[0]), Save(owner, visible[0]));
        Assert.All(race, outcome => Assert.Equal(SavedJobOutcome.Success, outcome));
        Assert.Equal(1, await db.SavedJobs.CountAsync(x => x.UserId == owner && x.JobId == visible[0]));
        Assert.Empty((await saved.ListAsync(other, null, null, 20, default))!.Items);
        Assert.Null(await saved.ListAsync(employer, null, null, 20, default));
        Assert.Equal(SavedJobOutcome.Success, await saved.RemoveAsync(other, visible[0], default));
        Assert.Equal(1, await db.SavedJobs.CountAsync(x => x.UserId == owner && x.JobId == visible[0]));
        Assert.Equal(SavedJobOutcome.Success, await Save(owner, visible[1]));
        Assert.Equal(SavedJobOutcome.Success, await Save(owner, visible[2]));
        var first = (await saved.ListAsync(owner, null, null, 1, default))!;
        var second = (await saved.ListAsync(owner, first.Next!.SavedAt, first.Next.JobId, 1, default))!;
        var third = (await saved.ListAsync(owner, second.Next!.SavedAt, second.Next.JobId, 1, default))!;
        Assert.Null(third.Next);
        Assert.Equal(3, new[] { first.Items[0].JobId, second.Items[0].JobId, third.Items[0].JobId }.Distinct().Count());
        await db.Jobs.Where(j => j.Id == visible[0]).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Closed"));
        var unavailable = Assert.Single((await saved.ListAsync(owner, null, null, 20, default))!.Items, x => x.JobId == visible[0]);
        Assert.Equal("Unavailable", unavailable.Availability);
        Assert.Null(unavailable.Job);
        Assert.Equal(SavedJobOutcome.Success, await Save(owner, visible[0]));
        Assert.Equal(SavedJobOutcome.NotFound, await Save(other, visible[0]));
        Assert.Equal(SavedJobOutcome.Success, await saved.RemoveAsync(owner, visible[0], default));
        Assert.Equal(SavedJobOutcome.Success, await saved.RemoveAsync(owner, visible[0], default));
        Assert.Equal(2, (await saved.ListAsync(owner, null, null, 20, default))!.Items.Count);
        await db.Jobs.Where(j => j.Id == visible[0]).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Published"));
    }
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
