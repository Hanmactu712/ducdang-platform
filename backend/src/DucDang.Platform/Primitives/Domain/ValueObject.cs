namespace DucDang.Platform.Primitives.Domain;

/// <summary>
/// Base class for immutable domain value objects compared structurally across all equality components.
/// </summary>
/// <remarks>
/// Invariants: value objects must validate invariants during construction and expose no public setters.
/// </remarks>
public abstract class ValueObject
{
    /// <summary>Yields every component participating in structural equality and hashing.</summary>
    /// <returns>Ordered sequence of equality components.</returns>
    protected abstract IEnumerable<object?> GetEqualityComponents();

    /// <summary>Determines structural equality against another object of the exact same concrete type.</summary>
    /// <param name="obj">Object to compare.</param>
    /// <returns><see langword="true"/> when all components match in order; otherwise <see langword="false"/>.</returns>
    public override bool Equals(object? obj)
    {
        if (obj is null || obj.GetType() != GetType())
        {
            return false;
        }

        return GetEqualityComponents().SequenceEqual(((ValueObject)obj).GetEqualityComponents());
    }

    /// <summary>Combines hash codes across all equality components.</summary>
    /// <returns>Structural hash code.</returns>
    public override int GetHashCode() =>
        GetEqualityComponents().Aggregate(0, static (hash, component) => HashCode.Combine(hash, component));

    /// <summary>Evaluates structural equality between two value objects.</summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns><see langword="true"/> if both are <see langword="null"/> or structurally equal.</returns>
    public static bool operator ==(ValueObject? left, ValueObject? right)
    {
        if (left is null && right is null)
        {
            return true;
        }

        return left is not null && right is not null && left.Equals(right);
    }

    /// <summary>Evaluates structural inequality between two value objects.</summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns><see langword="true"/> if not equal.</returns>
    public static bool operator !=(ValueObject? left, ValueObject? right) => !(left == right);
}
