using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Pelitar.CarShare.Infrastructure.Health;

public static class HealthExtensions
{
    /// <summary>Adds a database readiness check tagged "ready".</summary>
    public static IHealthChecksBuilder AddDbReadinessCheck<TContext>(this IHealthChecksBuilder builder)
        where TContext : DbContext
        => builder.AddCheck<DbReadinessCheck<TContext>>("database", tags: ["ready"]);

    /// <summary>
    /// Maps <c>/health/live</c> (process is up) and <c>/health/ready</c>
    /// (dependencies reachable — checks tagged "ready").
    /// </summary>
    public static void MapPlatformHealthChecks(this WebApplication app)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("ready"),
        });
    }
}
