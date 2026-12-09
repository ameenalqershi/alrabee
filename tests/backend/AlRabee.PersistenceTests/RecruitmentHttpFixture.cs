using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using AlRabee.Api.Contracts.V1;
using AlRabee.Application.Candidates;
using AlRabee.Application.Identity;
using AlRabee.Domain.Authorization;
using AlRabee.Infrastructure.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace AlRabee.PersistenceTests;

// Only the disposable PostgreSQL suite may instantiate this fixture. The real API,
// authorization handlers, stores and private file storage are not replaced.
internal sealed class RecruitmentHttpFixture : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("alrabee-qa03-");
    private readonly WebApplicationFactory<Program> root = new();
    private readonly WebApplicationFactory<Program> host;
    private readonly JourneyClock clock = new();
    private readonly string password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    public const string Prefix = "/api/v1";
    public string StoragePath { get; }

    public RecruitmentHttpFixture(string connection)
    {
        var db = new NpgsqlConnectionStringBuilder(connection);
        StoragePath = directory.CreateSubdirectory("storage").FullName;
        var keys = directory.CreateSubdirectory("keys").FullName;
        var certificatePath = Path.Combine(directory.FullName, "keys.pfx");
        var passphrase = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Disposable QA03", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        File.WriteAllBytes(certificatePath, certificate.Export(X509ContentType.Pfx, passphrase));
        var configuration = new Dictionary<string, string?>
        {
            ["RuntimeDependencies:Enabled"] = "true",
            ["RuntimeDependencies:RequireCurrentSchema"] = "true",
            ["RuntimeDependencies:PostgresHost"] = db.Host,
            ["RuntimeDependencies:PostgresPort"] = db.Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["RuntimeDependencies:PostgresDatabase"] = db.Database,
            ["RuntimeDependencies:PostgresUsername"] = db.Username,
            ["RuntimeDependencies:PostgresPassword"] = string.IsNullOrEmpty(db.Password) ? "disposable-fixture" : db.Password,
            ["RuntimeDependencies:StorageRoot"] = StoragePath,
            ["PublicSessions:Enabled"] = "true",
            ["DistributedCredentialLimits:Enabled"] = "true",
            ["StaffAuthentication:Enabled"] = "true",
            ["WebSessions:KeyRingDirectory"] = keys,
            ["WebSessions:KeyEncryptionCertificatePath"] = certificatePath,
            ["WebSessions:KeyEncryptionCertificatePassword"] = passphrase
        };
        host = root.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(configuration));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
                // Scanner transport is separately qualified; only its clean result is simulated here.
                services.RemoveAll<ICvScanner>();
                services.AddSingleton<ICvScanner, SyntheticScanner>();
            });
        });
    }

    public HttpClient Client() => host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });

    public async Task<Guid> PublicLogin(HttpClient client, string email, string kind)
    {
        // Create and confirm synthetic accounts through production services, never through an auth stub.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var registration = await scope.ServiceProvider.GetRequiredService<RegistrationService>().RegisterAsync(email, "Synthetic QA03", kind, password);
            Assert.True(registration.IsSuccess);
            Assert.NotNull(registration.Value.DeliveryToken);
            Assert.True(await scope.ServiceProvider.GetRequiredService<ConfirmEmailService>().ConfirmAsync(registration.Value.DeliveryToken!.Secret, password));
        }
        var login = await Post<SessionTokenResponse>(client, "/sessions/login", new { email, password });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        Assert.Equal(kind, login.Session.AccountKind);
        return login.Session.UserId;
    }

    public async Task<Guid> StaffLogin(HttpClient client)
    {
        const string email = "qa03-staff@example.invalid";
        var seed = RandomNumberGenerator.GetBytes(20);
        string Code() => TotpVerifier.Generate(seed, clock.GetUtcNow().ToUnixTimeSeconds() / 30);
        Guid staffId;
        await using (var scope = host.Services.CreateAsyncScope())
            staffId = await scope.ServiceProvider.GetRequiredService<StaffProvisioning>().CreateAsync(email, "Synthetic QA03 Staff", password, seed, Code(),
                [StaffPermission.ReviewOrganizations, StaffPermission.ReviewStaffing, StaffPermission.PrepareJob, StaffPermission.PublishJob, StaffPermission.ManageApplications, StaffPermission.ReadCandidateDocuments, StaffPermission.CoordinateInterviews]);
        clock.Now = clock.Now.AddSeconds(30);
        var login = await Post<StaffTokenResponse>(client, "/staff/sessions/login", new { email, password, code = Code() });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        Assert.Equal(staffId, login.Session.UserId);
        return staffId;
    }

    public static async Task<T> Post<T>(HttpClient client, string path, object body, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var response = await client.PostAsJsonAsync(Prefix + path, body);
        Assert.Equal(expected, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
    public static async Task Status(HttpClient client, string path, object body, HttpStatusCode expected)
    {
        using var response = await client.PostAsJsonAsync(Prefix + path, body);
        Assert.Equal(expected, response.StatusCode);
    }
    public static async Task GetStatus(HttpClient client, string path, HttpStatusCode expected)
    {
        using var response = await client.GetAsync(Prefix + path);
        Assert.Equal(expected, response.StatusCode);
    }

    public void Dispose()
    {
        host.Dispose();
        root.Dispose();
        directory.Delete(true);
    }
    private sealed class JourneyClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private sealed class SyntheticScanner : ICvScanner
    {
        public Task<CvScanOutcome> ScanAsync(ReadOnlyMemory<byte> content, CancellationToken ct) => Task.FromResult(CvScanOutcome.Clean);
    }
}
