using System.Net;
using System.Text.Json;
using AlRabee.Application.Jobs;
using AlRabee.Domain.Jobs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlRabee.IntegrationTests;

public sealed class PublicJobSearchEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Anonymous_search_returns_only_public_projection()
    {
        var search = new SearchStub();
        using var host = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IPublicJobSearch>();
            s.AddSingleton<IPublicJobSearch>(search);
        }));
        using var client = host.CreateClient();
        using var response = await client.GetAsync("/api/v1/jobs?q=" + Uri.EscapeDataString("إِدَارَة") + "&limit=1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("ادارة", search.Criteria!.Query);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var item = json.RootElement.GetProperty("items")[0];
        Assert.Equal(new[] { "category", "city", "employmentType", "expiresAt", "id", "minimumExperienceYears", "publishedAt", "title", "workMode" },
            item.EnumerateObject().Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal("SearchPublicJobs", (await ReadOperation(client)).GetString());
        using var invalid = await client.GetAsync("/api/v1/jobs?limit=51");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var cursor = await client.GetAsync("/api/v1/jobs?beforeId=" + Guid.NewGuid());
        Assert.Equal(HttpStatusCode.BadRequest, cursor.StatusCode);
    }

    [Fact]
    public async Task Combined_query_binds_repeated_values_and_rejects_bad_parameters()
    {
        var search = new SearchStub();
        using var host = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IPublicJobSearch>(); s.AddSingleton<IPublicJobSearch>(search);
        }));
        using var client = host.CreateClient();
        using var response = await client.GetAsync("/api/v1/jobs?q=Developer&city=" + Uri.EscapeDataString("عَدَن") + "&city=" + Uri.EscapeDataString("صنعاء") + "&workMode=Remote&workMode=Hybrid&employmentType=FullTime&employmentType=PartTime&category=" + Uri.EscapeDataString("تقنية") + "&experienceYears=3&publishedSince=2026-01-01T00:00:00Z&limit=20");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new[] { "Hybrid", "Remote" }, search.Criteria!.WorkModes);
        Assert.Equal(2, search.Criteria.Cities.Count);
        Assert.Contains("عدن", search.Criteria.Cities);
        Assert.Equal(new[] { "FullTime", "PartTime" }, search.Criteria.EmploymentTypes);
        Assert.Equal(3, search.Criteria.ExperienceYears);
        foreach (var query in new[] { "workMode=maybe", "workMode=", "workMode=Remote,Hybrid", "city=", "employmentType=none", "category=", "limit=bad", "experienceYears=NaN", "publishedSince=invalid", "beforeId=bad", "q=a&q=b", string.Join("&", Enumerable.Repeat("workMode=Remote", 11)) })
        {
            using var invalid = await client.GetAsync("/api/v1/jobs?" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
        using var live = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var parameters = live.RootElement.GetProperty("paths").GetProperty("/api/v1/jobs").GetProperty("get").GetProperty("parameters");
        foreach (var name in new[] { "city", "workMode", "employmentType", "category" })
        {
            var parameter = Assert.Single(parameters.EnumerateArray(), p => p.GetProperty("name").GetString() == name);
            Assert.Equal("array", parameter.GetProperty("schema").GetProperty("type").GetString());
            Assert.Equal(10, parameter.GetProperty("schema").GetProperty("maxItems").GetInt32());
        }
        Assert.Equal("integer", Assert.Single(parameters.EnumerateArray(), p => p.GetProperty("name").GetString() == "limit").GetProperty("schema").GetProperty("type").GetString());
        Assert.Equal("uuid", Assert.Single(parameters.EnumerateArray(), p => p.GetProperty("name").GetString() == "beforeId").GetProperty("schema").GetProperty("format").GetString());
    }

    private static async Task<JsonElement> ReadOperation(HttpClient client)
    {
        using var live = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        return live.RootElement.GetProperty("paths").GetProperty("/api/v1/jobs").GetProperty("get").GetProperty("operationId").Clone();
    }

    private sealed class SearchStub : IPublicJobSearch
    {
        public JobSearchCriteria? Criteria { get; private set; }
        public Task<PublicJobPage> SearchAsync(JobSearchCriteria criteria, CancellationToken ct)
        {
            Criteria = criteria;
            var row = new PublicJobSummary(Guid.NewGuid(), "إدارة", "عدن", "FullTime", DateTimeOffset.UnixEpoch, null);
            return Task.FromResult(new PublicJobPage([row], new PublicJobCursor(row.PublishedAt, row.Id)));
        }
    }
}
