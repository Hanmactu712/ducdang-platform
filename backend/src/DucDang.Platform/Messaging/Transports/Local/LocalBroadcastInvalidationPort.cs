using DucDang.Platform.Primitives.Application.Messaging;
using System.Collections.Concurrent;
using System.Text.Json;
using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Messaging.Transports.Local;

/// <summary>
/// In-process implementation of <see cref="IBroadcastInvalidationPort"/> for <c>Local</c> transport mode.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class LocalBroadcastInvalidationPort : IBroadcastInvalidationPort
{
    private readonly ConcurrentDictionary<string, List<Func<ReadOnlyMemory<byte>, CancellationToken, Task>>> _handlers =
        new(StringComparer.Ordinal);
    private readonly Lock _sync = new();

    /// <inheritdoc />
    public async Task BroadcastAsync<TEvent>(string channelName, TEvent evt, CancellationToken ct = default)
        where TEvent : class, IIntegrationEvent
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(channelName);
        ArgumentNullException.ThrowIfNull(evt);

        if (!_handlers.TryGetValue(channelName, out var handlers))
        {
            return;
        }

        var payload = JsonSerializer.SerializeToUtf8Bytes(evt);
        List<Func<ReadOnlyMemory<byte>, CancellationToken, Task>> snapshot;
        lock (_sync)
        {
            snapshot = [.. handlers];
        }

        foreach (var handler in snapshot)
        {
            await handler(payload, ct).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public IDisposable Subscribe<TEvent>(string channelName, Func<TEvent, CancellationToken, Task> handler)
        where TEvent : class, IIntegrationEvent
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(channelName);
        ArgumentNullException.ThrowIfNull(handler);

        Func<ReadOnlyMemory<byte>, CancellationToken, Task> wrapper = async (bytes, ct) =>
        {
            var evt = JsonSerializer.Deserialize<TEvent>(bytes.Span);
            if (evt is not null)
            {
                await handler(evt, ct).ConfigureAwait(false);
            }
        };

        var list = _handlers.GetOrAdd(channelName, _ => []);
        lock (_sync)
        {
            list.Add(wrapper);
        }

        return new Subscription(() =>
        {
            lock (_sync)
            {
                list.Remove(wrapper);
            }
        });
    }

    private sealed class Subscription(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }
}
