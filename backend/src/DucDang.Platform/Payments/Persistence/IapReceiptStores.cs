using System.Collections.Concurrent;
using DucDang.Platform.Payments.Iap;

namespace DucDang.Platform.Payments.Persistence;

/// <summary>
/// Store-agnostic persistence port for immutable IAP receipt bindings and quarantined notifications.
/// </summary>
/// <remarks>
/// Keeps <c>DucDang.Platform.Payments</c> free of EF Core and Marten dependencies.
/// </remarks>
public interface IIapReceiptStore
{
    /// <summary>Retrieves an existing binding for <paramref name="provider"/>/<paramref name="storeTransactionKey"/>.</summary>
    /// <param name="provider">App store provider.</param>
    /// <param name="storeTransactionKey">Apple <c>OriginalTransactionId</c> or Google <c>PurchaseToken</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Existing binding or <see langword="null"/>.</returns>
    Task<IapReceiptBinding?> GetBindingAsync(IapProvider provider, string storeTransactionKey, CancellationToken ct = default);

    /// <summary>Atomically inserts a binding if absent, returning the persisted binding.</summary>
    /// <param name="binding">Candidate binding.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Winning binding (either newly inserted or pre-existing).</returns>
    Task<IapReceiptBinding> TryInsertBindingAsync(IapReceiptBinding binding, CancellationToken ct = default);

    /// <summary>Stores an early unmapped server-to-server notification for bounded reconciliation.</summary>
    /// <param name="notification">Quarantined notification record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once stored.</returns>
    Task SaveQuarantinedNotificationAsync(QuarantinedIapNotification notification, CancellationToken ct = default);

    /// <summary>Lists pending quarantined notifications for a store transaction key.</summary>
    /// <param name="provider">App store provider.</param>
    /// <param name="storeTransactionKey">Store key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Pending quarantined notifications.</returns>
    Task<IReadOnlyList<QuarantinedIapNotification>> GetPendingQuarantinedAsync(IapProvider provider, string storeTransactionKey, CancellationToken ct = default);
}

/// <summary>
/// Thread-safe in-memory <see cref="IIapReceiptStore"/> for unit tests and standalone sandbox apps.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class InMemoryIapReceiptStore : IIapReceiptStore
{
    private readonly ConcurrentDictionary<(IapProvider, string), IapReceiptBinding> _bindings = new();
    private readonly ConcurrentBag<QuarantinedIapNotification> _quarantined = [];

    /// <inheritdoc />
    public Task<IapReceiptBinding?> GetBindingAsync(IapProvider provider, string storeTransactionKey, CancellationToken ct = default)
    {
        _bindings.TryGetValue((provider, storeTransactionKey), out var binding);
        return Task.FromResult(binding);
    }

    /// <inheritdoc />
    public Task<IapReceiptBinding> TryInsertBindingAsync(IapReceiptBinding binding, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(binding);
        var winner = _bindings.GetOrAdd((binding.Provider, binding.StoreTransactionKey), binding);
        return Task.FromResult(winner);
    }

    /// <inheritdoc />
    public Task SaveQuarantinedNotificationAsync(QuarantinedIapNotification notification, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(notification);
        _quarantined.Add(notification);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<QuarantinedIapNotification>> GetPendingQuarantinedAsync(IapProvider provider, string storeTransactionKey, CancellationToken ct = default)
    {
        IReadOnlyList<QuarantinedIapNotification> matches = _quarantined
            .Where(n => n.Provider == provider && string.Equals(n.StoreTransactionKey, storeTransactionKey, StringComparison.Ordinal))
            .ToList();
        return Task.FromResult(matches);
    }
}
