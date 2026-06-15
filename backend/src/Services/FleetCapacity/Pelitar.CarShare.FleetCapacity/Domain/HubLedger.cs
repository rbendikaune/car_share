using System.Security.Cryptography;
using System.Text;

namespace Pelitar.CarShare.FleetCapacity.Domain;

/// <summary>
/// Aggregate that owns posting to one ledger (one hub + one category — handoff
/// rule 4: never share a ledger across hubs or categories). Every post is a
/// balanced double-entry, enforced here, so the zero-sum invariant holds on
/// every write.
/// </summary>
public sealed class HubLedger
{
    public Guid LedgerId { get; }
    public string HubId { get; }
    public string Category { get; }

    public HubLedger(string hubId, string category)
    {
        if (string.IsNullOrWhiteSpace(hubId)) throw new ArgumentException("Hub is required.", nameof(hubId));
        if (string.IsNullOrWhiteSpace(category)) throw new ArgumentException("Category is required.", nameof(category));
        HubId = hubId;
        Category = category;
        LedgerId = LedgerIdFor(hubId, category);
    }

    /// <summary>Posts a balanced entry, validating the double-entry invariant.</summary>
    public CapacityEntry Post(
        EntryType entryType, AccountType drAccount, AccountType crAccount, int quantity,
        DateTimeOffset effectiveFrom, DateTimeOffset effectiveTo,
        string referenceId, DateTimeOffset recordedAt, string recordedBy = "system",
        DateTimeOffset? originalDeadline = null)
    {
        if (quantity <= 0)
            throw new InvalidOperationException("Ledger quantity must be positive.");
        if (drAccount == crAccount)
            throw new InvalidOperationException("Debit and credit accounts must differ.");
        if (effectiveTo < effectiveFrom)
            throw new InvalidOperationException("effective_to cannot precede effective_from.");

        return new CapacityEntry(
            LedgerId, HubId, Category, drAccount, crAccount, quantity,
            effectiveFrom, effectiveTo, entryType, referenceId, recordedAt, recordedBy, originalDeadline);
    }

    /// <summary>Car added to hub: DR Available / CR TotalFleet, open-ended (handoff §5).</summary>
    public CapacityEntry PostFleetGrowth(int quantity, string referenceId, DateTimeOffset recordedAt, string recordedBy = "system")
        => Post(EntryType.FleetGrowth, AccountType.Available, AccountType.TotalFleet, quantity,
                recordedAt, CapacityEntry.OpenEnded, referenceId, recordedAt, recordedBy);

    /// <summary>Deterministic ledger id from hub + category (stable across services).</summary>
    public static Guid LedgerIdFor(string hubId, string category)
    {
        var bytes = MD5.HashData(Encoding.UTF8.GetBytes($"{hubId.Trim().ToLowerInvariant()}|{category.Trim().ToLowerInvariant()}"));
        return new Guid(bytes);
    }
}
