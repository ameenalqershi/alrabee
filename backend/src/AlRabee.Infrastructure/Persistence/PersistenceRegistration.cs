using AlRabee.Infrastructure.Readiness;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AlRabee.Infrastructure.Persistence;

public static class PersistenceRegistration
{
    public static IServiceCollection AddAlRabeePersistence(this IServiceCollection services)
    {
        services.AddDbContext<AlRabeeDbContext>((provider, options) =>
        {
            var dataSource = provider.GetRequiredService<RuntimePostgresDataSource>().DataSource
                ?? throw new InvalidOperationException("Database persistence requires enabled runtime dependencies.");
            options.EnableSensitiveDataLogging(false).EnableDetailedErrors(false);
            options.UseNpgsql(dataSource, postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", "public"));
        });
        return services;
    }
}
