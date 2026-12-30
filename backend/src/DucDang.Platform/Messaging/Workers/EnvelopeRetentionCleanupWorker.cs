using System.Text.RegularExpressions;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Hosting.Workers;
using DucDang.Platform.Messaging.Validation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace DucDang.Platform.Messaging.Workers;

/// <summary>
/// Periodic worker cleaning expired Wolverine inbox, outbox, and dead-letter envelopes older than
/// <see cref="KernelMessagingOptions.RetentionDays"/> in bounded <c>1000</c>-row batches
/// and invoking service-registered <see cref="IRetentionCleanupHook"/> implementations in a dedicated scope.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed partial class EnvelopeRetentionCleanupWorker(
    IConfiguration configuration,
    IOptions<PlatformHostOptions> hostOptions,
    IOptionsMonitor<KernelMessagingOptions> messagingOptions,
    ILogger<EnvelopeRetentionCleanupWorker> logger,
    TimeProvider? timeProvider = null,
    IServiceScopeFactory? scopeFactory = null) : KernelPeriodicWorker(logger, timeProvider)
{
    /// <summary>Retention Batch Size constant.</summary>
    public const int RetentionBatchSize = 1000;

    [GeneratedRegex(@"^[a-z_][a-z0-9_]{0,62}$", RegexOptions.Compiled, matchTimeoutMilliseconds: 50)]
    private static partial Regex SafeSchemaPattern();

    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private readonly PlatformHostOptions _host = hostOptions.Value;

    /// <summary>Interval.</summary>
    protected override TimeSpan Interval =>
        TimeSpan.FromMinutes(Math.Clamp(messagingOptions.CurrentValue.RetentionSweepIntervalMinutes, 5, 1440));

    internal Task ExecuteTickInternalAsync(string correlationId, CancellationToken stoppingToken) =>
        ExecuteTickAsync(correlationId, stoppingToken);

    /// <summary>Execute Tick Async.</summary>
    /// <param name="correlationId">correlation Id.</param>
    /// <param name="stoppingToken">stopping Token.</param>
    /// <returns>Operation result.</returns>
    protected override async Task ExecuteTickAsync(string correlationId, CancellationToken stoppingToken)
    {
        var utcNow = _timeProvider.GetUtcNow();
        await InvokeRetentionHooksAsync(utcNow, stoppingToken).ConfigureAwait(false);

        var cs = configuration.GetConnectionString("DefaultConnection");
        var schema = _host.DatabaseSchema;

        if (string.IsNullOrWhiteSpace(cs) || string.IsNullOrWhiteSpace(schema) || !SafeSchemaPattern().IsMatch(schema))
        {
            return;
        }

        var retentionDays = Math.Clamp(messagingOptions.CurrentValue.RetentionDays, 1, 90);
        var cutoff = utcNow.AddDays(-retentionDays).UtcDateTime;

        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync(stoppingToken).ConfigureAwait(false);

        try
        {
            await DeleteInBatchesAsync(
                conn,
                $"""
                WITH target AS (
                    SELECT ctid FROM "{schema}".wolverine_incoming_envelopes
                    WHERE status = 'Handled'
                      AND keep_until IS NOT NULL
                      AND keep_until < @cutoff
                    LIMIT {RetentionBatchSize}
                )
                DELETE FROM "{schema}".wolverine_incoming_envelopes w
                USING target t
                WHERE w.ctid = t.ctid;
                """,
                cutoff,
                stoppingToken).ConfigureAwait(false);

            await DeleteInBatchesAsync(
                conn,
                $"""
                WITH target AS (
                    SELECT ctid FROM "{schema}".wolverine_outgoing_envelopes
                    WHERE deliver_by IS NOT NULL
                      AND deliver_by < @cutoff
                    LIMIT {RetentionBatchSize}
                )
                DELETE FROM "{schema}".wolverine_outgoing_envelopes w
                USING target t
                WHERE w.ctid = t.ctid;
                """,
                cutoff,
                stoppingToken).ConfigureAwait(false);

            await DeleteInBatchesAsync(
                conn,
                $"""
                WITH target AS (
                    SELECT ctid FROM "{schema}".wolverine_dead_letters
                    WHERE (sent_at IS NOT NULL AND sent_at < @cutoff)
                       OR (sent_at IS NULL AND execution_time IS NOT NULL AND execution_time < @cutoff)
                    LIMIT {RetentionBatchSize}
                )
                DELETE FROM "{schema}".wolverine_dead_letters w
                USING target t
                WHERE w.ctid = t.ctid;
                """,
                cutoff,
                stoppingToken).ConfigureAwait(false);

            await using var metricsCmd = new NpgsqlCommand(
                $"""
                SELECT
                    (SELECT COUNT(*) FROM "{schema}".wolverine_outgoing_envelopes),
                    (SELECT COUNT(*) FROM "{schema}".wolverine_dead_letters);
                """,
                conn);
            await using var reader = await metricsCmd.ExecuteReaderAsync(stoppingToken).ConfigureAwait(false);
            if (await reader.ReadAsync(stoppingToken).ConfigureAwait(false))
            {
                var outboxLag = reader.IsDBNull(0) ? 0 : reader.GetInt64(0);
                var deadLetters = reader.IsDBNull(1) ? 0 : reader.GetInt64(1);
                PlatformTelemetryMeters.UpdateMessagingGauges(_host.ServiceName, schema, outboxLag, deadLetters);
            }
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
            logger.LogDebug("Skipping envelope retention sweep; Wolverine tables do not yet exist in schema '{Schema}'.", schema);
        }
    }

    private async Task InvokeRetentionHooksAsync(DateTimeOffset utcNow, CancellationToken ct)
    {
        if (scopeFactory is null)
        {
            return;
        }

        using var scope = scopeFactory.CreateScope();
        var hooks = scope.ServiceProvider.GetServices<IRetentionCleanupHook>();
        foreach (var hook in hooks)
        {
            try
            {
                await hook.ExecuteCleanupAsync(utcNow, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Retention cleanup hook {HookType} failed.", hook.GetType().Name);
            }
        }
    }

    private static async Task DeleteInBatchesAsync(
        NpgsqlConnection conn,
        string batchSql,
        DateTime cutoffUtc,
        CancellationToken ct)
    {
        int deleted;
        do
        {
            await using var cmd = new NpgsqlCommand(batchSql, conn);
            cmd.Parameters.AddWithValue("@cutoff", cutoffUtc);
            deleted = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        while (deleted >= RetentionBatchSize && !ct.IsCancellationRequested);
    }
}
