using System.Text.RegularExpressions;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Hosting.Workers;
using DucDang.Platform.Messaging.Validation;
using DucDang.Platform.Primitives.Application.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace DucDang.Platform.Messaging.Workers;

/// <summary>
/// Dedicated periodic worker sweeping <c>wolverine_dead_letters</c> grouped by message type
/// to publish <c>platform_messaging_dlq_messages</c> (<c>service</c>, <c>topic</c>) every
/// <see cref="KernelMessagingOptions.DlqMetricsPollIntervalSeconds"/> (<c>30s</c> default) (<c>NFR-055-05</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed partial class MessagingDlqMetricsWorker(
    IConfiguration configuration,
    IOptions<PlatformHostOptions> hostOptions,
    IOptionsMonitor<KernelMessagingOptions> messagingOptions,
    ILogger<MessagingDlqMetricsWorker> logger,
    TimeProvider? timeProvider = null) : KernelPeriodicWorker(logger, timeProvider)
{
    [GeneratedRegex(@"^[a-z_][a-z0-9_]{0,62}$", RegexOptions.Compiled, matchTimeoutMilliseconds: 50)]
    private static partial Regex SafeSchemaPattern();

    private readonly PlatformHostOptions _host = hostOptions.Value;

    /// <summary>Interval.</summary>
    protected override TimeSpan Interval =>
        TimeSpan.FromSeconds(Math.Clamp(messagingOptions.CurrentValue.DlqMetricsPollIntervalSeconds, 10, 300));

    internal Task ExecuteTickInternalAsync(string correlationId, CancellationToken ct) =>
        ExecuteTickAsync(correlationId, ct);

    /// <summary>Execute Tick Async.</summary>
    /// <param name="correlationId">correlation Id.</param>
    /// <param name="stoppingToken">stopping Token.</param>
    /// <returns>Operation result.</returns>
    protected override async Task ExecuteTickAsync(string correlationId, CancellationToken stoppingToken)
    {
        var cs = configuration.GetConnectionString("DefaultConnection");
        var schema = _host.DatabaseSchema;
        if (string.IsNullOrWhiteSpace(cs)
            || cs.Contains("DataSource=", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(schema)
            || !SafeSchemaPattern().IsMatch(schema))
        {
            return;
        }

        try
        {
            await using var conn = new NpgsqlConnection(cs);
            await conn.OpenAsync(stoppingToken).ConfigureAwait(false);

            await using var cmd = new NpgsqlCommand(
                $"""
                SELECT COALESCE(message_type, 'unknown') AS message_type, COUNT(*) AS cnt
                FROM "{schema}".wolverine_dead_letters
                GROUP BY COALESCE(message_type, 'unknown');
                """,
                conn);

            var countsByTopic = new Dictionary<string, long>(StringComparer.Ordinal);
            await using var reader = await cmd.ExecuteReaderAsync(stoppingToken).ConfigureAwait(false);
            while (await reader.ReadAsync(stoppingToken).ConfigureAwait(false))
            {
                var msgType = reader.GetString(0);
                var count = reader.GetInt64(1);
                var topic = PlatformTopologyRegistry.Current.TryGetLogicalChannelByMessageType(msgType, out var desc) && desc is not null
                    ? (desc.PublisherRule == PublisherRule.SelfService && desc.TopicName == PlatformTopologyRegistry.Current.RuntimeInvalidationTopicPattern
                        ? PlatformTopologyRegistry.Current.GetRuntimeInvalidationTopic(_host.ServiceName)
                        : desc.TopicName)
                    : "unknown";
                countsByTopic[topic] = countsByTopic.GetValueOrDefault(topic) + count;
            }

            PlatformTelemetryMeters.ClearTopicDlqGaugesForService(_host.ServiceName);
            foreach (var (topic, count) in countsByTopic)
            {
                PlatformTelemetryMeters.UpdateTopicDlqGauge(_host.ServiceName, topic, count);
            }
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
            logger.LogDebug("Skipping DLQ metrics sweep; wolverine_dead_letters does not yet exist in schema '{Schema}'.", schema);
        }
    }
}
