using System.Text.RegularExpressions;

namespace DucDang.Platform.Accounting.Vietnam.Domain;

/// <summary>
/// Statutory Vietnam tax invoicing applicability policy for a payment channel or grant.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum TaxPolicyKind
{
    /// <summary>Direct seller-of-record commercial transaction requiring statutory VAT e-invoice.</summary>
    DirectSellerTaxable = 1,

    /// <summary>External Merchant-of-Record transaction recorded in 10-year journal without duplicate seller e-invoice.</summary>
    ExternalMerchantOfRecord = 2,

    /// <summary>Non-revenue promotional, bonus, or commission grant recorded without VAT e-invoice.</summary>
    NonRevenueGrant = 3
}

/// <summary>
/// Classification of an immutable 10-year accounting journal entry.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum AccountingEntryKind
{
    /// <summary>Standard paid sale.</summary>
    Sale = 1,

    /// <summary>Admin-approved underpaid sale booked at collected actual amount.</summary>
    ApprovedUnderpaidSale = 2,

    /// <summary>Paid manual admin commercial credit order (<c>PaidAmount &gt; 0</c>).</summary>
    CommercialManualSale = 3,

    /// <summary>Full-order refund reversal.</summary>
    RefundReversal = 4,

    /// <summary>Partial refund reversal.</summary>
    PartialRefundReversal = 5,

    /// <summary>Chargeback/dispute reversal.</summary>
    ChargebackReversal = 6,

    /// <summary>Zero-paid, promotional, goodwill, or commission grant.</summary>
    Grant = 7
}

/// <summary>
/// Statutory Vietnam VAT tiers persisted internally (explicit integer values per Constitution B11).
/// </summary>
/// <remarks>
/// <see cref="Kct"/> uses internal value <c>99</c> and maps strictly to wire code <c>-2</c> inside <c>ViettelSInvoiceAdapter</c>.
/// </remarks>
public enum VietnamVatTier
{
    /// <summary>0% VAT rate.</summary>
    Zero = 0,

    /// <summary>5% VAT rate.</summary>
    Five = 5,

    /// <summary>8% VAT rate.</summary>
    Eight = 8,

    /// <summary>10% VAT rate.</summary>
    Ten = 10,

    /// <summary>VAT-exempt (<c>Không chịu thuế</c>).</summary>
    Kct = 99
}

/// <summary>
/// Vietnam Decree 123/2020 &amp; 70/2025 e-invoice document kind.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum EInvoiceKind
{
    /// <summary>Initial issued invoice.</summary>
    Original = 1,

    /// <summary>One-time replacement invoice (<c>Hóa đơn thay thế</c>).</summary>
    Replacement = 2,

    /// <summary>Downward adjustment invoice for refunds/chargebacks (<c>Hóa đơn điều chỉnh giảm</c>).</summary>
    DownwardAdjustment = 3
}

/// <summary>
/// Lifecycle status of an <see cref="EInvoiceRecord"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum EInvoiceStatus
{
    /// <summary>Queued awaiting worker lease claim.</summary>
    Queued = 1,

    /// <summary>In flight submitting to external provider HSM.</summary>
    Submitting = 2,

    /// <summary>Accepted by provider; awaiting asynchronous <c>Mã cơ quan thuế</c> confirmation.</summary>
    SubmittedAwaitingTaxCode = 3,

    /// <summary>Issued with statutory tax authority verification code.</summary>
    Issued = 4,

    /// <summary>Deterministic validation or tax-authority rejection awaiting operator review.</summary>
    RejectedNeedsReview = 5,

    /// <summary>Replaced by a newer <see cref="EInvoiceKind.Replacement"/> invoice.</summary>
    Superseded = 6,

    /// <summary>Terminal failure after retry budget exhaustion or admin closure.</summary>
    FailedPermanent = 7
}

