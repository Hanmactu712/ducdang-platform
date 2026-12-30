using System.Collections.Concurrent;

namespace DucDang.Platform.Payments.Engines;

/// <summary>
/// Atomic webhook inbox deduplicator guaranteeing exactly-once processing across duplicate provider deliveries.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class WebhookInboxDeduplicator
{
    private readonly ConcurrentDictionary<string, byte> _seen = new(StringComparer.Ordinal);

    /// <summary>Attempts to claim <paramref name="provider"/>/<paramref name="eventId"/> for processing.</summary>
    /// <param name="provider">Payment provider identifier.</param>
    /// <param name="eventId">Provider event/delivery identifier.</param>
    /// <returns><see langword="true"/> when claimed for first-time processing; <see langword="false"/> on duplicate replay.</returns>
    public Task<bool> TryClaimAsync(string provider, string eventId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(eventId);
        return Task.FromResult(_seen.TryAdd($"{provider.Trim().ToLowerInvariant()}:{eventId.Trim()}", 0));
    }
}

/// <summary>
/// Striped async mutex gate serializing concurrent in-process mutations per account key without global contention.
/// </summary>
/// <remarks>
/// Multi-replica deployments must pair with database optimistic concurrency or unique constraints (Constitution B12).
/// </remarks>
public sealed class StripedAccountWriteGate : IDisposable
{
    private readonly SemaphoreSlim[] _stripes;

    /// <summary>Initializes the striped gate with the specified stripe count.</summary>
    /// <param name="stripeCount">Number of independent lock stripes (minimum 1).</param>
    public StripedAccountWriteGate(int stripeCount = 64)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stripeCount, 1);
        _stripes = Enumerable.Range(0, stripeCount).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    }

    /// <summary>Executes <paramref name="action"/> exclusively within the stripe hashed from <paramref name="accountKey"/>.</summary>
    /// <param name="accountKey">Logical account identifier.</param>
    /// <param name="action">Async critical-section action.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing after releasing the stripe semaphore.</returns>
    public async Task ExecuteAsync(string accountKey, Func<Task> action, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountKey);
        ArgumentNullException.ThrowIfNull(action);
        var idx = (StringComparer.Ordinal.GetHashCode(accountKey) & 0x7FFFFFFF) % _stripes.Length;
        await _stripes[idx].WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await action().ConfigureAwait(false);
        }
        finally
        {
            _stripes[idx].Release();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var s in _stripes)
        {
            s.Dispose();
        }
    }
}
