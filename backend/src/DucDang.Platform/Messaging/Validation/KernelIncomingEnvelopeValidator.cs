using DucDang.Platform.Primitives.Application.Messaging;
using System.Text;
using DucDang.Platform.Primitives.Domain;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Observability;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolverine;

namespace DucDang.Platform.Messaging.Validation;

/// <summary>
/// Messaging payload, dead-letter, retry, and retention configuration bound from <c>"Messaging"</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelMessagingOptions
{
    /// <summary>Section Name constant.</summary>
    public const string SectionName = "Messaging";

    /// <summary>Max Payload Bytes.</summary>
    public int MaxPayloadBytes { get; set; } = 262_144; // 256 KB
    /// <summary>Max Dead Letter Body Bytes.</summary>
    public int MaxDeadLetterBodyBytes { get; set; } = 65_536; // 64 KB
    /// <summary>Retention Days.</summary>
    public int RetentionDays { get; set; } = 30;
    /// <summary>Retention Sweep Interval Minutes.</summary>
    public int RetentionSweepIntervalMinutes { get; set; } = 60;
    /// <summary>Dlq Metrics Poll Interval Seconds.</summary>
    public int DlqMetricsPollIntervalSeconds { get; set; } = 30;
    /// <summary>Retry Cooldown Ms.</summary>
    public int[] RetryCooldownMs { get; set; } = [200, 400, 800];
}

