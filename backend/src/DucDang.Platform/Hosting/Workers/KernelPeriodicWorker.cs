using System.Diagnostics;
using DucDang.Platform.Hosting.Observability;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DucDang.Platform.Hosting.Workers;

/// <summary>
/// Base <see cref="BackgroundService"/> executing periodic ticks via <see cref="PeriodicTimer"/>
/// with fresh per-tick <see cref="CorrelationContext"/>, OpenTelemetry <see cref="Activity"/>,
/// <see cref="PlatformTelemetryMeters"/> instrumentation, exception isolation, and graceful shutdown.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public abstract class KernelPeriodicWorker(
    ILogger logger,
    TimeProvider? timeProvider = null) : BackgroundService
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <summary>Interval between consecutive worker ticks.</summary>
    protected abstract TimeSpan Interval { get; }

    /// <summary>Maximum random startup jitter applied before the first tick (defaults up to 5 seconds).</summary>
    protected virtual TimeSpan MaxStartupJitter => TimeSpan.FromSeconds(5);

    /// <summary>Logical worker name used in logs, traces, and metrics.</summary>
    protected virtual string WorkerName => GetType().Name;

    /// <summary>Executes one periodic iteration inside an active <see cref="CorrelationContext"/>.</summary>
    protected abstract Task ExecuteTickAsync(string correlationId, CancellationToken stoppingToken);

    /// <summary>Execute Async.</summary>
    /// <param name="stoppingToken">stopping Token.</param>
    /// <returns>Operation result.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var maxJitterMs = (int)Math.Min(Math.Max(0, Interval.TotalMilliseconds / 2), Math.Max(0, MaxStartupJitter.TotalMilliseconds));
        if (maxJitterMs > 0)
        {
            var jitterDelay = TimeSpan.FromMilliseconds(Random.Shared.Next(1, maxJitterMs + 1));
            try
            {
                await Task.Delay(jitterDelay, _timeProvider, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }

        using var timer = new PeriodicTimer(Interval, _timeProvider);

        while (!stoppingToken.IsCancellationRequested)
        {
            var correlationId = Guid.NewGuid().ToString("N");
            var sw = Stopwatch.StartNew();
            var succeeded = true;

            using (CorrelationContext.BeginScope(correlationId))
            using (var activity = PlatformTelemetryMeters.ActivitySource.StartActivity($"worker.{WorkerName}", ActivityKind.Internal))
            {
                activity?.SetTag("correlation_id", correlationId);
                activity?.SetTag("worker.name", WorkerName);

                try
                {
                    await ExecuteTickAsync(correlationId, stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    succeeded = false;
                    break;
                }
                catch (Exception ex)
                {
                    succeeded = false;
                    activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                    logger.LogError(
                        ex,
                        "Periodic worker {WorkerName} tick failed. CorrelationId={CorrelationId}",
                        WorkerName,
                        correlationId);
                }
                finally
                {
                    PlatformTelemetryMeters.RecordWorkerExecution(WorkerName, sw.Elapsed.TotalMilliseconds, succeeded);
                }
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
                {
                    break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
