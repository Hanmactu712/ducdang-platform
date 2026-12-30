using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace DucDang.Platform.Hosting.Observability;

/// <summary>
/// Centralized OpenTelemetry meter and activity source recording platform RED, worker, rate-limit,
/// outbound HTTP, idempotency, messaging, and secret-refresh metrics.
/// </summary>
/// <remarks>
/// Thread safety: counters, histograms, and concurrent gauge dictionaries are thread-safe singletons.
/// </remarks>
public static class PlatformTelemetryMeters
{
    /// <summary>Canonical platform OpenTelemetry meter name.</summary>
    public const string MeterName = "DucDang.Platform.Hosting";

    /// <summary>Canonical platform OpenTelemetry activity source name.</summary>
    public const string ActivitySourceName = "DucDang.Platform.Hosting";

    /// <summary>Shared activity source for custom platform spans.</summary>
    public static readonly ActivitySource ActivitySource = new(ActivitySourceName);

    /// <summary>Shared meter for platform counters, histograms, and gauges.</summary>
    public static readonly Meter Meter = new(MeterName, "1.0.0");

    private static readonly Counter<long> s_workerExecutionsTotal =
        Meter.CreateCounter<long>("platform.worker.executions.total", description: "Total background worker executions.");

    private static readonly Histogram<double> s_workerExecutionDurationMs =
        Meter.CreateHistogram<double>("platform.worker.execution.duration.ms", unit: "ms", description: "Background worker duration.");

    private static readonly Counter<long> s_rateLimitRejectionsTotal =
        Meter.CreateCounter<long>("platform.rate_limit.rejections.total", description: "Total HTTP 429 rate-limit rejections.");

    private static readonly Counter<long> s_rateLimitDegradedTotal =
        Meter.CreateCounter<long>("platform.rate_limit.degraded.total", description: "Rate-limiter fail-safe local fallback activations.");

    private static readonly Counter<long> s_outboundHttpRequestsTotal =
        Meter.CreateCounter<long>("platform.http.outbound.requests.total", description: "Total outbound third-party HTTP requests.");

    private static readonly Histogram<double> s_outboundHttpDurationMs =
        Meter.CreateHistogram<double>("platform.http.outbound.duration.ms", unit: "ms", description: "Outbound third-party HTTP duration.");

    private static readonly Histogram<double> s_messagingReplicationLagMs =
        Meter.CreateHistogram<double>("platform_messaging_replication_lag_ms", unit: "ms", description: "Integration event replication lag.");

    private static readonly ConcurrentDictionary<(string Service, string Schema), long> s_outboxLagBySchema = new();
    private static readonly ConcurrentDictionary<(string Service, string Schema), long> s_deadLettersBySchema = new();
    private static readonly ConcurrentDictionary<(string Service, string Topic), long> s_dlqMessagesByTopic = new();

    static PlatformTelemetryMeters()
    {
        Meter.CreateObservableGauge(
            "platform.messaging.outbox.lag",
            static () => s_outboxLagBySchema.Select(kv => new Measurement<long>(
                kv.Value,
                new KeyValuePair<string, object?>("service", kv.Key.Service),
                new KeyValuePair<string, object?>("schema", kv.Key.Schema))),
            description: "Pending outbox envelopes.");
        Meter.CreateObservableGauge(
            "wolverine_dead_letters",
            static () => s_deadLettersBySchema.Select(kv => new Measurement<long>(
                kv.Value,
                new KeyValuePair<string, object?>("service", kv.Key.Service),
                new KeyValuePair<string, object?>("schema", kv.Key.Schema))),
            description: "Current PostgreSQL durable dead-letter count.");
        Meter.CreateObservableGauge(
            "platform_messaging_dlq_messages",
            static () => s_dlqMessagesByTopic.Select(kv => new Measurement<long>(
                kv.Value,
                new KeyValuePair<string, object?>("service", kv.Key.Service),
                new KeyValuePair<string, object?>("topic", kv.Key.Topic))),
            description: "Dead-letter count grouped by service and logical topic.");
    }

