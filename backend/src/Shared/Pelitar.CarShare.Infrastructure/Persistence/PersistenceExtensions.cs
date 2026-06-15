using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pelitar.CarShare.Infrastructure.Persistence;

public static class PersistenceExtensions
{
    /// <summary>
    /// Registers the service's <typeparamref name="TContext"/> against its own
    /// PostgreSQL database (database-per-service) with snake_case naming and
    /// transient-fault retry. The connection string is read from
    /// <c>ConnectionStrings:&lt;connectionName&gt;</c> (default "Postgres").
    /// </summary>
    public static IServiceCollection AddPlatformPersistence<TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        string connectionName = "Postgres")
        where TContext : DbContext
    {
        var connectionString = configuration.GetConnectionString(connectionName)
            ?? throw new InvalidOperationException($"Missing connection string 'ConnectionStrings:{connectionName}'.");

        services.AddDbContext<TContext>(options =>
        {
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorCodesToAdd: null);
                npgsql.MigrationsHistoryTable("__ef_migrations_history");
            });
            options.UseSnakeCaseNamingConvention();
        });

        return services;
    }
}
