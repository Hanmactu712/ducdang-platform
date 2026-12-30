using System.Text;
using System.Text.Json;
using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Primitives.Application.Messaging;

/// <summary>
/// Broker-neutral delivery semantics for a cataloged logical topic.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum LogicalDeliveryMode
{
    /// <summary>Delivers each message to a single competing consumer replica within a subscribing service.</summary>
    CompetingConsumer = 0,

    /// <summary>Broadcasts each message to every distinct subscribing service (or active replica for ephemeral channels).</summary>
    Broadcast = 1
}

/// <summary>
/// Governs how incoming envelope source-service headers are authorized against the channel catalog.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum PublisherRule
{
    /// <summary>Only the single named <see cref="LogicalChannelDescriptor.PublisherService"/> may publish this event.</summary>
    SpecificService = 0,

    /// <summary>Only the consuming service itself may publish onto this intra-service channel.</summary>
    SelfService = 1
}

/// <summary>
/// Broker-neutral descriptor binding an integration event type to a logical topic, delivery mode, and publisher rule.
/// </summary>
/// <param name="EventType">CLR type of the <see cref="IIntegrationEvent"/>.</param>
/// <param name="TopicName">Logical topic name independent of any broker SDK.</param>
/// <param name="DeliveryMode">Broadcast or competing-consumer delivery semantics.</param>
/// <param name="PublisherRule">Authoritative publisher verification rule.</param>
/// <param name="PublisherService">Owning service name when <paramref name="PublisherRule"/> is <see cref="PublisherRule.SpecificService"/>.</param>
/// <param name="RequiresPartitionKey">Indicates whether the event must implement <see cref="IPartitionedIntegrationEvent"/>.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record LogicalChannelDescriptor(
    Type EventType,
    string TopicName,
    LogicalDeliveryMode DeliveryMode,
    PublisherRule PublisherRule,
    string? PublisherService,
    bool RequiresPartitionKey);

/// <summary>
/// Application-supplied registry mapping every <see cref="IIntegrationEvent"/> type to its authoritative logical channel descriptor.
/// </summary>
/// <remarks>
/// Publishing an unregistered event throws; receiving a mismatched source service routes directly to DLQ with zero retries (Constitution VI.2, B4).
/// </remarks>
public interface ILogicalChannelCatalog
{
    /// <summary>All cataloged integration event channel descriptors.</summary>
    IReadOnlyCollection<LogicalChannelDescriptor> AllChannels { get; }

    /// <summary>Attempts to resolve the descriptor for <paramref name="eventType"/>.</summary>
    /// <param name="eventType">Integration event CLR type.</param>
    /// <param name="descriptor">Matching descriptor when registered.</param>
    /// <returns><see langword="true"/> if registered; otherwise <see langword="false"/>.</returns>
    bool TryGetChannel(Type eventType, out LogicalChannelDescriptor descriptor);

    /// <summary>Attempts to resolve the descriptor by serialized wire message type name.</summary>
    /// <param name="messageTypeName">CLR or contract message type identifier.</param>
    /// <param name="descriptor">Matching descriptor when registered.</param>
    /// <returns><see langword="true"/> if registered; otherwise <see langword="false"/>.</returns>
    bool TryGetChannelByTypeName(string messageTypeName, out LogicalChannelDescriptor descriptor);

    /// <summary>Verifies whether <paramref name="sourceService"/> is authorized to publish <paramref name="descriptor"/> for <paramref name="consumingService"/>.</summary>
    /// <param name="descriptor">Cataloged channel descriptor.</param>
    /// <param name="sourceService">Source service header value from incoming envelope.</param>
    /// <param name="consumingService">Local consuming service name (used for <see cref="PublisherRule.SelfService"/>).</param>
    /// <returns><see langword="true"/> when authorized; otherwise <see langword="false"/>.</returns>
    bool IsAuthorizedPublisher(LogicalChannelDescriptor descriptor, string? sourceService, string consumingService);
}

/// <summary>
/// Portable per-replica broadcast abstraction for intra-service runtime cache invalidation and live cancellations.
/// </summary>
/// <remarks>
/// Backed by native ephemeral fanout (e.g. RabbitMQ) or Redis Pub/Sub on cloud brokers lacking native ephemeral fanout (Constitution X).
/// </remarks>
public interface IBroadcastInvalidationPort
{
    /// <summary>Broadcasts <paramref name="evt"/> to all active replicas subscribed on <paramref name="channelName"/>.</summary>
    /// <typeparam name="TEvent">Integration event type.</typeparam>
    /// <param name="channelName">Logical broadcast channel name.</param>
    /// <param name="evt">Event payload.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once published.</returns>
    Task BroadcastAsync<TEvent>(string channelName, TEvent evt, CancellationToken ct = default)
        where TEvent : class, IIntegrationEvent;

