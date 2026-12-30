using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

namespace DucDang.Platform.Messaging.Transports.RabbitMq;

/// <summary>
/// Maintains a lightweight RabbitMQ recovery monitor connection so that whenever a replica loses
/// and re-establishes broker connectivity, all <see cref="IRuntimeInvalidationReconnectNotifier"/>
/// instances run full PostgreSQL DB hydration and never retain stale runtime overrides
/// across ephemeral fanout disconnections (<c>BR-050-13</c>, <c>ADR-050-02</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class RabbitMqRuntimeInvalidationReconnectWorker(
    IEnumerable<IRuntimeInvalidationReconnectNotifier> notifiers,
    IRuntimeInvalidationReconnectCoordinator coordinator,
    IConfiguration configuration,
    ILogger<RabbitMqRuntimeInvalidationReconnectWorker> logger) : BackgroundService
{
    private IConnection? _connection;

    /// <summary>Execute Async.</summary>
    /// <param name="stoppingToken">stopping Token.</param>
    /// <returns>Operation result.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!notifiers.Any())
        {
            return;
        }

        if (string.Equals(configuration["Messaging:DisableReconnectMonitor"], "true", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var rabbitCs = configuration.GetConnectionString("RabbitMq");
        if (string.IsNullOrWhiteSpace(rabbitCs) || !Uri.TryCreate(rabbitCs, UriKind.Absolute, out var rabbitUri))
        {
            return;
        }

        var factory = new ConnectionFactory
        {
            Uri = rabbitUri,
            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = false,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
        };

        var hadConnectFailure = false;
        var failureCount = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            AsyncEventHandler<AsyncEventArgs>? recoveryHandler = null;
            IConnection? currentConn = null;
            try
            {
                currentConn = await factory.CreateConnectionAsync("platform-runtime-invalidation-monitor", stoppingToken)
                    .ConfigureAwait(false);
                _connection = currentConn;
                failureCount = 0;
                recoveryHandler = async (_, _) =>
                    await HandleRecoveryAsync(stoppingToken).ConfigureAwait(false);
                currentConn.RecoverySucceededAsync += recoveryHandler;

                if (hadConnectFailure)
                {
                    await HandleRecoveryAsync(stoppingToken).ConfigureAwait(false);
                    hadConnectFailure = false;
                }

                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                hadConnectFailure = true;
                failureCount++;
                var delay = TimeSpan.FromSeconds(Math.Min(60, 5 * Math.Pow(2, Math.Min(failureCount - 1, 4))));
                if (ex is BrokerUnreachableException)
                {
                    if (failureCount == 1 || failureCount % 10 == 0)
                    {
                        logger.LogWarning(
                            "RabbitMQ broker unreachable for reconnect monitor (attempt {Attempt}); retrying in {Delay}s. Runtime DB hydration will run on recovery.",
                            failureCount,
                            (int)delay.TotalSeconds);
                    }
                }
                else
                {
                    logger.LogWarning(
                        ex,
                        "RabbitMQ reconnect monitor connection failed (attempt {Attempt}); retrying in {Delay}s and will trigger runtime DB hydration on recovery.",
                        failureCount,
                        (int)delay.TotalSeconds);
                }

                try
                {
                    await Task.Delay(delay, stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
            finally
            {
                if (currentConn is not null && recoveryHandler is not null)
                {
                    currentConn.RecoverySucceededAsync -= recoveryHandler;
                }
            }
        }
    }

    /// <summary>Handle Recovery Async.</summary>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public async Task HandleRecoveryAsync(CancellationToken ct = default)
    {
        try
        {
            await coordinator.NotifyReconnectedAsync(ct).ConfigureAwait(false);
            logger.LogInformation("Runtime invalidation reconnect DB hydration triggered after RabbitMQ recovery.");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Transient error while running runtime invalidation reconnect DB hydration.");
        }
    }

    /// <summary>Stop Async.</summary>
    /// <param name="cancellationToken">cancellation Token.</param>
    /// <returns>Operation result.</returns>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_connection is not null)
        {
            try
            {
                await _connection.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Error disposing RabbitMQ reconnect monitor connection during shutdown.");
            }
            finally
            {
                _connection = null;
            }
        }

        await base.StopAsync(cancellationToken).ConfigureAwait(false);
    }
}
