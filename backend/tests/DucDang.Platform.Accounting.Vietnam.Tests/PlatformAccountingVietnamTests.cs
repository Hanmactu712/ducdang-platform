using DucDang.Platform.Accounting.Vietnam.Domain;
using DucDang.Platform.Accounting.Vietnam.Fx;
using DucDang.Platform.Accounting.Vietnam.Options;
using DucDang.Platform.Accounting.Vietnam.Providers;

namespace DucDang.Platform.Accounting.Vietnam.Tests;

/// <summary>
/// Verifies Decree 123/2020 &amp; 70/2025 enterprise-only <c>MST</c> validation (blocking 12-digit <c>CCCD</c>),
/// <c>0</c>-decimal VAT-inclusive math, <c>UTC+7</c> replacement cutoff, <c>KCT</c>→<c>-2</c> Viettel wire mapping,
/// <c>replace:{orderId}</c> crash recovery, FX fallback, <c>AccountBoundIEv1</c> re-keying, and 10-year erasure preservation.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class PlatformAccountingVietnamTests
{
    [Theory]
    [InlineData("0100109106", true)]
    [InlineData("0100109106-001", true)]
    [InlineData("001099012345", false)] // 12-digit personal CCCD rejected
    [InlineData("12345", false)]
    [InlineData("", false)]
    public void CorporateTaxCodeValidator_AcceptsOnlyEnterpriseMst_AndBlocksCccd(string candidate, bool expected)
    {
        CorporateTaxCodeValidator.IsValidEnterpriseMst(candidate).Should().Be(expected);
    }

    [Fact]
    public void VietnamTaxRules_ComputesZeroDecimalVatInclusive_AndUtcPlus7Cutoff_AndViettelWireCodes()
    {
        var split = VietnamTaxRules.CalculateVatInclusive(110_000m, VietnamVatTier.Ten);
        split.GrossVnd.Should().Be(110_000m);
        split.NetVnd.Should().Be(100_000m);
        split.VatVnd.Should().Be(10_000m);

        var kct = VietnamTaxRules.CalculateVatInclusive(50_000m, VietnamVatTier.Kct);
        kct.NetVnd.Should().Be(50_000m);
        kct.VatVnd.Should().Be(0m);
        ((int)VietnamVatTier.Kct).Should().Be(99);
        ViettelSInvoiceAdapter.MapVatTierToWireCode(VietnamVatTier.Kct).Should().Be(-2);
        ViettelSInvoiceAdapter.MapVatTierToWireCode(VietnamVatTier.Ten).Should().Be(10);

        // Settlement on 2026-12-28 10:00 UTC+7 (03:00 UTC) -> end of month (2026-12-31 23:59:59 UTC+7) is earlier than +7d (2027-01-04)
        var settledUtc = new DateTimeOffset(2026, 12, 28, 3, 0, 0, TimeSpan.Zero);
        var deadline = VietnamTaxRules.ComputeReplacementDeadlineUtc(settledUtc, defaultCutoffDays: 7);
        deadline.ToOffset(TimeSpan.FromHours(7)).Month.Should().Be(12);
        deadline.ToOffset(TimeSpan.FromHours(7)).Day.Should().Be(31);
    }

    [Fact]
    public async Task FxRateProvider_UsesFallbackRateWithFlag_WhenLiveProviderFails()
    {
        var provider = new CachedBankTransferFxRateProvider(
            fallbackUsdToVndRate: 25_500m,
            liveFetcher: (_, _) => Task.FromException<decimal>(new TimeoutException("Bank API down")));

        var quote = await provider.GetRateToVndAsync("USDT");
        quote.RateToVnd.Should().Be(25_500m);
        quote.IsFallback.Should().BeTrue();
        quote.Source.Should().Be("fallback-lkg");
    }

    [Fact]
    public async Task CallbackSignature_VerifiesConstantTimeHmacAndReplayWindow()
    {
        var opts = new VietnamEInvoiceOptions
        {
            SellerTaxCode = "0100109106",
            SellerLegalName = "Platform Test JSC",
            SellerAddress = "Hanoi",
            DefaultLineItemName = "ITU Credits",
            DefaultLineItemUnit = "Pack",
            CallbackSigningSecret = "test-callback-secret-32-bytes!!!"
        };
        var adapter = new SandboxVietnamEInvoiceAdapter();
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        const string body = "{\"transactionUuid\":\"orig:1\",\"status\":\"Issued\"}";
        var sig = ViettelSInvoiceAdapter.ComputeCallbackSignature(opts.CallbackSigningSecret, now, body);

        var ok = ViettelSInvoiceAdapter.VerifyCallbackSignature(opts.CallbackSigningSecret, sig, now.ToString(), body, DateTimeOffset.UtcNow);
        ok.Should().BeTrue();

        // Stale timestamp outside 300s window rejected
        var stale = ViettelSInvoiceAdapter.VerifyCallbackSignature(opts.CallbackSigningSecret, sig, (now - 400).ToString(), body, DateTimeOffset.UtcNow);
        stale.Should().BeFalse();

        // Issue & crash recovery lookup by replace:{orderId}
        var orderId = Guid.NewGuid();
        var issued = await adapter.IssueInvoiceAsync(new EInvoiceIssueRequest($"orig:{orderId}", 110_000m, 100_000m, 10_000m, VietnamVatTier.Ten, null, null, null, null, null, null));
        issued.Status.Should().Be(EInvoiceStatus.Issued);

        var replaced = await adapter.ReplaceInvoiceAsync(new EInvoiceReplaceRequest($"replace:{orderId}", issued.ProviderInvoiceRef!, 110_000m, 100_000m, 10_000m, VietnamVatTier.Ten, null, null, null, "Nguyen Van A", "001099012345", "Hanoi", "a@b.com"));
        replaced.Status.Should().Be(EInvoiceStatus.Issued);

        var lookup = await adapter.QueryStatusByTransactionUuidAsync($"replace:{orderId}");
        lookup.Should().NotBeNull();
        lookup!.ProviderInvoiceRef.Should().Be(replaced.ProviderInvoiceRef);
    }

    [Fact]
    public void AccountingEntry_AndEInvoiceRecord_Preserve10YearRetentionOnErasure_AndReKeyOnAccountBind()
    {
        var occurred = new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero);
        var entry = AccountingEntry.Create(Guid.NewGuid(), 100001, Guid.NewGuid(), "SePay", TaxPolicyKind.DirectSellerTaxable, AccountingEntryKind.Sale, "VND", 110_000m, 1m, "native", false, VietnamVatTier.Ten, occurred);
        entry.RetentionUntilUtc.Should().BeOnOrAfter(occurred.AddDays(3_650));

        var permanentUser = Guid.NewGuid();
        entry.ReKeyUser(permanentUser);
        entry.UserId.Should().Be(permanentUser);

        entry.Pseudonymize("erased_abc123");
        entry.UserId.Should().BeNull();
        entry.ErasurePseudonym.Should().Be("erased_abc123");
        entry.RetentionUntilUtc.Should().BeOnOrAfter(occurred.AddDays(3_650));

        var invoice = EInvoiceRecord.CreateQueued(entry.OrderId, permanentUser, EInvoiceKind.Original, null, $"orig:{entry.OrderId}", "Sandbox", "1C26TAA", "K26TAA", 110_000m, 100_000m, 10_000m, VietnamVatTier.Ten, 1m, occurred, 7);
        invoice.RetentionUntilUtc.Should().BeOnOrAfter(occurred.AddDays(3_650));
        invoice.Pseudonymize("erased_abc123");
        invoice.UserId.Should().BeNull();
        invoice.ErasurePseudonym.Should().Be("erased_abc123");
    }
}
