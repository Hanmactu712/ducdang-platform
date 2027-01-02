using HotChocolate.Subscriptions;
using Microsoft.EntityFrameworkCore;
using Sample.Contracts;
using Sample.ReadHost.Persistence;

namespace Sample.ReadHost.Consumers;

/// <summary>
/// Wolverine integration-event consumers keeping <see cref="SampleReadDbContext"/> synchronized
/// with events published by <c>Sample.WriteHost</c>, and optionally broadcasting live GraphQL subscriptions.
/// </summary>
public sealed class SampleOrderCreatedConsumer(
    SampleReadDbContext db,
    ITopicEventSender? eventSender,
    ILogger<SampleOrderCreatedConsumer> logger)
{
    /// <summary>Handles <see cref="SampleOrderCreatedIEv1"/> idempotently.</summary>
    public async Task HandleAsync(SampleOrderCreatedIEv1 evt, CancellationToken ct)
    {
        var existing = await db.Orders.FirstOrDefaultAsync(x => x.OrderId == evt.OrderId, ct).ConfigureAwait(false);
        if (existing is not null)
        {
            return;
        }

        var projection = new SampleOrderProjection
        {
            OrderId = evt.OrderId,
            OrderNumber = evt.OrderNumber,
            UserId = evt.UserId,
            OriginalAmount = evt.OriginalAmount,
            RefundedAmount = 0m,
            Currency = evt.Currency,
            VndGrossAmount = evt.VndGrossAmount,
            VndNetAmount = evt.VndNetAmount,
            VndVatAmount = evt.VndVatAmount,
            ExchangeRateToVnd = evt.ExchangeRateToVnd,
            ExchangeRateSource = evt.ExchangeRateSource,
            VatTier = evt.VatTier,
            Status = "Paid",
            CreatedAtUtc = evt.OccurredOnUtc,
            UpdatedAtUtc = evt.OccurredOnUtc
        };

        db.Orders.Add(projection);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        if (eventSender is not null)
        {
            await eventSender.SendAsync(nameof(GraphQL.SampleReadSubscription.OnOrderUpdated), projection, ct).ConfigureAwait(false);
        }

        logger.LogInformation("Projected SampleOrderCreatedIEv1 Order={OrderId} CorrelationId={CorrelationId}", evt.OrderId, evt.CorrelationId);
    }
}

/// <summary>Handles <see cref="SampleOrderRefundedIEv1"/> idempotently.</summary>
public sealed class SampleOrderRefundedConsumer(
    SampleReadDbContext db,
    ITopicEventSender? eventSender,
    ILogger<SampleOrderRefundedConsumer> logger)
{
    /// <summary>Updates order projection refunded totals and lifecycle status.</summary>
    public async Task HandleAsync(SampleOrderRefundedIEv1 evt, CancellationToken ct)
    {
        var existing = await db.Orders.FirstOrDefaultAsync(x => x.OrderId == evt.OrderId, ct).ConfigureAwait(false);
        if (existing is null)
        {
            return;
        }

        existing.RefundedAmount = existing.OriginalAmount - evt.RemainingRefundableAmount;
        existing.Status = evt.RemainingRefundableAmount <= 0m ? "Refunded" : "PartiallyRefunded";
        existing.UpdatedAtUtc = evt.OccurredOnUtc;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        if (eventSender is not null)
        {
            await eventSender.SendAsync(nameof(GraphQL.SampleReadSubscription.OnOrderUpdated), existing, ct).ConfigureAwait(false);
        }

        logger.LogInformation("Projected SampleOrderRefundedIEv1 Order={OrderId} CorrelationId={CorrelationId}", evt.OrderId, evt.CorrelationId);
    }
}

/// <summary>Handles <see cref="SampleInvoiceIssuedIEv1"/> idempotently.</summary>
public sealed class SampleInvoiceIssuedConsumer(
    SampleReadDbContext db,
    ILogger<SampleInvoiceIssuedConsumer> logger)
{
    /// <summary>Inserts the issued Vietnam e-invoice read projection when absent.</summary>
    public async Task HandleAsync(SampleInvoiceIssuedIEv1 evt, CancellationToken ct)
    {
        var exists = await db.Invoices.AnyAsync(x => x.TransactionUuid == evt.TransactionUuid, ct).ConfigureAwait(false);
        if (exists)
        {
            return;
        }

        db.Invoices.Add(new SampleInvoiceProjection
        {
            InvoiceId = evt.InvoiceId,
            OrderId = evt.OrderId,
            TransactionUuid = evt.TransactionUuid,
            InvoiceKind = evt.InvoiceKind,
            Status = evt.Status,
            TaxAuthorityCode = evt.TaxAuthorityCode,
            TemplateCode = evt.TemplateCode,
            InvoiceSeries = evt.InvoiceSeries,
            VndGrossAmount = evt.VndGrossAmount,
            VndNetAmount = evt.VndNetAmount,
            VndVatAmount = evt.VndVatAmount,
            IssuedAtUtc = evt.OccurredOnUtc
        });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        logger.LogInformation("Projected SampleInvoiceIssuedIEv1 Invoice={InvoiceId} CorrelationId={CorrelationId}", evt.InvoiceId, evt.CorrelationId);
    }
}
