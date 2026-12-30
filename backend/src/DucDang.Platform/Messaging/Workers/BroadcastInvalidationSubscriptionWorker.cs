using DucDang.Platform.Primitives.Application.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using DucDang.Platform.Messaging.Transports;
using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Messaging.Workers;

/// <summary>
/// Hosted worker subscribing to <see cref="DucDang.Platform.Primitives.Application.Messaging.IBroadcastInvalidationPort"/> for the service's runtime invalidation
/// topic and dispatching each received event inside a fresh DI scope.
/// </summary>
/// <typeparam name="TEvent">Application-defined runtime invalidation integration event type.</typeparam>
/// <param name="broadcastPort">Broadcast invalidation port.</param>
/// <param name="scopeFactory">DI scope factory for resolving scoped handlers.</param>
/// <param name="serviceName">Service name owning the subscription topic.</param>
/// <param name="logger">Logger instance.</param>
public sealed class BroadcastInvalidationSubscriptionWorker<TEvent>(
    DucDang.Platform.Primitives.Application.Messaging.IBroadcastInvalidationPort broadcastPort,
    IServiceScopeFactory scopeFactory,
    string serviceName,
    ILogger<BroadcastInvalidationSubscriptionWorker<TEvent>> logger) : IHostedService
    where TEvent : class, IIntegrationEvent
{
    private IDisposable? _subscription;

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var channel = PlatformTopologyRegistry.Current.GetRuntimeInvalidationTopic(serviceName);
        _subscription = broadcastPort.Subscribe<TEvent>(channel, async (evt, ct) =>
        {
            using var scope = scopeFactory.CreateScope();
            var scopedHandlers = scope.ServiceProvider.GetServices<IBroadcastEventHandler<TEvent>>().ToList();
            foreach (var handler in scopedHandlers)
            {
                try
                {
                    await handler.HandleAsync(evt, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logger.LogWarning(
                        ex,
                        "Broadcast invalidation handler {HandlerType} failed for service {ServiceName}.",
                        handler.GetType().Name,
                        serviceName);
                }
            }
        });

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _subscription?.Dispose();
        _subscription = null;
        return Task.CompletedTask;
    }
}
