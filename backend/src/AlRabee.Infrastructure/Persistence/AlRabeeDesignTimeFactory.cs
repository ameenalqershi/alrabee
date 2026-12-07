using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AlRabee.Infrastructure.Persistence;

public sealed class AlRabeeDesignTimeFactory : IDesignTimeDbContextFactory<AlRabeeDbContext>
{
    public AlRabeeDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ALRABEE_MIGRATION_CONNECTION");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("Set ALRABEE_MIGRATION_CONNECTION explicitly for the intended database.");
        var options = new DbContextOptionsBuilder<AlRabeeDbContext>().UseNpgsql(connection,
            postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", "public")).Options;
        return new AlRabeeDbContext(options);
    }
}
