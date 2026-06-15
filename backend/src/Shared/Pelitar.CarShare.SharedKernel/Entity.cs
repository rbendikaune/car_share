namespace Pelitar.CarShare.SharedKernel;

/// <summary>
/// Base class for entities with identity-based equality.
/// </summary>
public abstract class Entity<TId>
    where TId : notnull
{
    public TId Id { get; protected set; } = default!;

    protected Entity(TId id) => Id = id;

    // For EF Core materialisation.
    protected Entity() { }

    public override bool Equals(object? obj)
        => obj is Entity<TId> other
           && other.GetType() == GetType()
           && EqualityComparer<TId>.Default.Equals(other.Id, Id);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
