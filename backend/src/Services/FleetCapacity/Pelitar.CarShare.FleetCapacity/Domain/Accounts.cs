namespace Pelitar.CarShare.FleetCapacity.Domain;

/// <summary>
/// The 8 accounts of the temporal double-entry capacity ledger (handoff §5).
/// TotalFleet is credit-normal (the source); the other seven are debit-normal.
/// Core invariant: TotalFleet = Available + Reserved + PreAssigned + Active +
/// PendingInspection + InTransit + OutOfService.
/// </summary>
public enum AccountType
{
    TotalFleet,
    Available,
    Reserved,
    PreAssigned,
    Active,
    PendingInspection,
    InTransit,
    OutOfService,
}

/// <summary>Why a ledger entry was posted (handoff §5).</summary>
public enum EntryType
{
    FleetGrowth,
    Booking,
    PreAssignment,
    RentalStart,
    RentalEnd,
    Extension,
    Cancellation,
    PlannedService,
    Incident,
    InspectionClear,
    TransferOut,
    TransferFleetExit,
    TransferIn,
    WriteOff,
    Correction,
}
