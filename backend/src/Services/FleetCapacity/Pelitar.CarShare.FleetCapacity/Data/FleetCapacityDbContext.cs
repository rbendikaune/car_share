using Microsoft.EntityFrameworkCore;
using Pelitar.CarShare.FleetCapacity.Domain;
using Pelitar.CarShare.Infrastructure.Persistence;

namespace Pelitar.CarShare.FleetCapacity.Data;

public sealed class FleetCapacityDbContext(DbContextOptions<FleetCapacityDbContext> options)
    : PlatformDbContext(options)
{
    public DbSet<CapacityEntry> CapacityEntries => Set<CapacityEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);   // outbox/inbox tables

        modelBuilder.Entity<CapacityEntry>(b =>
        {
            b.ToTable("capacity_entries");
            b.HasKey(e => e.EntryId);

            b.Property(e => e.HubId).HasMaxLength(64).IsRequired();
            b.Property(e => e.Category).HasMaxLength(64).IsRequired();
            b.Property(e => e.DrAccount).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(e => e.CrAccount).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(e => e.EntryType).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(e => e.ReferenceId).HasMaxLength(128).IsRequired();
            b.Property(e => e.RecordedBy).HasMaxLength(128).IsRequired();
            b.Property(e => e.CorrectionReason).HasMaxLength(512);

            // Hot path: overdue detection (handoff §5).
            b.HasIndex(e => new { e.DrAccount, e.EntryType, e.EffectiveTo, e.ClosedAt })
                .HasDatabaseName("idx_capacity_overdue")
                .HasFilter("closed_at IS NULL");

            // Point-in-time balance / temporal range scans.
            b.HasIndex(e => new { e.LedgerId, e.ClosedAt, e.EffectiveFrom, e.EffectiveTo })
                .HasDatabaseName("idx_capacity_temporal");
        });
    }
}
