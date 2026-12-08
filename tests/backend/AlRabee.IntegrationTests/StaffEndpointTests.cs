using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using AlRabee.Application.Authorization;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlRabee.IntegrationTests;

public sealed class StaffEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Root = "/api/v1/staff";
    private const string Password = "synthetic staff passphrase";

    [Fact]
    public async Task Disabled_staff_login_fails_closed()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var response = await client.PostAsJsonAsync(Root + "/sessions/login", new { email = "staff@example.invalid", password = Password, code = "123456" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Staff_scheme_rejects_public_tokens_and_enforces_fresh_permissions()
    {
        var directory = Path.Combine(Path.GetTempPath(), "alrabee-staff-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            const string passphrase = "synthetic-keyring-passphrase";
            var certPath = Path.Combine(directory, "keyring.pfx");
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest("CN=AlRabee staff test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            await File.WriteAllBytesAsync(certPath, cert.Export(X509ContentType.Pfx, passphrase));
            var auth = new AuthenticationStub();
            var management = new ManagementStub();
            using var host = factory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["StaffAuthentication:Enabled"] = "true",
                    ["WebSessions:KeyRingDirectory"] = directory,
                    ["WebSessions:KeyEncryptionCertificatePath"] = certPath,
                    ["WebSessions:KeyEncryptionCertificatePassword"] = passphrase
                }));
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IStaffAuthentication>();
                    services.RemoveAll<IStaffPermissionManagement>();
                    services.AddSingleton<IStaffAuthentication>(auth);
                    services.AddSingleton<IStaffPermissionManagement>(management);
                });
            });
            using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
            var target = Guid.NewGuid();
            var route = Root + "/accounts/" + target + "/permissions";
            using var anonymous = await client.PutAsJsonAsync(route, new { permissions = new[] { "PublishJob" } });
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new OpaqueSessionTokens().Issue().AccessToken);
            using var publicToken = await client.PutAsJsonAsync(route, new { permissions = new[] { "PublishJob" } });
            Assert.Equal(HttpStatusCode.Unauthorized, publicToken.StatusCode);
            Assert.Equal(0, auth.AuthenticationCalls);
            client.DefaultRequestHeaders.Authorization = null;
            using var wrong = await client.PostAsJsonAsync(Root + "/sessions/login", new { email = "staff@example.invalid", password = Password, code = "000000" });
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
            using var login = await client.PostAsJsonAsync(Root + "/sessions/login", new { email = "staff@example.invalid", password = Password, code = "123456", role = "PlatformAdmin" });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            Assert.True(login.Headers.CacheControl!.NoStore);
            using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.RootElement.GetProperty("accessToken").GetString());
            using var forbidden = await client.PutAsJsonAsync(route, new { permissions = new[] { "PublishJob" } });
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            Assert.Equal(0, management.Calls);
            auth.Permissions = [StaffPermission.ManageStaff, StaffPermission.PublishJob];
            using var invalid = await client.PutAsJsonAsync(route, new { permissions = new[] { "3" } });
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            using var allowed = await client.PutAsJsonAsync(route, new { permissions = new[] { "PublishJob" }, actorId = Guid.NewGuid() });
            Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
            Assert.Equal(auth.User, management.Actor);
            Assert.Equal(auth.Session, management.Session);
            Assert.Equal(target, management.Target);
            Assert.Equal(StaffPermission.PublishJob, Assert.Single(management.Grants));
            using var current = await client.GetAsync(Root + "/sessions/current");
            Assert.Equal(HttpStatusCode.OK, current.StatusCode);
            Assert.DoesNotContain(auth.Token, await current.Content.ReadAsStringAsync());
            using var disable = await client.PostAsync(Root + "/accounts/" + target + "/disable", null);
            Assert.Equal(HttpStatusCode.NoContent, disable.StatusCode);
            using var logout = await client.PostAsync(Root + "/sessions/logout", null);
            Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
            using var revoked = await client.GetAsync(Root + "/sessions/current");
            Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        }
        finally { Directory.Delete(directory, true); }
    }

    private sealed class AuthenticationStub : IStaffAuthentication
    {
        public Guid User { get; } = Guid.NewGuid();
        public Guid Session { get; } = Guid.NewGuid();
        public string Token { get; } = "s_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        public IReadOnlyList<StaffPermission> Permissions { get; set; } = [StaffPermission.PublishJob];
        public int AuthenticationCalls { get; private set; }
        private bool _active;
        private StaffIdentity Identity => new(User, Session, DateTimeOffset.UtcNow.AddMinutes(15), Permissions);
        public Task<StaffGrant?> LoginAsync(string? email, string? password, string? code, CancellationToken ct = default)
        {
            if (password != Password || code != "123456") return Task.FromResult<StaffGrant?>(null);
            _active = true;
            return Task.FromResult<StaffGrant?>(new StaffGrant(Identity, Token));
        }
        public Task<StaffIdentity?> AuthenticateAsync(string? token, CancellationToken ct = default)
        {
            AuthenticationCalls++;
            return Task.FromResult(_active && token == Token ? Identity : null);
        }
        public Task<bool> LogoutAsync(string? token, CancellationToken ct = default)
        {
            _active = false;
            return Task.FromResult(true);
        }
    }

    private sealed class ManagementStub : IStaffPermissionManagement
    {
        public int Calls { get; private set; }
        public Guid Actor { get; private set; }
        public Guid Session { get; private set; }
        public Guid Target { get; private set; }
        public IReadOnlyCollection<StaffPermission> Grants { get; private set; } = [];
        public Task<bool> ReplaceAsync(Guid actorId, Guid sessionId, Guid targetId, IReadOnlyCollection<StaffPermission> permissions, CancellationToken ct)
        {
            Calls++;
            Actor = actorId; Session = sessionId; Target = targetId; Grants = permissions;
            return Task.FromResult(true);
        }
        public Task<bool> DisableAsync(Guid actorId, Guid sessionId, Guid targetId, CancellationToken ct) =>
            ReplaceAsync(actorId, sessionId, targetId, [], ct);
    }
}
