using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace Pelitar.CarShare.Infrastructure.Persistence;

/// <summary>
/// Base DbContext for every service. Registers the MassTransit EF Core
/// transactional outbox + consumer inbox tables so "guaranteed publish"
/// (outbox) and "guaranteed consume / dedup" (inbox) work in the same
/// transaction as the business write (handoff §1).
/// </summary>
public abstract class PlatformDbContext(DbContextOptions options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
