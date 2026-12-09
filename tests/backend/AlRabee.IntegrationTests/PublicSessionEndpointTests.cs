using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using AlRabee.Application.Identity;
using AlRabee.Application.Candidates;
using AlRabee.Application.Jobs;
using AlRabee.Application.Applications;
using AlRabee.Application.Notifications;
using AlRabee.Application.Metrics;
using AlRabee.Application.Moderation;
using AlRabee.Application.Privacy;
using AlRabee.Application.Coordination;
using AlRabee.Domain.Applications;
using AlRabee.Application.Organizations;
using AlRabee.Application.Staffing;
using AlRabee.Domain.Staffing;
using AlRabee.Domain.Organizations;
using AlRabee.Domain.Candidates;
using AlRabee.Application.Identity.Sessions;
using AlRabee.Application.Identity.Recovery;
using AlRabee.Application.Identity.Security;
using AlRabee.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlRabee.IntegrationTests;

public sealed class PublicSessionEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Root = "/api/v1/sessions";
    private const string ExamplePassword = "synthetic confirmed phrase";

    [Theory]
    [InlineData("login")]
    [InlineData("refresh")]
    public async Task Disabled_credentials_endpoints_fail_closed(string route)
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(Root + "/" + route, new { });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Protected_routes_reject_missing_and_wrong_token_types()
    {
        var store = new Store();
        using var host = Enabled(store);
        using var client = host.CreateClient();
        var pair = new OpaqueSessionTokens().Issue();
        using var missing = await client.GetAsync(Root + "/current");
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        Assert.Equal("Bearer", Assert.Single(missing.Headers.WwwAuthenticate).Scheme);
        using var query = await client.GetAsync(Root + "/current?access_token=" + pair.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, query.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pair.RefreshToken);
        using var wrong = await client.GetAsync(Root + "/current");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(0, store.AuthenticationCalls);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pair.AccessToken);
        using var invalid = await client.PostAsync(Root + "/logout", null);
        Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
        Assert.Equal(0, store.RevocationCalls);
    }

    [Fact]
    public async Task Login_refresh_current_and_logout_roundtrip()
    {
        var store = new Store { AccountExists = true, Confirmed = true };
        using var host = Enabled(store);
        using var client = host.CreateClient();
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword, accountKind = "Admin" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True(login.Headers.CacheControl!.NoStore);
        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var firstAccess = json.RootElement.GetProperty("accessToken").GetString()!;
        var firstRefresh = json.RootElement.GetProperty("refreshToken").GetString()!;
        Assert.Equal("Bearer", json.RootElement.GetProperty("tokenType").GetString());
        Assert.Equal("Employer", json.RootElement.GetProperty("session").GetProperty("accountKind").GetString());
        Assert.NotEqual(firstAccess, store.AccessDigest);
        Assert.NotEqual(firstRefresh, store.RefreshDigest);
        Assert.DoesNotContain(ExamplePassword, json.RootElement.GetRawText());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", firstAccess);
        using var current = await client.GetAsync(Root + "/current");
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        var currentBody = await current.Content.ReadAsStringAsync();
        Assert.DoesNotContain(firstAccess, currentBody);
        Assert.DoesNotContain(firstRefresh, currentBody);
        client.DefaultRequestHeaders.Authorization = null;
        using var refresh = await client.PostAsJsonAsync(Root + "/refresh", new { refreshToken = firstRefresh });
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        using var next = JsonDocument.Parse(await refresh.Content.ReadAsStringAsync());
        var access = next.RootElement.GetProperty("accessToken").GetString()!;
        Assert.NotEqual(firstAccess, access);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", firstAccess);
        using var old = await client.GetAsync(Root + "/current");
        Assert.Equal(HttpStatusCode.Unauthorized, old.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", access);
        using var logout = await client.PostAsync(Root + "/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(1, store.RevocationCalls);
        using var revoked = await client.GetAsync(Root + "/current");
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    [Fact]
    public async Task Invalid_and_unconfirmed_accounts_have_same_public_failure()
    {
        var store = new Store();
        using var host = Enabled(store);
        using var client = host.CreateClient();
        async Task<string?> Attempt(string password)
        {
            using var response = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("title").GetString();
        }
        var unknown = await Attempt(ExamplePassword);
        store.AccountExists = true;
        Assert.Equal(unknown, await Attempt(ExamplePassword));
        store.Confirmed = true;
        Assert.Equal(unknown, await Attempt("incorrect synthetic phrase"));
        store.Kind = "PlatformAdmin";
        Assert.Equal(unknown, await Attempt(ExamplePassword));
        Assert.Null(store.AccessDigest);
    }

    [Fact]
    public async Task Credential_rate_limit_rejects_excess_requests()
    {
        using var host = Enabled(new Store());
        using var client = host.CreateClient();
        for (var i = 0; i < 20; i++)
        {
            using var result = await client.PostAsJsonAsync(Root + "/refresh", new { refreshToken = "invalid" });
            Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode);
        }
        using var blocked = await client.PostAsJsonAsync(Root + "/refresh", new { refreshToken = "invalid" });
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        using var health = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Fact]
    public async Task Live_openapi_contains_session_routes()
    {
        using var client = factory.CreateClient();
        using var doc = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var paths = doc.RootElement.GetProperty("paths");
        foreach (var route in new[] { "login", "refresh", "logout" })
            Assert.True(paths.GetProperty(Root + "/" + route).TryGetProperty("post", out _));
        Assert.True(paths.GetProperty(Root + "/current").TryGetProperty("get", out _));
    }

    [Fact]
    public async Task Browser_cookie_flow_rejects_csrf_and_keeps_credentials_out_of_json()
    {
        var store = new Store { AccountExists = true, Confirmed = true };
        using var host = Enabled(store);
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        const string web = "/api/v1/web/sessions";
        var payload = new { email = "user@example.invalid", password = ExamplePassword };
        using var missing = await client.PostAsJsonAsync(web + "/login", payload);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        async Task<string> Csrf()
        {
            using var response = await client.GetAsync(web + "/csrf");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return body.RootElement.GetProperty("requestToken").GetString()!;
        }
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await Csrf());
        client.DefaultRequestHeaders.Add("Origin", "https://other.example.invalid");
        using var crossSite = await client.PostAsJsonAsync(web + "/login", payload);
        Assert.Equal(HttpStatusCode.BadRequest, crossSite.StatusCode);
        Assert.Null(store.AccessDigest);
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        using var login = await client.PostAsJsonAsync(web + "/login", payload);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadAsStringAsync();
        Assert.DoesNotContain("accessToken", body);
        Assert.DoesNotContain("refreshToken", body);
        var cookies = login.Headers.GetValues("Set-Cookie").Where(x => x.StartsWith("__Host-AlRabee", StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, cookies.Length);
        foreach (var cookie in cookies)
        {
            Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
        }
        using var current = await client.GetAsync(web + "/current");
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        // Cookies must not authorize the separate bearer API.
        using var bearer = await client.GetAsync(Root + "/current");
        Assert.Equal(HttpStatusCode.Unauthorized, bearer.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await Csrf());
        using var refresh = await client.PostAsync(web + "/refresh", null);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        Assert.DoesNotContain("refreshToken", await refresh.Content.ReadAsStringAsync());
        using var logout = await client.PostAsync(web + "/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var revoked = await client.GetAsync(web + "/current");
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    [Fact]
    public async Task Browser_management_requires_cookie_and_csrf_and_uses_owner()
    {
        var store = new Store { AccountExists = true, Confirmed = true };
        var management = new ManagementStore();
        using var host = Enabled(store).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISessionManagement>();
            services.AddSingleton<ISessionManagement>(management);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        const string web = "/api/v1/web/sessions";
        async Task SetCsrf()
        {
            using var response = await client.GetAsync(web + "/csrf");
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("requestToken").GetString());
        }
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        await SetCsrf();
        using var login = await client.PostAsJsonAsync(web + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var owner = json.RootElement.GetProperty("userId").GetGuid();
        using var list = await client.GetAsync(web + "/");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(owner, management.Owner);
        await SetCsrf();
        var target = Guid.NewGuid();
        using var foreign = await client.DeleteAsync(web + "/" + target);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(owner, management.Owner);
        Assert.Equal(target, management.Target);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        using var rejected = await client.PostAsync(web + "/logout-all", null);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        await SetCsrf();
        using var all = await client.PostAsync(web + "/logout-all", null);
        Assert.Equal(HttpStatusCode.NoContent, all.StatusCode);
        Assert.Equal(owner, management.Owner);
    }

    [Fact]
    public async Task Recovery_http_acknowledges_unknown_and_eligible_without_secrets()
    {
        var store = new Store();
        var recovery = new RecoveryStore();
        var sender = new RecoverySender();
        using var host = Enabled(store).WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["VerificationEmail:Enabled"] = "true",
                ["VerificationEmail:Host"] = "smtp.example.invalid",
                ["VerificationEmail:Username"] = "synthetic",
                ["VerificationEmail:Password"] = "synthetic-placeholder",
                ["VerificationEmail:From"] = "sender@example.invalid"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPasswordRecoveryStore>();
                services.RemoveAll<IPasswordRecoverySender>();
                services.AddSingleton<IPasswordRecoveryStore>(recovery);
                services.AddSingleton<IPasswordRecoverySender>(sender);
            });
        });
        using var client = host.CreateClient();
        using var unknown = await client.PostAsJsonAsync(Root + "/recovery/request", new { email = "unknown@example.invalid" });
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Null(sender.Token);
        recovery.Recipient = "stored@example.invalid";
        using var eligible = await client.PostAsJsonAsync(Root + "/recovery/request", new { email = "stored@example.invalid" });
        Assert.Equal(HttpStatusCode.Accepted, eligible.StatusCode);
        Assert.Equal(await unknown.Content.ReadAsStringAsync(), await eligible.Content.ReadAsStringAsync());
        Assert.Null(sender.Token);
        Assert.NotNull(recovery.QueuedToken);
        var token = recovery.QueuedToken!;
        Assert.DoesNotContain(token.Secret, await eligible.Content.ReadAsStringAsync());
        using var malformed = await client.PostAsJsonAsync(Root + "/recovery/complete", new { token = "invalid", password = ExamplePassword });
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        recovery.Completed = true;
        using var completed = await client.PostAsJsonAsync(Root + "/recovery/complete", new { token = token.Secret, password = ExamplePassword });
        Assert.Equal(HttpStatusCode.NoContent, completed.StatusCode);
        Assert.Equal(token.Digest, recovery.Digest);
        Assert.NotEqual(ExamplePassword, recovery.Hash);
    }

    [Fact]
    public async Task Management_routes_use_authenticated_owner_not_request_identity()
    {
        var store = new Store { AccountExists = true, Confirmed = true };
        var management = new ManagementStore();
        using var host = Enabled(store).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISessionManagement>();
            services.AddSingleton<ISessionManagement>(management);
        }));
        using var client = host.CreateClient();
        using var anonymous = await client.GetAsync(Root + "/");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var owner = body.RootElement.GetProperty("session").GetProperty("userId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.RootElement.GetProperty("accessToken").GetString());
        using var list = await client.GetAsync(Root + "/?userId=" + Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(owner, management.Owner);
        var foreign = Guid.NewGuid();
        using var notFound = await client.DeleteAsync(Root + "/" + foreign);
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal(foreign, management.Target);
        Assert.Equal(owner, management.Owner);
        management.Revoked = true;
        using var revoked = await client.DeleteAsync(Root + "/" + foreign);
        Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
        using var all = await client.PostAsync(Root + "/logout-all", null);
        Assert.Equal(HttpStatusCode.NoContent, all.StatusCode);
        Assert.Equal(owner, management.Owner);
    }

    [Fact]
    public async Task Shared_limiter_denial_and_unavailability_fail_closed()
    {
        var limiter = new Throttle();
        using var host = Enabled(new Store()).WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DistributedCredentialLimits:Enabled"] = "true"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ICredentialThrottle>();
                services.AddSingleton<ICredentialThrottle>(limiter);
            });
        });
        using var client = host.CreateClient();
        using var denied = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        Assert.Equal(HttpStatusCode.TooManyRequests, denied.StatusCode);
        Assert.Equal("sessions", limiter.Scope);
        limiter.AllowTransport = true;
        using var targetDenied = await client.PostAsJsonAsync(Root + "/login", new { email = " User@Example.Invalid ", password = ExamplePassword });
        Assert.Equal(HttpStatusCode.TooManyRequests, targetDenied.StatusCode);
        Assert.Equal("USER@EXAMPLE.INVALID", limiter.Account);
        Assert.Equal("public-login", limiter.Purpose);
        limiter.AccountUnavailable = true;
        using var targetUnavailable = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, targetUnavailable.StatusCode);
        limiter.Unavailable = true;
        using var unavailable = await client.PostAsJsonAsync(Root + "/refresh", new { refreshToken = "invalid" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        using var health = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Fact]
    public async Task Shared_encrypted_key_ring_accepts_csrf_across_independent_hosts()
    {
        var directory = Path.Combine(Path.GetTempPath(), "alrabee-key-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var certPath = Path.Combine(directory, "test.pfx");
            const string passphrase = "synthetic test certificate password";
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest("CN=AlRabee test only", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(1));
            await File.WriteAllBytesAsync(certPath, cert.Export(X509ContentType.Pfx, passphrase));
            var store = new Store { AccountExists = true, Confirmed = true };
            using var first = Shared();
            using var second = Shared();
            WebApplicationFactory<Program> Shared() => Enabled(store).WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["WebSessions:KeyRingDirectory"] = directory,
                    ["WebSessions:KeyEncryptionCertificatePath"] = certPath,
                    ["WebSessions:KeyEncryptionCertificatePassword"] = passphrase
                })));
            using var left = first.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
            using var csrf = await left.GetAsync("/api/v1/web/sessions/csrf");
            Assert.Equal(HttpStatusCode.OK, csrf.StatusCode);
            using var json = JsonDocument.Parse(await csrf.Content.ReadAsStringAsync());
            var cookie = Assert.Single(csrf.Headers.GetValues("Set-Cookie"), x => x.StartsWith("__Host-AlRabeeCsrf=", StringComparison.Ordinal)).Split(';')[0];
            var key = Assert.Single(Directory.GetFiles(directory, "key-*.xml"));
            Assert.Contains("encryptedSecret", await File.ReadAllTextAsync(key));
            using var right = second.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
            right.DefaultRequestHeaders.Add("Cookie", cookie);
            right.DefaultRequestHeaders.Add("Origin", "https://localhost");
            right.DefaultRequestHeaders.Add("X-CSRF-TOKEN", json.RootElement.GetProperty("requestToken").GetString());
            using var login = await right.PostAsJsonAsync("/api/v1/web/sessions/login", new { email = "user@example.invalid", password = ExamplePassword });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public void Production_public_auth_requires_shared_protection()
    {
        using var host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PublicSessions:Enabled"] = "true",
                ["DistributedCredentialLimits:Enabled"] = "false",
                ["WebSessions:Enabled"] = "false"
            }));
        });
        var error = Record.Exception(() => { using var client = host.CreateClient(); });
        Assert.NotNull(error);
        Assert.Contains("Production authentication requires", error.ToString());
    }

    private sealed class RecoveryStore : IPasswordRecoveryStore
    {
        public string? Recipient { get; set; }
        public bool Completed { get; set; }
        public string? Digest { get; private set; }
        public string? Hash { get; private set; }
        public IssuedVerificationToken? QueuedToken { get; private set; }
        public Task<string?> IssueAsync(string normalizedEmail, IssuedVerificationToken token, CancellationToken cancellationToken)
        {
            if (Recipient is not null) QueuedToken = token;
            return Task.FromResult(Recipient);
        }
        public Task<bool> CompleteAsync(string digest, string finalHash, DateTimeOffset now, CancellationToken cancellationToken)
        {
            Digest = digest;
            Hash = finalHash;
            return Task.FromResult(Completed);
        }
    }

    private sealed class RecoverySender : IPasswordRecoverySender
    {
        public IssuedVerificationToken? Token { get; private set; }
        public Task<bool> TrySendRecoveryAsync(string email, IssuedVerificationToken token, CancellationToken cancellationToken)
        {
            Token = token;
            return Task.FromResult(true);
        }
    }

    private sealed class ManagementStore : ISessionManagement
    {
        public Guid Owner { get; private set; }
        public Guid Target { get; private set; }
        public bool Revoked { get; set; }
        public Task<IReadOnlyList<SessionIdentity>> ListAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
        {
            Owner = userId;
            return Task.FromResult<IReadOnlyList<SessionIdentity>>([]);
        }
        public Task<bool> RevokeAsync(Guid userId, Guid sessionId, DateTimeOffset now, CancellationToken ct)
        {
            Owner = userId;
            Target = sessionId;
            return Task.FromResult(Revoked);
        }
        public Task<int> RevokeAllAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
        {
            Owner = userId;
            return Task.FromResult(1);
        }
    }

    private sealed class Throttle : ICredentialThrottle
    {
        public bool AllowTransport { get; set; }
        public bool Unavailable { get; set; }
        public bool AccountUnavailable { get; set; }
        public string? Account { get; private set; }
        public string? Purpose { get; private set; }
        public string? Scope { get; private set; }
        public Task<bool> TryAcquireAsync(string scope, string clientKey, CancellationToken cancellationToken)
        {
            Scope = scope;
            if (Unavailable) throw new TimeoutException();
            return Task.FromResult(AllowTransport);
        }
        public Task<bool> TryAcquireAccountAsync(string purpose, string normalizedEmail, CancellationToken cancellationToken)
        {
            Purpose = purpose; Account = normalizedEmail;
            if (AccountUnavailable) throw new TimeoutException();
            return Task.FromResult(false);
        }
    }

    [Fact]
    public async Task Candidate_profile_requires_candidate_and_uses_claimed_owner_with_version_conflict()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Candidate" };
        var profiles = new ProfileStub();
        using var host = Enabled(sessions).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICandidateProfiles>();
            services.AddSingleton<ICandidateProfiles>(profiles);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        const string path = "/api/v1/candidate/profile";
        using var anonymous = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var identity = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var owner = identity.RootElement.GetProperty("session").GetProperty("userId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.RootElement.GetProperty("accessToken").GetString());
        using var initial = await client.GetAsync(path + "?userId=" + Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, initial.StatusCode);
        Assert.Equal(owner, profiles.Owner);
        using var invalid = await client.PutAsJsonAsync(path, new { version = 0, skills = new[] { "SQL", "sql" } });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(0, profiles.Writes);
        using var invalidName = await client.PutAsJsonAsync(path, new { version = 0, displayName = " " });
        Assert.Equal(HttpStatusCode.BadRequest, invalidName.StatusCode);
        Assert.Equal(0, profiles.Writes);
        using var saved = await client.PutAsJsonAsync(path, new { userId = Guid.NewGuid(), version = 0, displayName = "اسم تجريبي", headline = "مطور", skills = new[] { "SQL" } });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        using var response = JsonDocument.Parse(await saved.Content.ReadAsStringAsync());
        Assert.Equal(1L, response.RootElement.GetProperty("version").GetInt64());
        Assert.Equal("مطور", response.RootElement.GetProperty("headline").GetString());
        Assert.Equal("اسم تجريبي", response.RootElement.GetProperty("displayName").GetString());
        Assert.Equal(owner, profiles.Owner);
        using var stale = await client.PutAsJsonAsync(path, new { version = 0 });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        sessions.Kind = "Employer";
        using var forbidden = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Candidate_cv_http_bounds_body_and_preserves_attachment_and_owner()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Candidate" };
        var documents = new DocumentsStub();
        using var host = Enabled(sessions).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICandidateDocuments>();
            services.AddSingleton<ICandidateDocuments>(documents);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        const string path = "/api/v1/candidate/cvs";
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        using var identity = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var owner = identity.RootElement.GetProperty("session").GetProperty("userId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.RootElement.GetProperty("accessToken").GetString());
        async Task<HttpResponseMessage> Upload(byte[] bytes, string name, string type = "application/pdf", string? replacement = null)
        {
            using var body = new ByteArrayContent(bytes);
            body.Headers.ContentType = new MediaTypeHeaderValue(type);
            using var request = new HttpRequestMessage(replacement is null ? HttpMethod.Post : HttpMethod.Put, path + replacement) { Content = body };
            request.Headers.Add("X-File-Name", Uri.EscapeDataString(name));
            return await client.SendAsync(request);
        }
        var data = "%PDF-1.7 synthetic"u8.ToArray();
        using var wrongType = await Upload(data, "cv.pdf", "text/plain");
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, wrongType.StatusCode);
        using var traversal = await Upload(data, "../cv.pdf");
        Assert.Equal(HttpStatusCode.BadRequest, traversal.StatusCode);
        using var malformed = await Upload("bad body"u8.ToArray(), "cv.pdf");
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        using var huge = await Upload(new byte[CvPolicy.MaximumBytes + 1], "cv.pdf");
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, huge.StatusCode);
        Assert.Equal(0, documents.Uploads);
        using var uploaded = await Upload(data, "سيرة.pdf");
        Assert.Equal(HttpStatusCode.Created, uploaded.StatusCode);
        Assert.Equal(owner, documents.Owner);
        Assert.Equal("سيرة.pdf", documents.Name);
        using var list = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var quarantined = await client.GetAsync(path + "/" + documents.Id + "/download");
        Assert.Equal(HttpStatusCode.NotFound, quarantined.StatusCode);
        using var scanned = await client.PostAsync(path + "/" + documents.Id + "/rescan", null);
        Assert.Equal(HttpStatusCode.OK, scanned.StatusCode);
        using var download = await client.GetAsync(path + "/" + documents.Id + "/download");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition!.DispositionType);
        Assert.True(download.Headers.CacheControl!.NoStore);
        Assert.Equal(data, await download.Content.ReadAsByteArrayAsync());
        using var replacement = await Upload(data, "new.pdf", replacement: "/" + documents.Id);
        Assert.Equal(HttpStatusCode.Created, replacement.StatusCode);
        Assert.Equal(owner, documents.Owner);
        using var deleted = await client.DeleteAsync(path + "/" + documents.Id);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        sessions.Kind = "Employer";
        using var forbidden = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Candidate_browser_mutations_require_csrf_and_never_accept_public_bearer_as_cookie()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Candidate" };
        var profiles = new ProfileStub();
        var documents = new DocumentsStub();
        using var host = Enabled(sessions).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICandidateProfiles>();
            services.RemoveAll<ICandidateDocuments>();
            services.AddSingleton<ICandidateProfiles>(profiles);
            services.AddSingleton<ICandidateDocuments>(documents);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        async Task Csrf()
        {
            using var response = await client.GetAsync("/api/v1/web/sessions/csrf");
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("requestToken").GetString());
        }
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        await Csrf();
        using var login = await client.PostAsJsonAsync("/api/v1/web/sessions/login", new { email = "user@example.invalid", password = ExamplePassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        const string path = "/api/v1/web/candidate/profile";
        const string cvs = "/api/v1/web/candidate/cvs";
        using var bearer = await client.GetAsync("/api/v1/candidate/profile");
        Assert.Equal(HttpStatusCode.Unauthorized, bearer.StatusCode);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        using var missing = await client.PutAsJsonAsync(path, new { version = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        using var missingDelete = await client.DeleteAsync(cvs + "/" + documents.Id);
        Assert.Equal(HttpStatusCode.BadRequest, missingDelete.StatusCode);
        await Csrf();
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://foreign.example.invalid");
        using var crossSite = await client.PutAsJsonAsync(path, new { version = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, crossSite.StatusCode);
        Assert.Equal(0, profiles.Writes);
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        using var allowed = await client.PutAsJsonAsync(path, new { version = 0, city = "عدن" });
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        using var deleted = await client.DeleteAsync(cvs + "/" + documents.Id);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task Saved_jobs_use_claim_owner_and_enforce_candidate_and_cursor()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Candidate" };
        var saved = new SavedJobsStub();
        using var host = Enabled(sessions).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISavedJobs>();
            services.AddSingleton<ISavedJobs>(saved);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        const string path = "/api/v1/candidate/saved-jobs";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        using var identity = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var owner = identity.RootElement.GetProperty("session").GetProperty("userId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.RootElement.GetProperty("accessToken").GetString());
        using var list = await client.GetAsync(path + "?userId=" + Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.True(list.Headers.CacheControl!.NoStore);
        Assert.Equal(owner, saved.Owner);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path + "?limit=51")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path + "?beforeJobId=" + Guid.NewGuid())).StatusCode);
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync(path + "/" + id, new { userId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(owner, saved.Owner);
        Assert.Equal(id, saved.JobId);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(path + "/" + id)).StatusCode);
        saved.Outcome = SavedJobOutcome.NotFound;
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsync(path + "/" + id, null)).StatusCode);
        sessions.Kind = "Employer";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsync(path + "/" + id, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync(path + "/" + id)).StatusCode);
    }

    [Fact]
    public async Task Saved_jobs_web_requires_valid_origin_and_csrf()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Candidate" };
        var saved = new SavedJobsStub();
        using var host = Enabled(sessions).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISavedJobs>();
            services.AddSingleton<ISavedJobs>(saved);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        async Task Csrf()
        {
            using var response = await client.GetAsync("/api/v1/web/sessions/csrf");
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("requestToken").GetString());
        }
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        await Csrf();
        using var login = await client.PostAsJsonAsync("/api/v1/web/sessions/login", new { email = "user@example.invalid", password = ExamplePassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var path = "/api/v1/web/candidate/saved-jobs/" + Guid.NewGuid();
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsync(path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.DeleteAsync(path)).StatusCode);
        await Csrf();
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://foreign.example.invalid");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsync(path, null)).StatusCode);
        Assert.Equal(0, saved.Writes);
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsync(path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(path)).StatusCode);
        Assert.Equal(2, saved.Writes);
    }

    [Fact]
    public async Task Application_submission_uses_claims_consent_and_safe_receipt()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Candidate" };
        var submissions = new SubmissionStub();
        using var host = Enabled(sessions).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICandidateApplications>();
            services.AddSingleton<ICandidateApplications>(submissions);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var job = Guid.NewGuid();
        var document = Guid.NewGuid();
        var path = "/api/v1/candidate/jobs/" + job + "/applications";
        var input = new { documentId = document, coverLetter = "خطاب", consentVersion = "cv-sharing-v1", candidateId = Guid.NewGuid() };
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(path, input)).StatusCode);
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        using var identity = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var owner = identity.RootElement.GetProperty("session").GetProperty("userId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.RootElement.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, new { documentId = document })).StatusCode);
        Assert.Equal(0, submissions.Writes);
        using var result = await client.PostAsJsonAsync(path, input);
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        Assert.True(result.Headers.CacheControl!.NoStore);
        Assert.Equal(owner, submissions.Owner);
        Assert.NotEqual(Guid.Empty, submissions.Session);
        Assert.Equal(job, submissions.Job);
        Assert.Equal(document, submissions.Input!.DocumentId);
        using var json = JsonDocument.Parse(await result.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "id", "jobId", "submittedAt" }, json.RootElement.EnumerateObject().Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal));
        foreach (var (outcome, status) in new[] {
            (SubmissionOutcome.Replayed, HttpStatusCode.OK), (SubmissionOutcome.Conflict, HttpStatusCode.Conflict),
            (SubmissionOutcome.InvalidDocument, HttpStatusCode.NotFound), (SubmissionOutcome.NotFound, HttpStatusCode.NotFound),
            (SubmissionOutcome.Forbidden, HttpStatusCode.Forbidden), (SubmissionOutcome.Unavailable, HttpStatusCode.ServiceUnavailable) })
        {
            submissions.Outcome = outcome;
            Assert.Equal(status, (await client.PostAsJsonAsync(path, input)).StatusCode);
        }
        sessions.Kind = "Employer";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(path, input)).StatusCode);
    }

    [Fact]
    public async Task Web_application_requires_origin_and_csrf()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Candidate" };
        var submissions = new SubmissionStub();
        using var host = Enabled(sessions).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICandidateApplications>();
            services.AddSingleton<ICandidateApplications>(submissions);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        async Task Csrf()
        {
            using var response = await client.GetAsync("/api/v1/web/sessions/csrf");
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("requestToken").GetString());
        }
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        await Csrf();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/web/sessions/login", new { email = "user@example.invalid", password = ExamplePassword })).StatusCode);
        var path = "/api/v1/web/candidate/jobs/" + Guid.NewGuid() + "/applications";
        var input = new { documentId = Guid.NewGuid(), consentVersion = "cv-sharing-v1" };
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, input)).StatusCode);
        await Csrf();
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://foreign.example.invalid");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, input)).StatusCode);
        Assert.Equal(0, submissions.Writes);
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(path, input)).StatusCode);
        Assert.Equal(1, submissions.Writes);
    }

    [Fact]
    public async Task Candidate_application_lifecycle_redacts_private_history_and_restricts_mutation()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Candidate" };
        var lifecycle = new LifecycleStub();
        using var host = Enabled(sessions).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IApplicationLifecycle>();
            services.AddSingleton<IApplicationLifecycle>(lifecycle);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var path = "/api/v1/candidate/applications/" + Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        using var identity = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var owner = identity.RootElement.GetProperty("session").GetProperty("userId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.RootElement.GetProperty("accessToken").GetString());
        const string listPath = "/api/v1/candidate/applications";
        using var list = await client.GetAsync(listPath + "?status=Review&limit=1");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.True(list.Headers.CacheControl!.NoStore);
        Assert.Equal(owner, lifecycle.Actor);
        using var listJson = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Empty(listJson.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, listJson.RootElement.GetProperty("next").ValueKind);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(listPath + "?limit=51")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(listPath + "?status=Wrong")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(listPath + "?beforeId=" + Guid.NewGuid())).StatusCode);
        using var history = await client.GetAsync(path + "/history");
        Assert.Equal(HttpStatusCode.OK, history.StatusCode);
        Assert.True(history.Headers.CacheControl!.NoStore);
        using var json = JsonDocument.Parse(await history.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "fromStatus", "occurredAt", "revision", "toStatus" }, json.RootElement[0].EnumerateObject().Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path + "/withdraw", new { })).StatusCode);
        Assert.Equal(0, lifecycle.Writes);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(path + "/withdraw", new { revision = 0, actor = Guid.NewGuid(), command = "Accept" })).StatusCode);
        Assert.Equal(owner, lifecycle.Actor);
        Assert.Equal(ApplicationCommand.Withdraw, lifecycle.Command);
        lifecycle.Outcome = LifecycleOutcome.Conflict;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path + "/withdraw", new { revision = 0 })).StatusCode);
        sessions.Kind = "Employer";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(listPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(path + "/withdraw", new { revision = 0 })).StatusCode);
    }

    [Fact]
    public async Task Notifications_require_owner_claims_and_allow_both_public_roles()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Candidate" };
        var notifications = new NotificationStub();
        using var host = Enabled(sessions).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IUserNotifications>();
            services.AddSingleton<IUserNotifications>(notifications);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        const string path = "/api/v1/notifications";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        using var identity = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var owner = identity.RootElement.GetProperty("session").GetProperty("userId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.RootElement.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path + "?limit=51")).StatusCode);
        using var list = await client.GetAsync(path + "?unreadOnly=true");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.True(list.Headers.CacheControl!.NoStore);
        Assert.Equal(owner, notifications.Owner);
        Assert.True(notifications.UnreadOnly);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path + "/" + notifications.Id + "/read", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync(path + "/" + notifications.Id + "/read", new { read = false, userId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(owner, notifications.Owner);
        Assert.False(notifications.Read);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(path + "/" + Guid.NewGuid() + "/read", new { read = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path + "/preferences", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync(path + "/preferences", new { applicationStatusUpdates = false })).StatusCode);
        var prefs = await client.GetFromJsonAsync<NotificationPreferences>(path + "/preferences");
        Assert.False(prefs!.ApplicationStatusUpdates);
        sessions.Kind = "Employer";
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Web_notification_mutations_require_origin_and_csrf()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Candidate" };
        var notifications = new NotificationStub();
        using var host = Enabled(sessions).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IUserNotifications>();
            services.AddSingleton<IUserNotifications>(notifications);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        async Task Csrf()
        {
            using var response = await client.GetAsync("/api/v1/web/sessions/csrf");
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("requestToken").GetString());
        }
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        await Csrf();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/web/sessions/login", new { email = "user@example.invalid", password = ExamplePassword })).StatusCode);
        const string path = "/api/v1/web/notifications/preferences";
        var payload = new { applicationStatusUpdates = false };
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, payload)).StatusCode);
        await Csrf();
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://foreign.example.invalid");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, payload)).StatusCode);
        Assert.True(notifications.StatusUpdates);
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync(path, payload)).StatusCode);
        Assert.False(notifications.StatusUpdates);
    }

    [Fact]
    public async Task Employer_dashboard_returns_only_staffing_and_rejects_candidate_role()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Candidate" };
        var dashboard = new DashboardStub();
        using var host = Enabled(sessions).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IRecruitmentDashboard>();
            services.AddSingleton<IRecruitmentDashboard>(dashboard);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        const string path = "/api/v1/employer/dashboard";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        using var identity = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var owner = identity.RootElement.GetProperty("session").GetProperty("userId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.RootElement.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
        sessions.Kind = "Employer";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path + "?organization=" + Guid.Empty)).StatusCode);
        var org = Guid.NewGuid();
        using var result = await client.GetAsync(path + "?organization=" + org);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.True(result.Headers.CacheControl!.NoStore);
        using var body = JsonDocument.Parse(await result.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "asOf", "staffing" }, body.RootElement.EnumerateObject().Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal(owner, dashboard.Owner);
        Assert.Equal(org, dashboard.Organization);
        dashboard.Deny = true;
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path + "?organization=" + org)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/staff/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Public_reports_are_owner_scoped_and_never_authorize_staff_moderation()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Candidate" };
        var reports = new PublicModerationStub();
        using var host = Enabled(sessions).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPlatformModeration>();
            services.AddSingleton<IPlatformModeration>(reports);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var job = Guid.NewGuid();
        var report = Guid.NewGuid();
        var path = "/api/v1/reports/jobs/" + job;
        var input = new { reportId = report, category = "Fraud", description = "Synthetic", reporterId = Guid.NewGuid() };
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(path, input)).StatusCode);
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        using var identity = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var actor = identity.RootElement.GetProperty("session").GetProperty("userId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.RootElement.GetProperty("accessToken").GetString());
        using var created = await client.PostAsJsonAsync(path, input);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(actor, reports.Actor);
        Assert.True(created.Headers.CacheControl!.NoStore);
        using var receipt = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "createdAt", "id", "jobId", "status" }, receipt.RootElement.EnumerateObject().Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/reports/" + report)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/reports/" + Guid.NewGuid())).StatusCode);
        reports.Outcome = ModerationOutcome.Quota;
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync(path, input)).StatusCode);
        sessions.Kind = "Employer";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/staff/reports")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync("/api/v1/staff/accounts/" + actor + "/moderation", new { revision = 0, suspended = true, reason = "Synthetic" })).StatusCode);
    }

    [Fact]
    public async Task Privacy_export_and_ticket_use_authenticated_owner_and_no_store()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Candidate" };
        var privacy = new PrivacyStub();
        using var host = Enabled(sessions).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPrivacyService>(); services.AddSingleton<IPrivacyService>(privacy);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        const string root = "/api/v1/privacy";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(root + "/export")).StatusCode);
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        using var identity = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var owner = identity.RootElement.GetProperty("session").GetProperty("userId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.RootElement.GetProperty("accessToken").GetString());
        using var export = await client.GetAsync(root + "/export");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.True(export.Headers.CacheControl!.NoStore);
        Assert.Equal("attachment", export.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(owner, privacy.Actor);
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(root + "/erasure-requests", new { requestId = id, userId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(owner, privacy.Actor);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(root + "/cvs/" + Guid.NewGuid() + "/ticket", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(root + "/cvs/redeem", new { ticket = "" })).StatusCode);
        using var pdf = await client.PostAsJsonAsync(root + "/cvs/redeem", new { ticket = "synthetic" });
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType!.MediaType);
        Assert.True(pdf.Headers.CacheControl!.NoStore);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/staff/privacy/erasure-requests")).StatusCode);
    }
    [Fact]
    public async Task Coordination_endpoints_reject_cross_role_requests()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Employer" };
        using var host = Enabled(sessions).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICoordination>(); services.AddSingleton<ICoordination>(new CoordinationForbiddenStub());
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var app = Guid.NewGuid();
        var candidate = "/api/v1/candidate/applications/" + app + "/interviews";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(candidate)).StatusCode);
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        using var identity = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", identity.RootElement.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(candidate)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/staff/applications/" + app + "/interviews", new { id = Guid.NewGuid() })).StatusCode);
        sessions.Kind = "Candidate";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/employer/staffing-requests/" + Guid.NewGuid() + "/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(candidate + "/" + Guid.NewGuid() + "/response", new { command = "Confirm" })).StatusCode);
    }

    private sealed class CoordinationForbiddenStub : ICoordination
    {
        private static Task<T> Unexpected<T>() => throw new InvalidOperationException("Unauthorized or malformed request reached service.");
        public Task<MessagePage?> MessagesAsync(Guid actor, Guid session, Guid request, bool staff, Guid? after, int limit, CancellationToken ct) => Unexpected<MessagePage?>();
        public Task<CoordinationResult<StaffingMessage>> SendAsync(Guid actor, Guid session, Guid request, bool staff, Guid id, string? body, CancellationToken ct) => Unexpected<CoordinationResult<StaffingMessage>>();
        public Task<IReadOnlyList<InterviewItem>?> InterviewsAsync(Guid actor, Guid session, Guid application, bool staff, CancellationToken ct) => Unexpected<IReadOnlyList<InterviewItem>?>();
        public Task<CoordinationResult<InterviewItem>> InviteAsync(Guid actor, Guid session, Guid application, InterviewInput input, CancellationToken ct) => Unexpected<CoordinationResult<InterviewItem>>();
        public Task<CoordinationResult<InterviewItem>> ChangeAsync(Guid actor, Guid session, Guid application, Guid id, bool staff, long revision, string? command, CancellationToken ct) => Unexpected<CoordinationResult<InterviewItem>>();
        public Task<IReadOnlyList<InterviewHistory>?> HistoryAsync(Guid actor, Guid session, Guid application, Guid id, bool staff, CancellationToken ct) => Unexpected<IReadOnlyList<InterviewHistory>?>();
        public Task<MessagePage?> IncomingAsync(Guid actor, Guid session, Guid? after, int limit, CancellationToken ct) => Unexpected<MessagePage?>();
        public Task<IReadOnlyList<InterviewItem>?> InterviewQueueAsync(Guid actor, Guid session, string? status, Guid? after, CancellationToken ct) => Unexpected<IReadOnlyList<InterviewItem>?>();
    }

    private sealed class PrivacyStub : IPrivacyService
    {
        public Guid Actor { get; private set; }
        public Task<DataExport?> ExportAsync(Guid actor, Guid session, CancellationToken ct) { Actor = actor; return Task.FromResult<DataExport?>(new("{}"u8.ToArray())); }
        public Task<PrivacyDecisionResult> RequestAsync(Guid actor, Guid session, Guid id, CancellationToken ct) { Actor = actor; return Task.FromResult(new PrivacyDecisionResult("Saved", new(id, "Pending", DateTimeOffset.UnixEpoch, 0))); }
        public Task<PrivacyReceipt?> ReadAsync(Guid actor, Guid session, Guid id, CancellationToken ct) => Task.FromResult<PrivacyReceipt?>(null);
        public Task<IReadOnlyList<StaffPrivacyReceipt>?> ListAsync(Guid actor, Guid session, CancellationToken ct) => Task.FromResult<IReadOnlyList<StaffPrivacyReceipt>?>(null);
        public Task<PrivacyDecisionResult> DecideAsync(Guid actor, Guid session, Guid id, long revision, bool approve, string? reason, CancellationToken ct) => Task.FromResult(new PrivacyDecisionResult("Forbidden"));
        public Task<string?> IssueCvTicketAsync(Guid actor, Guid session, Guid document, CancellationToken ct) => Task.FromResult<string?>("synthetic");
        public Task<CvDownload?> RedeemCvTicketAsync(Guid actor, Guid session, string ticket, CancellationToken ct) => Task.FromResult<CvDownload?>(new("synthetic.pdf", "%PDF-1.7 synthetic"u8.ToArray()));
    }

    private sealed class PublicModerationStub : IPlatformModeration
    {
        public Guid Actor { get; private set; }
        private ReportReceipt? receipt;
        public ModerationOutcome Outcome { get; set; } = ModerationOutcome.Saved;
        public Task<ReportResult> SubmitAsync(Guid actor, Guid session, Guid job, Guid report, string? category, string? description, CancellationToken ct)
        { Actor = actor; receipt = new(report, job, "Submitted", DateTimeOffset.UnixEpoch); return Task.FromResult(new ReportResult(Outcome, receipt)); }
        public Task<ReportReceipt?> ReadOwnAsync(Guid actor, Guid session, Guid report, CancellationToken ct) => Task.FromResult(receipt?.Id == report && actor == Actor ? receipt : null);
        public Task<ReportPage?> ListReportsAsync(Guid actor, Guid session, string? status, Guid? after, int limit, CancellationToken ct) => Task.FromResult<ReportPage?>(null);
        public Task<ReportResult> DecideAsync(Guid actor, Guid session, Guid report, long revision, string? command, string? reason, CancellationToken ct) => Task.FromResult(new ReportResult(ModerationOutcome.Forbidden));
        public Task<IReadOnlyList<ModerationDecision>?> ReportHistoryAsync(Guid actor, Guid session, Guid report, CancellationToken ct) => Task.FromResult<IReadOnlyList<ModerationDecision>?>(null);
        public Task<AccountState?> ReadAccountAsync(Guid actor, Guid session, Guid user, CancellationToken ct) => Task.FromResult<AccountState?>(null);
        public Task<AccountResult> ChangeAccountAsync(Guid actor, Guid session, Guid user, long revision, bool suspended, string? reason, CancellationToken ct) => Task.FromResult(new AccountResult(ModerationOutcome.Forbidden));
    }

    private sealed class DashboardStub : IRecruitmentDashboard
    {
        public Guid Owner { get; private set; }
        public Guid? Organization { get; private set; }
        public bool Deny { get; set; }
        public Task<EmployerDashboard?> EmployerAsync(Guid actor, Guid session, Guid? organization, CancellationToken ct)
        { Owner = actor; Organization = organization; return Task.FromResult<EmployerDashboard?>(Deny ? null : new(DateTimeOffset.UnixEpoch, new(1, 1, 0, 0, 0, 0, 0, 0))); }
        public Task<StaffDashboard?> StaffAsync(Guid actor, Guid session, Guid? organization, CancellationToken ct) =>
            Task.FromResult<StaffDashboard?>(null);
    }

    private sealed class NotificationStub : IUserNotifications
    {
        public Guid Id { get; } = Guid.NewGuid();
        public Guid Owner { get; private set; }
        public bool UnreadOnly { get; private set; }
        public bool Read { get; private set; }
        public bool StatusUpdates { get; private set; } = true;
        public Task<NotificationPage?> ListAsync(Guid user, Guid session, bool unreadOnly, DateTimeOffset? before, Guid? beforeId, int limit, CancellationToken ct)
        {
            Owner = user; UnreadOnly = unreadOnly;
            return Task.FromResult<NotificationPage?>(new([new(Id, "Application.Submitted", "Synthetic", null, DateTimeOffset.UnixEpoch, null)], null, 1));
        }
        public Task<NotificationOutcome> MarkAsync(Guid user, Guid session, Guid id, bool read, CancellationToken ct)
        {
            Owner = user; Read = read;
            return Task.FromResult(id == Id ? NotificationOutcome.Success : NotificationOutcome.NotFound);
        }
        public Task<NotificationPreferences?> PreferencesAsync(Guid user, Guid session, CancellationToken ct) =>
            Task.FromResult<NotificationPreferences?>(new(StatusUpdates));
        public Task<NotificationOutcome> SetPreferencesAsync(Guid user, Guid session, bool statusUpdates, CancellationToken ct)
        { StatusUpdates = statusUpdates; return Task.FromResult(NotificationOutcome.Success); }
    }

    private sealed class LifecycleStub : IApplicationLifecycle
    {
        public int Writes { get; private set; }
        public Guid Actor { get; private set; }
        public ApplicationCommand Command { get; private set; }
        public LifecycleOutcome Outcome { get; set; } = LifecycleOutcome.Saved;
        public Task<CandidateApplicationPage?> ListCandidateAsync(Guid actor, Guid session, string? status, DateTimeOffset? beforeCreatedAt, Guid? beforeId, int limit, CancellationToken ct)
        { Actor = actor; return Task.FromResult<CandidateApplicationPage?>(new([], null)); }
        public Task<LifecycleResult> ChangeAsync(Guid actor, Guid session, Guid id, long revision, ApplicationCommand command, string? reason, bool candidate, CancellationToken ct)
        { Actor = actor; Command = command; Writes++; return ReadAsync(actor, session, id, candidate, ct); }
        public Task<LifecycleResult> ReadAsync(Guid actor, Guid session, Guid id, bool candidate, CancellationToken ct) =>
            Task.FromResult(new LifecycleResult(Outcome, new ApplicationState(id, Guid.NewGuid(), "Withdrawn", 1, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch)));
        public Task<IReadOnlyList<CandidateApplicationHistory>?> CandidateHistoryAsync(Guid actor, Guid session, Guid id, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CandidateApplicationHistory>?>([new(null, "Submitted", DateTimeOffset.UnixEpoch, 0)]);
        public Task<IReadOnlyList<StaffApplicationHistory>?> StaffHistoryAsync(Guid actor, Guid session, Guid id, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<StaffApplicationHistory>?>([]);
    }

    private sealed class SubmissionStub : ICandidateApplications
    {
        public Guid Owner { get; private set; }
        public Guid Session { get; private set; }
        public Guid Job { get; private set; }
        public ApplicationSubmission? Input { get; private set; }
        public int Writes { get; private set; }
        public SubmissionOutcome Outcome { get; set; } = SubmissionOutcome.Created;
        public Task<SubmissionResult> SubmitAsync(Guid candidate, Guid session, Guid jobId, ApplicationSubmission input, CancellationToken ct)
        {
            Owner = candidate; Session = session; Job = jobId; Input = input; Writes++;
            return Task.FromResult(new SubmissionResult(Outcome, new SubmissionReceipt(Guid.NewGuid(), jobId, DateTimeOffset.UnixEpoch)));
        }
    }

    private sealed class SavedJobsStub : ISavedJobs
    {
        public Guid Owner { get; private set; }
        public Guid JobId { get; private set; }
        public int Writes { get; private set; }
        public SavedJobOutcome Outcome { get; set; } = SavedJobOutcome.Success;
        public Task<SavedJobPage?> ListAsync(Guid owner, DateTimeOffset? at, Guid? id, int limit, CancellationToken ct)
        {
            Owner = owner;
            return Task.FromResult<SavedJobPage?>(new([], null));
        }
        public Task<SavedJobOutcome> SaveAsync(Guid owner, Guid jobId, CancellationToken ct)
        {
            Owner = owner; JobId = jobId; Writes++;
            return Task.FromResult(Outcome);
        }
        public Task<SavedJobOutcome> RemoveAsync(Guid owner, Guid jobId, CancellationToken ct) => SaveAsync(owner, jobId, ct);
    }

    private sealed class ProfileStub : ICandidateProfiles
    {
        public Guid Owner { get; private set; }
        public int Writes { get; private set; }
        private long _version;
        private string _name = "Synthetic";
        private CandidateProfile _profile = CandidateProfile.Create(null, null, null, null, null, null, null, new DateOnly(2026, 1, 1)).Value;
        public Task<CandidateProfileSnapshot?> ReadAsync(Guid userId, CancellationToken ct)
        {
            Owner = userId;
            return Task.FromResult<CandidateProfileSnapshot?>(new(_version, _profile, _name));
        }
        public Task<ProfileWriteOutcome> SaveAsync(Guid userId, long expectedVersion, CandidateProfile profile, CancellationToken ct, string? displayName = null)
        {
            Owner = userId;
            Writes++;
            if (expectedVersion != _version) return Task.FromResult(ProfileWriteOutcome.Conflict);
            _profile = profile;
            if (displayName is not null) _name = displayName.Trim();
            _version++;
            return Task.FromResult(ProfileWriteOutcome.Saved);
        }
    }

    private sealed class DocumentsStub : ICandidateDocuments
    {
        public Guid Id { get; } = Guid.NewGuid();
        public Guid Owner { get; private set; }
        public string Name { get; private set; } = "cv.pdf";
        public int Uploads { get; private set; }
        private byte[] _content = [];
        private bool _clean;
        private CvMetadata Metadata => new(Id, Name, _content.Length, _clean ? "Clean" : "Quarantined", DateTimeOffset.UtcNow);
        public Task<IReadOnlyList<CvMetadata>?> ListAsync(Guid ownerId, CancellationToken ct)
        {
            Owner = ownerId;
            return Task.FromResult<IReadOnlyList<CvMetadata>?>([Metadata]);
        }
        public Task<CvWriteResult> UploadAsync(Guid ownerId, string name, byte[] content, CancellationToken ct)
        {
            Owner = ownerId; Name = name; _content = content; Uploads++;
            return Task.FromResult(new CvWriteResult(CvWriteOutcome.Saved, Metadata));
        }
        public Task<CvWriteResult> ReplaceAsync(Guid ownerId, Guid previousId, string name, byte[] content, CancellationToken ct) =>
            UploadAsync(ownerId, name, content, ct);
        public Task<CvWriteResult> RescanAsync(Guid ownerId, Guid id, CancellationToken ct)
        {
            Owner = ownerId; _clean = true;
            return Task.FromResult(new CvWriteResult(CvWriteOutcome.Saved, Metadata));
        }
        public Task<CvDownload?> DownloadAsync(Guid ownerId, Guid id, CancellationToken ct)
        {
            Owner = ownerId;
            return Task.FromResult<CvDownload?>(_clean ? new(Name, _content) : null);
        }
        public Task<CvDownload?> DownloadStaffAsync(Guid actorId, Guid sessionId, Guid id, CancellationToken ct) =>
            Task.FromResult<CvDownload?>(null);
        public Task<CvWriteOutcome> DeleteAsync(Guid ownerId, Guid id, CancellationToken ct)
        {
            Owner = ownerId;
            return Task.FromResult(CvWriteOutcome.Saved);
        }
    }

    [Fact]
    public async Task Employer_organization_routes_use_owner_claim_and_deny_self_verification()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Employer" };
        var organizations = new OrganizationStub();
        using var host = Enabled(sessions).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IOrganizations>();
            services.AddSingleton<IOrganizations>(organizations);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        const string endpoint = "/api/v1/employer/organizations";
        using var anonymous = await client.GetAsync(endpoint);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var owner = body.RootElement.GetProperty("session").GetProperty("userId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.RootElement.GetProperty("accessToken").GetString());
        var payload = new
        {
            name = "شركة اختبار",
            contactEmail = "office@example.invalid",
            contactPhone = "+967777123456",
            city = "عدن",
            website = "https://example.invalid",
            status = "Verified",
            ownerId = Guid.NewGuid()
        };
        using var created = await client.PostAsJsonAsync(endpoint, payload);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(owner, organizations.Owner);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("Pending", json.RootElement.GetProperty("status").GetString());
        using var list = await client.GetAsync(endpoint + "?ownerId=" + Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(owner, organizations.Owner);
        using var foreign = await client.PutAsJsonAsync(endpoint + "/" + Guid.NewGuid(), new
        { version = 1, name = "Test", contactEmail = "office@example.invalid", contactPhone = "+967777123456", city = "Aden" });
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        using var verify = await client.PostAsJsonAsync("/api/v1/staff/organizations/" + organizations.Id + "/review",
            new { version = 1, status = "Verified", reason = "self approval" });
        Assert.Equal(HttpStatusCode.Unauthorized, verify.StatusCode);
        Assert.Equal(0, organizations.ReviewCalls);
        sessions.Kind = "Candidate";
        using var candidate = await client.GetAsync(endpoint);
        Assert.Equal(HttpStatusCode.Forbidden, candidate.StatusCode);
    }

    [Fact]
    public async Task Employer_web_organization_mutation_requires_csrf_and_exact_origin()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Employer" };
        var organizations = new OrganizationStub();
        var staffing = new StaffingStub();
        using var host = Enabled(sessions).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IOrganizations>();
            services.AddSingleton<IOrganizations>(organizations);
            services.RemoveAll<IStaffingRequests>();
            services.AddSingleton<IStaffingRequests>(staffing);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        const string web = "/api/v1/web/sessions";
        const string endpoint = "/api/v1/web/employer/organizations";
        async Task Csrf()
        {
            using var response = await client.GetAsync(web + "/csrf");
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("requestToken").GetString());
        }
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        await Csrf();
        using var login = await client.PostAsJsonAsync(web + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var payload = new { name = "Test", contactEmail = "office@example.invalid", contactPhone = "+967777123456", city = "Aden" };
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        using var missing = await client.PostAsJsonAsync(endpoint, payload);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        await Csrf();
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://foreign.example.invalid");
        using var foreign = await client.PostAsJsonAsync(endpoint, payload);
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal(Guid.Empty, organizations.Owner);
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        using var allowed = await client.PostAsJsonAsync(endpoint, payload);
        Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
        const string staffingEndpoint = "/api/v1/web/employer/staffing-requests";
        var submission = new
        {
            organizationId = organizations.Id,
            details = new
            {
                title = "Engineer",
                headcount = 1,
                city = "Aden",
                employmentType = "FullTime",
                requirements = "Synthetic"
            }
        };
        client.DefaultRequestHeaders.Add("Idempotency-Key", "web-staffing-test");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        using var noStaffingCsrf = await client.PostAsJsonAsync(staffingEndpoint, submission);
        Assert.Equal(HttpStatusCode.BadRequest, noStaffingCsrf.StatusCode);
        Assert.Equal(Guid.Empty, staffing.Actor);
        await Csrf();
        using var validStaffing = await client.PostAsJsonAsync(staffingEndpoint, submission);
        Assert.Equal(HttpStatusCode.Created, validStaffing.StatusCode);
        Assert.Equal(organizations.Owner, staffing.Actor);
        using var bearer = await client.GetAsync("/api/v1/employer/organizations");
        Assert.Equal(HttpStatusCode.Unauthorized, bearer.StatusCode);
    }

    private sealed class OrganizationStub : IOrganizations
    {
        public Guid Owner { get; private set; }
        public Guid Id { get; } = Guid.NewGuid();
        public int ReviewCalls { get; private set; }
        public Task<IReadOnlyList<OrganizationSnapshot>?> ListOwnedAsync(Guid owner, CancellationToken ct)
        {
            Owner = owner;
            return Task.FromResult<IReadOnlyList<OrganizationSnapshot>?>([]);
        }
        public Task<OrganizationResult> CreateAsync(Guid owner, OrganizationDetails details, CancellationToken ct)
        {
            Owner = owner;
            return Task.FromResult(new OrganizationResult(OrganizationOutcome.Saved,
                new OrganizationSnapshot(Id, details.Name, "Pending", 1, details.Email, details.Phone, details.City, details.Website, DateTimeOffset.UtcNow)));
        }
        public Task<OrganizationResult> UpdateAsync(Guid owner, Guid id, long version, OrganizationDetails details, CancellationToken ct) =>
            Task.FromResult(new OrganizationResult(OrganizationOutcome.NotFound));
        public Task<IReadOnlyList<OrganizationSnapshot>?> ListForReviewAsync(Guid actor, Guid session, Guid? after, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<OrganizationSnapshot>?>([]);
        public Task<OrganizationResult> ReviewAsync(Guid actor, Guid session, Guid id, long version, string status, string reason, CancellationToken ct)
        {
            ReviewCalls++;
            return Task.FromResult(new OrganizationResult(OrganizationOutcome.Forbidden));
        }
    }

    [Fact]
    public async Task Staffing_http_enforces_actor_scope_command_roles_and_idempotency_header()
    {
        var sessions = new Store { AccountExists = true, Confirmed = true, Kind = "Employer" };
        var requests = new StaffingStub();
        using var host = Enabled(sessions).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IStaffingRequests>();
            services.AddSingleton<IStaffingRequests>(requests);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        const string endpoint = "/api/v1/employer/staffing-requests";
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var owner = body.RootElement.GetProperty("session").GetProperty("userId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.RootElement.GetProperty("accessToken").GetString());
        var org = Guid.NewGuid();
        var input = new
        {
            organizationId = org,
            details = new { title = "مطور", headcount = 2, city = "عدن", employmentType = "FullTime", requirements = "Synthetic" },
            status = "Approved",
            actorId = Guid.NewGuid()
        };
        using var missing = await client.PostAsJsonAsync(endpoint, input);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "staffing-test-1");
        using var created = await client.PostAsJsonAsync(endpoint, input);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(owner, requests.Actor);
        Assert.Equal(org, requests.Organization);
        Assert.Equal("staffing-test-1", requests.Key);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("Submitted", json.RootElement.GetProperty("status").GetString());
        using var approval = await client.PostAsJsonAsync(endpoint + "/" + requests.Id + "/actions", new { revision = 0, command = "Approve", reason = "forged" });
        Assert.Equal(HttpStatusCode.Forbidden, approval.StatusCode);
        Assert.Equal(0, requests.Changes);
        using var staff = await client.PostAsJsonAsync("/api/v1/staff/staffing-requests/" + requests.Id + "/decisions", new { revision = 0, command = "Approve", reason = "forged" });
        Assert.Equal(HttpStatusCode.Unauthorized, staff.StatusCode);
        using var foreign = await client.GetAsync(endpoint + "/" + Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        using var cancel = await client.PostAsJsonAsync(endpoint + "/" + requests.Id + "/actions", new { revision = 0, command = "RequestCancellation", reason = "Synthetic" });
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal(1, requests.Changes);
        sessions.Kind = "Candidate";
        using var candidate = await client.GetAsync(endpoint);
        Assert.Equal(HttpStatusCode.Forbidden, candidate.StatusCode);
    }

    private sealed class StaffingStub : IStaffingRequests
    {
        public Guid Actor { get; private set; }
        public Guid Organization { get; private set; }
        public Guid Id { get; } = Guid.NewGuid();
        public string? Key { get; private set; }
        public int Changes { get; private set; }
        private StaffingSnapshot Snapshot(string status, long revision) =>
            new(Id, Organization, "مطور", 2, "عدن", "FullTime", "Synthetic", status, revision, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        public Task<StaffingResult> SubmitAsync(Guid employer, Guid organization, string key, StaffingDetails details, CancellationToken ct)
        {
            Actor = employer; Organization = organization; Key = key;
            return Task.FromResult(new StaffingResult(StaffingOutcome.Saved, Snapshot("Submitted", 0)));
        }
        public Task<IReadOnlyList<StaffingSnapshot>?> ListAsync(Guid actor, Guid? staffSession, Guid? organization, Guid? after, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<StaffingSnapshot>?>([]);
        public Task<StaffingSnapshot?> ReadAsync(Guid actor, Guid? staffSession, Guid id, CancellationToken ct) =>
            Task.FromResult<StaffingSnapshot?>(id == Id ? Snapshot("Submitted", 0) : null);
        public Task<StaffingResult> ChangeAsync(Guid actor, Guid? staffSession, Guid id, long revision, StaffingCommand command, string reason, StaffingDetails? clarification, CancellationToken ct)
        {
            Actor = actor; Changes++;
            return Task.FromResult(new StaffingResult(StaffingOutcome.Saved, Snapshot("CancellationRequested", 1)));
        }
        public Task<IReadOnlyList<StaffingHistoryItem>?> HistoryAsync(Guid actor, Guid staffSession, Guid id, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<StaffingHistoryItem>?>(null);
    }

    [Fact]
    public async Task Employer_cannot_access_any_staff_job_management_route()
    {
        var store = new Store { AccountExists = true, Confirmed = true, Kind = "Employer" };
        using var host = Enabled(store);
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        const string path = "/api/v1/staff/jobs";
        using var anonymous = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var login = await client.PostAsJsonAsync(Root + "/login", new { email = "user@example.invalid", password = ExamplePassword });
        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.RootElement.GetProperty("accessToken").GetString());
        using var list = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        using var create = await client.PostAsJsonAsync(path, new { staffingRequestId = Guid.NewGuid(), reason = "forged" });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        var id = Guid.NewGuid();
        using var edit = await client.PutAsJsonAsync(path + "/" + id, new { revision = 0, reason = "forged" });
        Assert.Equal(HttpStatusCode.Forbidden, edit.StatusCode);
        using var publish = await client.PostAsJsonAsync(path + "/" + id + "/decisions", new { revision = 0, command = "Publish", reason = "forged" });
        Assert.Equal(HttpStatusCode.Forbidden, publish.StatusCode);
        using var history = await client.GetAsync(path + "/" + id + "/history");
        Assert.Equal(HttpStatusCode.Forbidden, history.StatusCode);
    }

    private WebApplicationFactory<Program> Enabled(Store store) => factory.WithWebHostBuilder(builder =>
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PublicSessions:Enabled"] = "true",
            ["WebSessions:Enabled"] = "true",
            ["WebSessions:Origin"] = "https://localhost"
        }));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISessionStore>();
            services.AddSingleton<ISessionStore>(store);
        });
    });

    private sealed class Store : ISessionStore
    {
        private readonly Guid _user = Guid.NewGuid();
        private readonly Guid _session = Guid.NewGuid();
        private readonly string _hash = new IdentityPasswordCredentialService().Hash(ExamplePassword);
        public bool AccountExists { get; set; }
        public bool Confirmed { get; set; }
        public string Kind { get; set; } = "Employer";
        public string? AccessDigest { get; private set; }
        public string? RefreshDigest { get; private set; }
        public int AuthenticationCalls { get; private set; }
        public int RevocationCalls { get; private set; }

        public Task<PublicLoginAccount?> FindAsync(string normalizedEmail, CancellationToken cancellationToken) =>
            Task.FromResult(AccountExists ? new PublicLoginAccount(_user, Kind, Confirmed, _hash) : null);

        public Task<SessionIdentity?> CreateAsync(Guid userId, string expectedPasswordHash, string? upgradedHash,
            string accessDigest, string refreshDigest, DateTimeOffset now, CancellationToken cancellationToken)
        {
            AccessDigest = accessDigest;
            RefreshDigest = refreshDigest;
            return Task.FromResult<SessionIdentity?>(Identity(now));
        }

        public Task<SessionIdentity?> RotateAsync(string refreshDigest, string nextAccessDigest, string nextRefreshDigest,
            DateTimeOffset now, CancellationToken cancellationToken)
        {
            if (RefreshDigest != refreshDigest) return Task.FromResult<SessionIdentity?>(null);
            AccessDigest = nextAccessDigest;
            RefreshDigest = nextRefreshDigest;
            return Task.FromResult<SessionIdentity?>(Identity(now));
        }

        public Task<SessionIdentity?> AuthenticateAsync(string accessDigest, DateTimeOffset now, CancellationToken cancellationToken)
        {
            AuthenticationCalls++;
            return Task.FromResult(AccessDigest == accessDigest ? Identity(now) : null);
        }

        public Task<bool> RevokeAsync(string accessDigest, DateTimeOffset now, CancellationToken cancellationToken)
        {
            RevocationCalls++;
            if (AccessDigest != accessDigest) return Task.FromResult(false);
            AccessDigest = null;
            RefreshDigest = null;
            return Task.FromResult(true);
        }

        private SessionIdentity Identity(DateTimeOffset now) =>
            new(_session, _user, Kind, now.AddMinutes(10), now.AddDays(30));
    }
}
