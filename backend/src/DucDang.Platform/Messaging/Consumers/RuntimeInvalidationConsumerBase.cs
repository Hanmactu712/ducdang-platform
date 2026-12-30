using DucDang.Platform.Messaging.Deduplication;
using DucDang.Platform.Messaging.Transports;
using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Messaging.Consumers;

/// <summary>
/// Base handler for domain-scoped runtime invalidation fanout consumers,
/// filtering by <c>serviceName</c> and isolating bounded deduplication per service instance
/// via <see cref="IBoundedEventDeduplicator"/>.
/// </summary>
/// <typeparam name="TService">Marker type identifying the consuming service instance.</typeparam>
/// <typeparam name="TEvent">Application-defined runtime invalidation event type.</typeparam>
/// <param name="serviceName">Service name used to filter incoming broadcasts.</param>
/// <param name="deduplicator">Bounded event deduplicator instance.</param>
public abstract class RuntimeInvalidationConsumerBase<TService, TEvent>(
    string serviceName,
    IBoundedEventDeduplicator deduplicator) : IBroadcastEventHandler<TEvent>
    where TEvent : class, IRuntimeInvalidationEvent
{
    /// <summary>Consuming service name used for filtering.</summary>
    protected string ServiceName { get; } = !string.IsNullOrWhiteSpace(serviceName)
        ? serviceName
        : throw new ArgumentException("Service name must be non-empty.", nameof(serviceName));

    /// <summary>Bounded deduplicator isolating duplicate fanout deliveries.</summary>
    protected IBoundedEventDeduplicator Deduplicator { get; } = deduplicator
        ?? throw new ArgumentNullException(nameof(deduplicator));

    /// <inheritdoc />
    public Task HandleAsync(TEvent evt, CancellationToken ct = default) =>
        ProcessAsync(evt, ct);

    /// <summary>Filters by service name, deduplicates by event ID, and invokes <see cref="HandleScopedAsync"/>.</summary>
    /// <param name="evt">Incoming invalidation event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing when processed.</returns>
    public async Task ProcessAsync(TEvent evt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(evt);

        if (!string.Equals(evt.ServiceName, ServiceName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!Deduplicator.TryMarkProcessed(evt.EventId))
        {
            return;
        }

        await HandleScopedAsync(evt, ct).ConfigureAwait(false);
    }

    /// <summary>Removes an event ID from the deduplicator after transient failure so retries proceed.</summary>
    /// <param name="eventId">Event identifier to forget.</param>
    protected void ForgetProcessed(Guid eventId) => Deduplicator.Forget(eventId);

    /// <summary>Processes a validated, deduplicated invalidation event for this service.</summary>
    /// <param name="evt">Incoming invalidation event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing when handled.</returns>
    protected abstract Task HandleScopedAsync(TEvent evt, CancellationToken ct);
}
