using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using AlRabee.Application.Authorization;
using AlRabee.Application.Identity.Security;
using AlRabee.Application.Staffing;
using AlRabee.Application.Jobs;
using AlRabee.Application.Applications;
using AlRabee.Application.Metrics;
using AlRabee.Application.Operations;
using AlRabee.Application.Coordination;
using AlRabee.Application.Candidates;
using AlRabee.Domain.Applications;
using AlRabee.Domain.Jobs;
using AlRabee.Domain.Staffing;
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
            var throttle = new StaffThrottleStub();
            var management = new ManagementStub();
            var staffing = new StaffingStub();
            var jobs = new JobStub();
            var applications = new ApplicationLifecycleStub();
            var candidates = new StaffCandidatesStub();
            var dashboard = new StaffDashboardStub();
            var operations = new OperationsStub();
            using var host = factory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["StaffAuthentication:Enabled"] = "true",
                    ["DistributedCredentialLimits:Enabled"] = "true",
                    ["StaffAuthentication:WebEnabled"] = "true",
                    ["StaffAuthentication:WebOrigin"] = "https://localhost",
                    ["WebSessions:KeyRingDirectory"] = directory,
                    ["WebSessions:KeyEncryptionCertificatePath"] = certPath,
                    ["WebSessions:KeyEncryptionCertificatePassword"] = passphrase
                }));
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IStaffAuthentication>();
                    services.RemoveAll<IStaffPermissionManagement>();
                    services.AddSingleton<IStaffAuthentication>(auth);
                    services.RemoveAll<ICredentialThrottle>();
                    services.AddSingleton<ICredentialThrottle>(throttle);
                    services.AddSingleton<IStaffPermissionManagement>(management);
                    services.RemoveAll<IStaffingRequests>();
                    services.AddSingleton<IStaffingRequests>(staffing);
                    services.RemoveAll<IStaffJobs>();
                    services.AddSingleton<IStaffJobs>(jobs);
                    services.RemoveAll<IApplicationLifecycle>();
                    services.AddSingleton<IApplicationLifecycle>(applications);
                    services.RemoveAll<IStaffCandidates>();
                    services.AddSingleton<IStaffCandidates>(candidates);
                    services.RemoveAll<IRecruitmentDashboard>();
                    services.AddSingleton<IRecruitmentDashboard>(dashboard);
                    services.RemoveAll<IOperationsQuery>(); services.AddSingleton<IOperationsQuery>(operations);
                    services.RemoveAll<ICoordination>(); services.AddSingleton<ICoordination>(new CoordinationForbiddenStub());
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
            throttle.AllowAccount = false;
            using (var limited = await client.PostAsJsonAsync(Root + "/sessions/login", new { email = " Staff@Example.Invalid ", password = Password, code = "000000" }))
            {
                Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
                Assert.Equal("60", limited.Headers.GetValues("Retry-After").Single());
                Assert.Equal("staff-login", throttle.Purpose);
                Assert.Equal("STAFF@EXAMPLE.INVALID", throttle.Account);
                Assert.Equal(0, auth.LoginCalls);
            }
            throttle.Unavailable = true;
            using (var unavailable = await client.PostAsJsonAsync(Root + "/sessions/login", new { email = "staff@example.invalid", password = Password, code = "000000" }))
                Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
            Assert.Equal(0, auth.LoginCalls);
            throttle.Unavailable = false;
            throttle.AllowAccount = true;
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
            var decisionPath = Root + "/staffing-requests/" + staffing.Id + "/decisions";
            using var noGrant = await client.PostAsJsonAsync(decisionPath, new { revision = 0, command = "Approve", reason = "Synthetic" });
            Assert.Equal(HttpStatusCode.Forbidden, noGrant.StatusCode);
            Assert.Equal(0, staffing.Changes);
            auth.Permissions = [StaffPermission.ManageStaff, StaffPermission.ReviewStaffing];
            using var employerCommand = await client.PostAsJsonAsync(decisionPath, new { revision = 0, command = "RequestCancellation", reason = "Synthetic" });
            Assert.Equal(HttpStatusCode.Forbidden, employerCommand.StatusCode);
            using var allowedDecision = await client.PostAsJsonAsync(decisionPath, new { revision = 0, command = "Approve", reason = "Synthetic", actorId = Guid.NewGuid() });
            Assert.Equal(HttpStatusCode.OK, allowedDecision.StatusCode);
            Assert.Equal(auth.User, staffing.Actor);
            Assert.Equal(auth.Session, staffing.Session);
            Assert.Equal(1, staffing.Changes);
            var jobPath = Root + "/jobs";
            var jobPayload = new
            {
                staffingRequestId = staffing.Id,
                details = new
                {
                    title = "Engineer",
                    description = "Synthetic",
                    city = "Aden",
                    employmentType = "FullTime"
                },
                reason = "Prepare",
                actorId = Guid.NewGuid(),
                status = "Published"
            };
            using var noPrepare = await client.PostAsJsonAsync(jobPath, jobPayload);
            Assert.Equal(HttpStatusCode.Forbidden, noPrepare.StatusCode);
            Assert.Equal(0, jobs.Writes);
            auth.Permissions = [StaffPermission.ManageStaff, StaffPermission.ReviewStaffing, StaffPermission.PrepareJob];
            using var created = await client.PostAsJsonAsync(jobPath, jobPayload);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            Assert.Equal(auth.User, jobs.Actor);
            Assert.Equal(auth.Session, jobs.Session);
            Assert.Equal(staffing.Id, jobs.Origin);
            using var createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
            Assert.Equal("Draft", createdBody.RootElement.GetProperty("status").GetString());
            var publishPath = jobPath + "/" + jobs.Id + "/decisions";
            using var noPublish = await client.PostAsJsonAsync(publishPath, new { revision = 1, command = "Publish", reason = "Synthetic" });
            Assert.Equal(HttpStatusCode.Forbidden, noPublish.StatusCode);
            Assert.Equal(1, jobs.Writes);
            auth.Permissions = [StaffPermission.ManageStaff, StaffPermission.ReviewStaffing, StaffPermission.PublishJob];
            using var publish = await client.PostAsJsonAsync(publishPath, new { revision = 1, command = "Publish", reason = "Synthetic" });
            Assert.Equal(HttpStatusCode.OK, publish.StatusCode);
            Assert.Equal(2, jobs.Writes);
            using var noClose = await client.PostAsJsonAsync(publishPath, new { revision = 2, command = "Close", reason = "Synthetic" });
            Assert.Equal(HttpStatusCode.Forbidden, noClose.StatusCode);
            var applicationPath = Root + "/applications/" + applications.Id;
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(applicationPath)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(applicationPath + "/decisions", new { revision = 0, command = "BeginReview", reason = "Private" })).StatusCode);
            auth.Permissions = [.. auth.Permissions, StaffPermission.ManageApplications];
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(applicationPath + "/decisions", new { command = "BeginReview", reason = "Private" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(applicationPath + "/decisions", new { revision = 0, command = "Withdraw", reason = "Private" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(applicationPath + "/decisions", new { revision = 0, command = "BeginReview", reason = "Private", actorId = Guid.NewGuid() })).StatusCode);
            Assert.Equal(auth.User, applications.Actor);
            Assert.Equal(auth.Session, applications.Session);
            Assert.Equal(1, applications.Writes);
            using var privateHistory = await client.GetAsync(applicationPath + "/history");
            Assert.Equal(HttpStatusCode.OK, privateHistory.StatusCode);
            Assert.Contains("Private", await privateHistory.Content.ReadAsStringAsync());
            var candidatesPath = Root + "/jobs/" + jobs.Id + "/candidates";
            auth.Permissions = [StaffPermission.PublishJob];
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(candidatesPath)).StatusCode);
            auth.Permissions = [StaffPermission.ManageApplications];
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(candidatesPath + "?limit=51")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(candidatesPath)).StatusCode);
            var detailPath = candidatesPath + "/" + candidates.Id;
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(detailPath)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(detailPath + "/cv")).StatusCode);
            auth.Permissions = [.. auth.Permissions, StaffPermission.ReadCandidateDocuments, StaffPermission.ManageStaff, StaffPermission.ReviewStaffing, StaffPermission.PublishJob];
            using var file = await client.GetAsync(detailPath + "/cv");
            Assert.Equal(HttpStatusCode.OK, file.StatusCode);
            Assert.Equal("application/pdf", file.Content.Headers.ContentType!.MediaType);
            Assert.True(file.Headers.CacheControl!.NoStore);
            Assert.Equal("attachment", file.Content.Headers.ContentDisposition!.DispositionType);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(detailPath + "/evaluations", new { evaluationId = Guid.NewGuid(), note = "Evidence" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(detailPath + "/evaluations", new { evaluationId = Guid.NewGuid(), revision = 1, note = "Evidence" })).StatusCode);
            Assert.Equal(auth.User, candidates.Actor);
            Assert.Equal(jobs.Id, candidates.Job);
            Assert.Equal(1, candidates.Writes);
            var grants = auth.Permissions;
            auth.Permissions = [StaffPermission.ReviewStaffing, StaffPermission.PublishJob, StaffPermission.ManageApplications];
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Root + "/dashboard")).StatusCode);
            auth.Permissions = [.. auth.Permissions, StaffPermission.CoordinateInterviews];
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(Root + "/dashboard?organization=" + Guid.Empty)).StatusCode);
            var organization = Guid.NewGuid();
            using var stats = await client.GetAsync(Root + "/dashboard?organization=" + organization);
            Assert.Equal(HttpStatusCode.OK, stats.StatusCode);
            Assert.True(stats.Headers.CacheControl!.NoStore);
            Assert.Equal(auth.User, dashboard.Actor);
            Assert.Equal(organization, dashboard.Organization);
            Assert.Contains("publiclyVisible", await stats.Content.ReadAsStringAsync());
            auth.Permissions = [StaffPermission.ManageUsers];
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Root + "/operations/audit")).StatusCode);
            auth.Permissions = [StaffPermission.ReadAudit];
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(Root + "/operations/audit?limit=101")).StatusCode);
            using var audit = await client.GetAsync(Root + "/operations/audit");
            Assert.Equal(HttpStatusCode.OK, audit.StatusCode);
            Assert.True(audit.Headers.CacheControl!.NoStore);
            Assert.Equal(auth.User, operations.Actor);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Root + "/operations/accounts/" + Guid.NewGuid() + "/history")).StatusCode);
            auth.Permissions = [StaffPermission.ReadAudit, StaffPermission.ManageUsers];
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Root + "/operations/accounts/" + Guid.NewGuid() + "/history")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Root + "/operations/status")).StatusCode);
            auth.Permissions = [StaffPermission.ReviewStaffing];
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Root + "/applications/interview-queue")).StatusCode);
            auth.Permissions = [StaffPermission.CoordinateInterviews];
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Root + "/staffing-requests/incoming-messages")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(Root + "/applications/interview-queue?status=invalid")).StatusCode);
            auth.Permissions = grants;
            using var logout = await client.PostAsync(Root + "/sessions/logout", null);
            Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
            using var revoked = await client.GetAsync(Root + "/sessions/current");
            Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
            await VerifyBrowser(host, auth, management, staffing, jobs, applications, candidates, target, throttle);
        }
        finally { Directory.Delete(directory, true); }
    }

    private static async Task VerifyBrowser(WebApplicationFactory<Program> host, AuthenticationStub auth,
        ManagementStub management, StaffingStub staffing, JobStub jobs, ApplicationLifecycleStub applications, StaffCandidatesStub candidates, Guid target, StaffThrottleStub throttle)
    {
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        const string web = Root + "/web";
        var request = new { email = "staff@example.invalid", password = Password, code = "123456" };
        using var missing = await client.PostAsJsonAsync(web + "/sessions/login", request);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        async Task SetCsrf()
        {
            using var response = await client.GetAsync(web + "/sessions/csrf");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", body.RootElement.GetProperty("requestToken").GetString());
        }
        await SetCsrf();
        client.DefaultRequestHeaders.Add("Origin", "https://foreign.example.invalid");
        using var foreign = await client.PostAsJsonAsync(web + "/sessions/login", request);
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        var before = auth.LoginCalls;
        throttle.AllowAccount = false;
        using (var limited = await client.PostAsJsonAsync(web + "/sessions/login", request))
        {
            Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
            Assert.Equal("staff-login", throttle.Purpose);
            Assert.Equal("STAFF@EXAMPLE.INVALID", throttle.Account);
            Assert.Equal(before, auth.LoginCalls);
        }
        throttle.Unavailable = true;
        using (var unavailable = await client.PostAsJsonAsync(web + "/sessions/login", request))
            Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Equal(before, auth.LoginCalls);
        throttle.Unavailable = false;
        throttle.AllowAccount = true;
        using var login = await client.PostAsJsonAsync(web + "/sessions/login", request);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.DoesNotContain("accessToken", await login.Content.ReadAsStringAsync());
        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), x => x.StartsWith("__Host-AlRabeeStaffAccess=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
        using var current = await client.GetAsync(web + "/sessions/current");
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        using var bearer = await client.GetAsync(Root + "/sessions/current");
        Assert.Equal(HttpStatusCode.Unauthorized, bearer.StatusCode);
        using var publicSession = await client.GetAsync("/api/v1/web/sessions/current");
        Assert.Equal(HttpStatusCode.Unauthorized, publicSession.StatusCode);
        var path = web + "/accounts/" + target + "/permissions";
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        using var noCsrf = await client.PutAsJsonAsync(path, new { permissions = new[] { "PublishJob" } });
        Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);
        await SetCsrf();
        using var allowed = await client.PutAsJsonAsync(path, new { permissions = new[] { "PublishJob" } });
        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        Assert.Equal(auth.User, management.Actor);
        using var disabled = await client.PostAsync(web + "/accounts/" + target + "/disable", null);
        Assert.Equal(HttpStatusCode.NoContent, disabled.StatusCode);
        var decisionPath = web + "/staffing-requests/" + staffing.Id + "/decisions";
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        using var rejectedDecision = await client.PostAsJsonAsync(decisionPath, new { revision = 1, command = "Approve", reason = "Synthetic" });
        Assert.Equal(HttpStatusCode.BadRequest, rejectedDecision.StatusCode);
        Assert.Equal(1, staffing.Changes);
        await SetCsrf();
        using var allowedDecision = await client.PostAsJsonAsync(decisionPath, new { revision = 1, command = "Approve", reason = "Synthetic" });
        Assert.Equal(HttpStatusCode.OK, allowedDecision.StatusCode);
        Assert.Equal(2, staffing.Changes);
        Assert.Equal(auth.Session, staffing.Session);
        var publishPath = web + "/jobs/" + jobs.Id + "/decisions";
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        using var rejectedJob = await client.PostAsJsonAsync(publishPath, new { revision = 1, command = "Publish", reason = "Synthetic" });
        Assert.Equal(HttpStatusCode.BadRequest, rejectedJob.StatusCode);
        Assert.Equal(2, jobs.Writes);
        await SetCsrf();
        using var allowedJob = await client.PostAsJsonAsync(publishPath, new { revision = 1, command = "Publish", reason = "Synthetic" });
        Assert.Equal(HttpStatusCode.OK, allowedJob.StatusCode);
        Assert.Equal(3, jobs.Writes);
        var applicationPath = web + "/applications/" + applications.Id + "/decisions";
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(applicationPath, new { revision = 1, command = "MarkInterview", reason = "Private" })).StatusCode);
        await SetCsrf();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(applicationPath, new { revision = 1, command = "MarkInterview", reason = "Private" })).StatusCode);
        Assert.Equal(2, applications.Writes);
        var evaluationPath = web + "/jobs/" + jobs.Id + "/candidates/" + candidates.Id + "/evaluations";
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        var evaluation = new { evaluationId = Guid.NewGuid(), revision = 1, note = "Evidence" };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(evaluationPath, evaluation)).StatusCode);
        await SetCsrf();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(evaluationPath, evaluation)).StatusCode);
        Assert.Equal(2, candidates.Writes);
        using var logout = await client.PostAsync(web + "/sessions/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using var revoked = await client.GetAsync(web + "/sessions/current");
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    private sealed class StaffThrottleStub : ICredentialThrottle
    {
        public bool AllowAccount { get; set; } = true;
        public bool Unavailable { get; set; }
        public string? Purpose { get; private set; }
        public string? Account { get; private set; }
        public Task<bool> TryAcquireAsync(string scope, string clientKey, CancellationToken ct) => Task.FromResult(true);
        public Task<bool> TryAcquireAccountAsync(string purpose, string normalizedEmail, CancellationToken ct)
        {
            Purpose = purpose;
            Account = normalizedEmail;
            return Unavailable ? Task.FromException<bool>(new InvalidOperationException("Synthetic limiter unavailable")) : Task.FromResult(AllowAccount);
        }
    }

    private sealed class AuthenticationStub : IStaffAuthentication
    {
        public Guid User { get; } = Guid.NewGuid();
        public Guid Session { get; } = Guid.NewGuid();
        public string Token { get; } = "s_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        public IReadOnlyList<StaffPermission> Permissions { get; set; } = [StaffPermission.PublishJob];
        public int AuthenticationCalls { get; private set; }
        public int LoginCalls { get; private set; }
        private bool _active;
        private StaffIdentity Identity => new(User, Session, DateTimeOffset.UtcNow.AddMinutes(15), Permissions);
        public Task<StaffGrant?> LoginAsync(string? email, string? password, string? code, CancellationToken ct = default)
        {
            LoginCalls++;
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
            if (token != Token) return Task.FromResult(false);
            _active = false;
            return Task.FromResult(true);
        }
    }

    private sealed class StaffingStub : IStaffingRequests
    {
        public Guid Id { get; } = Guid.NewGuid();
        public Guid Actor { get; private set; }
        public Guid? Session { get; private set; }
        public int Changes { get; private set; }
        public Task<StaffingResult> SubmitAsync(Guid employer, Guid organization, string key, StaffingDetails details, CancellationToken ct) =>
            Task.FromResult(new StaffingResult(StaffingOutcome.Forbidden));
        public Task<IReadOnlyList<StaffingSnapshot>?> ListAsync(Guid actor, Guid? staffSession, Guid? organization, Guid? after, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<StaffingSnapshot>?>([]);
        public Task<StaffingSnapshot?> ReadAsync(Guid actor, Guid? staffSession, Guid id, CancellationToken ct) =>
            Task.FromResult<StaffingSnapshot?>(null);
        public Task<StaffingResult> ChangeAsync(Guid actor, Guid? staffSession, Guid id, long revision, StaffingCommand command, string reason, StaffingDetails? clarification, CancellationToken ct)
        {
            Actor = actor; Session = staffSession; Changes++;
            return Task.FromResult(new StaffingResult(StaffingOutcome.Saved,
                new StaffingSnapshot(id, Guid.NewGuid(), "Synthetic", 1, "Aden", "FullTime", "Synthetic", "Approved", revision + 1,
                    DateTimeOffset.UtcNow, DateTimeOffset.UtcNow)));
        }
        public Task<IReadOnlyList<StaffingHistoryItem>?> HistoryAsync(Guid actor, Guid staffSession, Guid id, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<StaffingHistoryItem>?>([]);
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

    private sealed class OperationsStub : IOperationsQuery
    {
        public Guid Actor { get; private set; }
        public Task<AuditPage?> AuditAsync(Guid actor, Guid session, Guid? target, string? action, DateTimeOffset? before, Guid? beforeId, int limit, CancellationToken ct)
        { Actor = actor; return Task.FromResult<AuditPage?>(new([], null)); }
        public Task<IReadOnlyList<AccountDecision>?> AccountHistoryAsync(Guid actor, Guid session, Guid user, CancellationToken ct) => Task.FromResult<IReadOnlyList<AccountDecision>?>([]);
        public Task<OperationsStatus?> StatusAsync(Guid actor, Guid session, CancellationToken ct) => Task.FromResult<OperationsStatus?>(new(0, 0, 0, []));
    }

    private sealed class StaffDashboardStub : IRecruitmentDashboard
    {
        public Guid Actor { get; private set; }
        public Guid? Organization { get; private set; }
        public Task<EmployerDashboard?> EmployerAsync(Guid actor, Guid session, Guid? organization, CancellationToken ct) => Task.FromResult<EmployerDashboard?>(null);
        public Task<StaffDashboard?> StaffAsync(Guid actor, Guid session, Guid? organization, CancellationToken ct)
        { Actor = actor; Organization = organization; return Task.FromResult<StaffDashboard?>(new(DateTimeOffset.UnixEpoch, new(0, 0, 0, 0, 0, 0, 0, 0), new(0, 0, 0, 0, 0, 0, 0), new(0, 0, 0, 0, 0, 0, 0), new(0, 0, 0, 0, 0, 0))); }
    }

    private sealed class StaffCandidatesStub : IStaffCandidates
    {
        public Guid Id { get; } = Guid.NewGuid();
        public Guid Actor { get; private set; }
        public Guid Job { get; private set; }
        public int Writes { get; private set; }
        private StaffCandidateItem Item => new(Id, Guid.NewGuid(), "Synthetic", "Aden", "Review", 1, DateTimeOffset.UnixEpoch);
        public Task<StaffCandidatePage?> ListAsync(Guid actor, Guid session, Guid job, string? status, DateTimeOffset? before, Guid? beforeId, int limit, CancellationToken ct) =>
            Task.FromResult<StaffCandidatePage?>(new([Item], null));
        public Task<StaffCandidateDetail?> ReadAsync(Guid actor, Guid session, Guid job, Guid application, CancellationToken ct) =>
            Task.FromResult<StaffCandidateDetail?>(new(Item, null, null, true));
        public Task<CvDownload?> DownloadAsync(Guid actor, Guid session, Guid job, Guid application, CancellationToken ct) =>
            Task.FromResult<CvDownload?>(new("synthetic.pdf", "%PDF-1.7 synthetic"u8.ToArray()));
        public Task<EvaluationResult> EvaluateAsync(Guid actor, Guid session, Guid job, Guid application, Guid evaluationId, long revision, string? note, CancellationToken ct)
        { Actor = actor; Job = job; Writes++; return Task.FromResult(new EvaluationResult(EvaluationOutcome.Saved, new(evaluationId, actor, revision, note!, DateTimeOffset.UnixEpoch))); }
        public Task<IReadOnlyList<StaffEvaluation>?> EvaluationsAsync(Guid actor, Guid session, Guid job, Guid application, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<StaffEvaluation>?>([]);
    }

    private sealed class ApplicationLifecycleStub : IApplicationLifecycle
    {
        public Guid Id { get; } = Guid.NewGuid();
        public Guid Actor { get; private set; }
        public Guid Session { get; private set; }
        public int Writes { get; private set; }
        public Task<CandidateApplicationPage?> ListCandidateAsync(Guid actor, Guid session, string? status, DateTimeOffset? beforeCreatedAt, Guid? beforeId, int limit, CancellationToken ct)
        { Actor = actor; return Task.FromResult<CandidateApplicationPage?>(new([], null)); }
        public Task<LifecycleResult> ChangeAsync(Guid actor, Guid session, Guid id, long revision, ApplicationCommand command, string? reason, bool candidate, CancellationToken ct)
        { Actor = actor; Session = session; Writes++; return ReadAsync(actor, session, id, candidate, ct); }
        public Task<LifecycleResult> ReadAsync(Guid actor, Guid session, Guid id, bool candidate, CancellationToken ct) =>
            Task.FromResult(new LifecycleResult(LifecycleOutcome.Saved, new ApplicationState(id, Guid.NewGuid(), "Review", 1, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch)));
        public Task<IReadOnlyList<CandidateApplicationHistory>?> CandidateHistoryAsync(Guid actor, Guid session, Guid id, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CandidateApplicationHistory>?>([]);
        public Task<IReadOnlyList<StaffApplicationHistory>?> StaffHistoryAsync(Guid actor, Guid session, Guid id, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<StaffApplicationHistory>?>([new(actor, "Submitted", "Review", DateTimeOffset.UnixEpoch, 1, "Private")]);
    }

    private sealed class JobStub : IStaffJobs
    {
        public Guid Id { get; } = Guid.NewGuid();
        public Guid Actor { get; private set; }
        public Guid Session { get; private set; }
        public Guid Origin { get; private set; }
        public int Writes { get; private set; }
        private JobSnapshot Snapshot(string status, long revision) =>
            new(Id, Guid.NewGuid(), Origin, "Engineer", "Synthetic", "Aden", "FullTime", status, revision,
                DateTimeOffset.UtcNow, status == "Published" ? DateTimeOffset.UtcNow : null, null, Actor,
                status == "Published" ? Actor : null);
        public Task<JobResult> CreateAsync(Guid actor, Guid session, Guid staffingId, JobDetails details, string reason, CancellationToken ct)
        {
            Actor = actor; Session = session; Origin = staffingId; Writes++;
            return Task.FromResult(new JobResult(JobOutcome.Saved, Snapshot("Draft", 0)));
        }
        public Task<JobResult> EditAsync(Guid actor, Guid session, Guid id, long revision, JobDetails details, string reason, CancellationToken ct) =>
            Task.FromResult(new JobResult(JobOutcome.Forbidden));
        public Task<JobResult> ChangeAsync(Guid actor, Guid session, Guid id, long revision, JobCommand command, string reason, CancellationToken ct)
        {
            Actor = actor; Session = session; Writes++;
            return Task.FromResult(new JobResult(JobOutcome.Saved, Snapshot("Published", revision + 1)));
        }
        public Task<IReadOnlyList<JobSnapshot>?> ListAsync(Guid actor, Guid session, Guid? after, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<JobSnapshot>?>([]);
        public Task<JobSnapshot?> ReadAsync(Guid actor, Guid session, Guid id, CancellationToken ct) =>
            Task.FromResult<JobSnapshot?>(null);
        public Task<IReadOnlyList<JobHistoryItem>?> HistoryAsync(Guid actor, Guid session, Guid id, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<JobHistoryItem>?>([]);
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
