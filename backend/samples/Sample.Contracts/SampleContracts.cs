using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Domain;

namespace Sample.Contracts;

/// <summary>
/// Sample integration event emitted when a custom order item is created on <c>Sample.WriteHost</c>.
/// </summary>
/// <param name="EventId">Unique event identifier.</param>
/// <param name="OrderId">Aggregate order identifier.</param>
/// <param name="Amount">Exact decimal order amount.</param>
/// <param name="Currency">Order currency code.</param>
/// <param name="OccurredOnUtc">UTC creation timestamp.</param>
/// <param name="CorrelationId">Trace correlation ID.</param>
/// <remarks>
/// Registered inside <see cref="SampleTopologyCatalog"/> with zero dependency on <c>Platform.*</c>.
/// </remarks>
public sealed record SampleOrderCreatedIEv1(
    Guid EventId,
    Guid OrderId,
    decimal Amount,
    string Currency,
    DateTimeOffset OccurredOnUtc,
    string CorrelationId) : IPartitionedIntegrationEvent
{
    /// <inheritdoc />
    public string PartitionKey => OrderId.ToString("D");
}

/// <summary>
/// Broker-agnostic logical channel catalog for the standalone two-host CQRS reference sample.
/// </summary>
/// <remarks>
/// Demonstrates registering application events against <see cref="ILogicalChannelCatalog"/> without referencing <c>Platform.Contracts</c>.
/// </remarks>
public sealed class SampleTopologyCatalog : ILogicalChannelCatalog
{
    /// <summary>Authoritative publisher service name for sample write events.</summary>
    public const string WriteServiceName = "sample-write";

    /// <summary>Logical topic carrying sample order sync events.</summary>
    public const string OrdersTopic = "sample.orders";

    private static readonly LogicalChannelDescriptor s_orderCreated = new(
        typeof(SampleOrderCreatedIEv1),
        OrdersTopic,
        LogicalDeliveryMode.Broadcast,
        PublisherRule.SpecificService,
        WriteServiceName,
        RequiresPartitionKey: true);

    private static readonly LogicalChannelDescriptor[] s_all = [s_orderCreated];

    /// <inheritdoc />
    public IReadOnlyCollection<LogicalChannelDescriptor> AllChannels => s_all;

    /// <inheritdoc />
    public bool TryGetChannel(Type eventType, out LogicalChannelDescriptor descriptor)
    {
        if (eventType == typeof(SampleOrderCreatedIEv1))
        {
            descriptor = s_orderCreated;
            return true;
        }

        descriptor = default!;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetChannelByTypeName(string messageTypeName, out LogicalChannelDescriptor descriptor)
    {
        if (string.Equals(messageTypeName, typeof(SampleOrderCreatedIEv1).FullName, StringComparison.Ordinal)
            || string.Equals(messageTypeName, nameof(SampleOrderCreatedIEv1), StringComparison.Ordinal))
        {
            descriptor = s_orderCreated;
            return true;
        }

        descriptor = default!;
        return false;
    }

    /// <inheritdoc />
    public bool IsAuthorizedPublisher(LogicalChannelDescriptor descriptor, string? sourceService, string consumingService) =>
        descriptor.PublisherRule == PublisherRule.SpecificService
            ? string.Equals(descriptor.PublisherService, sourceService, StringComparison.Ordinal)
            : string.Equals(consumingService, sourceService, StringComparison.Ordinal);
}