/// <summary>
/// Administrative resolution actions permitted on <c>POST /api/v1/admin/einvoices/{orderId}/resolve-review</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum EInvoiceReviewResolutionAction
{
    /// <summary>Re-queues the invoice using its deterministic <c>transactionUuid</c>.</summary>
    Requeue = 1,

    /// <summary>Marks a reviewable invoice as <see cref="EInvoiceStatus.FailedPermanent"/>.</summary>
    MarkFailedPermanent = 2,

    /// <summary>Records an out-of-band external manual issuance with invoice number, CQT code, and issue date.</summary>
    RecordExternalManualIssuance = 3
}

/// <summary>
/// Zero-PII buyer category recorded on <see cref="EInvoiceRecord"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum EInvoiceBuyerKind
{
    /// <summary>Statutory non-identified B2C retail invoice.</summary>
    NonIdentifiedRetail = 1,

    /// <summary>Persisted non-personal corporate B2B entity (<c>MST</c>).</summary>
    CorporateB2B = 2,

    /// <summary>Ephemeral in-memory individual buyer pass-through (zero raw PII stored locally).</summary>
    EphemeralIndividualMasked = 3
}

/// <summary>
/// Validates enterprise-only Vietnam corporate tax codes (<c>MST</c>), explicitly rejecting 12-digit personal <c>CCCD</c> values.
/// </summary>
/// <remarks>
/// Complies with Constitution VI.6 Zero-PII persistence rules.
/// </remarks>
public static partial class CorporateTaxCodeValidator
{
    [GeneratedRegex(@"^\d{10}(-\d{3})?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex EnterpriseMstPattern();

    /// <summary>Returns <see langword="true"/> strictly when <paramref name="taxCode"/> matches <c>^\d{10}(-\d{3})?$</c>.</summary>
    /// <param name="taxCode">Candidate corporate tax code.</param>
    /// <returns>Validity flag (always <see langword="false"/> for 12-digit personal CCCD numbers).</returns>
    public static bool IsValidEnterpriseMst(string? taxCode) =>
        !string.IsNullOrWhiteSpace(taxCode) && EnterpriseMstPattern().IsMatch(taxCode.Trim());
}

/// <summary>
/// Exact 0-decimal VND VAT-inclusive calculation result.
/// </summary>
/// <param name="GrossVnd">Total VAT-inclusive VND amount rounded away from zero.</param>
/// <param name="NetVnd">Extracted pre-tax net base VND amount.</param>
/// <param name="VatVnd">Extracted VAT component (<c>GrossVnd - NetVnd</c>).</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public readonly record struct VietnamVatBreakdown(decimal GrossVnd, decimal NetVnd, decimal VatVnd);

/// <summary>
/// Statutory Vietnam VAT-inclusive extraction and <c>Asia/Ho_Chi_Minh</c> (<c>UTC+7</c>) replacement-cutoff calculations.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class VietnamTaxRules
{
    /// <summary>Non-overridable 10-year statutory retention floor in days.</summary>
    public const int StatutoryRetentionDays = 3_650;

    private static readonly TimeSpan s_vietnamUtcOffset = TimeSpan.FromHours(7);

    /// <summary>Extracts exact 0-decimal VND net and VAT amounts from a VAT-inclusive gross amount.</summary>
    /// <param name="grossVnd">VAT-inclusive VND amount.</param>
    /// <param name="tier">Statutory VAT tier.</param>
    /// <returns>Exact <see cref="VietnamVatBreakdown"/>.</returns>
    public static VietnamVatBreakdown CalculateVatInclusive(decimal grossVnd, VietnamVatTier tier)
    {
        var gross = Math.Round(grossVnd, 0, MidpointRounding.AwayFromZero);
        if (tier is VietnamVatTier.Zero or VietnamVatTier.Kct)
        {
            return new VietnamVatBreakdown(gross, gross, 0m);
        }

        var rate = (decimal)(int)tier / 100m;
        var net = Math.Round(gross / (1m + rate), 0, MidpointRounding.AwayFromZero);
        return new VietnamVatBreakdown(gross, net, gross - net);
    }

    /// <summary>
    /// Computes the replacement cutoff as <c>MIN(end of settlement calendar month in UTC+7, settledAt + defaultCutoffDays)</c>.
    /// </summary>
    /// <param name="settledAtUtc">Order settlement timestamp in UTC.</param>
    /// <param name="defaultCutoffDays">Maximum allowed days post-settlement (default 7).</param>
    /// <returns>Cutoff deadline in UTC.</returns>
    public static DateTimeOffset ComputeReplacementDeadlineUtc(DateTimeOffset settledAtUtc, int defaultCutoffDays = 7)
    {
        var vnTime = settledAtUtc.ToOffset(s_vietnamUtcOffset);
        var lastDay = DateTime.DaysInMonth(vnTime.Year, vnTime.Month);
        var endOfMonthVn = new DateTimeOffset(vnTime.Year, vnTime.Month, lastDay, 23, 59, 59, s_vietnamUtcOffset);
        var plusDays = settledAtUtc.AddDays(Math.Max(1, defaultCutoffDays));
        return endOfMonthVn < plusDays ? endOfMonthVn.ToUniversalTime() : plusDays.ToUniversalTime();
    }
}

/// <summary>
/// Immutable 10-year statutory accounting journal document (<c>&gt;= 3,650-day</c> retention floor; zero deletion on user erasure).
/// </summary>
/// <remarks>
/// Exempt from <c>readonly record struct</c> ID wrappers under Constitution B2.
/// </remarks>
public sealed class AccountingEntry
{
    /// <summary>Deterministic entry ID.</summary>
    public Guid Id { get; set; }

    /// <summary>Owning order identifier.</summary>
    public Guid OrderId { get; set; }

    /// <summary>Human-readable order number.</summary>
    public long OrderNumber { get; set; }

    /// <summary>Owning user ID (re-keyed on bind; <see langword="null"/> after erasure).</summary>
    public Guid? UserId { get; set; }

    /// <summary>Zero-PII erasure pseudonym assigned on permanent account deletion.</summary>
    public string? ErasurePseudonym { get; set; }

    /// <summary>Payment provider identifier.</summary>
    public string Provider { get; set; } = string.Empty;

    /// <summary>Statutory tax invoicing policy classification.</summary>
    public TaxPolicyKind TaxPolicyKind { get; set; }

    /// <summary>Journal entry kind.</summary>
    public AccountingEntryKind EntryKind { get; set; }

    /// <summary>Original transaction currency code.</summary>
    public string OriginalCurrency { get; set; } = "VND";

    /// <summary>Original exact decimal collected or refunded amount.</summary>
    public decimal OriginalAmount { get; set; }

    /// <summary>Snapshotted exchange rate to VND.</summary>
    public decimal ExchangeRateToVnd { get; set; }

    /// <summary>FX provider source identifier.</summary>
    public string ExchangeRateSource { get; set; } = "native";

    /// <summary>True when a fallback last-known-good FX rate was used.</summary>
    public bool IsFallbackFxRate { get; set; }

    /// <summary>0-decimal rounded gross VND amount.</summary>
    public decimal VndGrossAmount { get; set; }

    /// <summary>Statutory VAT tier.</summary>
    public VietnamVatTier VatTier { get; set; }

    /// <summary>Extracted pre-tax net VND amount.</summary>
    public decimal VndNetAmount { get; set; }

    /// <summary>Extracted VAT VND amount.</summary>
    public decimal VndVatAmount { get; set; }

    /// <summary>Optional linked e-invoice ID for <see cref="TaxPolicyKind.DirectSellerTaxable"/> entries.</summary>
    public Guid? LinkedEInvoiceId { get; set; }

    /// <summary>Monotonic replication sync version.</summary>
    public long SyncVersion { get; set; } = 1;

    /// <summary>UTC settlement/reversal timestamp.</summary>
    public DateTimeOffset OccurredAtUtc { get; set; }

    /// <summary>Non-overridable 10-year retention floor timestamp.</summary>
    public DateTimeOffset RetentionUntilUtc { get; set; }

    /// <summary>Creates a new statutory accounting entry enforcing VAT-inclusive extraction and 10-year retention.</summary>
    public static AccountingEntry Create(
        Guid orderId,
        long orderNumber,
        Guid userId,
        string provider,
        TaxPolicyKind policyKind,
        AccountingEntryKind entryKind,
        string originalCurrency,
        decimal originalAmount,
        decimal exchangeRateToVnd,
        string exchangeRateSource,
        bool isFallbackFxRate,
        VietnamVatTier vatTier,
        DateTimeOffset occurredAtUtc)
    {
        var vat = VietnamTaxRules.CalculateVatInclusive(originalAmount * exchangeRateToVnd, vatTier);
        return new AccountingEntry
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            OrderNumber = orderNumber,
            UserId = userId,
            Provider = provider,
            TaxPolicyKind = policyKind,
            EntryKind = entryKind,
            OriginalCurrency = originalCurrency,
            OriginalAmount = originalAmount,
            ExchangeRateToVnd = exchangeRateToVnd,
            ExchangeRateSource = exchangeRateSource,
            IsFallbackFxRate = isFallbackFxRate,
            VndGrossAmount = vat.GrossVnd,
            VatTier = vatTier,
            VndNetAmount = vat.NetVnd,
            VndVatAmount = vat.VatVnd,
            OccurredAtUtc = occurredAtUtc,
            RetentionUntilUtc = occurredAtUtc.AddDays(VietnamTaxRules.StatutoryRetentionDays)
        };
    }

    /// <summary>Re-keys ownership during anonymous-to-permanent account binding without issuing a tax replacement.</summary>
    /// <param name="permanentUserId">Permanent canonical user GUID.</param>
    public void ReKeyUser(Guid permanentUserId)
    {
        if (UserId.HasValue)
        {
            UserId = permanentUserId;
            SyncVersion++;
        }
    }

    /// <summary>Pseudonymizes the entry on <c>UserDeletedIEv2</c> while preserving all statutory tax columns.</summary>
    /// <param name="pseudonym">Permanent Zero-PII erasure pseudonym.</param>
    public void Pseudonymize(string pseudonym)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pseudonym);
        UserId = null;
        ErasurePseudonym = pseudonym;
        SyncVersion++;
    }
}

