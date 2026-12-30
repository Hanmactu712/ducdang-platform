using System.Diagnostics;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Messaging.Validation;
using DucDang.Platform.Primitives.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace DucDang.Platform.Messaging.Middleware;

/// <summary>
/// Outermost Wolverine middleware syncing <see cref="Envelope.CorrelationId"/>,
/// <see cref="IIntegrationEvent.CorrelationId"/>, and ambient <see cref="CorrelationContext"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class CorrelationIdMiddleware
{
    /// <summary>Correlation Scopes.</summary>
    /// <param name="contextScope">context Scope.</param>
    /// <param name="logScope">log Scope.</param>
    /// <returns>Operation result.</returns>
    public sealed class CorrelationScopes(IDisposable? contextScope, IDisposable? logScope) : IDisposable
    {
        /// <summary>Dispose.</summary>
        public void Dispose()
        {
            logScope?.Dispose();
            contextScope?.Dispose();
        }
    }

    /// <summary>Ensure Correlation Id.</summary>
    /// <param name="envelope">envelope.</param>
    /// <returns>Operation result.</returns>
    public static string EnsureCorrelationId(Envelope envelope)
    {
        string? candidate = null;

        if (envelope.Message is IIntegrationEvent integrationEvent && !string.IsNullOrWhiteSpace(integrationEvent.CorrelationId))
        {
            candidate = integrationEvent.CorrelationId;
        }
        else if (!string.IsNullOrWhiteSpace(envelope.CorrelationId))
        {
            candidate = envelope.CorrelationId;
        }
        else if (!string.IsNullOrWhiteSpace(CorrelationContext.CurrentId))
        {
            candidate = CorrelationContext.CurrentId;
        }

        var normalized = CorrelationContext.NormalizeOrCreate(candidate);
        envelope.CorrelationId = normalized;
        Activity.Current?.SetTag("correlation_id", normalized);
        return normalized;
    }

    /// <summary>Before.</summary>
    /// <param name="envelope">envelope.</param>
    /// <param name="logger">logger.</param>
    /// <returns>Operation result.</returns>
    public static CorrelationScopes Before(Envelope envelope, ILogger logger)
    {
        var correlationId = EnsureCorrelationId(envelope);
        var contextScope = CorrelationContext.BeginScope(correlationId);
        var logScope = logger.BeginScope(new Dictionary<string, object>
        {
            [CorrelationContext.ItemKey] = correlationId
        });
        return new CorrelationScopes(contextScope, logScope);
    }

    /// <summary>Finally.</summary>
    public static void Finally(CorrelationScopes? scopes) => scopes?.Dispose();
}

/// <summary>
/// Stamps outgoing envelopes with ambient <c>CorrelationId</c>, <c>x-platform-source-service</c>,
/// and (for <see cref="IPartitionedIntegrationEvent"/>) <c>x-platform-partition-key</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class OutgoingEnvelopeMetadataRule(
    string? serviceName = null,
    IHttpContextAccessor? accessor = null) : IEnvelopeRule
{
    /// <summary>Modify.</summary>
    /// <param name="envelope">envelope.</param>
    public void Modify(Envelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        if (envelope.Message is IIntegrationEvent ie && !string.IsNullOrWhiteSpace(ie.CorrelationId))
        {
            envelope.CorrelationId = CorrelationContext.NormalizeOrCreate(ie.CorrelationId);
        }
        else
        {
            var candidate = envelope.CorrelationId
                ?? CorrelationContext.CurrentId
                ?? accessor?.HttpContext?.Items[CorrelationContext.ItemKey] as string;
            envelope.CorrelationId = CorrelationContext.NormalizeOrCreate(candidate);
        }

        envelope.Headers["x-correlation-id"] = envelope.CorrelationId;

        if (!string.IsNullOrWhiteSpace(serviceName)
            && !envelope.Headers.ContainsKey("x-source-service"))
        {
            envelope.Headers["x-source-service"] = serviceName;
        }

        if (envelope.Message is IPartitionedIntegrationEvent partitioned
            && !string.IsNullOrWhiteSpace(partitioned.PartitionKey))
        {
            envelope.Headers["x-partition-key"] = partitioned.PartitionKey;
        }
    }
}

/// <summary>Backward-compatible alias for <see cref="OutgoingEnvelopeMetadataRule"/>.</summary>
public sealed class OutgoingCorrelationIdRule(
    IHttpContextAccessor? accessor = null,
    string? serviceName = null) : IEnvelopeRule
{
    private readonly OutgoingEnvelopeMetadataRule _inner = new(serviceName, accessor);

    /// <summary>Modify.</summary>
    public void Modify(Envelope envelope) => _inner.Modify(envelope);
}
