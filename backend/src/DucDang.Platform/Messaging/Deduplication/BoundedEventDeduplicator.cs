namespace DucDang.Platform.Messaging.Deduplication;

/// <summary>
/// Thread-safe, capacity-bounded per-service event ID deduplicator replacing process-global
/// <c>static ConcurrentDictionary</c> instances across Dual-Mode hosts (<c>BR-053-07</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IBoundedEventDeduplicator
{
    /// <summary>Count.</summary>
    int Count { get; }
    /// <summary>Try Mark Processed.</summary>
    /// <param name="eventId">event Id.</param>
    /// <returns>Operation result.</returns>
    bool TryMarkProcessed(Guid eventId);
    /// <summary>Forget.</summary>
    /// <param name="eventId">event Id.</param>
    void Forget(Guid eventId);
}

/// <summary>
/// Default FIFO-bounded in-memory <see cref="IBoundedEventDeduplicator"/> safe for concurrent consumer delivery.
/// </summary>
public sealed class BoundedEventDeduplicator : IBoundedEventDeduplicator
{
    private readonly int _maxEntries;
    private readonly Lock _sync = new();
    private readonly HashSet<Guid> _seen = [];
    private readonly Queue<Guid> _order = new();

    /// <summary>Bounded Event Deduplicator.</summary>
    /// <param name="maxEntries">max Entries.</param>
    public BoundedEventDeduplicator(int maxEntries = 4096)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxEntries, 0);
        _maxEntries = maxEntries;
    }

    /// <summary>Count.</summary>
    public int Count
    {
        get
        {
            lock (_sync)
            {
                return _seen.Count;
            }
        }
    }

    /// <summary>Try Mark Processed.</summary>
    /// <param name="eventId">event Id.</param>
    /// <returns>Operation result.</returns>
    public bool TryMarkProcessed(Guid eventId)
    {
        if (eventId == Guid.Empty)
        {
            return false;
        }

        lock (_sync)
        {
            if (!_seen.Add(eventId))
            {
                return false;
            }

            _order.Enqueue(eventId);
            while (_order.Count > _maxEntries && _order.TryDequeue(out var oldest))
            {
                _seen.Remove(oldest);
            }

            return true;
        }
    }

    /// <summary>Forget.</summary>
    /// <param name="eventId">event Id.</param>
    public void Forget(Guid eventId)
    {
        if (eventId == Guid.Empty)
        {
            return;
        }

        lock (_sync)
        {
            _seen.Remove(eventId);
        }
    }
}