/// <summary>
/// Zero-PII Vietnam statutory e-invoice record (<c>&gt;= 3,650-day</c> retention floor; zero raw individual buyer PII persisted).
/// </summary>
/// <remarks>
/// Exempt from <c>readonly record struct</c> ID wrappers under Constitution B2.
/// </remarks>
public sealed class EInvoiceRecord
{
    /// <summary>Unique e-invoice record ID.</summary>
    public Guid Id { get; set; }

    /// <summary>Owning order identifier.</summary>
    public Guid OrderId { get; set; }

    /// <summary>Owning user ID (re-keyed on bind; <see langword="null"/> after erasure).</summary>
    public Guid? UserId { get; set; }

    /// <summary>Zero-PII erasure pseudonym blocking post-erasure buyer replacement requests.</summary>
    public string? ErasurePseudonym { get; set; }

    /// <summary>Original, replacement, or downward adjustment kind.</summary>
    public EInvoiceKind InvoiceKind { get; set; }

    /// <summary>Optional parent invoice identifier.</summary>
    public Guid? ParentInvoiceId { get; set; }

    /// <summary>Deterministic idempotency key (<c>orig:{orderId}</c>, <c>replace:{orderId}</c>, <c>adj:{orderId}:{refundKey}</c>).</summary>
    public string TransactionUuid { get; set; } = string.Empty;

