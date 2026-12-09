using AlRabee.Application.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AlRabee.Infrastructure.Identity;

public static class RegistrationDependencyInjection
{
    public static IServiceCollection AddPublicRegistration(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<VerificationEmailOptions>()
            .Bind(configuration.GetSection(VerificationEmailOptions.SectionName))
            .Validate(x => x.IsValid(), "Enabled verification delivery requires valid SMTP settings.")
            .ValidateOnStart();
        services.AddScoped<IRegistrationStore, EfRegistrationStore>();
        services.AddSingleton<IPasswordCredentialService, IdentityPasswordCredentialService>();
        services.AddSingleton<IEmailVerificationTokens, EmailVerificationTokens>();
        services.AddScoped<RegistrationService>();
        services.AddScoped<ConfirmEmailService>();
        services.AddScoped<ResendVerificationService>();
        services.AddScoped<IVerificationEmailSender, SmtpVerificationEmailSender>();
        services.AddScoped<IdentityMailDispatcher>();
        services.AddHostedService<IdentityMailWorker>();
        return services;
    }
}
