using AlRabee.Application.Notifications;
using AlRabee.Domain.Notifications;
using AlRabee.Infrastructure.Notifications;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Applications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
namespace AlRabee.PersistenceTests;

internal static class NotificationScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, Guid app, Guid owner, Guid session, Guid other, Guid otherSession, Guid employer, Guid employerSession, DateTimeOffset now)
    {
        await using var db = new AlRabeeDbContext(options);
        var clock = new MutableClock(now);
        async Task<bool> Dispatch()
        {
            await using var context = new AlRabeeDbContext(options);
            return await new ApplicationNotificationDispatcher(context, clock, NullLogger<ApplicationNotificationDispatcher>.Instance).DispatchOneAsync(default);
        }
        async Task<T> User<T>(Func<EfUserNotifications, Task<T>> action)
        {
            await using var context = new AlRabeeDbContext(options);
            return await action(new EfUserNotifications(context, clock));
        }
        var events = db.Set<ApplicationOutboxRecord>();
        Assert.Equal(4, await events.CountAsync(e => e.ApplicationId == app));
        await events.Where(e => e.ApplicationId == app && e.EventType != "Application.Submitted").ExecuteUpdateAsync(s => s.SetProperty(e => e.NextAttemptAt, now.AddDays(1)));
        Assert.True((await User(s => s.PreferencesAsync(owner, session, default)))!.ApplicationStatusUpdates);
        Assert.Equal(NotificationOutcome.Success, await User(s => s.SetPreferencesAsync(owner, session, false, default)));
        var race = await Task.WhenAll(Dispatch(), Dispatch());
        Assert.Single(race, x => x);
        Assert.Single(await db.Notifications.Where(n => n.ApplicationId == app).ToListAsync());
        var page = (await User(s => s.ListAsync(owner, session, true, null, null, 20, default)))!;
        var item = Assert.Single(page.Items);
        Assert.Equal("Application.Submitted", item.Type);
        Assert.Equal(1, page.UnreadCount);
        Assert.Equal(app, item.ApplicationId);
        Assert.Empty((await User(s => s.ListAsync(other, otherSession, false, null, null, 20, default)))!.Items);
        Assert.Empty((await User(s => s.ListAsync(employer, employerSession, false, null, null, 20, default)))!.Items);
        Assert.Null(await User(s => s.ListAsync(owner, otherSession, false, null, null, 20, default)));
        Assert.Equal(NotificationOutcome.NotFound, await User(s => s.MarkAsync(other, otherSession, item.Id, true, default)));
        Assert.Equal(NotificationOutcome.Success, await User(s => s.MarkAsync(owner, session, item.Id, true, default)));
        Assert.Equal(NotificationOutcome.Success, await User(s => s.MarkAsync(owner, session, item.Id, true, default)));
        Assert.Equal(0, (await User(s => s.ListAsync(owner, session, true, null, null, 20, default)))!.UnreadCount);
        Assert.Equal(NotificationOutcome.Success, await User(s => s.MarkAsync(owner, session, item.Id, false, default)));
        // Opt-out consumes the terminal event without materializing notification, not a failure.
        await events.Where(e => e.ApplicationId == app && (e.EventType == "Application.Accepted" || e.EventType == "Application.Withdrawn")).ExecuteUpdateAsync(s => s.SetProperty(e => e.NextAttemptAt, (DateTimeOffset?)null));
        Assert.True(await Dispatch());
        Assert.Single(await db.Notifications.Where(n => n.ApplicationId == app).ToListAsync());
        Assert.Equal(NotificationOutcome.Success, await User(s => s.SetPreferencesAsync(owner, session, true, default)));
        await events.Where(e => e.ApplicationId == app && e.EventType == "Application.Review").ExecuteUpdateAsync(s => s.SetProperty(e => e.NextAttemptAt, (DateTimeOffset?)null));
        // Real PostgreSQL failure injection, no fake dispatcher.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION recruitment.test_notification_failure() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN
              RAISE EXCEPTION 'synthetic delivery failure'; END $$;
            CREATE TRIGGER test_notification_failure BEFORE INSERT ON recruitment."Notifications"
              FOR EACH ROW EXECUTE FUNCTION recruitment.test_notification_failure();
            """);
        try
        {
            Assert.True(await Dispatch());
            var review = await events.AsNoTracking().SingleAsync(e => e.ApplicationId == app && e.EventType == "Application.Review");
            Assert.Equal(1, review.Attempts);
            Assert.Equal(now.AddSeconds(30), review.NextAttemptAt);
            Assert.Null(review.ProcessedAt);
            Assert.False(await Dispatch());
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("""DROP TRIGGER test_notification_failure ON recruitment."Notifications"; DROP FUNCTION recruitment.test_notification_failure();""");
        }
        clock.Now = now.AddSeconds(30);
        Assert.True(await Dispatch());
        Assert.False(await Dispatch());
        var first = (await User(s => s.ListAsync(owner, session, false, null, null, 1, default)))!;
        Assert.NotNull(first.Next);
        var second = (await User(s => s.ListAsync(owner, session, false, first.Next!.CreatedAt, first.Next.Id, 1, default)))!;
        Assert.NotEqual(first.Items[0].Id, second.Items[0].Id);
        Assert.Equal(2, first.UnreadCount);
        // Replaying a committed outbox item cannot duplicate delivery.
        await events.Where(e => e.ApplicationId == app && e.EventType == "Application.Review").ExecuteUpdateAsync(s => s.SetProperty(e => e.ProcessedAt, (DateTimeOffset?)null));
        Assert.True(await Dispatch());
        Assert.Equal(2, await db.Notifications.CountAsync(n => n.ApplicationId == app));
        await events.Where(e => e.ApplicationId == app && e.EventType == "Application.Interview").ExecuteUpdateAsync(s => s.SetProperty(e => e.NextAttemptAt, (DateTimeOffset?)null));
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION recruitment.test_notification_failure() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN
              RAISE EXCEPTION 'synthetic permanent failure'; END $$;
            CREATE TRIGGER test_notification_failure BEFORE INSERT ON recruitment."Notifications"
              FOR EACH ROW EXECUTE FUNCTION recruitment.test_notification_failure();
            """);
        try
        {
            for (var i = 1; i <= NotificationPolicy.MaximumAttempts; i++)
            {
                Assert.True(await Dispatch());
                var failed = await events.AsNoTracking().SingleAsync(e => e.ApplicationId == app && e.EventType == "Application.Interview");
                Assert.Equal(i, failed.Attempts);
                Assert.Null(failed.ProcessedAt);
                if (i < NotificationPolicy.MaximumAttempts) clock.Now = failed.NextAttemptAt!.Value;
                else { Assert.NotNull(failed.FailedAt); Assert.Null(failed.NextAttemptAt); }
            }
            Assert.False(await Dispatch());
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("""DROP TRIGGER test_notification_failure ON recruitment."Notifications"; DROP FUNCTION recruitment.test_notification_failure();""");
        }
        Assert.Equal(2, await db.Notifications.CountAsync(n => n.ApplicationId == app));
    }
    private sealed class MutableClock(DateTimeOffset now) : TimeProvider
    { public DateTimeOffset Now { get; set; } = now; public override DateTimeOffset GetUtcNow() => Now; }
}
