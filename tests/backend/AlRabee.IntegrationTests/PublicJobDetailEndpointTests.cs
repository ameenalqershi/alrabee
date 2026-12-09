using System.Net;
using System.Text.Json;
using AlRabee.Application.Jobs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlRabee.IntegrationTests;

public sealed class PublicJobDetailEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("FullTime", "FULL_TIME")]
    [InlineData("PartTime", "PART_TIME")]
    [InlineData("Contract", "CONTRACTOR")]
    [InlineData("Internship", "INTERN")]
    [InlineData("Temporary", "TEMPORARY")]
    [InlineData("LegacyUnknown", null)]
    public async Task Anonymous_detail_projects_public_fields_and_safe_structured_data(string type, string? mapped)
    {
        var id = Guid.NewGuid();
        var published = DateTimeOffset.UnixEpoch.AddYears(50);
        var stub = new DetailStub(new(id, "مهندس", "Public description <script>synthetic</script>", "عدن",
            type, published, type == "FullTime" ? published.AddDays(1) : null, "تقنية", 2));
        using var host = Host(stub);
        using var client = host.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/jobs/" + id);
        request.Headers.Host = "untrusted.example.invalid";
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var body = json.RootElement;
        Assert.Equal(new[] { "canonicalPath", "category", "city", "description", "employmentType", "expiresAt", "id",
            "minimumExperienceYears", "publishedAt", "structuredData", "title", "workMode" },
            body.EnumerateObject().Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal($"/jobs/{id:D}", body.GetProperty("canonicalPath").GetString());
        var data = body.GetProperty("structuredData");
        Assert.Equal("https://schema.org", data.GetProperty("@context").GetString());
        Assert.Equal("JobPosting", data.GetProperty("@type").GetString());
        Assert.Equal("Confidential", data.GetProperty("hiringOrganization").GetProperty("name").GetString());
        Assert.Equal(new[] { "@type", "name" }, data.GetProperty("hiringOrganization").EnumerateObject().Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal("عدن", data.GetProperty("jobLocation").GetProperty("address").GetProperty("addressLocality").GetString());
        Assert.Equal(published, data.GetProperty("datePosted").GetDateTimeOffset());
        Assert.Equal(type == "FullTime", data.TryGetProperty("validThrough", out _));
        Assert.Equal(mapped, data.TryGetProperty("employmentType", out var value) ? value.GetString() : null);
        Assert.Equal(stub.Job.Description, body.GetProperty("description").GetString());
        Assert.Equal(System.Net.WebUtility.HtmlEncode(stub.Job.Description), data.GetProperty("description").GetString());
        Assert.DoesNotContain("<script>", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_and_ineligible_details_have_the_same_not_found_contract()
    {
        var stub = new DetailStub(new(Guid.NewGuid(), "Synthetic", "Public", "عدن", "FullTime",
            DateTimeOffset.UnixEpoch, null, null, null));
        using var host = Host(stub);
        using var client = host.CreateClient();
        foreach (var id in new[] { Guid.Empty, Guid.NewGuid(), Guid.NewGuid() })
        {
            using var response = await client.GetAsync("/api/v1/jobs/" + id);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.True(response.Headers.CacheControl!.NoStore);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.False(json.RootElement.TryGetProperty("structuredData", out _));
            Assert.False(json.RootElement.TryGetProperty("organizationId", out _));
            Assert.Equal("http.not_found", json.RootElement.GetProperty("code").GetString());
        }
        using var malformed = await client.GetAsync("/api/v1/jobs/not-a-guid");
        Assert.Equal(HttpStatusCode.NotFound, malformed.StatusCode);
        using var openapi = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var operation = openapi.RootElement.GetProperty("paths").GetProperty("/api/v1/jobs/{id}").GetProperty("get");
        Assert.Equal("ReadPublicJob", operation.GetProperty("operationId").GetString());
        Assert.True(operation.GetProperty("responses").TryGetProperty("404", out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("عدن")]
    public async Task Remote_details_do_not_invent_a_physical_location(string city)
    {
        var id = Guid.NewGuid();
        using var host = Host(new DetailStub(new(id, "Synthetic", "Public", city, "FullTime", DateTimeOffset.UnixEpoch, null, "تقنية", 3, "Remote")));
        using var client = host.CreateClient();
        using var json = JsonDocument.Parse(await client.GetStringAsync("/api/v1/jobs/" + id));
        Assert.Equal("Remote", json.RootElement.GetProperty("workMode").GetString());
        var data = json.RootElement.GetProperty("structuredData");
        Assert.Equal("Confidential", data.GetProperty("hiringOrganization").GetProperty("name").GetString());
        Assert.Equal("TELECOMMUTE", data.GetProperty("jobLocationType").GetString());
        Assert.False(data.TryGetProperty("jobLocation", out _));
        Assert.Equal(city != "", data.TryGetProperty("applicantLocationRequirements", out var area));
        if (city != "") Assert.Equal(city, area.GetProperty("name").GetString());
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Host(DetailStub stub) =>
        factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IPublicJobDetail>();
            s.AddSingleton<IPublicJobDetail>(stub);
        }));

    private sealed class DetailStub(PublicJobDetail job) : IPublicJobDetail
    {
        public PublicJobDetail Job => job;
        public Task<PublicJobDetail?> ReadAsync(Guid id, CancellationToken ct) =>
            Task.FromResult<PublicJobDetail?>(id == job.Id ? job : null);
    }
}
