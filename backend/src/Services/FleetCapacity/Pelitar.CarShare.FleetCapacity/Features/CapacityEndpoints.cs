using Microsoft.EntityFrameworkCore;
using Pelitar.CarShare.FleetCapacity.Data;
using Pelitar.CarShare.FleetCapacity.Domain;
using Pelitar.CarShare.SharedKernel;

namespace Pelitar.CarShare.FleetCapacity.Features;

public sealed record AvailabilityResponse(string HubId, string Category, Guid LedgerId, int Available, DateTimeOffset AsOf);
public sealed record OverdueResponse(string ReferenceId, DateTimeOffset? OriginalDeadline, DateTimeOffset ExtendedDeadline);
public sealed record EntryResponse(Guid EntryId, string DrAccount, string CrAccount, int Quantity, string EntryType,
    DateTimeOffset EffectiveFrom, DateTimeOffset EffectiveTo, string ReferenceId, DateTimeOffset RecordedAt);

public static class CapacityEndpoints
{
    public static IEndpointRouteBuilder MapCapacity(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/ledgers").RequireAuthorization();

        // Query 1 — Available right now (handoff §5 query library).
        group.MapGet("/{hubId}/{category}/available", async (
            string hubId, string category, FleetCapacityDbContext db, IClock clock, CancellationToken ct) =>
        {
            var ledgerId = HubLedger.LedgerIdFor(hubId, category);
            var now = clock.UtcNow;

            var available = await db.CapacityEntries
                .Where(e => e.LedgerId == ledgerId
                    && e.ClosedAt == null
                    && e.EffectiveFrom <= now
                    && e.EffectiveTo >= now
                    && (e.DrAccount == AccountType.Available || e.CrAccount == AccountType.Available))
                .SumAsync(e => e.DrAccount == AccountType.Available ? e.Quantity : -e.Quantity, ct);

            return Results.Ok(new AvailabilityResponse(hubId, category, ledgerId, available, now));
        });

        // Entries for a ledger (audit / verification).
        group.MapGet("/{hubId}/{category}/entries", async (
            string hubId, string category, FleetCapacityDbContext db, CancellationToken ct) =>
        {
            var ledgerId = HubLedger.LedgerIdFor(hubId, category);
            var entries = await db.CapacityEntries
                .Where(e => e.LedgerId == ledgerId)
                .OrderBy(e => e.RecordedAt)
                .Select(e => new EntryResponse(e.EntryId, e.DrAccount.ToString(), e.CrAccount.ToString(),
                    e.Quantity, e.EntryType.ToString(), e.EffectiveFrom, e.EffectiveTo, e.ReferenceId, e.RecordedAt))
                .ToListAsync(ct);
            return Results.Ok(entries);
        });

        // Query 3 — Cars overdue right now (handoff §5 hot path / idx_capacity_overdue).
        app.MapGet("/overdue", async (FleetCapacityDbContext db, IClock clock, CancellationToken ct) =>
        {
            var now = clock.UtcNow;
            var overdue = await db.CapacityEntries
                .Where(e => e.DrAccount == AccountType.Active
                    && e.EntryType == EntryType.RentalStart
                    && e.EffectiveTo < now
                    && e.ClosedAt == null)
                .Select(e => new OverdueResponse(e.ReferenceId, e.OriginalDeadline, e.EffectiveTo))
                .ToListAsync(ct);
            return Results.Ok(overdue);
        }).RequireAuthorization();

        return app;
    }
}
