using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Domain;

namespace Sample.Contracts;

/// <summary>
/// Deterministic sample identifiers used by <c>Sample.ReadHost</c> seeding and E2E tests.
/// </summary>
/// <remarks>
/// Demonstrates <see cref="DeterministicGuid"/> from <c>DucDang.Platform.Primitives</c> for idempotent seeding.
/// </remarks>
public static class SampleSeedIds
{
    /// <summary>Deterministic GUID namespace for reference sample fixtures.</summary>
    public static readonly Guid Namespace = Guid.Parse("7b3c9e40-8a11-4d9f-b2f5-100000000001");

    /// <summary>Seeded demo customer user ID.</summary>
    public static readonly Guid DemoCustomerId = DeterministicGuid.Create(Namespace, "user:demo-customer");

    /// <summary>Seeded enterprise customer user ID.</summary>
    public static readonly Guid EnterpriseCustomerId = DeterministicGuid.Create(Namespace, "user:enterprise-customer");

    /// <summary>Seeded admin operator user ID.</summary>
    public static readonly Guid DemoAdminId = DeterministicGuid.Create(Namespace, "user:demo-admin");

    /// <summary>First seeded VND order ID (fully paid, e-invoice issued).</summary>
    public static readonly Guid OrderVndPaidId = DeterministicGuid.Create(Namespace, "order:vnd-paid-001");

    /// <summary>Second seeded USD order ID (FX-converted to VND, e-invoice issued).</summary>
    public static readonly Guid OrderUsdPaidId = DeterministicGuid.Create(Namespace, "order:usd-paid-002");

    /// <summary>Third seeded VND order ID (partially refunded, adjustment invoice issued).</summary>
    public static readonly Guid OrderVndPartialRefundId = DeterministicGuid.Create(Namespace, "order:vnd-refund-003");
}

/// <summary>
/// Integration event emitted when a sample order is created on <c>Sample.WriteHost</c>.
/// </summary>
/// <param name="EventId">Unique event identifier.</param>
/// <param name="OrderId">Aggregate order identifier.</param>
/// <param name="OrderNumber">Human-readable monotonic order number.</param>
/// <param name="UserId">Owning customer user identifier.</param>
/// <param name="OriginalAmount">Exact decimal order amount in <paramref name="Currency"/>.</param>
/// <param name="Currency">Order currency code (<c>VND</c>, <c>USD</c>, or <c>USDT</c>).</param>
/// <param name="VndGrossAmount">0-decimal rounded gross VND amount.</param>
/// <param name="VndNetAmount">0-decimal pre-tax net VND amount.</param>
/// <param name="VndVatAmount">0-decimal VAT VND amount.</param>
/// <param name="ExchangeRateToVnd">Snapshotted FX rate to VND.</param>
/// <param name="ExchangeRateSource">FX rate provider source identifier.</param>
/// <param name="VatTier">Statutory VAT tier label (<c>Zero</c>, <c>Five</c>, <c>Eight</c>, <c>Ten</c>, <c>Kct</c>).</param>
/// <param name="OccurredOnUtc">UTC creation timestamp.</param>
/// <param name="CorrelationId">Trace correlation ID.</param>
/// <remarks>
/// Registered inside <see cref="SampleTopologyCatalog"/> with zero dependency on <c>Platform.*</c>.
/// </remarks>
public sealed record SampleOrderCreatedIEv1(
    Guid EventId,
    Guid OrderId,
    long OrderNumber,
    Guid UserId,
    decimal OriginalAmount,
    string Currency,
    decimal VndGrossAmount,
    decimal VndNetAmount,
    decimal VndVatAmount,
    decimal ExchangeRateToVnd,
    string ExchangeRateSource,
    string VatTier,
    DateTimeOffset OccurredOnUtc,
    string CorrelationId) : IPartitionedIntegrationEvent
{
    /// <inheritdoc />
    public string PartitionKey => OrderId.ToString("D");
}

/// <summary>
/// Integration event emitted when a full or partial refund is applied to a sample order.
/// </summary>
/// <param name="EventId">Unique event identifier.</param>
/// <param name="OrderId">Aggregate order identifier.</param>
/// <param name="RefundReference">Gateway or internal refund reference.</param>
/// <param name="RefundAmount">Exact refunded decimal amount.</param>
/// <param name="Currency">Currency code.</param>
/// <param name="RemainingRefundableAmount">Exact remaining refundable amount.</param>
/// <param name="OccurredOnUtc">UTC refund timestamp.</param>
/// <param name="CorrelationId">Trace correlation ID.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> reference samples.
/// </remarks>
public sealed record SampleOrderRefundedIEv1(
    Guid EventId,
    Guid OrderId,
    string RefundReference,
    decimal RefundAmount,
    string Currency,
    decimal RemainingRefundableAmount,
    DateTimeOffset OccurredOnUtc,
    string CorrelationId) : IPartitionedIntegrationEvent
{
    /// <inheritdoc />
    public string PartitionKey => OrderId.ToString("D");
}

