namespace DucDang.Platform.Primitives.Domain;

/// <summary>
/// Defines an entity or aggregate root that buffers in-process domain events raised during a unit of work.
/// </summary>
/// <remarks>
/// Implementors collect domain events exclusively through domain methods and expose them as a read-only view.
/// Infrastructure clears the buffer after dispatching inside or immediately prior to transaction commit.
/// </remarks>
public interface IHasDomainEvents
{
    /// <summary>Read-only collection of domain events raised since the last clear.</summary>
    IReadOnlyList<IDomainEvent> DomainEvents { get; }

    /// <summary>Clears all recorded domain events after infrastructure dispatch.</summary>
    void ClearDomainEvents();
}

/// <summary>
/// Base class for all DDD aggregate roots enforcing encapsulated state transitions and domain-event buffering.
/// </summary>
/// <typeparam name="TId">Strongly-typed identifier type (must be a non-null <c>readonly record struct</c> per Constitution B2).</typeparam>
/// <remarks>
/// Invariants: no public setters on <see cref="Id"/> or state; mutate exclusively via behavior methods calling <see cref="RaiseDomainEvent"/>.
/// Concurrency: one transaction mutates one aggregate root with optimistic concurrency (<c>xmin</c> or version).
/// </remarks>
public abstract class AggregateRoot<TId> : IHasDomainEvents
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    /// <summary>The aggregate root's unique strongly-typed identifier.</summary>
    public TId Id { get; protected init; } = default!;

    /// <inheritdoc />
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <summary>
    /// Records a domain event to be dispatched within the owning unit of work.
    /// </summary>
    /// <param name="domainEvent">The non-null domain event raised by a state transition.</param>
    protected void RaiseDomainEvent(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        _domainEvents.Add(domainEvent);
    }

    /// <inheritdoc />
    public void ClearDomainEvents() => _domainEvents.Clear();
}
