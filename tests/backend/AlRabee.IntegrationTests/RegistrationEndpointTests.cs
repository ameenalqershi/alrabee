using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AlRabee.Application.Identity;
using AlRabee.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlRabee.IntegrationTests;

public sealed class RegistrationEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("register")]
    [InlineData("confirm-email")]
    [InlineData("resend-verification")]
    public async Task Disabled_registration_fails_closed(string route)
    {
        using var host = factory.WithWebHostBuilder(_ => { });
        using var client = host.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/accounts/" + route, new { email = "a@example.invalid" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task New_duplicate_and_queued_delivery_have_same_public_response()
    {
        var store = new Store { Created = true };
        var sender = new Sender();
        using var host = Enabled(store, sender);
        using var client = host.CreateClient();
        var payload = new { email = "User@example.invalid", displayName = "أحمد", accountKind = "Candidate", password = "synthetic long phrase", phoneNumber = "+12025550100" };
        using var first = await client.PostAsJsonAsync("/api/v1/accounts/register", payload);
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        var body = await first.Content.ReadAsStringAsync();
        Assert.Equal(0, sender.Calls);
        Assert.NotNull(store.QueuedToken);
        Assert.DoesNotContain(store.QueuedToken!.Secret, body);
        Assert.DoesNotContain(store.QueuedToken.Digest, body);
        Assert.DoesNotContain(payload.password, body);
        Assert.DoesNotContain(payload.phoneNumber, body);
        store.Created = false;
        using var duplicate = await client.PostAsJsonAsync("/api/v1/accounts/register", payload);
        Assert.Equal(HttpStatusCode.Accepted, duplicate.StatusCode);
        Assert.Equal(body, await duplicate.Content.ReadAsStringAsync());
        Assert.Equal(0, sender.Calls);
        store.Created = true;
        sender.Succeeded = false;
        using var failed = await client.PostAsJsonAsync("/api/v1/accounts/register", payload);
        Assert.Equal(HttpStatusCode.Accepted, failed.StatusCode);
        Assert.Equal(body, await failed.Content.ReadAsStringAsync());
        Assert.Equal(0, sender.Calls);
    }

    [Fact]
    public async Task Public_admin_registration_is_rejected_before_writing()
    {
        var store = new Store();
        var sender = new Sender();
        using var host = Enabled(store, sender);
        using var client = host.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/accounts/register", new
        {
            email = "a@example.invalid",
            displayName = "Admin",
            accountKind = "Admin",
            password = "synthetic long phrase"
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("registration.invalid_account_kind", body.RootElement.GetProperty("code").GetString());
        Assert.Equal(0, store.Writes);
        Assert.Equal(0, sender.Calls);
    }

    [Fact]
    public async Task Resend_is_uniform_and_uses_stored_address()
    {
        var store = new Store();
        var sender = new Sender();
        using var host = Enabled(store, sender);
        using var client = host.CreateClient();
        using var unknown = await client.PostAsJsonAsync("/api/v1/accounts/resend-verification", new { email = "unknown@example.invalid" });
        var body = await unknown.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Equal(0, sender.Calls);
        store.Recipient = "Stored@example.invalid";
        using var eligible = await client.PostAsJsonAsync("/api/v1/accounts/resend-verification", new { email = "stored@example.invalid" });
        Assert.Equal(HttpStatusCode.Accepted, eligible.StatusCode);
        Assert.Equal(body, await eligible.Content.ReadAsStringAsync());
        Assert.Equal("Stored@example.invalid", store.QueuedAddress);
        Assert.Equal(0, sender.Calls);
        Assert.DoesNotContain(store.QueuedToken!.Secret, body);
    }

    [Fact]
    public async Task Confirmation_is_generic_and_passes_only_digest()
    {
        var store = new Store();
        using var host = Enabled(store, new Sender());
        using var client = host.CreateClient();
        using var invalid = await client.PostAsJsonAsync("/api/v1/accounts/confirm-email", new { token = "bad", password = "synthetic final phrase" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var token = new EmailVerificationTokens(TimeProvider.System).Issue();
        store.Confirmed = true;
        using var missingPassword = await client.PostAsJsonAsync("/api/v1/accounts/confirm-email", new { token = token.Secret });
        Assert.Equal(HttpStatusCode.BadRequest, missingPassword.StatusCode);
        Assert.Null(store.Digest);
        using var confirmed = await client.PostAsJsonAsync("/api/v1/accounts/confirm-email", new { token = token.Secret, password = "synthetic final phrase" });
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
        Assert.Equal(token.Digest, store.Digest);
        Assert.NotEqual(token.Secret, store.Digest);
    }

    [Fact]
    public async Task Per_ip_rate_limit_rejects_excess_without_affecting_health()
    {
        using var host = Enabled(new Store(), new Sender());
        using var client = host.CreateClient();
        for (var i = 0; i < 20; i++)
        {
            using var accepted = await client.PostAsJsonAsync("/api/v1/accounts/resend-verification", new { email = "unknown@example.invalid" });
            Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        }
        using var blocked = await client.PostAsJsonAsync("/api/v1/accounts/resend-verification", new { email = "unknown@example.invalid" });
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        using var health = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Fact]
    public async Task Live_openapi_contains_account_routes()
    {
        using var client = factory.CreateClient();
        using var doc = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var paths = doc.RootElement.GetProperty("paths");
        foreach (var route in new[] { "register", "confirm-email", "resend-verification" })
            Assert.True(paths.GetProperty("/api/v1/accounts/" + route).TryGetProperty("post", out _));
    }

    private WebApplicationFactory<Program> Enabled(Store store, Sender sender) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["VerificationEmail:Enabled"] = "true",
                ["VerificationEmail:Host"] = "smtp.example.invalid",
                ["VerificationEmail:Username"] = "synthetic-user",
                ["VerificationEmail:Password"] = "synthetic-test-placeholder",
                ["VerificationEmail:From"] = "sender@example.invalid"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IRegistrationStore>();
                services.RemoveAll<IVerificationEmailSender>();
                services.AddSingleton<IRegistrationStore>(store);
                services.AddSingleton<IVerificationEmailSender>(sender);
            });
        });

    private sealed class Sender : IVerificationEmailSender
    {
        public int Calls { get; private set; }
        public string? Email { get; private set; }
        public IssuedVerificationToken? Token { get; private set; }
        public bool Succeeded { get; set; } = true;
        public Task<bool> TrySendAsync(string email, IssuedVerificationToken token, CancellationToken cancellationToken = default)
        {
            Calls++;
            Email = email;
            Token = token;
            return Task.FromResult(Succeeded);
        }
    }

    private sealed class Store : IRegistrationStore
    {
        public bool Created { get; set; }
        public bool Confirmed { get; set; }
        public string? Recipient { get; set; }
        public string? Digest { get; private set; }
        public int Writes { get; private set; }
        public IssuedVerificationToken? QueuedToken { get; private set; }
        public string? QueuedAddress { get; private set; }

        public Task<bool> TryCreateAsync(RegistrationDetails details, string passwordHash, IssuedVerificationToken token, CancellationToken cancellationToken = default)
        {
            Writes++;
            if (Created) { QueuedToken = token; QueuedAddress = details.Email; }
            return Task.FromResult(Created);
        }

        public Task<bool> TryConfirmAsync(string digest, string finalPasswordHash, DateTimeOffset now, CancellationToken cancellationToken = default)
        {
            Digest = digest;
            return Task.FromResult(Confirmed);
        }

        public Task<string?> TryRotateAsync(string normalizedEmail, IssuedVerificationToken token, DateTimeOffset issuedBeforeOrAt, CancellationToken cancellationToken = default)
        {
            if (Recipient is not null) { QueuedToken = token; QueuedAddress = Recipient; }
            return Task.FromResult(Recipient);
        }
    }
}
