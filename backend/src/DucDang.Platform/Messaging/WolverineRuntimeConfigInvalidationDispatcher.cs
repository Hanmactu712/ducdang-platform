using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Messaging.Transports;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Domain;
using Wolverine;

namespace DucDang.Platform.Messaging;

/// <summary>
/// Dispatches runtime override invalidation events over <see cref="DucDang.Platform.Primitives.Application.Messaging.IBroadcastInvalidationPort"/>
/// (or Wolverine <see cref="IMessageBus"/> fallback) so peer replicas reload runtime overrides within <c>&lt;= 5s</c>.
/// </summary>
/// <param name="bus">Wolverine message bus fallback.</param>
/// <param name="timeProvider">Clock provider.</param>
/// <param name="eventFactory">Application factory constructing the runtime invalidation integration event.</param>
/// <param name="broadcastPort">Optional ephemeral broadcast port.</param>
public sealed class WolverineRuntimeConfigInvalidationDispatcher(
    IMessageBus bus,
    TimeProvider timeProvider,
    Func<Guid, string, string, string?, long, DateTimeOffset, string, IIntegrationEvent> eventFactory,
    DucDang.Platform.Primitives.Application.Messaging.IBroadcastInvalidationPort? broadcastPort = null) : IRuntimeConfigInvalidationDispatcher
{
    /// <inheritdoc />
    public Task DispatchInvalidationAsync(
        string serviceName,
        string sectionKey,
        long version,
        CancellationToken ct = default) =>
        DispatchScopeInvalidationAsync(serviceName, "Config", sectionKey, version, ct);

    /// <inheritdoc />
    public async Task DispatchScopeInvalidationAsync(
        string serviceName,
        string scope,
        string? sectionOrKey,
        long version,
        CancellationToken ct = default)
    {
        var evt = eventFactory(
            Guid.NewGuid(),
            serviceName,
            scope,
            sectionOrKey,
            version,
            timeProvider.GetUtcNow(),
            CorrelationContext.GetOrCreate());

        if (broadcastPort is not null)
        {
            await broadcastPort.BroadcastAsync(
                PlatformTopologyRegistry.Current.GetRuntimeInvalidationTopic(serviceName),
                evt,
                ct).ConfigureAwait(false);
            return;
        }

        await bus.PublishAsync(evt).ConfigureAwait(false);
    }
}
