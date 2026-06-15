namespace Pelitar.CarShare.FleetCapacity.Domain;

/// <summary>
/// An immutable, append-only entry in the capacity ledger (handoff §5). Every
/// entry is a balanced double-entry (one debit account, one credit account, same
/// quantity), which keeps the zero-sum invariant true by construction.
/// </summary>
public sealed class CapacityEntry
{
    /// <summary>Sentinel for open-ended windows ("∞" in the handoff).</summary>
    public static readonly DateTimeOffset OpenEnded =
        new(9999, 12, 31, 23, 59, 59, TimeSpan.Zero);

    public Guid EntryId { get; private set; }
    public Guid LedgerId { get; private set; }          // hub + category
    public string HubId { get; private set; } = default!;
    public string Category { get; private set; } = default!;
    public AccountType DrAccount { get; private set; }
    public AccountType CrAccount { get; private set; }
    public int Quantity { get; private set; }
    public DateTimeOffset EffectiveFrom { get; private set; }
    public DateTimeOffset EffectiveTo { get; private set; }
    public DateTimeOffset? OriginalDeadline { get; private set; }   // IMMUTABLE — never updated on extension
    public DateTimeOffset? ClosedAt { get; private set; }           // null = still in effect
    public EntryType EntryType { get; private set; }
    public string ReferenceId { get; private set; } = default!;     // BookingId / RentalId / VehicleId / ...
    public DateTimeOffset RecordedAt { get; private set; }          // wall clock — audit
    public string RecordedBy { get; private set; } = default!;
    public Guid? CorrectionOf { get; private set; }                 // points to superseded entry
    public string? CorrectionReason { get; private set; }           // required when CorrectionOf is set

    private CapacityEntry() { }   // EF

    internal CapacityEntry(
        Guid ledgerId, string hubId, string category,
        AccountType drAccount, AccountType crAccount, int quantity,
        DateTimeOffset effectiveFrom, DateTimeOffset effectiveTo,
        EntryType entryType, string referenceId,
        DateTimeOffset recordedAt, string recordedBy,
        DateTimeOffset? originalDeadline = null,
        Guid? correctionOf = null, string? correctionReason = null)
    {
        EntryId = Guid.NewGuid();
        LedgerId = ledgerId;
        HubId = hubId;
        Category = category;
        DrAccount = drAccount;
        CrAccount = crAccount;
        Quantity = quantity;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        EntryType = entryType;
        ReferenceId = referenceId;
        RecordedAt = recordedAt;
        RecordedBy = recordedBy;
        OriginalDeadline = originalDeadline;
        CorrectionOf = correctionOf;
        CorrectionReason = correctionReason;
    }
}
