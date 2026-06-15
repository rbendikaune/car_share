using MassTransit;
using Pelitar.CarShare.Contracts;
using Pelitar.CarShare.FleetCapacity.Data;
using Pelitar.CarShare.FleetCapacity.Domain;
using Pelitar.CarShare.Infrastructure;
using Pelitar.CarShare.SharedKernel;

namespace Pelitar.CarShare.FleetCapacity.Features;

/// <summary>
/// Consumes Fleet's <see cref="VehicleRegistered"/> and posts a FleetGrowth
/// entry (DR Available / CR TotalFleet). The consumer inbox dedups redelivery,
/// and the request id flows in from the message header — so this async effect is
/// traceable back to the originating POST /vehicles call.
/// </summary>
public sealed class VehicleRegisteredConsumer(
    FleetCapacityDbContext db,
    IClock clock,
    ILogger<VehicleRegisteredConsumer> logger) : IConsumer<VehicleRegistered>
{
    public async Task Consume(ConsumeContext<VehicleRegistered> context)
    {
        using var activity = PlatformConstants.ActivitySource.StartActivity("fleetcapacity.post-fleet-growth");
        var message = context.Message;
        activity?.SetTag("vehicle.id", message.VehicleId);
        activity?.SetTag("ledger.hub", message.HubId);
        activity?.SetTag("ledger.category", message.Category);

        var ledger = new HubLedger(message.HubId, message.Category);
        var entry = ledger.PostFleetGrowth(quantity: 1, referenceId: message.VehicleId.ToString(), recordedAt: clock.UtcNow);
        db.CapacityEntries.Add(entry);

        await db.SaveChangesAsync(context.CancellationToken);

        logger.LogInformation(
            "Posted FleetGrowth (+1 Available) for vehicle {VehicleId} to ledger {LedgerId} ({Hub}/{Category}).",
            message.VehicleId, ledger.LedgerId, message.HubId, message.Category);
    }
}
