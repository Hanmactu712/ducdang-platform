using DucDang.Platform.Accounting.Vietnam.Domain;
using DucDang.Platform.Accounting.Vietnam.Persistence;
using DucDang.Platform.Accounting.Vietnam.Providers;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Payments.Adapters;
using DucDang.Platform.Primitives.Application.Messaging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Sample.Contracts;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<ILogicalChannelCatalog, SampleTopologyCatalog>();
builder.Services.AddSingleton<IPaymentGatewayAdapter, SandboxPaymentAdapter>();
builder.Services.AddSingleton<IVietnamEInvoiceProvider, SandboxVietnamEInvoiceAdapter>();
builder.Services.AddSingleton<InMemoryAccountingAndEInvoiceStore>();

builder.AddPlatformHost(SampleTopologyCatalog.WriteServiceName, profile =>
{
    profile.HostRole = HostRole.WriteOnly;
    profile.ConfigureAdditionalEndpoints = app =>
    {
        app.MapGet("/health/live", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
        app.MapGet("/health/ready", () => Results.Ok(new { status = "ready" })).AllowAnonymous();
        app.MapPost("/api/v1/sample/orders", async (
            SampleCreateOrderRequest req,
            IVietnamEInvoiceProvider eInvoice,
            InMemoryAccountingAndEInvoiceStore store,
            CancellationToken ct) =>
        {
            if (req.Amount <= 0m)
            {
                return Results.BadRequest(new { errorCode = "VALIDATION_FAILED" });
            }

            var orderId = Guid.NewGuid();
            var vat = VietnamTaxRules.CalculateVatInclusive(req.Amount, VietnamVatTier.Ten);
            var issued = await eInvoice.IssueInvoiceAsync(new EInvoiceIssueRequest(
                $"orig:{orderId}", vat.GrossVnd, vat.NetVnd, vat.VatVnd, VietnamVatTier.Ten,
                null, null, null, null, null, null), ct).ConfigureAwait(false);

            var entry = AccountingEntry.Create(
                orderId, 1, Guid.NewGuid(), "Sandbox", TaxPolicyKind.DirectSellerTaxable,
                AccountingEntryKind.Sale, req.Currency, req.Amount, 1m, "native", false,
                VietnamVatTier.Ten, DateTimeOffset.UtcNow);
            await store.SaveAsync(entry, ct).ConfigureAwait(false);

            return Results.Created($"/api/v1/sample/orders/{orderId}", new
            {
                orderId,
                taxAuthorityCode = issued.TaxAuthorityCode,
                invoiceStatus = issued.Status.ToString()
            });
        }).AllowAnonymous();
    };
});

var app = builder.Build();
app.UsePlatformHost();
await app.RunPlatformHostAsync(args);

/// <summary>Request payload for creating a sample order and sandbox Vietnam e-invoice.</summary>
/// <param name="Amount">Positive VND amount.</param>
/// <param name="Currency">Currency code (default <c>VND</c>).</param>
public sealed record SampleCreateOrderRequest(decimal Amount, string Currency = "VND");
