using System.Collections.Concurrent;
using System.Text.Json;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Domain;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace DucDang.Platform.Messaging.Transports;

/// <summary>
/// Redis Pub/Sub implementation of <see cref="IBroadcastInvalidationPort"/> for brokers lacking
/// native ephemeral per-replica fanout (e.g., AWS SQS, Apache Kafka) and local testing.
/// Triggers <see cref="IRuntimeInvalidationReconnectCoordinator"/> on Redis connection restoration (<c>FR-055-14</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class RedisPubSubBroadcastInvalidationPort : IBroadcastInvalidationPort
{
    private readonly IConnectionMultiplexer? _redis;
    private readonly IRuntimeInvalidationReconnectCoordinator? _reconnectCoordinator;
    private readonly ILogger<RedisPubSubBroadcastInvalidationPort>? _logger;
    private readonly ConcurrentDictionary<string, List<Func<ReadOnlyMemory<byte>, CancellationToken, Task>>> _inMemoryFallback =
        new(StringComparer.Ordinal);
    private readonly Lock _sync = new();

    /// <summary>Redis Pub Sub Broadcast Invalidation Port.</summary>
    /// <param name="redis">redis.</param>
    /// <param name="reconnectCoordinator">reconnect Coordinator.</param>
    /// <param name="logger">logger.</param>
    public RedisPubSubBroadcastInvalidationPort(
        IConnectionMultiplexer? redis = null,
        IRuntimeInvalidationReconnectCoordinator? reconnectCoordinator = null,
        ILogger<RedisPubSubBroadcastInvalidationPort>? logger = null)
    {
        _redis = redis;
        _reconnectCoordinator = reconnectCoordinator;
        _logger = logger;

        if (_redis is not null)
        {
            _redis.ConnectionRestored += (_, _) =>
            {
                if (_reconnectCoordinator is null)
                {
                    return;
                }

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await _reconnectCoordinator.NotifyReconnectedAsync().ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogWarning(ex, "RedisPubSub reconnect DB hydration callback failed.");
                    }
                });
            };
        }
    }

    /// <inheritdoc />
    public async Task BroadcastAsync<TEvent>(string channelName, TEvent evt, CancellationToken ct = default)
        where TEvent : class, IIntegrationEvent
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(channelName);
        ArgumentNullException.ThrowIfNull(evt);

        var payload = JsonSerializer.SerializeToUtf8Bytes(evt);
        if (_redis is not null)
        {
            var subscriber = _redis.GetSubscriber();
            await subscriber.PublishAsync(new RedisChannel(channelName, RedisChannel.PatternMode.Literal), payload).ConfigureAwait(false);
            return;
        }

        if (!_inMemoryFallback.TryGetValue(channelName, out var list))
        {
            return;
        }

        List<Func<ReadOnlyMemory<byte>, CancellationToken, Task>> snapshot;
        lock (_sync)
        {
            snapshot = [.. list];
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

        if (_redis is not null)
        {
            var subscriber = _redis.GetSubscriber();
            var channel = new RedisChannel(channelName, RedisChannel.PatternMode.Literal);
            var queue = subscriber.Subscribe(channel);
            queue.OnMessage(async msg =>
            {
                if (!msg.Message.HasValue)
                {
                    return;
                }

                byte[] bytes = msg.Message!;
                await wrapper(bytes, CancellationToken.None).ConfigureAwait(false);
            });

            return new Subscription(() => queue.Unsubscribe());
        }

        var list = _inMemoryFallback.GetOrAdd(channelName, _ => []);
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
