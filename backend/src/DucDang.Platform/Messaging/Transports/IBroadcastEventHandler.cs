using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Messaging.Transports;

/// <summary>
/// Scoped handler contract invoked by <c>BroadcastInvalidationSubscriptionWorker</c>
/// inside a fresh <c>IServiceScope</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IBroadcastEventHandler<in TEvent>
    where TEvent : class, IIntegrationEvent
{
    /// <summary>Processes the broadcast event within the current service scope.</summary>
    Task HandleAsync(TEvent evt, CancellationToken ct = default);
}
