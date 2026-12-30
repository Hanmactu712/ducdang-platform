using System.Text.Json;
using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Messaging.Serialization;

/// <summary>
/// Canonical broker-neutral envelope metadata serialized inside the UTF-8 JSON message payload.
/// </summary>
/// <param name="EventId">Unique event identifier used for deduplication.</param>
/// <param name="MessageType">Contract type identifier.</param>
/// <param name="SourceService">Authoritative publishing service identifier.</param>
/// <param name="PartitionKey">Optional logical ordering/partition key.</param>
/// <param name="CorrelationId">End-to-end distributed correlation identifier.</param>
/// <param name="OccurredOnUtc">UTC occurrence timestamp.</param>
/// <param name="Traceparent">Optional W3C traceparent header value.</param>
/// <remarks>
/// Keeping metadata inside JSON avoids AWS SQS's 10-attribute limit across all transports.
/// </remarks>
public sealed record CanonicalEnvelopeMetadata(
    Guid EventId,
    string MessageType,
    string SourceService,
    string? PartitionKey,
    string CorrelationId,
    DateTimeOffset OccurredOnUtc,
    string? Traceparent);

/// <summary>
/// Canonical UTF-8 JSON wire envelope shared across RabbitMQ, GCP Pub/Sub, and AWS SNS/SQS.
/// </summary>
/// <param name="Metadata">Routing, publisher, and tracing metadata.</param>
/// <param name="Data">Opaque serialized event payload JSON element.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record CanonicalEnvelopeFrame(CanonicalEnvelopeMetadata Metadata, JsonElement Data);

/// <summary>
/// Serializes and pre-validates canonical UTF-8 JSON broker envelopes enforcing the <c>256 KiB</c> hard cap.
/// </summary>
/// <remarks>
/// Oversized, malformed, or metadata-incomplete frames are rejected before domain deserialization (Constitution B4).
/// </remarks>
public static class CanonicalEnvelopeSerializer
{
    /// <summary>Hard maximum serialized UTF-8 byte cap (<c>256 KiB</c> = <c>262,144</c> bytes).</summary>
    public const int MaxEnvelopeBytes = 262_144;

    private static readonly JsonSerializerOptions s_jsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Serializes an <see cref="IIntegrationEvent"/> into a canonical UTF-8 JSON envelope frame.</summary>
    /// <typeparam name="TEvent">Integration event type.</typeparam>
    /// <param name="evt">Event payload.</param>
    /// <param name="sourceService">Publishing service identifier.</param>
    /// <param name="partitionKey">Optional logical partition key.</param>
    /// <param name="traceparent">Optional W3C traceparent value.</param>
    /// <returns>Serialized UTF-8 JSON byte array.</returns>
    /// <exception cref="InvalidOperationException">Thrown when serialized frame exceeds <see cref="MaxEnvelopeBytes"/>.</exception>
    public static byte[] Serialize<TEvent>(
        TEvent evt,
        string sourceService,
        string? partitionKey = null,
        string? traceparent = null)
        where TEvent : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(evt);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceService);

        var dataElement = JsonSerializer.SerializeToElement(evt, s_jsonOptions);
        var effectivePartitionKey = partitionKey ?? (evt is IPartitionedIntegrationEvent p ? p.PartitionKey : null);
        var frame = new CanonicalEnvelopeFrame(
            new CanonicalEnvelopeMetadata(
                evt.EventId,
                evt.GetType().FullName ?? evt.GetType().Name,
                sourceService,
                effectivePartitionKey,
                evt.CorrelationId,
                evt.OccurredOnUtc,
                traceparent),
            dataElement);

        var bytes = JsonSerializer.SerializeToUtf8Bytes(frame, s_jsonOptions);
        if (bytes.Length > MaxEnvelopeBytes)
        {
            throw new InvalidOperationException($"Canonical envelope byte length ({bytes.Length}) exceeds hard cap of {MaxEnvelopeBytes} bytes.");
        }

        return bytes;
    }

    /// <summary>Pre-validates byte size and metadata before deserializing a raw UTF-8 JSON broker frame.</summary>
    /// <param name="payload">Raw broker frame bytes.</param>
    /// <param name="failureReason">Safe diagnostic reason when validation fails.</param>
    /// <returns>Parsed frame on success; otherwise <see langword="null"/> (route directly to DLQ with zero retries).</returns>
    public static CanonicalEnvelopeFrame? TryDeserialize(ReadOnlySpan<byte> payload, out string? failureReason)
    {
        if (payload.Length == 0)
        {
            failureReason = "Empty broker envelope payload.";
            return null;
        }

        if (payload.Length > MaxEnvelopeBytes)
        {
            failureReason = $"Broker envelope size ({payload.Length}) exceeds maximum cap of {MaxEnvelopeBytes} bytes.";
            return null;
        }

        try
        {
            var frame = JsonSerializer.Deserialize<CanonicalEnvelopeFrame>(payload, s_jsonOptions);
            if (frame?.Metadata is null
                || frame.Metadata.EventId == Guid.Empty
                || string.IsNullOrWhiteSpace(frame.Metadata.SourceService)
                || string.IsNullOrWhiteSpace(frame.Metadata.MessageType))
            {
                failureReason = "Envelope metadata is missing required EventId, SourceService, or MessageType.";
                return null;
            }

            failureReason = null;
            return frame;
        }
        catch (JsonException)
        {
            failureReason = "Malformed UTF-8 JSON envelope frame.";
            return null;
        }
    }
}
