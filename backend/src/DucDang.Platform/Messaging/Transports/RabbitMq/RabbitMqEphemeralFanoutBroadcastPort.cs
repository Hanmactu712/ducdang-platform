using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace DucDang.Platform.Messaging.Transports.RabbitMq;

/// <summary>
/// RabbitMQ implementation of <see cref="IBroadcastInvalidationPort"/> using ephemeral
/// exclusive auto-delete fanout queues per replica (<c>FR-055-14</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class RabbitMqEphemeralFanoutBroadcastPort : IBroadcastInvalidationPort, IAsyncDisposable
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<RabbitMqEphemeralFanoutBroadcastPort>? _logger;
    private readonly ConcurrentDictionary<string, List<Func<ReadOnlyMemory<byte>, CancellationToken, Task>>> _localHandlers = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Guid, (CancellationTokenSource Cts, Task InitTask)> _activeSubscriptions = new();
    private readonly Lock _sync = new();
    private IConnection? _connection;

    /// <summary>Rabbit Mq Ephemeral Fanout Broadcast Port.</summary>
    /// <param name="configuration">configuration.</param>
    /// <param name="logger">logger.</param>
    public RabbitMqEphemeralFanoutBroadcastPort(
        IConfiguration configuration,
        ILogger<RabbitMqEphemeralFanoutBroadcastPort>? logger = null)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task BroadcastAsync<TEvent>(string channelName, TEvent evt, CancellationToken ct = default)
        where TEvent : class, IIntegrationEvent
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(channelName);
        ArgumentNullException.ThrowIfNull(evt);

        var payload = JsonSerializer.SerializeToUtf8Bytes(evt);
        var rabbitCs = _configuration.GetConnectionString("RabbitMq");
        if (string.IsNullOrWhiteSpace(rabbitCs) || !Uri.TryCreate(rabbitCs, UriKind.Absolute, out var uri))
        {
            await DispatchLocalAsync(channelName, payload, ct).ConfigureAwait(false);
            return;
        }

        var conn = await EnsureConnectionAsync(uri, ct).ConfigureAwait(false);
        await using var channel = await conn.CreateChannelAsync(cancellationToken: ct).ConfigureAwait(false);
        await channel.ExchangeDeclareAsync(channelName, ExchangeType.Fanout, durable: true, autoDelete: false, cancellationToken: ct)
            .ConfigureAwait(false);

        var props = new BasicProperties
        {
            ContentType = "application/json",
            MessageId = evt.EventId.ToString("D"),
            CorrelationId = evt.CorrelationId
        };
        await channel.BasicPublishAsync(channelName, string.Empty, mandatory: false, basicProperties: props, body: payload, cancellationToken: ct)
            .ConfigureAwait(false);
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

        var list = _localHandlers.GetOrAdd(channelName, _ => []);
        lock (_sync)
        {
            list.Add(wrapper);
        }

        var rabbitCs = _configuration.GetConnectionString("RabbitMq");
        IChannel? consumerChannel = null;
        var subId = Guid.NewGuid();
        var subCts = new CancellationTokenSource();
        if (!string.IsNullOrWhiteSpace(rabbitCs) && Uri.TryCreate(rabbitCs, UriKind.Absolute, out var uri))
        {
            var initTask = BindRemoteSubscriptionAsync(
                uri,
                channelName,
                wrapper,
                ch => consumerChannel = ch,
                subCts.Token);
            _activeSubscriptions[subId] = (subCts, initTask);
        }

        return new Subscription(() =>
        {
            lock (_sync)
            {
                list.Remove(wrapper);
            }

            if (_activeSubscriptions.TryRemove(subId, out var entry))
            {
                entry.Cts.Cancel();
                entry.Cts.Dispose();
            }
            else
            {
                subCts.Dispose();
            }

            consumerChannel?.Dispose();
        });
    }

    private async Task BindRemoteSubscriptionAsync(
        Uri uri,
        string channelName,
        Func<ReadOnlyMemory<byte>, CancellationToken, Task> wrapper,
        Action<IChannel> assignChannel,
        CancellationToken ct)
    {
        try
        {
            var conn = await EnsureConnectionAsync(uri, ct).ConfigureAwait(false);
            var consumerChannel = await conn.CreateChannelAsync(cancellationToken: ct).ConfigureAwait(false);
            assignChannel(consumerChannel);
            await consumerChannel.ExchangeDeclareAsync(channelName, ExchangeType.Fanout, durable: true, autoDelete: false, cancellationToken: ct)
                .ConfigureAwait(false);
            var queueName = $"{channelName}.{Guid.NewGuid():N}";
            await consumerChannel.QueueDeclareAsync(queueName, durable: false, exclusive: true, autoDelete: true, cancellationToken: ct)
                .ConfigureAwait(false);
            await consumerChannel.QueueBindAsync(queueName, channelName, string.Empty, cancellationToken: ct)
                .ConfigureAwait(false);

            var consumer = new AsyncEventingBasicConsumer(consumerChannel);
            consumer.ReceivedAsync += async (_, ea) =>
            {
                try
                {
                    await wrapper(ea.Body, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "Error dispatching RabbitMQ broadcast on channel '{ChannelName}'.", channelName);
                }
            };
            await consumerChannel.BasicConsumeAsync(queueName, autoAck: true, consumer: consumer, cancellationToken: ct)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Failed to bind RabbitMQ ephemeral broadcast queue on channel '{ChannelName}'.", channelName);
        }
    }

    private async Task DispatchLocalAsync(string channelName, ReadOnlyMemory<byte> payload, CancellationToken ct)
    {
        if (!_localHandlers.TryGetValue(channelName, out var list))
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

    private async Task<IConnection> EnsureConnectionAsync(Uri uri, CancellationToken ct)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        var factory = new ConnectionFactory { Uri = uri, AutomaticRecoveryEnabled = true };
        _connection = await factory.CreateConnectionAsync("platform-broadcast-port", ct).ConfigureAwait(false);
        return _connection;
    }

    /// <summary>Dispose Async.</summary>
    /// <returns>Operation result.</returns>
    public async ValueTask DisposeAsync()
    {
        foreach (var (_, entry) in _activeSubscriptions.ToArray())
        {
            await entry.Cts.CancelAsync().ConfigureAwait(false);
            try
            {
                await entry.InitTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            entry.Cts.Dispose();
        }

        _activeSubscriptions.Clear();

        if (_connection is not null)
        {
            await _connection.DisposeAsync().ConfigureAwait(false);
            _connection = null;
        }
    }

    private sealed class Subscription(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }
}