    /// <summary>Subscribes a replica-local handler for events broadcast on <paramref name="channelName"/>.</summary>
    /// <typeparam name="TEvent">Integration event type.</typeparam>
    /// <param name="channelName">Logical broadcast channel name.</param>
    /// <param name="handler">Asynchronous callback invoked per received broadcast.</param>
    /// <returns>Disposable registration removing the subscription.</returns>
    IDisposable Subscribe<TEvent>(
        string channelName,
        Func<TEvent, CancellationToken, Task> handler)
        where TEvent : class, IIntegrationEvent;
}

/// <summary>
/// Splits oversized replication text payloads and collections into <c>220 KB</c>-bounded chunks
/// so canonical JSON broker envelopes never exceed <c>256 KiB</c> (<c>262,144</c> bytes).
/// </summary>
/// <remarks>
/// Pure BCL utility safe for use in Application layers without referencing messaging SDKs.
/// </remarks>
public static class ReplicationChunkingHelper
{
    /// <summary>Maximum UTF-8 byte budget per chunk/batch (<c>220 KB</c> = <c>225,280</c> bytes).</summary>
    public const int MaxChunkPayloadBytes = 225_280;

    /// <summary>Splits <paramref name="text"/> into ordered UTF-8-safe substrings never splitting surrogate pairs.</summary>
    /// <param name="text">Input text to split.</param>
    /// <param name="maxChunkBytes">Maximum UTF-8 bytes per chunk (must be &gt;= 4).</param>
    /// <returns>Ordered list of chunk substrings.</returns>
    public static IReadOnlyList<string> SplitUtf8ByMaxBytes(string text, int maxChunkBytes = MaxChunkPayloadBytes)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (maxChunkBytes < 4)
        {
            throw new ArgumentOutOfRangeException(nameof(maxChunkBytes), maxChunkBytes, "maxChunkBytes must be >= 4.");
        }

        if (text.Length == 0)
        {
            return [string.Empty];
        }

        if (Encoding.UTF8.GetByteCount(text) <= maxChunkBytes)
        {
            return [text];
        }

        var chunks = new List<string>();
        var chunkStart = 0;
        var currentBytes = 0;

        for (var i = 0; i < text.Length;)
        {
            var step = char.IsSurrogatePair(text, i) ? 2 : 1;
            var scalarBytes = Rune.TryGetRuneAt(text, i, out var rune)
                ? rune.Utf8SequenceLength
                : Encoding.UTF8.GetByteCount(text.AsSpan(i, step));

            if (currentBytes > 0 && currentBytes + scalarBytes > maxChunkBytes)
            {
                chunks.Add(text.Substring(chunkStart, i - chunkStart));
                chunkStart = i;
                currentBytes = 0;
            }

            currentBytes += scalarBytes;
            i += step;
        }

        if (chunkStart < text.Length)
        {
            chunks.Add(text.Substring(chunkStart));
        }

        return chunks;
    }

    /// <summary>Partitions <paramref name="items"/> into ordered batches fitting within <paramref name="maxBatchBytes"/> JSON bytes.</summary>
    /// <typeparam name="T">Item type.</typeparam>
    /// <param name="items">Items to partition.</param>
    /// <param name="maxBatchBytes">Maximum UTF-8 serialized JSON array byte budget (must be &gt;= 16).</param>
    /// <returns>Ordered list of batches.</returns>
    public static IReadOnlyList<IReadOnlyList<T>> BatchByEstimatedJsonSize<T>(
        IReadOnlyList<T> items,
        int maxBatchBytes = MaxChunkPayloadBytes)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (maxBatchBytes < 16)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBatchBytes), maxBatchBytes, "maxBatchBytes must be >= 16.");
        }

        if (items.Count == 0)
        {
            return Array.Empty<IReadOnlyList<T>>();
        }

        var batches = new List<IReadOnlyList<T>>();
        var currentBatch = new List<T>();
        var currentArrayBytes = 2;

        foreach (var item in items)
        {
            var itemBytes = Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(item));
            var additionalBytes = currentBatch.Count == 0 ? itemBytes : itemBytes + 1;

            if (currentBatch.Count > 0 && currentArrayBytes + additionalBytes > maxBatchBytes)
            {
                batches.Add(currentBatch);
                currentBatch = [item];
                currentArrayBytes = 2 + itemBytes;
            }
            else
            {
                currentBatch.Add(item);
                currentArrayBytes += additionalBytes;
            }
        }

        if (currentBatch.Count > 0)
        {
            batches.Add(currentBatch);
        }

        return batches;
    }
}