/// <summary>Kernel Messaging Options Validator.</summary>
public sealed class KernelMessagingOptionsValidator : IValidateOptions<KernelMessagingOptions>
{
    /// <summary>Validate.</summary>
    /// <param name="name">name.</param>
    /// <param name="options">options.</param>
    /// <returns>Operation result.</returns>
    public ValidateOptionsResult Validate(string? name, KernelMessagingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();

        if (options.MaxPayloadBytes is < 4096 or > 4_194_304)
        {
            failures.Add("Messaging:MaxPayloadBytes must be between 4096 and 4194304.");
        }

        if (options.MaxDeadLetterBodyBytes < 1024 || options.MaxDeadLetterBodyBytes > options.MaxPayloadBytes)
        {
            failures.Add("Messaging:MaxDeadLetterBodyBytes must be between 1024 and Messaging:MaxPayloadBytes.");
        }

        if (options.RetentionDays is < 1 or > 90)
        {
            failures.Add("Messaging:RetentionDays must be between 1 and 90.");
        }

        if (options.RetentionSweepIntervalMinutes is < 5 or > 1440)
        {
            failures.Add("Messaging:RetentionSweepIntervalMinutes must be between 5 and 1440.");
        }

        if (options.DlqMetricsPollIntervalSeconds is < 10 or > 300)
        {
            failures.Add("Messaging:DlqMetricsPollIntervalSeconds must be between 10 and 300.");
        }

        if (options.RetryCooldownMs is null || options.RetryCooldownMs.Length == 0 || options.RetryCooldownMs.Any(x => x <= 0))
        {
            failures.Add("Messaging:RetryCooldownMs must contain at least one positive integer.");
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}

/// <summary>Envelope Validation Action.</summary>
public enum EnvelopeValidationAction
{
    /// <summary>Proceed.</summary>
    Proceed = 0,
    /// <summary>Discard Unsubscribed.</summary>
    DiscardUnsubscribed = 1,
    /// <summary>Dead Letter.</summary>
    DeadLetter = 2
}

/// <summary>Reason.</summary>
/// <param name="Action">Action.</param>
/// <param name="Reason">Reason.</param>
/// <returns>Operation result.</returns>
public sealed record EnvelopeValidationDecision(EnvelopeValidationAction Action, string? Reason = null);

/// <summary>Oversized Envelope Exception.</summary>
/// <returns>Operation result.</returns>
public sealed class OversizedEnvelopeException(string message) : Exception(message);
/// <summary>Unknown Envelope Exception.</summary>
/// <returns>Operation result.</returns>
public sealed class UnknownEnvelopeException(string message) : Exception(message);
/// <summary>Invalid Integration Event Metadata Exception.</summary>
/// <returns>Operation result.</returns>
public sealed class InvalidIntegrationEventMetadataException(string message) : Exception(message);

/// <summary>
/// Holds the set of integration event types explicitly subscribed by the current service.
/// </summary>
public sealed class KernelSubscribedMessageSet
{
    /// <summary>Types.</summary>
    public HashSet<Type> Types { get; } = [];
}

/// <summary>
/// Pre-deserialization payload cap, catalog filtering, <c>x-platform-source-service</c> /
/// <c>x-platform-partition-key</c> verification, and <see cref="IIntegrationEvent"/> runtime payload validation.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelIncomingEnvelopeValidator
{
    private static readonly byte[] s_truncatedMarker = Encoding.UTF8.GetBytes("...[TRUNCATED]");

    /// <summary>Evaluate Pre Deserialization.</summary>
    /// <param name="envelope">envelope.</param>
    /// <param name="subscribedMessageTypes">subscribed Message Types.</param>
    /// <param name="options">options.</param>
    /// <returns>Operation result.</returns>
    public static EnvelopeValidationDecision EvaluatePreDeserialization(
        Envelope envelope,
        IReadOnlySet<Type> subscribedMessageTypes,
        KernelMessagingOptions options) =>
        EvaluateIncomingEnvelope(envelope, subscribedMessageTypes, consumingServiceName: null, options);

    /// <summary>Evaluate Incoming Envelope.</summary>
    /// <param name="envelope">envelope.</param>
    /// <param name="subscribedMessageTypes">subscribed Message Types.</param>
    /// <param name="consumingServiceName">consuming Service Name.</param>
    /// <param name="options">options.</param>
    /// <returns>Operation result.</returns>
    public static EnvelopeValidationDecision EvaluateIncomingEnvelope(
        Envelope envelope,
        IReadOnlySet<Type> subscribedMessageTypes,
        string? consumingServiceName,
        KernelMessagingOptions options)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(subscribedMessageTypes);
        ArgumentNullException.ThrowIfNull(options);

        // 1. Pre-deserialization payload size cap
        if (TryGetRawData(envelope, out var data) && data.Length > options.MaxPayloadBytes)
        {
            envelope.Data = TruncateDeadLetterPayload(data, options.MaxDeadLetterBodyBytes);

            return new EnvelopeValidationDecision(
                EnvelopeValidationAction.DeadLetter,
                $"Envelope payload exceeded MaxPayloadBytes ({options.MaxPayloadBytes}).");
        }

        // 2. Broker-agnostic catalog filtering + SourceService + PartitionKey enforcement
        if (IsBrokerEnvelope(envelope) && !string.IsNullOrWhiteSpace(envelope.MessageType))
        {
            if (PlatformTopologyRegistry.Current.TryGetLogicalChannelByMessageType(envelope.MessageType, out var desc) && desc is not null)
            {
                if (!subscribedMessageTypes.Contains(desc.EventType))
                {
                    return new EnvelopeValidationDecision(
                        EnvelopeValidationAction.DiscardUnsubscribed,
                        $"Unsubscribed catalog event '{desc.EventType.Name}' discarded cleanly.");
                }

                if (envelope.Headers.TryGetValue("x-source-service", out var sourceServiceObj)
                    && !string.IsNullOrWhiteSpace(sourceServiceObj))
                {
                    var sourceService = sourceServiceObj.Trim();
                    if (desc.PublisherRule == PublisherRule.SpecificService)
                    {
                        if (!string.Equals(sourceService, desc.PublisherService, StringComparison.Ordinal))
                        {
                            return new EnvelopeValidationDecision(
                                EnvelopeValidationAction.DeadLetter,
                                $"{"x-source-service"} mismatch: expected '{desc.PublisherService}', received '{sourceService}'.");
                        }
                    }
                    else if (desc.PublisherRule == PublisherRule.SelfService
                             && !string.IsNullOrWhiteSpace(consumingServiceName)
                             && !string.Equals(sourceService, consumingServiceName, StringComparison.Ordinal))
                    {
                        return new EnvelopeValidationDecision(
                            EnvelopeValidationAction.DeadLetter,
                            $"SelfService channel '{desc.TopicName}' rejected {"x-source-service"} '{sourceService}' (expected '{consumingServiceName}').");
                    }
                }
                else if (RequiresHeaderValidation(envelope))
                {
                    return new EnvelopeValidationDecision(
                        EnvelopeValidationAction.DeadLetter,
                        $"Missing mandatory {"x-source-service"} header for '{desc.EventType.Name}'.");
                }

                if (desc.RequiresPartitionKey && RequiresHeaderValidation(envelope))
                {
                    if (!envelope.Headers.TryGetValue("x-partition-key", out var pk)
                        || string.IsNullOrWhiteSpace(pk))
                    {
                        return new EnvelopeValidationDecision(
                            EnvelopeValidationAction.DeadLetter,
                            $"Missing mandatory {"x-partition-key"} header for '{desc.EventType.Name}'.");
                    }
                }
            }
            else if (!subscribedMessageTypes.Any(t => MatchesTypeName(t, envelope.MessageType)))
            {
                return new EnvelopeValidationDecision(
                    EnvelopeValidationAction.DeadLetter,
                    $"Unknown external message type '{envelope.MessageType}'.");
            }
        }

        return new EnvelopeValidationDecision(EnvelopeValidationAction.Proceed);
    }

    /// <summary>Validate Integration Event Metadata.</summary>
    /// <param name="evt">evt.</param>
    public static void ValidateIntegrationEventMetadata(IIntegrationEvent evt)
    {
        ArgumentNullException.ThrowIfNull(evt);

        if (evt.EventId == Guid.Empty)
        {
            throw new InvalidIntegrationEventMetadataException("Integration event EventId must not be empty.");
        }

        if (evt.OccurredOnUtc == default)
        {
            throw new InvalidIntegrationEventMetadataException("Integration event OccurredOnUtc must not be default.");
        }

        if (string.IsNullOrWhiteSpace(evt.CorrelationId) || !CorrelationContext.IsValid(evt.CorrelationId))
        {
            throw new InvalidIntegrationEventMetadataException("Integration event CorrelationId must be non-empty and valid.");
        }

        EventPayloadRuntimeValidator.Validate(evt);
    }

    /// <summary>Before.</summary>
    /// <param name="envelope">envelope.</param>
    /// <param name="subscribedSet">subscribed Set.</param>
    /// <param name="options">options.</param>
    /// <param name="hostOptions">host Options.</param>
    /// <returns>Operation result.</returns>
    public static HandlerContinuation Before(
        Envelope envelope,
        KernelSubscribedMessageSet? subscribedSet = null,
        IOptions<KernelMessagingOptions>? options = null,
        IOptions<PlatformHostOptions>? hostOptions = null)
    {
        if (IsBrokerEnvelope(envelope))
        {
            var opts = options?.Value ?? new KernelMessagingOptions();
            var subscribed = subscribedSet?.Types ?? (IReadOnlySet<Type>)new HashSet<Type>();
            var serviceName = hostOptions?.Value.ServiceName;

            if (subscribed.Count > 0 || PlatformTopologyRegistry.Current.IsKnownCatalogMessageType(envelope.MessageType))
            {
                var decision = EvaluateIncomingEnvelope(envelope, subscribed, serviceName, opts);
                switch (decision.Action)
                {
                    case EnvelopeValidationAction.DiscardUnsubscribed:
                        return HandlerContinuation.Stop;
                    case EnvelopeValidationAction.DeadLetter:
                        if (decision.Reason?.Contains("MaxPayloadBytes", StringComparison.Ordinal) == true)
                        {
                            throw new OversizedEnvelopeException(decision.Reason);
                        }

                        if (decision.Reason?.Contains("x-source-service", StringComparison.Ordinal) == true
                            || decision.Reason?.Contains("x-partition-key", StringComparison.Ordinal) == true
                            || decision.Reason?.Contains("SelfService", StringComparison.Ordinal) == true)
                        {
                            throw new InvalidIntegrationEventMetadataException(decision.Reason);
                        }

                        throw new UnknownEnvelopeException(decision.Reason ?? "Unknown message.");
                }
            }
        }

        if (envelope.Message is IIntegrationEvent integrationEvent)
        {
            ValidateIntegrationEventMetadata(integrationEvent);
        }

        return HandlerContinuation.Continue;
    }

    internal static bool IsBrokerEnvelope(Envelope envelope)
    {
        if (envelope.Destination is null)
        {
            return false;
        }

        if (string.Equals(envelope.Destination.Scheme, "stub", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.Equals(envelope.Destination.Scheme, "local", StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(envelope.Destination.Host, "topic", StringComparison.OrdinalIgnoreCase)
                || PlatformTopologyRegistry.Current.IsKnownCatalogMessageType(envelope.MessageType);
        }

        return true;
    }

    private static bool TryGetRawData(Envelope envelope, out byte[] data)
    {
        if (envelope.Message is not null && envelope.Serializer is null)
        {
            data = [];
            return false;
        }

        try
        {
            var raw = envelope.Data;
            if (raw is { Length: > 0 })
            {
                data = raw;
                return true;
            }
        }
        catch (WolverineSerializationException)
        {
            // In-memory Envelope(object) instances created without a serializer have no serialized byte buffer yet.
        }

        data = [];
        return false;
    }

    private static bool RequiresHeaderValidation(Envelope envelope) =>
        envelope.Message is IIntegrationEvent
        || envelope.Headers.ContainsKey("x-source-service")
        || (envelope.Destination is not null
            && string.Equals(envelope.Destination.Host, "topic", StringComparison.OrdinalIgnoreCase));

    internal static byte[] TruncateDeadLetterPayload(byte[] data, int maxDeadLetterBodyBytes)
    {
        var copyBudget = Math.Max(0, maxDeadLetterBodyBytes - s_truncatedMarker.Length);
        var copyLen = Math.Min(data.Length, copyBudget);
        var truncated = new byte[copyLen + s_truncatedMarker.Length];
        Buffer.BlockCopy(data, 0, truncated, 0, copyLen);
        Buffer.BlockCopy(s_truncatedMarker, 0, truncated, copyLen, s_truncatedMarker.Length);
        return truncated;
    }

    private static bool MatchesTypeName(Type type, string messageType) =>
        string.Equals(type.Name, messageType, StringComparison.OrdinalIgnoreCase)
        || string.Equals(type.FullName, messageType, StringComparison.OrdinalIgnoreCase)
        || string.Equals(type.AssemblyQualifiedName, messageType, StringComparison.OrdinalIgnoreCase);
}

internal sealed class KernelSizeBoundedMessageSerializer(
    global::Wolverine.Runtime.Serialization.IMessageSerializer inner,
    KernelMessagingOptions options) : global::Wolverine.Runtime.Serialization.IMessageSerializer
{
    public string ContentType => inner.ContentType;

    public byte[] Write(Envelope envelope) => inner.Write(envelope);

    public object ReadFromData(Type messageType, Envelope envelope)
    {
        if (envelope.Data is { Length: > 0 } data && data.Length > options.MaxPayloadBytes)
        {
            var originalLength = data.Length;
            envelope.Data = KernelIncomingEnvelopeValidator.TruncateDeadLetterPayload(data, options.MaxDeadLetterBodyBytes);
            throw new OversizedEnvelopeException(
                $"Envelope payload ({originalLength} bytes) exceeded MaxPayloadBytes ({options.MaxPayloadBytes}).");
        }

        return inner.ReadFromData(messageType, envelope);
    }

    public object ReadFromData(byte[] data)
    {
        if (data is { Length: > 0 } && data.Length > options.MaxPayloadBytes)
        {
            throw new OversizedEnvelopeException(
                $"Envelope payload ({data.Length} bytes) exceeded MaxPayloadBytes ({options.MaxPayloadBytes}).");
        }

        return inner.ReadFromData(data);
    }

    public byte[] WriteMessage(object message) => inner.WriteMessage(message);
}

internal sealed class KernelMissingHandler(
    KernelSubscribedMessageSet subscribedSet,
    IOptions<KernelMessagingOptions> options,
    IOptions<PlatformHostOptions> hostOptions,
    ILogger<KernelMissingHandler> logger) : IMissingHandler
{
    public async ValueTask HandleAsync(IEnvelopeLifecycle context, global::Wolverine.Runtime.IWolverineRuntime runtime)
    {
        var envelope = context.Envelope;
        if (envelope is null)
        {
            return;
        }

        var decision = KernelIncomingEnvelopeValidator.EvaluateIncomingEnvelope(
            envelope,
            subscribedSet.Types,
            hostOptions.Value.ServiceName,
            options.Value);

        switch (decision.Action)
        {
            case EnvelopeValidationAction.DiscardUnsubscribed:
                logger.LogDebug(
                    "Discarding unsubscribed catalog event '{MessageType}' on '{Destination}'.",
                    envelope.MessageType,
                    envelope.Destination);
                await context.CompleteAsync().ConfigureAwait(false);
                break;

            case EnvelopeValidationAction.DeadLetter:
                Exception dlqEx = decision.Reason?.Contains("MaxPayloadBytes", StringComparison.Ordinal) == true
                    ? new OversizedEnvelopeException(decision.Reason)
                    : decision.Reason?.Contains("x-source-service", StringComparison.Ordinal) == true
                      || decision.Reason?.Contains("x-partition-key", StringComparison.Ordinal) == true
                        ? new InvalidIntegrationEventMetadataException(decision.Reason)
                        : new UnknownEnvelopeException(decision.Reason ?? $"Unknown message type '{envelope.MessageType}'.");
                logger.LogWarning(
                    "Moving unrouted envelope '{MessageType}' to DLQ: {Reason}",
                    envelope.MessageType,
                    decision.Reason);
                await context.MoveToDeadLetterQueueAsync(dlqEx).ConfigureAwait(false);
                break;

            default:
                logger.LogWarning(
                    "No handler registered for incoming message type '{MessageType}'; moving to DLQ.",
                    envelope.MessageType);
                await context.MoveToDeadLetterQueueAsync(
                    new UnknownEnvelopeException($"No handler registered for '{envelope.MessageType}'.")).ConfigureAwait(false);
                break;
        }
    }
}
