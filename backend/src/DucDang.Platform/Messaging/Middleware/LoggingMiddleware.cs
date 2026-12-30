using System.Diagnostics;
using DucDang.Platform.Primitives.Domain;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Observability;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolverine;

namespace DucDang.Platform.Messaging.Middleware;

/// <summary>
/// Wolverine logging middleware emitting start/completion timings, slow-request warnings,
/// and <c>platform_messaging_replication_lag_ms</c> histogram observations with <c>CorrelationId</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class LoggingMiddleware
{
    private const int SlowRequestThresholdMs = 500;

    /// <summary>Before.</summary>
    /// <param name="envelope">envelope.</param>
    /// <param name="logger">logger.</param>
    /// <returns>Operation result.</returns>
    public static Stopwatch Before(Envelope envelope, ILogger logger)
    {
        logger.LogInformation("Handling {RequestName} | CorrelationId={CorrelationId}",
            envelope.MessageType, envelope.CorrelationId ?? "none");
        return Stopwatch.StartNew();
    }

    /// <summary>Finally.</summary>
    /// <param name="stopwatch">stopwatch.</param>
    /// <param name="envelope">envelope.</param>
    /// <param name="logger">logger.</param>
    /// <param name="hostOptions">host Options.</param>
    public static void Finally(
        Stopwatch stopwatch,
        Envelope envelope,
        ILogger logger,
        IOptions<PlatformHostOptions>? hostOptions = null)
    {
        stopwatch.Stop();
        logger.LogInformation("Handled {RequestName} in {ElapsedMs}ms | CorrelationId={CorrelationId}",
            envelope.MessageType, stopwatch.ElapsedMilliseconds, envelope.CorrelationId ?? "none");

        RecordReplicationLag(envelope, hostOptions?.Value.ServiceName, TimeProvider.System);

        if (stopwatch.ElapsedMilliseconds > SlowRequestThresholdMs)
        {
            logger.LogWarning("Slow request detected: {RequestName} took {ElapsedMs}ms (threshold={ThresholdMs}ms) | CorrelationId={CorrelationId}",
                envelope.MessageType, stopwatch.ElapsedMilliseconds, SlowRequestThresholdMs, envelope.CorrelationId ?? "none");
        }
    }

    /// <summary>Record Replication Lag.</summary>
    /// <param name="envelope">envelope.</param>
    /// <param name="consumerServiceName">consumer Service Name.</param>
    /// <param name="timeProvider">time Provider.</param>
    public static void RecordReplicationLag(
        Envelope envelope,
        string? consumerServiceName,
        TimeProvider? timeProvider = null)
    {
        if (envelope.Message is IIntegrationEvent integrationEvent && integrationEvent.OccurredOnUtc != default)
        {
            var now = (timeProvider ?? TimeProvider.System).GetUtcNow();
            var lagMs = (now - integrationEvent.OccurredOnUtc).TotalMilliseconds;
            PlatformTelemetryMeters.RecordMessagingReplicationLag(
                consumerServiceName ?? "unknown",
                integrationEvent.GetType().Name,
                lagMs);
        }
    }
}
