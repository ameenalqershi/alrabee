using System.Diagnostics;
using System.Collections.Concurrent;
using AlRabee.Domain.Jobs;
using AlRabee.Infrastructure.Jobs;
using AlRabee.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlRabee.PersistenceTests;

internal static class FinalLoadScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, DateTimeOffset now, Guid visible, Guid hidden, Xunit.Abstractions.ITestOutputHelper output)
    {
        const int requests = 240, concurrency = 8;
        var elapsed = new ConcurrentBag<double>();
        var clock = new FixedClock(now);
        var rare = JobSearchCriteria.Create("فريدبحثتجريبي", null, null, null, null, null, 20, null, null).Value;
        var broad = JobSearchCriteria.Create(null, "عدن", null, null, null, null, 20, null, null).Value;
        var inject = JobSearchCriteria.Create("x' OR 1=1 --", null, null, null, null, null, 20, null, null).Value;
        await using (var warm = new AlRabeeDbContext(options))
        {
            Assert.Single((await new EfPublicJobSearch(warm, clock).SearchAsync(rare, default)).Items);
            Assert.Empty((await new EfPublicJobSearch(warm, clock).SearchAsync(inject, default)).Items);
            Assert.NotNull(await new EfPublicJobDetail(warm, clock).ReadAsync(visible, default));
        }
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        var total = Stopwatch.StartNew();
        await Parallel.ForEachAsync(Enumerable.Range(0, requests), new ParallelOptions { MaxDegreeOfParallelism = concurrency, CancellationToken = timeout.Token }, async (i, ct) =>
        {
            await using var db = new AlRabeeDbContext(options);
            var start = Stopwatch.GetTimestamp();
            switch (i % 4)
            {
                case 0: Assert.Single((await new EfPublicJobSearch(db, clock).SearchAsync(rare, ct)).Items); break;
                case 1:
                    var page = await new EfPublicJobSearch(db, clock).SearchAsync(broad, ct);
                    Assert.Equal(20, page.Items.Count); Assert.NotNull(page.Next); Assert.Equal(20, page.Items.Select(x => x.Id).Distinct().Count()); break;
                case 2: Assert.NotNull(await new EfPublicJobDetail(db, clock).ReadAsync(visible, ct)); break;
                default: Assert.Null(await new EfPublicJobDetail(db, clock).ReadAsync(hidden, ct)); break;
            }
            elapsed.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        });
        total.Stop();
        var values = elapsed.Order().ToArray();
        double Percentile(double p) => values[(int)Math.Ceiling(p * values.Length) - 1];
        output.WriteLine($"FINAL_LOAD requests={values.Length} concurrency={concurrency} errors=0 elapsedMs={total.Elapsed.TotalMilliseconds:F2} rps={requests / total.Elapsed.TotalSeconds:F2} p50Ms={Percentile(.50):F2} p95Ms={Percentile(.95):F2} p99Ms={Percentile(.99):F2} maxMs={values[^1]:F2}");
        Assert.Equal(requests, values.Length);
        Assert.True(Percentile(.95) < 2000, "Synthetic service/DB p95 regression above 2 seconds.");
    }
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
}