    /// <summary>Current lifecycle status.</summary>
    public EInvoiceStatus Status { get; set; } = EInvoiceStatus.Queued;

    /// <summary>Active provider name.</summary>
    public string ProviderName { get; set; } = string.Empty;

    /// <summary>Opaque provider reference ID.</summary>
    public string? ProviderInvoiceRef { get; set; }

    /// <summary>Invoice template code (<c>Mẫu số</c>).</summary>
    public string TemplateCode { get; set; } = string.Empty;

    /// <summary>Invoice series (<c>Ký hiệu</c>).</summary>
    public string InvoiceSeries { get; set; } = string.Empty;

    /// <summary>Assigned statutory invoice number.</summary>
    public string? InvoiceNumber { get; set; }

    /// <summary>Tax authority verification code (<c>Mã cơ quan thuế</c>).</summary>
    public string? TaxAuthorityCode { get; set; }

    /// <summary>Buyer category.</summary>
    public EInvoiceBuyerKind BuyerKind { get; set; } = EInvoiceBuyerKind.NonIdentifiedRetail;

    /// <summary>Enterprise-only corporate tax code (<c>MST</c>).</summary>
    public string? CorporateTaxCode { get; set; }

    /// <summary>Registered company legal name (non-personal).</summary>
    public string? CorporateLegalName { get; set; }

