namespace Pelitar.CarShare.SharedKernel;

/// <summary>
/// A fact that happened inside an aggregate. Raised on the aggregate and
/// dispatched (typically translated to an integration event) after persistence.
/// </summary>
public interface IDomainEvent
{
    Guid EventId { get; }
    DateTimeOffset OccurredAt { get; }
}

public abstract record DomainEvent : IDomainEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
}
