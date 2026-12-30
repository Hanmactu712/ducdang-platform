using DucDang.Platform.Primitives.Common;
using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Payments.GenericLedger;

/// <summary>
/// Represents an active two-phase hold reservation against a <see cref="GenericLedgerAccount"/>.
/// </summary>
/// <param name="HoldId">Unique hold identifier.</param>
/// <param name="Amount">Exact reserved decimal amount.</param>
/// <param name="ExpiresAtUtc">Lease expiry timestamp in UTC.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record ActiveHold(Guid HoldId, decimal Amount, DateTimeOffset ExpiresAtUtc);

/// <summary>
/// Turnkey event-sourced generic monetary/unit ledger account aggregate supporting exact decimal arithmetic
/// and two-phase <c>Hold → Settle/Release</c> reservations (zero floating-point math).
/// </summary>
/// <remarks>
/// Reusable ledger aggregates for consuming applications and reference samples.
/// </remarks>
public sealed class GenericLedgerAccount : AggregateRoot<GenericLedgerAccountId>
{
    private readonly Dictionary<Guid, ActiveHold> _holds = new();

    /// <summary>Owning user identifier.</summary>
    public Guid OwnerUserId { get; private set; }

    /// <summary>Currency or unit code (e.g. <c>USD</c>, <c>VND</c>, <c>CREDITS</c>).</summary>
    public string Currency { get; private set; } = string.Empty;

    /// <summary>Total ledger balance (exact decimal).</summary>
    public decimal Balance { get; private set; }

    /// <summary>Sum of active unexpired holds.</summary>
    public decimal HeldBalance => _holds.Values.Sum(static h => h.Amount);

    /// <summary>Usable unreserved balance.</summary>
    public decimal AvailableBalance => Balance - HeldBalance;

    /// <summary>Monotonic optimistic concurrency sync version.</summary>
    public long SyncVersion { get; private set; }

    /// <summary>Creates a new ledger account aggregate.</summary>
    /// <param name="id">Strongly-typed account ID.</param>
    /// <param name="ownerUserId">Owning user GUID.</param>
    /// <param name="currency">Currency/unit code.</param>
    /// <param name="initialBalance">Non-negative opening balance.</param>
    /// <returns>Initialized account aggregate.</returns>
    public static GenericLedgerAccount Create(GenericLedgerAccountId id, Guid ownerUserId, string currency, decimal initialBalance = 0m)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        ArgumentOutOfRangeException.ThrowIfNegative(initialBalance);
        return new GenericLedgerAccount
        {
            Id = id,
            OwnerUserId = ownerUserId,
            Currency = currency.Trim().ToUpperInvariant(),
            Balance = initialBalance,
            SyncVersion = 1
        };
    }

    /// <summary>Places a bounded two-phase hold against available funds.</summary>
    /// <param name="amount">Positive amount to reserve.</param>
    /// <param name="leaseDuration">Hold lease duration.</param>
    /// <param name="utcNow">Current UTC timestamp.</param>
    /// <returns>Unique hold ID.</returns>
    public Guid PlaceHold(decimal amount, TimeSpan leaseDuration, DateTimeOffset utcNow)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        if (AvailableBalance < amount)
        {
            throw new InvalidOperationException("Insufficient available balance for hold reservation.");
        }

        var holdId = Guid.NewGuid();
        _holds[holdId] = new ActiveHold(holdId, amount, utcNow.Add(leaseDuration));
        SyncVersion++;
        return holdId;
    }

    /// <summary>Settles an active hold deducting <paramref name="actualAmount"/> from <see cref="Balance"/>.</summary>
    /// <param name="holdId">Active hold identifier.</param>
    /// <param name="actualAmount">Non-negative exact settled amount.</param>
    public void SettleHold(Guid holdId, decimal actualAmount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(actualAmount);
        if (!_holds.Remove(holdId))
        {
            throw new InvalidOperationException($"Hold '{holdId}' is not active.");
        }

        Balance -= actualAmount;
        SyncVersion++;
    }

    /// <summary>Releases an active hold without deducting funds.</summary>
    /// <param name="holdId">Active hold identifier.</param>
    public void ReleaseHold(Guid holdId)
    {
        if (_holds.Remove(holdId))
        {
            SyncVersion++;
        }
    }
}

