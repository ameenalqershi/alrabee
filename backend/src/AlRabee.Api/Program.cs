using AlRabee.Api.Configuration;
using AlRabee.Api.Authentication;
using AlRabee.Api.Endpoints;
using AlRabee.Api.Errors;
using AlRabee.Application.SystemInfo;
using AlRabee.Infrastructure;
using AlRabee.Infrastructure.Identity;
using AlRabee.Infrastructure.Readiness;
using AlRabee.Infrastructure.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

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
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks()
    .AddCheck("process", () => HealthCheckResult.Healthy(), tags: ["ready"]);
builder.Services.AddRuntimeDependencies(builder.Configuration);
builder.Services.AddAlRabeePersistence();
builder.Services.AddPublicRegistration(builder.Configuration);
builder.Services.AddRegistrationRateLimits();
builder.Services.AddPublicSessions();
builder.Services.AddPublicSessionAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddOptions<DistributedCredentialLimitOptions>().BindConfiguration(DistributedCredentialLimitOptions.SectionName);

var app = builder.Build();
// Validate synchronously before the test/production server begins accepting requests.
_ = app.Services.GetRequiredService<IOptions<ServiceOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<RuntimeDependencyOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<VerificationEmailOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<WebSessionOptions>>().Value;
_ = app.Services.GetRequiredService<IOptions<SessionMaintenanceOptions>>().Value;
_ = app.Services.GetService<PublicSessionAuthenticationRegistration.KeyRingCertificateLifetime>();
AuthenticationDeploymentGuard.Validate(app.Services, app.Environment);
app.UseExceptionHandler();
app.UseStatusCodePages();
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
app.Run();

public partial class Program { }
