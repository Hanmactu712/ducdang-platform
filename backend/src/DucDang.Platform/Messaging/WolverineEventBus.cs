using DucDang.Platform.Primitives.Application;
using DucDang.Platform.Primitives.Domain;
using Wolverine;

namespace DucDang.Platform.Messaging;

/// <summary>
/// <see cref="IEventBus"/> backed by Wolverine; inside a transactional handler the publish is enlisted in the outbox.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class WolverineEventBus(IMessageBus bus) : IEventBus
{
    /// <summary>Publish Async.</summary>
    /// <param name="integrationEvent">integration Event.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public async Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken ct = default)
        where TEvent : IIntegrationEvent
        => await bus.PublishAsync(integrationEvent);
}
