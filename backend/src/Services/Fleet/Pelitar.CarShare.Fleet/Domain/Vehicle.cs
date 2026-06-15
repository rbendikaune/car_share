using Pelitar.CarShare.SharedKernel;

namespace Pelitar.CarShare.Fleet.Domain;

public enum VehicleStatus
{
    Available,
    OnRental,
    OutOfService,
}

/// <summary>
/// Fleet aggregate: a physical vehicle assigned to a hub and a category.
/// (Fleet Management context — handoff §2; no ledger here.)
/// </summary>
public sealed class Vehicle : AggregateRoot<Guid>
{
    public string HubId { get; private set; } = default!;
    public string Category { get; private set; } = default!;
    public string RegistrationPlate { get; private set; } = default!;
    public VehicleStatus Status { get; private set; }
    public DateTimeOffset RegisteredAt { get; private set; }

    private Vehicle() { }   // EF

    public Vehicle(Guid id, string hubId, string category, string registrationPlate, DateTimeOffset registeredAt)
        : base(id)
    {
        if (string.IsNullOrWhiteSpace(hubId)) throw new ArgumentException("Hub is required.", nameof(hubId));
        if (string.IsNullOrWhiteSpace(category)) throw new ArgumentException("Category is required.", nameof(category));
        if (string.IsNullOrWhiteSpace(registrationPlate)) throw new ArgumentException("Plate is required.", nameof(registrationPlate));

        HubId = hubId;
        Category = category;
        RegistrationPlate = registrationPlate;
        Status = VehicleStatus.Available;
        RegisteredAt = registeredAt;
    }
}
