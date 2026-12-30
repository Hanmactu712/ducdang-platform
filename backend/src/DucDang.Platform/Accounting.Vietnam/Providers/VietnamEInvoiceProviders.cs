using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using DucDang.Platform.Accounting.Vietnam.Domain;

namespace DucDang.Platform.Accounting.Vietnam.Providers;

/// <summary>Request to issue an original Vietnam VAT e-invoice.</summary>
/// <param name="TransactionUuid">Deterministic idempotency key (<c>orig:{orderId}</c>).</param>
/// <param name="GrossVnd">0-decimal rounded VND gross total.</param>
/// <param name="NetVnd">0-decimal rounded VND net base.</param>
/// <param name="VatVnd">0-decimal rounded VND VAT amount.</param>
/// <param name="VatTier">Statutory VAT tier.</param>
/// <param name="CorporateTaxCode">Optional enterprise MST.</param>
/// <param name="CorporateLegalName">Optional company legal name.</param>
/// <param name="CorporateBusinessAddress">Optional business address.</param>
/// <param name="EphemeralBuyerName">Optional in-memory individual buyer name (never persisted).</param>
/// <param name="EphemeralBuyerId">Optional in-memory personal ID/CCCD (never persisted).</param>
/// <param name="EphemeralBuyerAddress">Optional in-memory address (never persisted).</param>
/// <remarks>Part of the unified <c>DucDang.Platform</c> library.</remarks>
public sealed record EInvoiceIssueRequest(
    string TransactionUuid,
    decimal GrossVnd,
    decimal NetVnd,
    decimal VatVnd,
    VietnamVatTier VatTier,
    string? CorporateTaxCode,
    string? CorporateLegalName,
    string? CorporateBusinessAddress,
    string? EphemeralBuyerName,
    string? EphemeralBuyerId,
    string? EphemeralBuyerAddress);

/// <summary>Request to issue a one-time replacement e-invoice (<c>Hóa đơn thay thế</c>).</summary>
/// <param name="TransactionUuid">Deterministic key (<c>replace:{orderId}</c>).</param>
/// <param name="OriginalProviderInvoiceRef">Provider reference of the superseded invoice.</param>
/// <param name="GrossVnd">Gross VND.</param>
/// <param name="NetVnd">Net VND.</param>
/// <param name="VatVnd">VAT VND.</param>
/// <param name="VatTier">VAT tier.</param>
/// <param name="CorporateTaxCode">Optional enterprise MST.</param>
/// <param name="CorporateLegalName">Optional company name.</param>
/// <param name="CorporateBusinessAddress">Optional business address.</param>
/// <param name="EphemeralBuyerName">Optional in-memory buyer name.</param>
/// <param name="EphemeralBuyerId">Optional in-memory personal ID/CCCD.</param>
/// <param name="EphemeralBuyerAddress">Optional in-memory address.</param>
/// <param name="EphemeralBuyerEmail">Optional in-memory email.</param>
/// <remarks>Part of the unified <c>DucDang.Platform</c> library.</remarks>
public sealed record EInvoiceReplaceRequest(
    string TransactionUuid,
    string OriginalProviderInvoiceRef,
    decimal GrossVnd,
    decimal NetVnd,
    decimal VatVnd,
    VietnamVatTier VatTier,
    string? CorporateTaxCode,
    string? CorporateLegalName,
    string? CorporateBusinessAddress,
    string? EphemeralBuyerName,
    string? EphemeralBuyerId,
    string? EphemeralBuyerAddress,
    string? EphemeralBuyerEmail);

/// <summary>Outcome returned by a Vietnam online e-invoice provider.</summary>
/// <param name="TransactionUuid">Deterministic transaction UUID.</param>
/// <param name="Status">Resulting invoice lifecycle status.</param>
/// <param name="ProviderInvoiceRef">Opaque provider reference.</param>
/// <param name="InvoiceNumber">Assigned statutory sequential invoice number.</param>
/// <param name="TaxAuthorityCode">Assigned <c>Mã cơ quan thuế</c> code.</param>
/// <remarks>Part of the unified <c>DucDang.Platform</c> library.</remarks>
public sealed record EInvoiceProviderResult(
    string TransactionUuid,
    EInvoiceStatus Status,
    string? ProviderInvoiceRef,
    string? InvoiceNumber,
    string? TaxAuthorityCode);

/// <summary>
/// Provider-agnostic port for Vietnam Decree 123/2020 &amp; 70/2025 online e-invoice providers.
/// </summary>
/// <remarks>
/// Implementations must query provider status by deterministic <c>transactionUuid</c> to drive crash recovery
/// and asynchronous <c>Mã cơ quan thuế</c> convergence.
/// </remarks>
public interface IVietnamEInvoiceProvider
{
    /// <summary>Provider identifier.</summary>
    string ProviderName { get; }

    /// <summary>Submits a new original VAT e-invoice.</summary>
    /// <param name="request">Issuance request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Provider outcome.</returns>
    Task<EInvoiceProviderResult> IssueInvoiceAsync(EInvoiceIssueRequest request, CancellationToken ct = default);

    /// <summary>Submits a one-time replacement e-invoice with optional ephemeral in-memory individual buyer fields.</summary>
    /// <param name="request">Replacement request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Provider outcome.</returns>
    Task<EInvoiceProviderResult> ReplaceInvoiceAsync(EInvoiceReplaceRequest request, CancellationToken ct = default);