    /// <summary>Records an integration event replication lag sample in milliseconds.</summary>
    /// <param name="consumerService">Consuming service name.</param>
    /// <param name="eventType">Integration event type name.</param>
    /// <param name="lagMs">Elapsed lag in milliseconds.</param>
    public static void RecordMessagingReplicationLag(string consumerService, string eventType, double lagMs) =>
        s_messagingReplicationLagMs.Record(Math.Max(0d, lagMs), new TagList
        {
            { "consumer_service", string.IsNullOrWhiteSpace(consumerService) ? "unknown" : consumerService },
            { "event_type", string.IsNullOrWhiteSpace(eventType) ? "unknown" : eventType }
        });

    /// <summary>Records a background worker execution outcome and duration.</summary>
    /// <param name="workerName">Worker identifier.</param>
    /// <param name="durationMs">Elapsed duration in milliseconds.</param>
    /// <param name="succeeded">True when iteration succeeded.</param>
    public static void RecordWorkerExecution(string workerName, double durationMs, bool succeeded)
    {
        var tags = new TagList { { "worker", workerName }, { "status", succeeded ? "ok" : "error" } };
        s_workerExecutionsTotal.Add(1, tags);
        s_workerExecutionDurationMs.Record(durationMs, tags);
    }

    /// <summary>Records a rate-limit rejection.</summary>
    /// <param name="policyName">Rate-limiter policy name.</param>
    /// <param name="errorCode">Emitted RFC 7807 error code.</param>
    public static void RecordRateLimitRejection(string policyName, string errorCode) =>
        s_rateLimitRejectionsTotal.Add(1, new TagList { { "policy", policyName }, { "error_code", errorCode } });

    /// <summary>Records a distributed rate-limiter failover onto local per-replica buckets.</summary>
    /// <param name="policyName">Rate-limiter policy name.</param>
    public static void RecordRateLimitDegraded(string policyName) =>
        s_rateLimitDegradedTotal.Add(1, new TagList { { "policy", policyName } });

    /// <summary>Records an outbound third-party HTTP request outcome and duration.</summary>
    /// <param name="clientName">Typed HTTP client name.</param>
    /// <param name="method">HTTP verb.</param>
    /// <param name="statusCode">HTTP status code.</param>
    /// <param name="durationMs">Elapsed duration in milliseconds.</param>
    public static void RecordOutboundHttp(string clientName, string method, int statusCode, double durationMs)
    {
        var tags = new TagList { { "client", clientName }, { "method", method }, { "status_code", statusCode } };
        s_outboundHttpRequestsTotal.Add(1, tags);
        s_outboundHttpDurationMs.Record(durationMs, tags);
    }

    /// <summary>Updates outbox lag and dead-letter gauges for a service schema.</summary>
    /// <param name="serviceName">Service name.</param>
    /// <param name="schema">Database schema.</param>
    /// <param name="outboxLagCount">Pending outbox count.</param>
    /// <param name="deadLettersCount">Dead-letter count.</param>
    public static void UpdateMessagingGauges(string serviceName, string schema, long outboxLagCount, long deadLettersCount)
    {
        var key = (string.IsNullOrWhiteSpace(serviceName) ? "unknown" : serviceName, string.IsNullOrWhiteSpace(schema) ? "public" : schema);
        s_outboxLagBySchema[key] = outboxLagCount;
        s_deadLettersBySchema[key] = deadLettersCount;
    }

    /// <summary>Updates per-topic dead-letter count gauge.</summary>
    /// <param name="serviceName">Service name.</param>
    /// <param name="topicName">Logical topic name.</param>
    /// <param name="count">Dead-letter count.</param>
    public static void UpdateTopicDlqGauge(string serviceName, string topicName, long count) =>
        s_dlqMessagesByTopic[(string.IsNullOrWhiteSpace(serviceName) ? "unknown" : serviceName, string.IsNullOrWhiteSpace(topicName) ? "unknown" : topicName)] = count;

    /// <summary>Resets all per-topic dead-letter gauges for <paramref name="serviceName"/> to zero.</summary>
    /// <param name="serviceName">Service name.</param>
    public static void ClearTopicDlqGaugesForService(string serviceName)
    {
        var target = string.IsNullOrWhiteSpace(serviceName) ? "unknown" : serviceName;
        foreach (var key in s_dlqMessagesByTopic.Keys)
        {
            if (string.Equals(key.Service, target, StringComparison.Ordinal))
            {
                s_dlqMessagesByTopic[key] = 0;
            }
        }
    }
}