/// <summary>
/// Integration event emitted when a Vietnam statutory e-invoice (sandbox or provider) is issued or adjusted.
/// </summary>
/// <param name="EventId">Unique event identifier.</param>
/// <param name="InvoiceId">Unique e-invoice record identifier.</param>
/// <param name="OrderId">Associated order identifier.</param>
/// <param name="TransactionUuid">Idempotent provider transaction UUID.</param>
/// <param name="InvoiceKind">Document kind (<c>Original</c>, <c>Replacement</c>, or <c>DownwardAdjustment</c>).</param>
/// <param name="Status">Lifecycle status string.</param>
/// <param name="TaxAuthorityCode">Assigned tax authority verification code.</param>
/// <param name="TemplateCode">Invoice template code (<c>Mẫu số</c>).</param>
/// <param name="InvoiceSeries">Invoice series (<c>Ký hiệu</c>).</param>
/// <param name="VndGrossAmount">0-decimal gross VND amount.</param>
/// <param name="VndNetAmount">0-decimal net VND amount.</param>
/// <param name="VndVatAmount">0-decimal VAT VND amount.</param>
/// <param name="OccurredOnUtc">UTC issuance timestamp.</param>
/// <param name="CorrelationId">Trace correlation ID.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> reference samples.
/// </remarks>
public sealed record SampleInvoiceIssuedIEv1(
    Guid EventId,
    Guid InvoiceId,
    Guid OrderId,
    string TransactionUuid,
    string InvoiceKind,
    string Status,
    string? TaxAuthorityCode,
    string TemplateCode,
    string InvoiceSeries,
    decimal VndGrossAmount,
    decimal VndNetAmount,
    decimal VndVatAmount,
    DateTimeOffset OccurredOnUtc,
    string CorrelationId) : IPartitionedIntegrationEvent
{
    /// <inheritdoc />
    public string PartitionKey => OrderId.ToString("D");
}

/// <summary>
/// Broadcast event signaling all replicas of a service to refresh cached runtime configuration overrides.
/// </summary>
/// <param name="EventId">Unique event identifier.</param>
/// <param name="ServiceName">Target service identifier.</param>
/// <param name="Scope">Invalidation scope (e.g. <c>section</c> or <c>all</c>).</param>
/// <param name="SectionKey">Optional modified configuration section key.</param>
/// <param name="Version">Monotonic section version after update.</param>
/// <param name="OccurredOnUtc">UTC mutation timestamp.</param>
/// <param name="CorrelationId">Trace correlation ID.</param>
/// <remarks>
/// Demonstrates <see cref="IRuntimeInvalidationEvent"/> fanout via RabbitMQ ephemeral queues or Redis Pub/Sub.
/// </remarks>
public sealed record SampleRuntimeConfigInvalidatedIEv1(
    Guid EventId,
    string ServiceName,
    string Scope,
    string? SectionKey,
    long Version,
    DateTimeOffset OccurredOnUtc,
    string CorrelationId) : IRuntimeInvalidationEvent;

/// <summary>
/// Shared broker-agnostic topology catalog implementing both <see cref="ILogicalChannelCatalog"/>
/// and <see cref="IPlatformTopologyCatalog"/> for the two-host CQRS reference samples.
/// </summary>
/// <remarks>
/// Register <see cref="Instance"/> into <see cref="PlatformTopologyRegistry.Current"/> before calling
/// <c>UseWolverineMessaging(...)</c> so all published and subscribed events resolve deterministically.
/// </remarks>
public sealed class SampleTopologyCatalog : ILogicalChannelCatalog, IPlatformTopologyCatalog
{
    /// <summary>Authoritative publisher service name for sample write events.</summary>
    public const string WriteServiceName = "sample-write";

    /// <summary>Read-only GraphQL query service name.</summary>
    public const string ReadServiceName = "sample-read";

    /// <summary>Logical topic carrying sample order sync events.</summary>
    public const string OrdersTopic = "sample.orders";

    /// <summary>Logical topic carrying sample refund sync events.</summary>
    public const string RefundsTopic = "sample.refunds";

    /// <summary>Logical topic carrying sample Vietnam e-invoice events.</summary>
    public const string InvoicesTopic = "sample.invoices";

