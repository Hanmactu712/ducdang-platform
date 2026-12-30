namespace DucDang.Platform.Payments.Adapters;

/// <summary>
/// Request payload for initiating full or partial payment refunds through <see cref="IPaymentGatewayAdapter"/>.
/// </summary>
/// <param name="OrderId">Logical order identifier.</param>
/// <param name="GatewayTransactionId">Original provider transaction identifier.</param>
/// <param name="Amount">Exact decimal amount to refund.</param>
/// <param name="Currency">Currency code.</param>
/// <param name="Reason">Operator or policy refund reason.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record PaymentRefundRequest(
    string OrderId,
    string GatewayTransactionId,
    decimal Amount,
    string Currency,
    string Reason);

/// <summary>
/// Result returned after attempting a full or partial refund.
/// </summary>
/// <param name="Succeeded">True when the gateway accepted the refund.</param>
/// <param name="ProviderRefundRef">Opaque provider refund reference ID.</param>
/// <param name="RefundedAmount">Exact refunded decimal amount.</param>
/// <param name="ErrorCode">Optional machine-readable error code when unsuccessful.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record PaymentRefundResult(
    bool Succeeded,
    string? ProviderRefundRef,
    decimal RefundedAmount,
    string? ErrorCode = null);

/// <summary>
/// Provider-agnostic Web payment gateway port supporting checkout initialization and full/partial refunds.
/// </summary>
/// <remarks>
/// Supports full and partial refunds depending on consuming host policy.
/// </remarks>
public interface IPaymentGatewayAdapter
{
    /// <summary>Gateway provider name.</summary>
    string ProviderName { get; }

    /// <summary>Initiates a full or partial refund against the gateway.</summary>
    /// <param name="request">Refund parameters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Refund outcome.</returns>
    Task<PaymentRefundResult> InitiateRefundAsync(PaymentRefundRequest request, CancellationToken ct = default);
}

/// <summary>
/// Deterministic sandbox <see cref="IPaymentGatewayAdapter"/> for CI, development, and <c>samples/</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class SandboxPaymentAdapter : IPaymentGatewayAdapter
{
    /// <inheritdoc />
    public string ProviderName => "Sandbox";

    /// <inheritdoc />
    public Task<PaymentRefundResult> InitiateRefundAsync(PaymentRefundRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Amount <= 0m)
        {
            return Task.FromResult(new PaymentRefundResult(false, null, 0m, "REFUND_AMOUNT_MUST_BE_POSITIVE"));
        }

        return Task.FromResult(new PaymentRefundResult(true, $"sbx-ref-{Guid.NewGuid():N}", request.Amount));
    }
}
