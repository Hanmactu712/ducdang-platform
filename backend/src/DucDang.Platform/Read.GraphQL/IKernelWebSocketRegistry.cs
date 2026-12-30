using System.Collections.Concurrent;
using HotChocolate.AspNetCore.Subscriptions;

namespace DucDang.Platform.Read.GraphQL;

/// <summary>
/// Tracks active GraphQL WebSocket sessions per canonical user so lifecycle terminations
/// (<c>UserDeletedIEv2</c>, <c>UserDeactivatedIEv1</c>, <c>AccountBoundIEv1</c>) can close sockets immediately (<c>FR-058-11</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IKernelWebSocketRegistry
{
    /// <summary>Registers an authenticated WebSocket session under <paramref name="userId"/>.</summary>
    void Register(Guid userId, string connectionId, ISocketSession session);

    /// <summary>Removes a closed or aborted WebSocket session by <paramref name="connectionId"/>.</summary>
    void Unregister(string connectionId);

    /// <summary>Closes all active WebSocket sessions belonging to <paramref name="userId"/>.</summary>
    Task<int> CloseUserSocketsAsync(Guid userId, string reason, CancellationToken ct = default);
}

/// <summary>
/// Thread-safe in-memory implementation of <see cref="IKernelWebSocketRegistry"/> for a single replica.
/// Cross-replica fanout is coordinated via Redis Pub/Sub (<c>ws:revoke</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class InMemoryKernelWebSocketRegistry : IKernelWebSocketRegistry
{
    private sealed record RegisteredSocket(Guid UserId, ISocketSession Session);

    private readonly ConcurrentDictionary<string, RegisteredSocket> _byConnection = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, byte>> _byUser = new();

    /// <inheritdoc />
    public void Register(Guid userId, string connectionId, ISocketSession session)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);
        ArgumentNullException.ThrowIfNull(session);
        if (userId == Guid.Empty)
        {
            return;
        }

        _byConnection[connectionId] = new RegisteredSocket(userId, session);
        var userSet = _byUser.GetOrAdd(userId, static _ => new ConcurrentDictionary<string, byte>(StringComparer.Ordinal));
        userSet[connectionId] = 0;
    }

    /// <inheritdoc />
    public void Unregister(string connectionId)
    {
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return;
        }

        if (_byConnection.TryRemove(connectionId, out var entry)
            && _byUser.TryGetValue(entry.UserId, out var userSet))
        {
            userSet.TryRemove(connectionId, out _);
            if (userSet.IsEmpty)
            {
                _byUser.TryRemove(new KeyValuePair<Guid, ConcurrentDictionary<string, byte>>(entry.UserId, userSet));
            }
        }
    }

    /// <inheritdoc />
    public async Task<int> CloseUserSocketsAsync(Guid userId, string reason, CancellationToken ct = default)
    {
        if (userId == Guid.Empty || !_byUser.TryGetValue(userId, out var userSet))
        {
            return 0;
        }

        var connectionIds = userSet.Keys.ToArray();
        var closed = 0;
        foreach (var connectionId in connectionIds)
        {
            if (!_byConnection.TryGetValue(connectionId, out var registered))
            {
                continue;
            }

            Unregister(connectionId);
            try
            {
                await registered.Session.Connection.CloseAsync(
                    reason,
                    4401,
                    ct).ConfigureAwait(false);
            }
            catch
            {
                // Best-effort protocol close before disposing the underlying session.
            }

            try
            {
                if (registered.Session is IAsyncDisposable asyncDisposable)
                {
                    await asyncDisposable.DisposeAsync().ConfigureAwait(false);
                }
                else
                {
                    registered.Session.Dispose();
                }
            }
            catch
            {
                // Ignore already-disposed sockets during concurrent disconnect.
            }

            closed++;
        }

        return closed;
    }
}
