namespace DucDang.Platform.Messaging.Transports;

/// <summary>
/// Configuration options selecting the active broker transport provider, per-replica broadcast mode,
/// and startup topology pre-declaration behavior.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class BrokerTransportOptions
{
    /// <summary>Configuration section path.</summary>
    public const string SectionName = "Messaging:Transport";

    /// <summary>RabbitMQ transport provider identifier.</summary>
    public const string ProviderRabbitMq = "RabbitMq";

    /// <summary>Local in-memory / per-service database transport provider identifier.</summary>
    public const string ProviderLocal = "Local";

    /// <summary>Native broker ephemeral per-replica fanout mode.</summary>
    public const string BroadcastModeNativeBroker = "NativeBroker";

    /// <summary>Redis Pub/Sub per-replica broadcast mode for brokers lacking native ephemeral fanout.</summary>
    public const string BroadcastModeRedisPubSub = "RedisPubSub";

    /// <summary>Active message broker provider (<c>"RabbitMq"</c> or <c>"Local"</c>).</summary>
    public string Provider { get; init; } = ProviderRabbitMq;

    /// <summary>Active per-replica broadcast mode (<c>"NativeBroker"</c> or <c>"RedisPubSub"</c>).</summary>
    public string BroadcastMode { get; init; } = BroadcastModeNativeBroker;

    /// <summary>Whether cataloged logical topics and durable service queues are pre-declared at startup.</summary>
    public bool PreDeclareTopologyOnStartup { get; init; } = true;

    /// <summary>Optional elevated connection string used exclusively to pre-declare topology in dev/Testcontainers.</summary>
    public string? TopologyBootstrapConnectionString { get; init; }

    /// <summary>RabbitMQ-specific topology provisioning options.</summary>
    public RabbitMqTransportOptions RabbitMq { get; init; } = new();
}
