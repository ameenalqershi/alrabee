using AlRabee.Api.Configuration;
using AlRabee.Api.Authentication;
using Microsoft.AspNetCore.DataProtection;
using AlRabee.Api.Endpoints;
using AlRabee.Api.Errors;
using AlRabee.Application.SystemInfo;
using AlRabee.Infrastructure;
using AlRabee.Infrastructure.Authorization;
using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Organizations;
using AlRabee.Infrastructure.Staffing;
using AlRabee.Infrastructure.Jobs;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Readiness;
using AlRabee.Infrastructure.Persistence;
using AlRabee.Infrastructure.Notifications;
using AlRabee.Infrastructure.Privacy;
using AlRabee.Infrastructure.Operations;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using OpenTelemetry.Resources;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

var provisionStaff = args.Length == 1 && args[0] == "--provision-staff";
var builder = WebApplication.CreateBuilder(provisionStaff ? [] : args);
// Explicit mounted secret directory, never log its contents. Key-per-file names use __ for nesting.
var secretsDirectory = builder.Configuration["ALRABEE_SECRETS_DIRECTORY"];
if (!string.IsNullOrEmpty(secretsDirectory))
{
    if (!Path.IsPathFullyQualified(secretsDirectory) || !Directory.Exists(secretsDirectory))
        throw new InvalidOperationException("Configured secret directory is unavailable.");
    builder.Configuration.AddKeyPerFile(secretsDirectory, optional: false, reloadOnChange: false);
}
// Do not log request bodies, raw URLs, SQL parameters or provider exception detail.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.AspNetCore.HttpLogging", LogLevel.None);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.None);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Update", LogLevel.None);
builder.Logging.AddFilter("Npgsql", LogLevel.None);

builder.Services.AddOptions<ServiceOptions>()
    .BindConfiguration(ServiceOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton(provider =>
{
    var options = provider.GetRequiredService<IOptions<ServiceOptions>>().Value;
    return new ServiceIdentity(options.Name, options.Version);
});
builder.Services.AddAlRabeeInfrastructure();
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context => ProblemDetailsContract.Apply(context.HttpContext, context.ProblemDetails));
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi(options => options.AddOperationTransformer(PublicSearchOpenApi.TransformAsync));
builder.Services.AddHealthChecks()
    .AddCheck("process", () => HealthCheckResult.Healthy(), tags: ["ready"]);
builder.Services.AddRuntimeDependencies(builder.Configuration);
builder.Services.AddAlRabeePersistence();
builder.Services.AddCentralAuthorization();
builder.Services.AddCandidateProfiles();
if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("CvScanner:DevelopmentHeuristic"))
    builder.Services.AddSingleton<AlRabee.Application.Candidates.ICvScanner, DevelopmentCvScanner>();
builder.Services.AddOrganizations();
builder.Services.AddStaffingRequests();
builder.Services.AddScoped<AlRabee.Application.Metrics.IRecruitmentDashboard, AlRabee.Infrastructure.Metrics.EfRecruitmentDashboard>();
builder.Services.AddStaffJobs();
builder.Services.AddNotifications();
builder.Services.AddPrivacy();
builder.Services.AddOperations();
builder.Services.AddScoped<AlRabee.Application.Directories.IPublicOrganizationDirectory, AlRabee.Infrastructure.Directories.EfPublicOrganizationDirectory>();
builder.Services.AddScoped<AlRabee.Application.Directories.IAdministrationDirectory, AlRabee.Infrastructure.Directories.EfAdministrationDirectory>();
builder.Services.AddScoped<AlRabee.Application.Coordination.ICoordination, AlRabee.Infrastructure.Coordination.EfCoordination>();
if (builder.Configuration.GetValue<bool>("Telemetry:Enabled"))
{
    var telemetry = builder.Services.AddOpenTelemetry().ConfigureResource(r => r.AddService("AlRabee.Api"));
    telemetry.WithTracing(t => t.AddSource(OperationsTelemetry.Name).AddOtlpExporter());
    telemetry.WithMetrics(m => m.AddMeter(OperationsTelemetry.Name).AddOtlpExporter());
}
builder.Services.AddScoped<AlRabee.Application.Moderation.IPlatformModeration, AlRabee.Infrastructure.Moderation.EfPlatformModeration>();
builder.Services.AddPublicRegistration(builder.Configuration);
builder.Services.AddRegistrationRateLimits();
builder.Services.AddPublicSessions();
builder.Services.AddPublicSessionAuthentication();
builder.Services.AddStaffAuthentication();
builder.Services.AddOptions<DistributedCredentialLimitOptions>().BindConfiguration(DistributedCredentialLimitOptions.SectionName);

var app = builder.Build();
// Validate synchronously before the test/production server begins accepting requests.
_ = app.Services.GetRequiredService<IOptions<ServiceOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<RuntimeDependencyOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<VerificationEmailOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<WebSessionOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<SessionMaintenanceOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<StaffAuthenticationOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<CvScannerOptions>>().Value;
_ = app.Services.GetRequiredService<IDataProtectionProvider>();
AuthenticationDeploymentGuard.Validate(app.Services, app.Environment);
if (provisionStaff)
{
    await StaffProvisionCommand.RunAsync(app.Services);
    await app.DisposeAsync();
    return;
}
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<ApiSecurityBoundary>();
app.UseRateLimiter();
app.UseMiddleware<DistributedCredentialLimitMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.MapSystemEndpoints();
app.MapRegistrationEndpoints();
app.MapPublicSessionEndpoints();
app.MapPasswordRecoveryEndpoints();
app.MapSessionManagementEndpoints();
app.MapWebSessionEndpoints();
app.MapStaffSessionEndpoints();
app.MapStaffPermissionEndpoints();
app.MapStaffWebSessionEndpoints();
app.MapCandidateProfileEndpoints();
app.MapCandidateCvEndpoints();
app.MapOrganizationEndpoints();
app.MapStaffingEndpoints();
app.MapStaffJobEndpoints();
app.MapPublicJobEndpoints();
app.MapSavedJobEndpoints();
app.MapApplicationSubmission();
app.MapApplicationLifecycle();
app.MapStaffCandidateEndpoints();
app.MapNotifications();
app.MapDashboards();
app.MapModeration();
app.MapPrivacy();
app.MapOperations();
app.MapCoordination();
app.MapDirectories();
app.Run();

public partial class Program { }
