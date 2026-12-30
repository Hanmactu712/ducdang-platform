namespace DucDang.Platform.Primitives.Domain;

/// <summary>
/// Marker contract for in-process domain events raised by aggregates within a single transaction.
/// </summary>
/// <remarks>
/// Never conflate with <see cref="IIntegrationEvent"/>, which crosses service boundaries via transactional outbox (Constitution B4).
/// </remarks>
public interface IDomainEvent
{
    /// <summary>UTC timestamp when the domain event occurred.</summary>
    DateTimeOffset OccurredOnUtc { get; }
}

/// <summary>
/// Marker contract for cross-service integration events published strictly through a transactional outbox.
/// </summary>
/// <remarks>
/// Every implementation must be registered in the application's <c>ILogicalChannelCatalog</c> (Constitution B4).
/// Consumers must deduplicate by <see cref="EventId"/> and propagate <see cref="CorrelationId"/> for distributed tracing.
/// </remarks>
public interface IIntegrationEvent
{
    /// <summary>Unique identifier for this event instance used for durable inbox idempotency.</summary>
    Guid EventId { get; }

    /// <summary>UTC timestamp when the integration event was created.</summary>
    DateTimeOffset OccurredOnUtc { get; }

    /// <summary>End-to-end correlation identifier propagated across HTTP and messaging hops.</summary>
    string CorrelationId { get; }
}

/// <summary>
/// Marker contract for integration events carrying a deterministic logical partition key for ordered delivery.
/// </summary>
/// <remarks>
/// Enables broker portability across RabbitMQ, GCP Pub/Sub ordering keys, AWS SQS FIFO message groups, and Kafka.
/// </remarks>
public interface IPartitionedIntegrationEvent : IIntegrationEvent
{
    /// <summary>Deterministic aggregate, order, or user identifier used for logical partitioning.</summary>
    string PartitionKey { get; }
}

/// <summary>
/// Marker contract for application-owned runtime configuration invalidation broadcast events.
/// </summary>
/// <remarks>
/// Allows <c>DucDang.Platform.Messaging</c> fanout consumers to filter by service name without referencing application contracts.
/// </remarks>
public interface IRuntimeInvalidationEvent : IIntegrationEvent
{
    /// <summary>Target service name owning the invalidated runtime override.</summary>
    string ServiceName { get; }
}
