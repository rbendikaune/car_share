namespace Pelitar.CarShare.Contracts;

// Integration events are the public, versioned contracts exchanged over the bus
// (handoff §7: message versioning). Keep them as plain records with optional new
// fields; never remove or repurpose a field. Correlation/request-id and W3C trace
// context travel in MassTransit message headers, NOT in these bodies.

/// <summary>
/// Fleet → bus. A new vehicle has been added to a hub for a category.
/// FleetCapacity consumes this to post a FleetGrowth ledger entry
/// (DR Available / CR TotalFleet). This is the platform's end-to-end demo path.
/// </summary>
public sealed record VehicleRegistered
{
    public required Guid VehicleId { get; init; }
    public required string HubId { get; init; }
    public required string Category { get; init; }
    public required string RegistrationPlate { get; init; }
    public DateTimeOffset RegisteredAt { get; init; }
}

/// <summary>FleetCapacity → bus. Category capacity reserved for a booking.</summary>
public sealed record CapacityReserved
{
    public required Guid LedgerId { get; init; }
    public required string ReferenceId { get; init; }   // BookingId
    public required int Quantity { get; init; }
    public DateTimeOffset EffectiveFrom { get; init; }
    public DateTimeOffset EffectiveTo { get; init; }
}

/// <summary>FleetCapacity → bus. Previously reserved capacity released.</summary>
public sealed record CapacityReleased
{
    public required Guid LedgerId { get; init; }
    public required string ReferenceId { get; init; }
    public required int Quantity { get; init; }
}

/// <summary>Booking → bus. A booking has been confirmed (forward-declared).</summary>
public sealed record BookingConfirmed
{
    public required Guid BookingId { get; init; }
    public required Guid CustomerId { get; init; }
    public required string HubId { get; init; }
    public required string Category { get; init; }
    public DateTimeOffset PeriodStart { get; init; }
    public DateTimeOffset PeriodEnd { get; init; }
}

/// <summary>Rental → bus. A rental has started (forward-declared).</summary>
public sealed record RentalStarted
{
    public required Guid RentalId { get; init; }
    public required Guid BookingId { get; init; }
    public required Guid VehicleId { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset ExpectedReturn { get; init; }
}