    /// <summary>Queries invoice status by deterministic <paramref name="transactionUuid"/>.</summary>
    /// <param name="transactionUuid">Deterministic transaction key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Latest known provider outcome, or <see langword="null"/> if not accepted.</returns>
    Task<EInvoiceProviderResult?> QueryStatusByTransactionUuidAsync(string transactionUuid, CancellationToken ct = default);
}

/// <summary>
/// Wire-contract helpers and HMAC callback verification for <c>Viettel SInvoice</c> API v2.
/// </summary>
/// <remarks>
/// Maps internal <see cref="VietnamVatTier.Kct"/> (<c>99</c>) to Viettel wire code <c>-2</c>.
/// Verifies <c>X-EInvoice-Signature</c> (lowercase hex <c>HMAC-SHA256</c> over <c>{timestamp}.{rawBody}</c>)
/// within a <c>300s</c> replay window using constant-time comparison.
/// </remarks>
public static class ViettelSInvoiceAdapter
{
    /// <summary>Default inbound webhook replay window in seconds.</summary>
    public const int DefaultReplayWindowSeconds = 300;

    /// <summary>Maps an internal <see cref="VietnamVatTier"/> value to the Viettel SInvoice API v2 wire code.</summary>
    /// <param name="tier">Internal VAT tier enum.</param>
    /// <returns>Viettel wire integer (<c>0</c>, <c>5</c>, <c>8</c>, <c>10</c>, or <c>-2</c> for <c>KCT</c>).</returns>
    public static int MapVatTierToWireCode(VietnamVatTier tier) =>
        tier == VietnamVatTier.Kct ? -2 : (int)tier;

    /// <summary>Computes the canonical lowercase hex HMAC-SHA256 callback signature.</summary>
    /// <param name="secret">Shared webhook signing secret.</param>
    /// <param name="unixTimestampSeconds">Unix UTC timestamp in seconds.</param>
    /// <param name="rawBody">Raw UTF-8 callback payload body.</param>
    /// <returns>Lowercase hex HMAC-SHA256 signature.</returns>
    public static string ComputeCallbackSignature(string secret, long unixTimestampSeconds, string rawBody)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        ArgumentNullException.ThrowIfNull(rawBody);
        var message = $"{unixTimestampSeconds}.{rawBody}";
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(message));
        return Convert.ToHexStringLower(mac);
    }

    /// <summary>Verifies callback signature and replay window in constant time.</summary>
    /// <param name="secret">Shared webhook signing secret.</param>
    /// <param name="signatureHeader">Value of <c>X-EInvoice-Signature</c>.</param>
    /// <param name="timestampHeader">Value of <c>X-EInvoice-Timestamp</c>.</param>
    /// <param name="rawBody">Raw callback JSON body.</param>
    /// <param name="utcNow">Current UTC timestamp.</param>
    /// <param name="replayWindowSeconds">Maximum allowed clock skew/age in seconds.</param>
    /// <returns><see langword="true"/> when authentic and within window; otherwise <see langword="false"/>.</returns>
    public static bool VerifyCallbackSignature(
        string secret,
        string? signatureHeader,
        string? timestampHeader,
        string rawBody,
        DateTimeOffset utcNow,
        int replayWindowSeconds = DefaultReplayWindowSeconds)
    {
        if (string.IsNullOrWhiteSpace(secret)
            || string.IsNullOrWhiteSpace(signatureHeader)
            || !long.TryParse(timestampHeader, out var ts))
        {
            return false;
        }

        if (Math.Abs(utcNow.ToUnixTimeSeconds() - ts) > replayWindowSeconds)
        {
            return false;
        }

        var expected = ComputeCallbackSignature(secret, ts, rawBody);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signatureHeader.Trim().ToLowerInvariant()));
    }
}

/// <summary>
/// Deterministic in-memory sandbox <see cref="IVietnamEInvoiceProvider"/> for CI, local development, and <c>samples/</c>.
/// </summary>
/// <remarks>
/// Tracks issued invoices by deterministic <c>transactionUuid</c> so crash-recovery lookups behave identically to production.
/// Never stores raw ephemeral individual buyer PII.
/// </remarks>
public sealed class SandboxVietnamEInvoiceAdapter : IVietnamEInvoiceProvider
{
    private readonly ConcurrentDictionary<string, EInvoiceProviderResult> _byTxUuid = new(StringComparer.Ordinal);
    private int _sequence;

    /// <inheritdoc />
    public string ProviderName => "Sandbox";

    /// <inheritdoc />
    public Task<EInvoiceProviderResult> IssueInvoiceAsync(EInvoiceIssueRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = _byTxUuid.GetOrAdd(request.TransactionUuid, tx =>
        {
            var seq = Interlocked.Increment(ref _sequence);
            return new EInvoiceProviderResult(tx, EInvoiceStatus.Issued, $"sbx-inv-{seq}", seq.ToString("D7"), $"CQT-SBX-{seq:D8}");
        });
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<EInvoiceProviderResult> ReplaceInvoiceAsync(EInvoiceReplaceRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = _byTxUuid.GetOrAdd(request.TransactionUuid, tx =>
        {
            var seq = Interlocked.Increment(ref _sequence);
            return new EInvoiceProviderResult(tx, EInvoiceStatus.Issued, $"sbx-rep-{seq}", seq.ToString("D7"), $"CQT-REP-{seq:D8}");
        });
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<EInvoiceProviderResult?> QueryStatusByTransactionUuidAsync(string transactionUuid, CancellationToken ct = default)
    {
        _byTxUuid.TryGetValue(transactionUuid, out var existing);
        return Task.FromResult(existing);
    }
}