    /// <summary>Logical topic pattern for per-service runtime config invalidation fanout.</summary>
    public const string RuntimeInvalidationPattern = "{service}.runtime-invalidated";

    /// <summary>Shared singleton instance.</summary>
    public static readonly SampleTopologyCatalog Instance = new();

    private static readonly LogicalChannelDescriptor s_orderCreated = new(
        typeof(SampleOrderCreatedIEv1),
        OrdersTopic,
        LogicalDeliveryMode.Broadcast,
        PublisherRule.SpecificService,
        WriteServiceName,
        RequiresPartitionKey: true);

    private static readonly LogicalChannelDescriptor s_orderRefunded = new(
        typeof(SampleOrderRefundedIEv1),
        RefundsTopic,
        LogicalDeliveryMode.Broadcast,
        PublisherRule.SpecificService,
        WriteServiceName,
        RequiresPartitionKey: true);

    private static readonly LogicalChannelDescriptor s_invoiceIssued = new(
        typeof(SampleInvoiceIssuedIEv1),
        InvoicesTopic,
        LogicalDeliveryMode.Broadcast,
        PublisherRule.SpecificService,
        WriteServiceName,
        RequiresPartitionKey: true);

    private static readonly LogicalChannelDescriptor s_runtimeInvalidated = new(
        typeof(SampleRuntimeConfigInvalidatedIEv1),
        RuntimeInvalidationPattern,
        LogicalDeliveryMode.Broadcast,
        PublisherRule.SelfService,
        PublisherService: null,
        RequiresPartitionKey: false);

    private static readonly LogicalChannelDescriptor[] s_all =
    [
        s_orderCreated,
        s_orderRefunded,
        s_invoiceIssued,
        s_runtimeInvalidated
    ];

    /// <inheritdoc />
    public IReadOnlyCollection<LogicalChannelDescriptor> AllChannels => s_all;

    /// <inheritdoc />
    public string RuntimeInvalidationTopicPattern => RuntimeInvalidationPattern;

    /// <inheritdoc />
    public IReadOnlyCollection<LogicalChannelDescriptor> LogicalEvents => s_all;

    /// <inheritdoc />
    public Type? RuntimeInvalidationEventType => typeof(SampleRuntimeConfigInvalidatedIEv1);

    /// <inheritdoc />
    public string GetRuntimeInvalidationTopic(string serviceName) =>
        $"{serviceName.Trim().ToLowerInvariant()}.runtime-invalidated";

    /// <inheritdoc />
    public string GetDurableQueueName(string serviceName, string topicName) =>
        $"{serviceName.Trim().ToLowerInvariant()}.{topicName.Trim().ToLowerInvariant()}";

    /// <inheritdoc />
    public bool TryGetChannel(Type eventType, out LogicalChannelDescriptor descriptor)
    {
        foreach (var item in s_all)
        {
            if (item.EventType == eventType)
            {
                descriptor = item;
                return true;
            }
        }

        descriptor = default!;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetChannelByTypeName(string messageTypeName, out LogicalChannelDescriptor descriptor)
    {
        foreach (var item in s_all)
        {
            if (string.Equals(messageTypeName, item.EventType.FullName, StringComparison.Ordinal)
                || string.Equals(messageTypeName, item.EventType.Name, StringComparison.Ordinal))
            {
                descriptor = item;
                return true;
            }
        }

        descriptor = default!;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetLogicalChannel(Type eventType, out LogicalChannelDescriptor? descriptor)
    {
        if (TryGetChannel(eventType, out var found))
        {
            descriptor = found;
            return true;
        }

        descriptor = null;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetLogicalChannelByMessageType(string? messageType, out LogicalChannelDescriptor? descriptor)
    {
        if (!string.IsNullOrWhiteSpace(messageType) && TryGetChannelByTypeName(messageType, out var found))
        {
            descriptor = found;
            return true;
        }

        descriptor = null;
        return false;
    }

    /// <inheritdoc />
    public bool IsKnownCatalogMessageType(string? messageType) =>
        !string.IsNullOrWhiteSpace(messageType) && TryGetChannelByTypeName(messageType, out _);

    /// <inheritdoc />
    public bool IsAuthorizedPublisher(LogicalChannelDescriptor descriptor, string? sourceService, string consumingService) =>
        descriptor.PublisherRule == PublisherRule.SpecificService
            ? string.Equals(descriptor.PublisherService, sourceService, StringComparison.Ordinal)
            : string.Equals(consumingService, sourceService, StringComparison.Ordinal);
}
