using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Pelitar.CarShare.FleetCapacity.Data;

public sealed class FleetCapacityDbContextFactory : IDesignTimeDbContextFactory<FleetCapacityDbContext>
{
    public FleetCapacityDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        var options = new DbContextOptionsBuilder<FleetCapacityDbContext>()
            .UseNpgsql(configuration.GetConnectionString("Postgres"))
            .UseSnakeCaseNamingConvention()
            .Options;

        return new FleetCapacityDbContext(options);
    }
}