    /// <summary>Registered business office address (non-personal).</summary>
    public string? CorporateBusinessAddress { get; set; }

    /// <summary>Masked non-reversible display summary (zero raw individual PII).</summary>
    public string? MaskedBuyerSummary { get; set; }

    /// <summary>0-decimal rounded VND gross amount.</summary>
    public decimal VndGrossAmount { get; set; }

    /// <summary>0-decimal rounded VND net base.</summary>
    public decimal VndNetAmount { get; set; }

    /// <summary>0-decimal rounded VND VAT component.</summary>
    public decimal VndVatAmount { get; set; }

    /// <summary>Statutory VAT tier.</summary>
    public VietnamVatTier VatTier { get; set; }

    /// <summary>Snapshotted FX rate to VND.</summary>
    public decimal ExchangeRateToVnd { get; set; }

    /// <summary>UTC deadline for one-time buyer replacement.</summary>
    public DateTimeOffset ReplacementDeadlineUtc { get; set; }

    /// <summary>Replacement counter (0 or 1).</summary>
    public int ReplacementCount { get; set; }

    /// <summary>Monotonic replication sync version.</summary>
    public long SyncVersion { get; set; } = 1;

    /// <summary>Non-overridable 10-year retention floor timestamp.</summary>
    public DateTimeOffset RetentionUntilUtc { get; set; }

    /// <summary>Creates a queued statutory e-invoice record enforcing 10-year retention and UTC+7 cutoff.</summary>
    public static EInvoiceRecord CreateQueued(
        Guid orderId,
        Guid userId,
        EInvoiceKind kind,
        Guid? parentInvoiceId,
        string transactionUuid,
        string providerName,
        string templateCode,
        string invoiceSeries,
        decimal grossVnd,
        decimal netVnd,
        decimal vatVnd,
        VietnamVatTier vatTier,
        decimal exchangeRateToVnd,
        DateTimeOffset settledAtUtc,
        int defaultCutoffDays = 7) => new()
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            UserId = userId,
            InvoiceKind = kind,
            ParentInvoiceId = parentInvoiceId,
            TransactionUuid = transactionUuid,
            Status = EInvoiceStatus.Queued,
            ProviderName = providerName,
            TemplateCode = templateCode,
            InvoiceSeries = invoiceSeries,
            VndGrossAmount = grossVnd,
            VndNetAmount = netVnd,
            VndVatAmount = vatVnd,
            VatTier = vatTier,
            ExchangeRateToVnd = exchangeRateToVnd,
            ReplacementDeadlineUtc = VietnamTaxRules.ComputeReplacementDeadlineUtc(settledAtUtc, defaultCutoffDays),
            RetentionUntilUtc = settledAtUtc.AddDays(VietnamTaxRules.StatutoryRetentionDays)
        };

    /// <summary>Re-keys ownership on anonymous-to-permanent account binding.</summary>
    /// <param name="permanentUserId">Permanent user GUID.</param>
    public void ReKeyUser(Guid permanentUserId)
    {
        if (UserId.HasValue)
        {
            UserId = permanentUserId;
            SyncVersion++;
        }
    }

    /// <summary>Pseudonymizes the e-invoice on <c>UserDeletedIEv2</c> while keeping all tax records immutable.</summary>
    /// <param name="pseudonym">Permanent Zero-PII erasure pseudonym.</param>
    public void Pseudonymize(string pseudonym)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pseudonym);
        UserId = null;
        ErasurePseudonym = pseudonym;
        SyncVersion++;
    }
}
