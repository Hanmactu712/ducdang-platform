namespace DucDang.Platform.Messaging.Gcp;

/// <summary>
/// Configuration options for the Google Cloud Pub/Sub transport adapter.
/// </summary>
/// <remarks>
/// Maps each logical topic to 1 Pub/Sub topic fanning out to per-service durable subscriptions
/// with ordering keys and a <c>&lt;= 7 day</c> dead-letter topic safety net.
/// </remarks>
public sealed class GcpPubSubOptions
{
    /// <summary>Configuration section name (<c>Messaging:GcpPubSub</c>).</summary>
    public const string SectionName = "Messaging:GcpPubSub";

    /// <summary>GCP project identifier hosting topics and subscriptions.</summary>
    public string ProjectId { get; set; } = string.Empty;

    /// <summary>Enables GCP Pub/Sub message ordering keys for partitioned events.</summary>
    public bool EnableMessageOrdering { get; set; } = true;

    /// <summary>Dead-letter topic retention window in days (capped at 7 days).</summary>
    public int DeadLetterRetentionDays { get; set; } = 7;
}

/// <summary>
/// Naming and topology helpers for Google Cloud Pub/Sub topics and per-service durable subscriptions.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class GcpPubSubTransportAdapter
{
    /// <summary>Builds the canonical durable subscription name for <paramref name="serviceName"/> and <paramref name="logicalTopic"/>.</summary>
    /// <param name="serviceName">Consuming service identifier.</param>
    /// <param name="logicalTopic">Logical topic name.</param>
    /// <returns>Sanitized Pub/Sub subscription identifier.</returns>
    public static string BuildSubscriptionName(string serviceName, string logicalTopic)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalTopic);
        return $"{serviceName}-{logicalTopic.Replace('.', '-')}";
    }
}

/// <summary>
/// Decoupled GCP Pub/Sub pull bridge forwarding raw Google Play RTDN payloads to a host-wired delegate
/// (typically <c>DucDang.Platform.Payments.Iap.IGooglePlayRtdnPayloadIngress</c>) without coupling cloud broker SDKs into payments.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class GcpPubSubGooglePlayRtdnIngressBridge
{
    private readonly Func<ReadOnlyMemory<byte>, IReadOnlyDictionary<string, string>, CancellationToken, Task> _onRawPayload;

    /// <summary>Initializes the bridge with the raw payload ingress delegate.</summary>
    /// <param name="onRawPayload">Callback receiving raw RTDN bytes and message attributes.</param>
    public GcpPubSubGooglePlayRtdnIngressBridge(
        Func<ReadOnlyMemory<byte>, IReadOnlyDictionary<string, string>, CancellationToken, Task> onRawPayload)
    {
        ArgumentNullException.ThrowIfNull(onRawPayload);
        _onRawPayload = onRawPayload;
    }

    /// <summary>Forwards a received raw Pub/Sub message to the registered RTDN ingress delegate.</summary>
    /// <param name="payload">Raw RTDN message bytes.</param>
    /// <param name="attributes">Message attributes/headers.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once processed.</returns>
    public Task DispatchAsync(
        ReadOnlyMemory<byte> payload,
        IReadOnlyDictionary<string, string> attributes,
        CancellationToken ct = default) =>
        _onRawPayload(payload, attributes, ct);
}
