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
        Assert.Equal(new[] { "category", "city", "employmentType", "expiresAt", "id", "minimumExperienceYears", "publishedAt", "title" },
            item.EnumerateObject().Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal("SearchPublicJobs", (await ReadOperation(client)).GetString());
        using var invalid = await client.GetAsync("/api/v1/jobs?limit=51");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var cursor = await client.GetAsync("/api/v1/jobs?beforeId=" + Guid.NewGuid());
        Assert.Equal(HttpStatusCode.BadRequest, cursor.StatusCode);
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
