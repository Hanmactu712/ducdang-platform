using DucDang.Platform.Payments.Persistence;
using DucDang.Platform.Primitives.Common;

namespace DucDang.Platform.Payments.Iap;

/// <summary>
/// Supported mobile In-App Purchase store providers (opt-in per consuming application).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum IapProvider
{
    /// <summary>Apple App Store (StoreKit 2 JWS &amp; Server Notifications V2).</summary>
    AppleAppStore = 1,

    /// <summary>Google Play Store (Developer API &amp; RTDN).</summary>
    GooglePlay = 2
}

/// <summary>
/// Immutable binding locking a store transaction chain to exactly one <see cref="UserId"/>.
/// </summary>
/// <remarks>
/// Exempt from <c>readonly record struct</c> ID wrappers under Constitution B2.
/// Cross-account claims return <c>409 IAP_ACCOUNT_MISMATCH</c>.
/// </remarks>
public sealed class IapReceiptBinding
{
    /// <summary>Store provider.</summary>
    public IapProvider Provider { get; set; }

    /// <summary>Apple <c>OriginalTransactionId</c> or Google <c>PurchaseToken</c>.</summary>
    public string StoreTransactionKey { get; set; } = string.Empty;

    /// <summary>Immutably bound user identifier.</summary>
    public Guid UserId { get; set; }

    /// <summary>Store product or subscription identifier.</summary>
    public string ProductId { get; set; } = string.Empty;

    /// <summary>True for recurring subscriptions.</summary>
    public bool IsSubscription { get; set; }

    /// <summary>UTC timestamp when bound.</summary>
    public DateTimeOffset BoundAtUtc { get; set; }
}

/// <summary>
/// Quarantined server-to-server IAP notification received prior to client receipt binding.
/// </summary>
/// <remarks>
/// Exempt from <c>readonly record struct</c> ID wrappers under Constitution B2.
/// </remarks>
public sealed class QuarantinedIapNotification
{
    /// <summary>Unique quarantine record identifier.</summary>
    public Guid NotificationId { get; set; }

    /// <summary>Originating app store provider.</summary>
    public IapProvider Provider { get; set; }

    /// <summary>Store transaction key awaiting client binding.</summary>
    public string StoreTransactionKey { get; set; } = string.Empty;

    /// <summary>Redacted summary payload JSON.</summary>
    public string PayloadSummaryJson { get; set; } = string.Empty;

    /// <summary>UTC receipt timestamp.</summary>
    public DateTimeOffset ReceivedAtUtc { get; set; }

    /// <summary>UTC expiry timestamp for reconciliation.</summary>
    public DateTimeOffset ExpiresAtUtc { get; set; }
}

/// <summary>
/// Broker-neutral ingress port receiving verified Google Play RTDN payloads (HTTPS push or optional GCP Pub/Sub bridge).
/// </summary>
/// <remarks>
/// Keeps <c>DucDang.Platform.Payments</c> completely free of <c>Google.Cloud.PubSub.V1</c> dependencies.
/// </remarks>
public interface IGooglePlayRtdnPayloadIngress
{
    /// <summary>Processes raw RTDN notification bytes and metadata attributes.</summary>
    /// <param name="payload">Raw RTDN notification payload.</param>
    /// <param name="attributes">Transport attributes/headers.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once processed or quarantined.</returns>
    Task HandleRawRtdnAsync(ReadOnlyMemory<byte> payload, IReadOnlyDictionary<string, string> attributes, CancellationToken ct = default);
}

/// <summary>
/// Service enforcing single-user immutable IAP receipt binding and early-notification quarantine.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class IapReceiptBindingService
{
    private readonly IIapReceiptStore _store;

    /// <summary>Initializes the binding service with a store-agnostic receipt store.</summary>
    /// <param name="store">Receipt binding persistence port.</param>
    public IapReceiptBindingService(IIapReceiptStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <summary>Binds a store transaction key to <paramref name="userId"/> or rejects cross-account claims with <c>IAP_ACCOUNT_MISMATCH</c>.</summary>
    /// <param name="provider">App store provider.</param>
    /// <param name="storeTransactionKey">Apple <c>OriginalTransactionId</c> or Google <c>PurchaseToken</c>.</param>
    /// <param name="userId">Authenticated claiming user GUID.</param>
    /// <param name="productId">Store product ID.</param>
    /// <param name="isSubscription">True if subscription.</param>
    /// <param name="utcNow">UTC timestamp.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success with winning binding, or failure with <see cref="PlatformErrorCodes.IapAccountMismatch"/>.</returns>
    public async Task<Result<IapReceiptBinding>> BindOrVerifyAsync(
        IapProvider provider,
        string storeTransactionKey,
        Guid userId,
        string productId,
        bool isSubscription,
        DateTimeOffset utcNow,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeTransactionKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(productId);

        var candidate = new IapReceiptBinding
        {
            Provider = provider,
            StoreTransactionKey = storeTransactionKey.Trim(),
            UserId = userId,
            ProductId = productId.Trim(),
            IsSubscription = isSubscription,
            BoundAtUtc = utcNow
        };

        var winner = await _store.TryInsertBindingAsync(candidate, ct).ConfigureAwait(false);
        return winner.UserId == userId
            ? Result<IapReceiptBinding>.Success(winner)
            : Result<IapReceiptBinding>.Failure(PlatformErrorCodes.IapAccountMismatch);
    }

    /// <summary>Quarantines an early unmapped server notification for later reconciliation once client binding arrives.</summary>
    /// <param name="provider">App store provider.</param>
    /// <param name="storeTransactionKey">Store key.</param>
    /// <param name="payloadSummaryJson">Redacted payload summary JSON.</param>
    /// <param name="utcNow">UTC timestamp.</param>
    /// <param name="retention">Quarantine TTL.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once quarantined.</returns>
    public Task QuarantineEarlyNotificationAsync(
        IapProvider provider,
        string storeTransactionKey,
        string payloadSummaryJson,
        DateTimeOffset utcNow,
        TimeSpan retention,
        CancellationToken ct = default) =>
        _store.SaveQuarantinedNotificationAsync(new QuarantinedIapNotification
        {
            NotificationId = Guid.NewGuid(),
            Provider = provider,
            StoreTransactionKey = storeTransactionKey,
            PayloadSummaryJson = payloadSummaryJson,
            ReceivedAtUtc = utcNow,
            ExpiresAtUtc = utcNow.Add(retention)
        }, ct);
}
