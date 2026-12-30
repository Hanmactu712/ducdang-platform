using System.Xml.Linq;
using DucDang.Platform.Accounting.Vietnam.Domain;
using DucDang.Platform.Accounting.Vietnam.Providers;
using DucDang.Platform.Payments.Adapters;
using DucDang.Platform.Payments.GenericLedger;
using Sample.Contracts;

namespace Sample.E2E.Tests;

/// <summary>
/// Verifies standalone reference sample isolation (zero <c>Platform.*</c>/<c>services/*</c> references),
/// compiled <c>Sample.Contracts.xml</c> documentation, and end-to-end generic payment + partial refund +
/// sandbox Vietnam e-invoice execution.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class SampleEndToEndTests
{
    [Fact]
    public void SampleContracts_HasZeroPlatformReferences_AndCompilesXmlDocs()
    {
        var asm = typeof(SampleTopologyCatalog).Assembly;
        var refs = asm.GetReferencedAssemblies().Select(a => a.Name!).ToList();
        refs.Should().NotContain(r => r.StartsWith("Platform.", StringComparison.OrdinalIgnoreCase));

        var xmlPath = Path.Combine(AppContext.BaseDirectory, "Sample.Contracts.xml");
        File.Exists(xmlPath).Should().BeTrue($"Expected XML docs at {xmlPath}.");
        var doc = XDocument.Load(xmlPath);
        doc.Root!.Element("members")!.Elements("member").Should().NotBeEmpty();
    }

    [Fact]
    public async Task SampleFlow_ExecutesPaymentPartialRefund_AndSandboxEInvoiceIssuance()
    {
        var catalog = new SampleTopologyCatalog();
        catalog.TryGetChannel(typeof(SampleOrderCreatedIEv1), out var desc).Should().BeTrue();
        catalog.IsAuthorizedPublisher(desc, SampleTopologyCatalog.WriteServiceName, "sample-read").Should().BeTrue();
        catalog.IsAuthorizedPublisher(desc, "rogue-svc", "sample-read").Should().BeFalse();

        var order = GenericPaymentOrder.Create(GenericPaymentOrderId.New(), Guid.NewGuid(), 110_000m, "VND");
        var gateway = new SandboxPaymentAdapter();
        var refund = await gateway.InitiateRefundAsync(new PaymentRefundRequest(order.Id.Value.ToString("D"), "gw-1", 55_000m, "VND", "partial"));
        refund.Succeeded.Should().BeTrue();
        order.ApplyRefund(refund.RefundedAmount, refund.ProviderRefundRef!, DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        order.RemainingRefundableAmount.Should().Be(55_000m);

        var eInvoice = new SandboxVietnamEInvoiceAdapter();
        var vat = VietnamTaxRules.CalculateVatInclusive(110_000m, VietnamVatTier.Ten);
        var issued = await eInvoice.IssueInvoiceAsync(new EInvoiceIssueRequest(
            $"orig:{order.Id.Value}", vat.GrossVnd, vat.NetVnd, vat.VatVnd, VietnamVatTier.Ten,
            null, null, null, null, null, null));
        issued.Status.Should().Be(EInvoiceStatus.Issued);
        issued.TaxAuthorityCode.Should().StartWith("CQT-SBX-");
    }
}
