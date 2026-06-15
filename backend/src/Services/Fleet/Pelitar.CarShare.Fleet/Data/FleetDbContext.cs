using Microsoft.EntityFrameworkCore;
using Pelitar.CarShare.Fleet.Domain;
using Pelitar.CarShare.Infrastructure.Persistence;

namespace Pelitar.CarShare.Fleet.Data;

public sealed class FleetDbContext(DbContextOptions<FleetDbContext> options) : PlatformDbContext(options)
{
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);   // outbox/inbox tables

        modelBuilder.Entity<Vehicle>(b =>
        {
            b.ToTable("vehicles");
            b.HasKey(v => v.Id);
            b.Property(v => v.HubId).HasMaxLength(64).IsRequired();
            b.Property(v => v.Category).HasMaxLength(64).IsRequired();
            b.Property(v => v.RegistrationPlate).HasMaxLength(32).IsRequired();
            b.Property(v => v.Status).HasConversion<string>().HasMaxLength(32);
            b.HasIndex(v => v.RegistrationPlate).IsUnique();
            b.HasIndex(v => new { v.HubId, v.Category });
            b.Ignore(v => v.DomainEvents);
        });
    }
}
