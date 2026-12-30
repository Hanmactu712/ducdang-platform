using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Payments.GenericLedger;

/// <summary>
/// Strongly-typed identifier for a <see cref="GenericLedgerAccount"/> aggregate root.
/// </summary>
/// <param name="Value">Underlying GUID value.</param>
/// <remarks>
/// Complies with Constitution B2 (<c>readonly record struct</c> ID wrapper).
/// </remarks>
public readonly record struct GenericLedgerAccountId(Guid Value) : IStronglyTypedId
{
    /// <summary>Creates a new unique account identifier.</summary>
    /// <returns>New <see cref="GenericLedgerAccountId"/>.</returns>
    public static GenericLedgerAccountId New() => new(Guid.NewGuid());
}

/// <summary>
/// Strongly-typed identifier for a <see cref="GenericPaymentOrder"/> aggregate root.
/// </summary>
/// <param name="Value">Underlying GUID value.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public readonly record struct GenericPaymentOrderId(Guid Value) : IStronglyTypedId
{
    /// <summary>Creates a new unique payment order identifier.</summary>
    /// <returns>New <see cref="GenericPaymentOrderId"/>.</returns>
    public static GenericPaymentOrderId New() => new(Guid.NewGuid());
}

/// <summary>
/// Strongly-typed identifier for a <see cref="GenericRefundRecord"/> entity/stream.
/// </summary>
/// <param name="Value">Underlying GUID value.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public readonly record struct GenericRefundId(Guid Value) : IStronglyTypedId
{
    /// <summary>Creates a new unique refund identifier.</summary>
    /// <returns>New <see cref="GenericRefundId"/>.</returns>
    public static GenericRefundId New() => new(Guid.NewGuid());
}
