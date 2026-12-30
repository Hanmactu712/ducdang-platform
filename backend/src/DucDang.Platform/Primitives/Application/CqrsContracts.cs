using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Primitives.Application;

/// <summary>
/// Marker contract for CQRS write commands that return a typed response via the mediator bus.
/// </summary>
/// <typeparam name="TResponse">Response type produced by the command handler.</typeparam>
/// <remarks>
/// Every implementation must have a matching <c>AbstractValidator&lt;T&gt;</c> (Constitution B8).
/// </remarks>
public interface ICommand<TResponse>
{
}

/// <summary>
/// Marker contract for CQRS write commands with no return value.
/// </summary>
/// <remarks>
/// Every implementation must have a matching <c>AbstractValidator&lt;T&gt;</c> (Constitution B8).
/// </remarks>
public interface ICommand
{
}

/// <summary>
/// Marker contract for read-only CQRS queries returning <typeparamref name="TResponse"/>.
/// </summary>
/// <typeparam name="TResponse">Projected read DTO type.</typeparam>
/// <remarks>
/// Queries must never mutate domain state (except audited operator compliance entries under Constitution B3).
/// </remarks>
public interface IQuery<TResponse>
{
}

/// <summary>
/// Abstraction representing an atomic transactional unit of work.
/// </summary>
/// <remarks>
/// Commits domain mutations and staged outbox messages atomically (<c>RPO = 0</c>).
/// </remarks>
public interface IUnitOfWork
{
    /// <summary>Commits all staged changes within the current transaction.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once committed.</returns>
    Task CommitAsync(CancellationToken ct = default);
}

/// <summary>
/// Transactional outbox port for publishing cross-service integration events.
/// </summary>
/// <remarks>
/// Direct broker publish outside a transactional outbox is forbidden (Constitution B4).
/// Publishing an event not registered in <c>ILogicalChannelCatalog</c> throws.
/// </remarks>
public interface IEventBus
{
    /// <summary>Enqueues an integration event into the active transactional outbox for durable dispatch.</summary>
    /// <typeparam name="TEvent">Cataloged integration event type.</typeparam>
    /// <param name="integrationEvent">Event payload to publish.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once staged in the outbox.</returns>
    Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken ct = default)
        where TEvent : IIntegrationEvent;
}
