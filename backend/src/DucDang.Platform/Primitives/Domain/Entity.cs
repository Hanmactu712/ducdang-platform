namespace DucDang.Platform.Primitives.Domain;

/// <summary>
/// Base class for non-root domain entities using identifier-based structural equality.
/// </summary>
/// <typeparam name="TId">Strongly-typed entity identifier type.</typeparam>
/// <remarks>
/// Invariants: equality compares concrete runtime type and <see cref="Id"/> only; <see cref="Id"/> has no public setter.
/// Thread safety: entities are single-transaction scoped and must not be mutated concurrently.
/// </remarks>
public abstract class Entity<TId>
    where TId : notnull
{
    /// <summary>The entity's unique identifier within its aggregate boundary.</summary>
    public TId Id { get; protected init; } = default!;

    /// <summary>Initializes an entity instance for ORM or deserializer materialization.</summary>
    protected Entity()
    {
    }

    /// <summary>Initializes an entity instance with its strongly-typed identifier.</summary>
    /// <param name="id">The unique entity identifier.</param>
    protected Entity(TId id)
    {
        Id = id;
    }

    /// <summary>Determines whether another object is the same concrete entity type with an equal <see cref="Id"/>.</summary>
    /// <param name="obj">Object to compare against this entity.</param>
    /// <returns><see langword="true"/> when equal by runtime type and identifier; otherwise <see langword="false"/>.</returns>
    public override bool Equals(object? obj)
    {
        if (obj is null || obj.GetType() != GetType())
        {
            return false;
        }

        return Id.Equals(((Entity<TId>)obj).Id);
    }

    /// <summary>Computes a hash code derived from runtime type and <see cref="Id"/>.</summary>
    /// <returns>Stable hash code for dictionary and set membership.</returns>
    public override int GetHashCode() => HashCode.Combine(GetType(), Id);

    /// <summary>Determines whether two entity references represent the same entity or are both <see langword="null"/>.</summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns><see langword="true"/> if equivalent; otherwise <see langword="false"/>.</returns>
    public static bool operator ==(Entity<TId>? left, Entity<TId>? right) =>
        ReferenceEquals(left, right) || (left is not null && right is not null && left.Equals(right));

    /// <summary>Determines whether two entity references do not represent the same entity.</summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns><see langword="true"/> if distinct; otherwise <see langword="false"/>.</returns>
    public static bool operator !=(Entity<TId>? left, Entity<TId>? right) => !(left == right);
}
