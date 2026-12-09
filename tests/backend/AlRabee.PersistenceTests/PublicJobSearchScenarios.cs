using AlRabee.Domain.Jobs;
using AlRabee.Infrastructure.Jobs;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Persistence.Records.Jobs;
using AlRabee.Infrastructure.Persistence.Records.Organizations;
using AlRabee.Infrastructure.Persistence.Records.Staffing;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace AlRabee.PersistenceTests;

internal static class PublicJobSearchScenarios
{
    public static async Task VerifyAsync(DbContextOptions<AlRabeeDbContext> options, Guid user, Guid staff, Xunit.Abstractions.ITestOutputHelper output)
    {
        await using var db = new AlRabeeDbContext(options);
        var now = new DateTimeOffset(2026, 1, 5, 0, 0, 0, TimeSpan.Zero);
        var created = now.AddDays(-2);
        var published = now.AddDays(-1);
        var org = Guid.NewGuid();
        var suspended = Guid.NewGuid();
        db.Organizations.AddRange(
            new OrganizationRecord { Id = org, Name = "Synthetic PRIVATE organization", ContactEmail = "private@example.invalid", ContactPhone = "+967777123456", Status = "Verified", CreatedAt = created },
            new OrganizationRecord { Id = suspended, Name = "Synthetic suspended search", Status = "Suspended", CreatedAt = created });
        await db.SaveChangesAsync();
        var rows = new List<JobRecord>();
        void Add(string title, string status, Guid organization, string originStatus = "Approved",
            DateTimeOffset? expiry = null, DateTimeOffset? date = null, bool legacy = false, string employment = "FullTime", string? category = null, int? years = null)
        {
            var origin = Guid.NewGuid();
            if (!legacy)
                db.StaffingRequests.Add(new StaffingRequestRecord
                {
                    Id = origin,
                    OrganizationId = organization,
                    SubmittedByUserId = user,
                    Title = title,
                    Headcount = 1,
                    City = "عدن",
                    EmploymentType = employment,
                    Requirements = "Synthetic",
                    Status = originStatus,
                    CreatedAt = created,
                    UpdatedAt = created
                });
            var publication = status == "Published" || status == "Closed" ? date ?? published : (DateTimeOffset?)null;
            rows.Add(new JobRecord
            {
                Id = Guid.NewGuid(),
                OrganizationId = organization,
                StaffingRequestId = legacy ? null : origin,
                CreatedByAdminId = legacy ? null : staff,
                PublishedByAdminId = legacy || publication is null ? null : staff,
                Title = title,
                Description = "Synthetic إِدَارَة 100% quality",
                City = "عَدَن",
                EmploymentType = employment,
                Status = status,
                CreatedAt = created,
                PublishedAt = publication,
                ExpiresAt = expiry,
                Category = category,
                MinimumExperienceYears = years
            });
        }
        Add("إِدَارَة تقنية أ", "Published", org, category: "تِقْنِيَة", years: 2);
        Add("إدارة تقنية ب", "Published", org, category: "تقنية", years: 5);
        Add("إدارة تقنية ج", "Published", org, employment: "Contract");
        Add("إدارة مخفية", "Draft", org);
        Add("إدارة معلقة", "Pending", org);
        Add("إدارة مغلقة", "Closed", org);
        Add("إدارة مرفوضة", "Rejected", org);
        Add("إدارة ملغاة", "Published", org, "Cancelled");
        Add("إدارة منتهية", "Published", org, expiry: now);
        Add("إدارة مستقبلية", "Published", org, date: now.AddDays(1));
        Add("إدارة غير معتمدة", "Published", org, "Submitted");
        Add("إدارة جهة موقوفة", "Published", suspended);
        Add("إدارة قديمة", "Published", org, legacy: true);
        await db.SaveChangesAsync();
        db.Jobs.AddRange(rows);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var service = new EfPublicJobSearch(db, new FixedClock(now));
        async Task<AlRabee.Application.Jobs.PublicJobPage> Search(string? q = "ادارة", string? city = "عدن",
            string? employment = null, DateTimeOffset? since = null, DateTimeOffset? before = null, Guid? id = null, int limit = 20, string? category = null, int? experienceYears = null)
            => await service.SearchAsync(JobSearchCriteria.Create(q, city, employment, since, before, id, limit, category, experienceYears).Value, default);
        var all = await Search();
        Assert.Equal(3, all.Items.Count);
        Assert.All(all.Items, x => Assert.Contains(x.Id, rows.Take(3).Select(r => r.Id)));
        Assert.Null(all.Next);
        var detail = new EfPublicJobDetail(db, new FixedClock(now));
        foreach (var visible in rows.Take(3))
        {
            var result = await detail.ReadAsync(visible.Id, default);
            Assert.NotNull(result);
            Assert.Equal(visible.Title, result.Title);
            Assert.Equal(visible.Description, result.Description);
            Assert.Equal(visible.Category, result.Category);
            Assert.Equal(visible.MinimumExperienceYears, result.MinimumExperienceYears);
        }
        foreach (var hidden in rows.Skip(3))
            Assert.Null(await detail.ReadAsync(hidden.Id, default));
        Assert.Null(await detail.ReadAsync(Guid.NewGuid(), default));
        Assert.Null(await detail.ReadAsync(Guid.Empty, default));
        await SavedJobScenarios.VerifyAsync(options, rows.Take(3).Select(j => j.Id).ToArray(), rows[3].Id, now);
        await ApplicationSubmissionScenarios.VerifyAsync(options, rows.Take(3).Select(j => j.Id).ToArray(), rows[3].Id, now);
        // Changes in origin/visibility apply immediately to the same public ID.
        var changed = rows[0];
        await db.StaffingRequests.Where(s => s.Id == changed.StaffingRequestId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "CancellationRequested"));
        Assert.Null(await detail.ReadAsync(changed.Id, default));
        await db.StaffingRequests.Where(s => s.Id == changed.StaffingRequestId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Approved"));
        Assert.NotNull(await detail.ReadAsync(changed.Id, default));
        await db.Jobs.Where(j => j.Id == changed.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Closed"));
        Assert.Null(await detail.ReadAsync(changed.Id, default));
        await db.Jobs.Where(j => j.Id == changed.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Published"));
        Assert.NotNull(await detail.ReadAsync(changed.Id, default));
        Assert.Equal(2, (await Search(employment: "FullTime")).Items.Count);
        Assert.Single((await Search(employment: "Contract")).Items);
        Assert.Empty((await Search(city: "صنعاء")).Items);
        Assert.Equal(2, (await Search(category: "تقنية")).Items.Count);
        Assert.Single((await Search(experienceYears: 2)).Items);
        Assert.Empty((await Search(experienceYears: 1)).Items);
        Assert.Single((await Search(category: "تقنية", experienceYears: 3)).Items);
        Assert.Empty((await Search(since: now)).Items);
        Assert.Equal(3, (await Search(q: "100%")).Items.Count);
        Assert.Empty((await Search(q: "10_")).Items);
        var first = await Search(limit: 1);
        var second = await Search(before: first.Next!.PublishedAt, id: first.Next.Id, limit: 1);
        var third = await Search(before: second.Next!.PublishedAt, id: second.Next.Id, limit: 1);
        Assert.Equal(all.Items.Select(x => x.Id), new[] { first.Items[0].Id, second.Items[0].Id, third.Items[0].Id });
        Assert.Null(third.Next);
        // Synthetic isolated search qualification: a rare token among 5,000 normal published ads.
        // Each fixture has its own staffing origin; no production data or forced planner setting.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            WITH origins AS (
                INSERT INTO recruitment."StaffingRequests"
                    ("Id","OrganizationId","SubmittedByUserId","Title","Headcount","City","EmploymentType","Requirements","Status","Revision","CreatedAt","UpdatedAt")
                SELECT gen_random_uuid(), {org}, {user}, CASE WHEN n=5000 THEN 'فريدبحثتجريبي' ELSE 'Synthetic ordinary engineer' END,
                    1,'عدن','FullTime','Synthetic','Approved',0,{created},{created}
                FROM generate_series(1,5000) n RETURNING "Id","Title"
            )
            INSERT INTO recruitment."Jobs" ("Id","OrganizationId","StaffingRequestId","CreatedByAdminId","PublishedByAdminId","Title","Description","City","EmploymentType","Status","Revision","CreatedAt","PublishedAt")
            SELECT gen_random_uuid(),{org},"Id",{staff},{staff},"Title",'Synthetic','عدن','FullTime','Published',0,{created},{published} FROM origins
            """);
        // Flush the GIN pending list as normal PostgreSQL maintenance would after a bulk load.
        await db.Database.ExecuteSqlRawAsync("VACUUM (ANALYZE) recruitment.\"Jobs\"");
        await db.Database.ExecuteSqlRawAsync("ANALYZE recruitment.\"StaffingRequests\"; ANALYZE recruitment.\"Organizations\";");
        var trigramCount = await db.Database.SqlQueryRaw<int>("SELECT cardinality(show_trgm('فريدبحثتجريبي')) AS \"Value\"").SingleAsync();
        output.WriteLine("Arabic trigram count: " + trigramCount);
        Assert.True(trigramCount > 3, "Database locale must support Arabic trigrams");
        Assert.Single((await Search(q: "فريدبحثتجريبي", city: null)).Items);
        await db.Database.OpenConnectionAsync();
        await using (var command = db.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = """
                EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON)
                SELECT j."Id",j."Title",j."City",j."EmploymentType",j."PublishedAt",j."ExpiresAt",j."Category",j."MinimumExperienceYears"
                FROM recruitment."Jobs" j
                JOIN recruitment."StaffingRequests" s ON s."Id"=j."StaffingRequestId" AND s."OrganizationId"=j."OrganizationId"
                JOIN recruitment."Organizations" o ON o."Id"=j."OrganizationId"
                WHERE j."Status"='Published' AND j."CreatedByAdminId" IS NOT NULL AND j."PublishedByAdminId" IS NOT NULL
                  AND j."PublishedAt" <= TIMESTAMPTZ '2026-01-05T00:00:00Z'
                  AND (j."ExpiresAt" IS NULL OR j."ExpiresAt" > TIMESTAMPTZ '2026-01-05T00:00:00Z')
                  AND s."Status"='Approved' AND o."Status"='Verified' AND j."SearchText" LIKE '%فريدبحثتجريبي%'
                ORDER BY j."PublishedAt" DESC,j."Id" DESC LIMIT 21
                """;
            var plan = (string)(await command.ExecuteScalarAsync())!;
            output.WriteLine("BE-07 synthetic 5000-row equivalent search plan:\n" + plan);
            Assert.Contains("IX_Jobs_SearchText", plan);
        }
        await db.Database.CloseConnectionAsync();
        await FinalLoadScenarios.VerifyAsync(options, now, rows[0].Id, rows[3].Id, output);
        await SubmissionLoadScenarios.VerifyAsync(options, now, rows[0].Id, rows[3].Id, output);
        // Keep old fixtures unchanged until the original regression and load suites have completed.
        await db.Jobs.Where(j => j.Id == rows[0].Id).ExecuteUpdateAsync(s => s.SetProperty(j => j.WorkMode, "Remote"));
        await db.Jobs.Where(j => j.Id == rows[1].Id).ExecuteUpdateAsync(s => s.SetProperty(j => j.WorkMode, "Hybrid"));
        // A known mode must never make an otherwise ineligible job visible.
        var hiddenIds = rows.Skip(3).Select(x => x.Id).ToArray();
        await db.Jobs.Where(j => hiddenIds.Contains(j.Id)).ExecuteUpdateAsync(s => s.SetProperty(j => j.WorkMode, "Remote"));
        var originalCount = rows.Count;
        Add("Developer unrestricted", "Published", org, employment: "PartTime", category: "تقنية", years: 1);
        Add("Developer Sanaa", "Published", org, employment: "Contract", category: "تصميم", years: 2);
        Add("Developer Aden", "Published", org, employment: "FullTime", category: "تقنية", years: 3);
        Add("Developer OnSite", "Published", org, employment: "FullTime", category: "تقنية", years: 3);
        var extra = rows.Skip(originalCount).ToArray();
        extra[0].City = ""; extra[0].WorkMode = "Remote";
        extra[1].City = "صنعاء"; extra[1].WorkMode = "Hybrid";
        extra[2].WorkMode = "Remote"; extra[3].WorkMode = "OnSite";
        await db.SaveChangesAsync();
        db.Jobs.AddRange(extra); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        async Task<AlRabee.Application.Jobs.PublicJobPage> Combined(string? q = null, string?[]? cities = null, string?[]? modes = null,
            string?[]? types = null, string?[]? categories = null, int? experience = null, DateTimeOffset? since = null,
            DateTimeOffset? before = null, Guid? cursor = null, int limit = 50)
            => await service.SearchAsync(JobSearchCriteria.CreateCombined(q, cities ?? [], types ?? [], since, before, cursor, limit, categories ?? [], experience, modes ?? []).Value, default);
        Assert.Contains((await Combined(modes: ["Remote"])).Items, x => x.Id == extra[0].Id && x.City == "" && x.WorkMode == "Remote");
        Assert.Equal(extra[3].Id, Assert.Single((await Combined("Developer", modes: ["OnSite"])).Items).Id);
        Assert.Equal(extra[1].Id, Assert.Single((await Combined("Developer", modes: ["Hybrid"])).Items).Id);
        Assert.DoesNotContain((await Combined(modes: ["Remote"])).Items, x => hiddenIds.Contains(x.Id) || x.Id == rows[2].Id);
        Assert.Null((await detail.ReadAsync(rows[2].Id, default))!.WorkMode);
        Assert.Equal("Remote", (await detail.ReadAsync(extra[0].Id, default))!.WorkMode);
        Assert.Equal(extra[2].Id, Assert.Single((await Combined("Developer", ["عَدَن"], ["Remote"], ["FullTime"], ["تقنية"], 3, published)).Items).Id);
        Assert.Empty((await Combined("Developer", ["عدن"], ["Remote"], ["Contract"], ["تقنية"], 3, published)).Items);
        var combined = await Combined("Developer", ["عدن", "صنعاء"], ["Remote", "Hybrid"], ["FullTime", "Contract"], ["تِقْنِيَة", "تصميم"], 3, published);
        Assert.Equal(2, combined.Items.Count);
        Assert.All(combined.Items, x => Assert.Contains(x.Id, new[] { extra[1].Id, extra[2].Id }));
        var p1 = await Combined("Developer", ["عدن", "صنعاء"], ["Remote", "Hybrid"], ["FullTime", "Contract"], ["تقنية", "تصميم"], 3, published, limit: 1);
        Assert.NotNull(p1.Next);
        var p2 = await Combined("Developer", ["عدن", "صنعاء"], ["Remote", "Hybrid"], ["FullTime", "Contract"], ["تقنية", "تصميم"], 3, published, p1.Next.PublishedAt, p1.Next.Id, 1);
        Assert.Null(p2.Next);
        Assert.Equal(combined.Items.Select(x => x.Id), p1.Items.Concat(p2.Items).Select(x => x.Id));
        // Real persisted search plan with the exact generated EF SQL and parameter values.
        // Keep modes selective: 5,000 bulk ads are onsite, with only a few remote matches.
        await db.Jobs.Where(j => j.Title == "Synthetic ordinary engineer" || j.Title == "فريدبحثتجريبي").ExecuteUpdateAsync(s => s.SetProperty(j => j.WorkMode, "OnSite"));
        await db.Database.ExecuteSqlRawAsync("VACUUM (ANALYZE) recruitment.\"Jobs\"");
        var capture = new SearchCapture();
        var capturedOptions = new DbContextOptionsBuilder<AlRabeeDbContext>(options).AddInterceptors(capture).Options;
        await using (var captured = new AlRabeeDbContext(capturedOptions))
        {
            var result = await new EfPublicJobSearch(captured, new FixedClock(now)).SearchAsync(
                JobSearchCriteria.Create(null, null, null, null, null, null, 20, workMode: "Remote").Value, default);
            Assert.Equal(3, result.Items.Count);
            Assert.All(result.Items, x => Assert.Equal("Remote", x.WorkMode));
            await captured.Database.OpenConnectionAsync();
            await using var explain = (NpgsqlCommand)captured.Database.GetDbConnection().CreateCommand();
            explain.CommandText = "EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) " + capture.Sql;
            explain.Parameters.AddRange(capture.Parameters);
            var plan = (string)(await explain.ExecuteScalarAsync())!;
            output.WriteLine("BE_REMOTE_EXPLAIN actual parameterized EF SQL:\n" + plan);
            Assert.Contains("IX_Jobs_WorkMode_PublishedAt_Id", plan);
        }
        var invalid = await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            await using var bad = new AlRabeeDbContext(options);
            var row = await bad.Jobs.SingleAsync(j => j.Id == extra[2].Id);
            row.WorkMode = "Maybe"; await bad.SaveChangesAsync();
        });
        Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(invalid.InnerException).SqlState);
        var invalidCity = await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            await using var bad = new AlRabeeDbContext(options);
            var row = await bad.Jobs.SingleAsync(j => j.Id == extra[0].Id);
            row.WorkMode = "Hybrid"; await bad.SaveChangesAsync();
        });
        Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(invalidCity.InnerException).SqlState);
        output.WriteLine("BE_REMOTE_PERSISTENCE passed: all modes, legacy null, unrestricted remote, all combined filters, OR/AND, cursor, hidden rows and real indexed EF SQL.");
        await db.Organizations.Where(o => o.Id == org).ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, "Suspended"));
        Assert.Empty((await Search()).Items);
        Assert.Null(await detail.ReadAsync(rows[0].Id, default));
        var indexCount = await db.Database.SqlQueryRaw<int>("""
            SELECT count(*)::int AS "Value" FROM pg_indexes WHERE schemaname='recruitment' AND tablename='Jobs'
            AND indexname IN ('IX_Jobs_SearchText','IX_Jobs_PublishedAt_Id','IX_Jobs_SearchCity_EmploymentType_PublishedAt_Id','IX_Jobs_SearchCategory_MinimumExperienceYears')
            """).SingleAsync();
        Assert.Equal(4, indexCount);
        await OperationsScenarios.VerifyAsync(options, rows[8].Id, rows[0].Id, now, output);
    }

    private sealed class SearchCapture : DbCommandInterceptor
    {
        public string Sql { get; private set; } = "";
        public NpgsqlParameter[] Parameters { get; private set; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.StartsWith("SELECT", StringComparison.Ordinal))
            {
                Sql = command.CommandText; Parameters = command.Parameters.Cast<NpgsqlParameter>().Select(p => (NpgsqlParameter)((ICloneable)p).Clone()).ToArray();
            }
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
