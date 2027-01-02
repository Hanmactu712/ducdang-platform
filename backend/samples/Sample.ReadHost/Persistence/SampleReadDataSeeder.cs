using DucDang.Platform.Accounting.Vietnam.Domain;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Domain;
using Microsoft.EntityFrameworkCore;
using Sample.Contracts;

namespace Sample.ReadHost.Persistence;

/// <summary>
/// Idempotent initial read-side data seeder populating sample orders, Vietnam e-invoices,
/// and administrator audit logs so <c>Sample.ReadHost</c> GraphQL queries return realistic data on first boot.
/// </summary>
public static class SampleReadDataSeeder
{
    /// <summary>Seeds deterministic sample read projections when the database is empty.</summary>
    public static async Task SeedAsync(
        SampleReadDbContext db,
        TimeProvider timeProvider,
        ILogger logger,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        if (await db.Orders.AnyAsync(ct).ConfigureAwait(false))
        {
            return;
        }

        var now = timeProvider.GetUtcNow();

        // 1) VND paid order (110,000 VND @ 10% VAT => 100,000 net + 10,000 VAT)
        var vnd1 = VietnamTaxRules.CalculateVatInclusive(110_000m, VietnamVatTier.Ten);
        db.Orders.Add(new SampleOrderProjection
        {
            OrderId = SampleSeedIds.OrderVndPaidId,
            OrderNumber = 1001,
            UserId = SampleSeedIds.DemoCustomerId,
            OriginalAmount = 110_000m,
            RefundedAmount = 0m,
            Currency = "VND",
            VndGrossAmount = vnd1.GrossVnd,
            VndNetAmount = vnd1.NetVnd,
            VndVatAmount = vnd1.VatVnd,
            ExchangeRateToVnd = 1m,
            ExchangeRateSource = "native",
            VatTier = nameof(VietnamVatTier.Ten),
            Status = "Paid",
            CreatedAtUtc = now.AddDays(-5),
            UpdatedAtUtc = now.AddDays(-5)
        });

        // 2) USD FX-converted order ($20 @ 25,450 VND/USD = 509,000 VND @ 8% VAT)
        var usdRate = 25_450m;
        var usdVnd = VietnamTaxRules.CalculateVatInclusive(20m * usdRate, VietnamVatTier.Eight);
        db.Orders.Add(new SampleOrderProjection
        {
            OrderId = SampleSeedIds.OrderUsdPaidId,
            OrderNumber = 1002,
            UserId = SampleSeedIds.EnterpriseCustomerId,
            OriginalAmount = 20m,
            RefundedAmount = 0m,
            Currency = "USD",
            VndGrossAmount = usdVnd.GrossVnd,
            VndNetAmount = usdVnd.NetVnd,
            VndVatAmount = usdVnd.VatVnd,
            ExchangeRateToVnd = usdRate,
            ExchangeRateSource = "bank-transfer",
            VatTier = nameof(VietnamVatTier.Eight),
            Status = "Paid",
            CreatedAtUtc = now.AddDays(-3),
            UpdatedAtUtc = now.AddDays(-3)
        });

        // 3) VND partially refunded order (220,000 VND, 55,000 VND refunded)
        var vnd3 = VietnamTaxRules.CalculateVatInclusive(220_000m, VietnamVatTier.Ten);
        db.Orders.Add(new SampleOrderProjection
        {
            OrderId = SampleSeedIds.OrderVndPartialRefundId,
            OrderNumber = 1003,
            UserId = SampleSeedIds.DemoCustomerId,
            OriginalAmount = 220_000m,
            RefundedAmount = 55_000m,
            Currency = "VND",
            VndGrossAmount = vnd3.GrossVnd,
            VndNetAmount = vnd3.NetVnd,
            VndVatAmount = vnd3.VatVnd,
            ExchangeRateToVnd = 1m,
            ExchangeRateSource = "native",
            VatTier = nameof(VietnamVatTier.Ten),
            Status = "PartiallyRefunded",
            CreatedAtUtc = now.AddDays(-1),
            UpdatedAtUtc = now.AddHours(-12)
        });

        // Invoices (3 originals + 1 downward adjustment)
        var adjVat = VietnamTaxRules.CalculateVatInclusive(55_000m, VietnamVatTier.Ten);
        db.Invoices.AddRange(
            new SampleInvoiceProjection
            {
                InvoiceId = DeterministicGuid.Create(SampleSeedIds.Namespace, "invoice:vnd-paid-001"),
                OrderId = SampleSeedIds.OrderVndPaidId,
                TransactionUuid = $"orig:{SampleSeedIds.OrderVndPaidId:D}",
                InvoiceKind = nameof(EInvoiceKind.Original),
                Status = nameof(EInvoiceStatus.Issued),
                TaxAuthorityCode = "CQT-SBX-1001",
                TemplateCode = "1C26TAA",
                InvoiceSeries = "K26TAA",
                VndGrossAmount = vnd1.GrossVnd,
                VndNetAmount = vnd1.NetVnd,
                VndVatAmount = vnd1.VatVnd,
                IssuedAtUtc = now.AddDays(-5)
            },
            new SampleInvoiceProjection
            {
                InvoiceId = DeterministicGuid.Create(SampleSeedIds.Namespace, "invoice:usd-paid-002"),
                OrderId = SampleSeedIds.OrderUsdPaidId,
                TransactionUuid = $"orig:{SampleSeedIds.OrderUsdPaidId:D}",
                InvoiceKind = nameof(EInvoiceKind.Original),
                Status = nameof(EInvoiceStatus.Issued),
                TaxAuthorityCode = "CQT-SBX-1002",
                TemplateCode = "1C26TAA",
                InvoiceSeries = "K26TAA",
                VndGrossAmount = usdVnd.GrossVnd,
                VndNetAmount = usdVnd.NetVnd,
                VndVatAmount = usdVnd.VatVnd,
                IssuedAtUtc = now.AddDays(-3)
            },
            new SampleInvoiceProjection
            {
                InvoiceId = DeterministicGuid.Create(SampleSeedIds.Namespace, "invoice:vnd-refund-003"),
                OrderId = SampleSeedIds.OrderVndPartialRefundId,
                TransactionUuid = $"orig:{SampleSeedIds.OrderVndPartialRefundId:D}",
                InvoiceKind = nameof(EInvoiceKind.Original),
                Status = nameof(EInvoiceStatus.Issued),
                TaxAuthorityCode = "CQT-SBX-1003",
                TemplateCode = "1C26TAA",
                InvoiceSeries = "K26TAA",
                VndGrossAmount = vnd3.GrossVnd,
                VndNetAmount = vnd3.NetVnd,
                VndVatAmount = vnd3.VatVnd,
                IssuedAtUtc = now.AddDays(-1)
            },
            new SampleInvoiceProjection
            {
                InvoiceId = DeterministicGuid.Create(SampleSeedIds.Namespace, "invoice:vnd-refund-003-adj"),
                OrderId = SampleSeedIds.OrderVndPartialRefundId,
                TransactionUuid = $"adj:{SampleSeedIds.OrderVndPartialRefundId:D}:sbx-ref-seed",
                InvoiceKind = nameof(EInvoiceKind.DownwardAdjustment),
                Status = nameof(EInvoiceStatus.Issued),
                TaxAuthorityCode = "CQT-SBX-1003-ADJ",
                TemplateCode = "1C26TAA",
                InvoiceSeries = "K26TAA",
                VndGrossAmount = -adjVat.GrossVnd,
                VndNetAmount = -adjVat.NetVnd,
                VndVatAmount = -adjVat.VatVnd,
                IssuedAtUtc = now.AddHours(-12)
            });

        // Admin audit entries (visible via /graphql/admin and GET /api/v1/admin/exports/audit-logs)
        db.AdminAuditEntries.AddRange(
            new AdminAuditEntry
            {
                Id = DeterministicGuid.Create(SampleSeedIds.Namespace, "audit:001"),
                ServiceName = SampleTopologyCatalog.ReadServiceName,
                ActorAdminId = SampleSeedIds.DemoAdminId,
                Action = "sample.seed.initialized",
                TargetType = "ReadProjection",
                TargetId = "sample_read",
                Reason = "Initial reference sample read-side data seeding.",
                RedactedDiffSummary = "Seeded 3 orders and 4 Vietnam e-invoices.",
                Outcome = "Succeeded",
                CorrelationId = "seed-init-001",
                OccurredAtUtc = now.AddDays(-5)
            },
            new AdminAuditEntry
            {
                Id = DeterministicGuid.Create(SampleSeedIds.Namespace, "audit:002"),
                ServiceName = SampleTopologyCatalog.WriteServiceName,
                ActorAdminId = SampleSeedIds.DemoAdminId,
                Action = "einvoice.rollover.preview",
                TargetType = "RuntimeConfig",
                TargetId = "Accounting:VietnamEInvoice",
                Reason = "Verified 2026 invoice series K26TAA.",
                RedactedDiffSummary = "TemplateCode=1C26TAA, InvoiceSeries=K26TAA",
                Outcome = "Succeeded",
                CorrelationId = "seed-init-002",
                OccurredAtUtc = now.AddDays(-2)
            },
            new AdminAuditEntry
            {
                Id = DeterministicGuid.Create(SampleSeedIds.Namespace, "audit:003"),
                ServiceName = SampleTopologyCatalog.WriteServiceName,
                ActorAdminId = SampleSeedIds.DemoAdminId,
                Action = "order.partial_refund.approved",
                TargetType = "Order",
                TargetId = SampleSeedIds.OrderVndPartialRefundId.ToString("D"),
                Reason = "Goodwill 25% partial refund demonstration.",
                RedactedDiffSummary = "Refunded=55000 VND, Remaining=165000 VND",
                Outcome = "Succeeded",
                CorrelationId = "seed-init-003",
                OccurredAtUtc = now.AddHours(-12)
            });

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        logger.LogInformation("Seeded initial read projections (3 orders, 4 e-invoices, 3 audit entries) for Sample.ReadHost.");
    }
}