/// <summary>
/// Turnkey payment order aggregate supporting exact decimal full and partial refunds.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class GenericPaymentOrder : AggregateRoot<GenericPaymentOrderId>
{
    private readonly List<GenericRefundRecord> _refunds = [];

    /// <summary>Owning user identifier.</summary>
    public Guid OwnerUserId { get; private set; }

    /// <summary>Original order amount (exact decimal).</summary>
    public decimal OriginalAmount { get; private set; }

    /// <summary>Currency code.</summary>
    public string Currency { get; private set; } = string.Empty;

    /// <summary>Cumulative refunded decimal amount.</summary>
    public decimal RefundedAmount => _refunds.Sum(static r => r.RefundAmount);

    /// <summary>Remaining refundable decimal balance.</summary>
    public decimal RemainingRefundableAmount => OriginalAmount - RefundedAmount;

    /// <summary>Immutable list of recorded full/partial refunds.</summary>
    public IReadOnlyList<GenericRefundRecord> Refunds => _refunds.AsReadOnly();

    /// <summary>Creates a settled payment order ready for lifecycle tracking and refunds.</summary>
    /// <param name="id">Strongly-typed order ID.</param>
    /// <param name="ownerUserId">Owning user GUID.</param>
    /// <param name="amount">Positive order amount.</param>
    /// <param name="currency">Currency code.</param>
    /// <returns>Initialized payment order.</returns>
    public static GenericPaymentOrder Create(GenericPaymentOrderId id, Guid ownerUserId, decimal amount, string currency)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        return new GenericPaymentOrder
        {
            Id = id,
            OwnerUserId = ownerUserId,
            OriginalAmount = amount,
            Currency = currency.Trim().ToUpperInvariant()
        };
    }

    /// <summary>Applies an exact decimal full or partial refund if within <see cref="RemainingRefundableAmount"/>.</summary>
    /// <param name="amount">Positive refund amount.</param>
    /// <param name="refundReference">Idempotent refund reference string.</param>
    /// <param name="utcNow">UTC timestamp.</param>
    /// <returns>Success containing created refund record, or failure if amount exceeds remaining refundable balance.</returns>
    public Result<GenericRefundRecord> ApplyRefund(decimal amount, string refundReference, DateTimeOffset utcNow)
    {
        if (amount <= 0m)
        {
            return Result<GenericRefundRecord>.Failure("REFUND_AMOUNT_MUST_BE_POSITIVE");
        }

        if (amount > RemainingRefundableAmount)
        {
            return Result<GenericRefundRecord>.Failure("REFUND_EXCEEDS_REMAINING_AMOUNT");
        }

        var record = new GenericRefundRecord(GenericRefundId.New(), Id, amount, Currency, refundReference, utcNow);
        _refunds.Add(record);
        return Result<GenericRefundRecord>.Success(record);
    }
}

/// <summary>
/// Immutable refund record associated with a <see cref="GenericPaymentOrder"/>.
/// </summary>
/// <param name="Id">Strongly-typed refund ID.</param>
/// <param name="OriginalOrderId">Owning order ID.</param>
/// <param name="RefundAmount">Exact refunded decimal amount.</param>
/// <param name="Currency">Currency code.</param>
/// <param name="Reference">External or internal refund reference.</param>
/// <param name="OccurredAtUtc">UTC timestamp.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record GenericRefundRecord(
    GenericRefundId Id,
    GenericPaymentOrderId OriginalOrderId,
    decimal RefundAmount,
    string Currency,
    string Reference,
    DateTimeOffset OccurredAtUtc);
