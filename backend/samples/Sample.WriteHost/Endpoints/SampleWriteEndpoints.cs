using System.Text;
using DucDang.Platform.Accounting.Vietnam.Domain;
using DucDang.Platform.Accounting.Vietnam.Fx;
using DucDang.Platform.Accounting.Vietnam.Options;
using DucDang.Platform.Accounting.Vietnam.Persistence;
using DucDang.Platform.Accounting.Vietnam.Providers;
using DucDang.Platform.Hosting.Endpoints;
using DucDang.Platform.Hosting.Idempotency;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Hosting.Storage;
using DucDang.Platform.Payments.Adapters;
using DucDang.Platform.Payments.Engines;
using DucDang.Platform.Payments.GenericLedger;
using DucDang.Platform.Payments.Iap;
using DucDang.Platform.Primitives.Application;
using DucDang.Platform.Primitives.Application.Configuration;
using DucDang.Platform.Primitives.Application.Idempotency;
using DucDang.Platform.Primitives.Application.Storage;
using DucDang.Platform.Primitives.Application.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sample.Contracts;
using Sample.WriteHost.Persistence;
using Sample.WriteHost.Workers;

namespace Sample.WriteHost.Endpoints;

/// <summary>Request payload for creating a sample order with FX conversion and Vietnam e-invoice issuance.</summary>
/// <param name="Amount">Positive exact decimal amount.</param>
/// <param name="Currency">Currency code (<c>VND</c>, <c>USD</c>, or <c>USDT</c>).</param>
/// <param name="UserId">Optional customer GUID (defaults to <see cref="SampleSeedIds.DemoCustomerId"/>).</param>
/// <param name="CorporateTaxCode">Optional enterprise 10/13-digit Vietnam MST (personal 12-digit CCCD is rejected).</param>
/// <param name="VatTier">Optional VAT tier override.</param>
public sealed record SampleCreateOrderRequest(
    decimal Amount,
    string Currency = "VND",
    Guid? UserId = null,
    string? CorporateTaxCode = null,
    VietnamVatTier? VatTier = null);

/// <summary>Request payload for full or partial order refunds.</summary>
/// <param name="Amount">Positive exact decimal refund amount.</param>
/// <param name="Reason">Operator refund reason.</param>
public sealed record SampleRefundRequest(decimal Amount, string Reason = "customer-request");

/// <summary>Request payload for creating a sample generic ledger account.</summary>
/// <param name="OwnerUserId">Optional owner GUID.</param>
/// <param name="Currency">Currency or unit code.</param>
/// <param name="InitialBalance">Opening exact decimal balance.</param>
public sealed record SampleCreateLedgerAccountRequest(
    Guid? OwnerUserId = null,
    string Currency = "VND",
    decimal InitialBalance = 500_000m);

/// <summary>Request payload for placing a two-phase ledger hold.</summary>
/// <param name="AccountId">Target ledger account identifier.</param>
/// <param name="Amount">Positive amount to reserve.</param>
/// <param name="LeaseSeconds">Hold lease duration in seconds.</param>
public sealed record SamplePlaceHoldRequest(Guid AccountId, decimal Amount, int LeaseSeconds = 300);

/// <summary>Request payload for settling an active ledger hold.</summary>
/// <param name="ActualAmount">Exact non-negative amount to deduct.</param>
public sealed record SampleSettleHoldRequest(decimal ActualAmount);

/// <summary>Request payload for simulated payment gateway webhook deliveries.</summary>
/// <param name="Provider">Gateway provider identifier.</param>
/// <param name="EventId">Unique delivery/event identifier used for inbox deduplication.</param>
/// <param name="OrderId">Logical order identifier.</param>
/// <param name="Status">Gateway status payload.</param>
public sealed record SamplePaymentWebhookRequest(string Provider, string EventId, Guid OrderId, string Status = "paid");

/// <summary>Request payload for single-user mobile IAP receipt binding.</summary>
/// <param name="Provider">App store provider (<c>AppleAppStore</c> or <c>GooglePlay</c>).</param>
/// <param name="StoreTransactionKey">Apple OriginalTransactionId or Google PurchaseToken.</param>
/// <param name="UserId">Claiming user identifier.</param>
/// <param name="ProductId">Store SKU/product identifier.</param>
/// <param name="IsSubscription">Whether this is a recurring subscription.</param>
public sealed record SampleIapBindRequest(
    IapProvider Provider,
    string StoreTransactionKey,
    Guid UserId,
    string ProductId,
    bool IsSubscription = true);

/// <summary>Request payload for text file upload into <see cref="IFileStorage"/>.</summary>
/// <param name="LogicalKey">Relative key (e.g. <c>receipts/note-1.txt</c>).</param>
/// <param name="Content">UTF-8 file content (validated by <see cref="ContentSignatureValidator"/>).</param>
public sealed record SampleUploadFileRequest(string LogicalKey, string Content);

/// <summary>
/// Maps all reference write, streaming, and storage endpoints onto <c>Sample.WriteHost</c>
/// following <c>HostRole.WriteOnly</c> route governance.
/// </summary>
public static class SampleWriteEndpoints
{
    /// <summary>Registers write-host reference endpoints demonstrating every platform module.</summary>
    public static WebApplication MapSampleWriteEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // 1) Orders: Idempotency (RequiredTwoPhase) + FX + Vietnam VAT + E-Invoice + Accounting + Outbox + QueuedWorker
        app.MapPost("/api/v1/sample/orders", async (
            SampleCreateOrderRequest req,
            SampleWriteDbContext db,
            IFxRateProvider fx,
            IVietnamEInvoiceProvider eInvoice,
            IOptionsMonitor<VietnamEInvoiceOptions> eInvoiceOptions,
            IAccountingEntryStore accountingStore,
            IEInvoiceRecordStore invoiceStore,
            IEventBus eventBus,
            IKernelBackgroundQueue<SampleReceiptJob> receiptQueue,
            TimeProvider timeProvider,
            CancellationToken ct) =>
        {
            if (req.Amount <= 0m)
            {
                return Results.BadRequest(new { errorCode = "VALIDATION_FAILED", detail = "Amount must be positive." });
            }

            if (!string.IsNullOrWhiteSpace(req.CorporateTaxCode) && !CorporateTaxCodeValidator.IsValidEnterpriseMst(req.CorporateTaxCode))
            {
                return Results.BadRequest(new { errorCode = "INVALID_CORPORATE_MST", detail = "CorporateTaxCode must match 10 or 13 digit enterprise MST format." });
            }

            var now = timeProvider.GetUtcNow();
            var userId = req.UserId ?? SampleSeedIds.DemoCustomerId;
            var currency = string.IsNullOrWhiteSpace(req.Currency) ? "VND" : req.Currency.Trim().ToUpperInvariant();
            var fxQuote = await fx.GetRateToVndAsync(currency, ct).ConfigureAwait(false);
            var opts = eInvoiceOptions.CurrentValue;
            var vatTier = req.VatTier ?? opts.DefaultVatTier;
            var orderId = Guid.NewGuid();
            var orderNumber = await db.Orders.CountAsync(ct).ConfigureAwait(false) + 1001;

            var entry = AccountingEntry.Create(
                orderId,
                orderNumber,
                userId,
                "Sandbox",
                TaxPolicyKind.DirectSellerTaxable,
                AccountingEntryKind.Sale,
                currency,
                req.Amount,
                fxQuote.RateToVnd,
                fxQuote.Source,
                fxQuote.IsFallback,
                vatTier,
                now);

            var invoiceRecord = EInvoiceRecord.CreateQueued(
                orderId,
                userId,
                EInvoiceKind.Original,
                parentInvoiceId: null,
                transactionUuid: $"orig:{orderId:D}",
                providerName: "Sandbox",
                templateCode: opts.TemplateCode,
                invoiceSeries: opts.InvoiceSeries,
                grossVnd: entry.VndGrossAmount,
                netVnd: entry.VndNetAmount,
                vatVnd: entry.VndVatAmount,
                vatTier: vatTier,
                exchangeRateToVnd: fxQuote.RateToVnd,
                settledAtUtc: now,
                defaultCutoffDays: opts.DefaultReplacementCutoffDays);

            if (!string.IsNullOrWhiteSpace(req.CorporateTaxCode))
            {
                invoiceRecord.BuyerKind = EInvoiceBuyerKind.CorporateB2B;
                invoiceRecord.CorporateTaxCode = req.CorporateTaxCode.Trim();
            }

            var issued = await eInvoice.IssueInvoiceAsync(
                new EInvoiceIssueRequest(
                    invoiceRecord.TransactionUuid,
                    entry.VndGrossAmount,
                    entry.VndNetAmount,
                    entry.VndVatAmount,
                    vatTier,
                    invoiceRecord.CorporateTaxCode,
                    null,
                    null,
                    null,
                    null,
                    null),
                ct).ConfigureAwait(false);

            invoiceRecord.Status = issued.Status;
            invoiceRecord.TaxAuthorityCode = issued.TaxAuthorityCode;
            invoiceRecord.ProviderInvoiceRef = issued.ProviderInvoiceRef;
            entry.LinkedEInvoiceId = invoiceRecord.Id;

            db.Orders.Add(new SampleOrderRecord
            {
                OrderId = orderId,
                OrderNumber = orderNumber,
                UserId = userId,
                OriginalAmount = req.Amount,
                RefundedAmount = 0m,
                Currency = currency,
                VndGrossAmount = entry.VndGrossAmount,
                VndNetAmount = entry.VndNetAmount,
                VndVatAmount = entry.VndVatAmount,
                ExchangeRateToVnd = fxQuote.RateToVnd,
                ExchangeRateSource = fxQuote.Source,
                VatTier = vatTier.ToString(),
                GatewayTransactionId = $"gw-sbx-{orderId:N}"[..20],
                CreatedAtUtc = now
            });

            await accountingStore.SaveAsync(entry, ct).ConfigureAwait(false);
            await invoiceStore.SaveAsync(invoiceRecord, ct).ConfigureAwait(false);

            var correlationId = CorrelationContext.GetOrCreate();
            await eventBus.PublishAsync(new SampleOrderCreatedIEv1(
                Guid.NewGuid(), orderId, orderNumber, userId, req.Amount, currency,
                entry.VndGrossAmount, entry.VndNetAmount, entry.VndVatAmount,
                fxQuote.RateToVnd, fxQuote.Source, vatTier.ToString(), now, correlationId), ct).ConfigureAwait(false);

            await eventBus.PublishAsync(new SampleInvoiceIssuedIEv1(
                Guid.NewGuid(), invoiceRecord.Id, orderId, invoiceRecord.TransactionUuid,
                invoiceRecord.InvoiceKind.ToString(), invoiceRecord.Status.ToString(),
                invoiceRecord.TaxAuthorityCode, invoiceRecord.TemplateCode, invoiceRecord.InvoiceSeries,
                invoiceRecord.VndGrossAmount, invoiceRecord.VndNetAmount, invoiceRecord.VndVatAmount,
                now, correlationId), ct).ConfigureAwait(false);

            await receiptQueue.EnqueueAsync(new SampleReceiptJob(orderId, invoiceRecord.Id, invoiceRecord.TaxAuthorityCode), ct).ConfigureAwait(false);

            return Results.Created($"/api/v1/sample/orders/{orderId}", new
            {
                orderId,
                orderNumber,
                currency,
                originalAmount = req.Amount,
                vndGrossAmount = entry.VndGrossAmount,
                vndNetAmount = entry.VndNetAmount,
                vndVatAmount = entry.VndVatAmount,
                exchangeRateToVnd = fxQuote.RateToVnd,
                exchangeRateSource = fxQuote.Source,
                invoiceId = invoiceRecord.Id,
                taxAuthorityCode = issued.TaxAuthorityCode,
                invoiceStatus = issued.Status.ToString()
            });
        })
        .WithMetadata(new IdempotencyModeAttribute(IdempotencyMode.RequiredTwoPhase))
        .AllowAnonymous()
        .WithTags("Orders");

        // 2) Full / Partial Refunds: GenericPaymentOrder + SandboxPaymentAdapter + Reversal AccountingEntry + Event
        app.MapPost("/api/v1/sample/orders/{orderId:guid}/refunds", async (
            Guid orderId,
            SampleRefundRequest req,
            SampleWriteDbContext db,
            IPaymentGatewayAdapter gateway,
            IAccountingEntryStore accountingStore,
            IEventBus eventBus,
            TimeProvider timeProvider,
            CancellationToken ct) =>
        {
            var record = await db.Orders.FirstOrDefaultAsync(o => o.OrderId == orderId, ct).ConfigureAwait(false);
            if (record is null)
            {
                return Results.NotFound(new { errorCode = "ORDER_NOT_FOUND" });
            }

            var aggregate = GenericPaymentOrder.Create(
                new GenericPaymentOrderId(record.OrderId),
                record.UserId,
                record.OriginalAmount,
                record.Currency);

            if (record.RefundedAmount > 0m)
            {
                aggregate.ApplyRefund(record.RefundedAmount, "prior-refunds", record.CreatedAtUtc);
            }

            if (req.Amount <= 0m || req.Amount > aggregate.RemainingRefundableAmount)
            {
                return Results.BadRequest(new
                {
                    errorCode = "REFUND_EXCEEDS_REMAINING_AMOUNT",
                    remainingRefundableAmount = aggregate.RemainingRefundableAmount
                });
            }

            var gatewayResult = await gateway.InitiateRefundAsync(
                new PaymentRefundRequest(orderId.ToString("D"), record.GatewayTransactionId, req.Amount, record.Currency, req.Reason),
                ct).ConfigureAwait(false);

            if (!gatewayResult.Succeeded)
            {
                return Results.BadRequest(new { errorCode = gatewayResult.ErrorCode ?? "REFUND_FAILED" });
            }

            var now = timeProvider.GetUtcNow();
            var applied = aggregate.ApplyRefund(gatewayResult.RefundedAmount, gatewayResult.ProviderRefundRef!, now);
            if (!applied.IsSuccess)
            {
                return Results.BadRequest(new { errorCode = applied.Error });
            }

            record.RefundedAmount = aggregate.RefundedAmount;
            var vatTier = Enum.TryParse<VietnamVatTier>(record.VatTier, out var parsedTier) ? parsedTier : VietnamVatTier.Ten;
            var reversalKind = aggregate.RemainingRefundableAmount == 0m
                ? AccountingEntryKind.RefundReversal
                : AccountingEntryKind.PartialRefundReversal;

            var reversal = AccountingEntry.Create(
                orderId, record.OrderNumber, record.UserId, gateway.ProviderName,
                TaxPolicyKind.DirectSellerTaxable, reversalKind, record.Currency,
                gatewayResult.RefundedAmount, record.ExchangeRateToVnd, record.ExchangeRateSource, false, vatTier, now);

            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await accountingStore.SaveAsync(reversal, ct).ConfigureAwait(false);

            await eventBus.PublishAsync(new SampleOrderRefundedIEv1(
                Guid.NewGuid(), orderId, gatewayResult.ProviderRefundRef!,
                gatewayResult.RefundedAmount, record.Currency, aggregate.RemainingRefundableAmount,
                now, CorrelationContext.GetOrCreate()), ct).ConfigureAwait(false);

            return Results.Ok(new
            {
                orderId,
                refundReference = gatewayResult.ProviderRefundRef,
                refundedAmount = gatewayResult.RefundedAmount,
                remainingRefundableAmount = aggregate.RemainingRefundableAmount,
                entryKind = reversalKind.ToString()
            });
        })
        .AllowAnonymous()
        .WithTags("Orders");

        // 3) Generic Ledger Accounts & Two-Phase Holds (with StripedAccountWriteGate)
        app.MapPost("/api/v1/sample/ledger/accounts", async (
            SampleCreateLedgerAccountRequest req,
            SampleWriteDbContext db,
            CancellationToken ct) =>
        {
            var account = GenericLedgerAccount.Create(
                GenericLedgerAccountId.New(),
                req.OwnerUserId ?? SampleSeedIds.DemoCustomerId,
                req.Currency,
                req.InitialBalance);

            db.LedgerAccounts.Add(new SampleLedgerAccountRecord
            {
                AccountId = account.Id.Value,
                OwnerUserId = account.OwnerUserId,
                Currency = account.Currency,
                Balance = account.Balance,
                SyncVersion = account.SyncVersion
            });
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            return Results.Created($"/api/v1/sample/ledger/accounts/{account.Id.Value}", new
            {
                accountId = account.Id.Value,
                currency = account.Currency,
                balance = account.Balance
            });
        })
        .AllowAnonymous()
        .WithTags("Ledger");

        app.MapPost("/api/v1/sample/ledger/holds", async (
            SamplePlaceHoldRequest req,
            SampleWriteDbContext db,
            StripedAccountWriteGate writeGate,
            TimeProvider timeProvider,
            CancellationToken ct) =>
        {
            IResult result = Results.NotFound(new { errorCode = "ACCOUNT_NOT_FOUND" });
            await writeGate.ExecuteAsync(req.AccountId.ToString("D"), async () =>
            {
                var account = await db.LedgerAccounts.FirstOrDefaultAsync(x => x.AccountId == req.AccountId, ct).ConfigureAwait(false);
                if (account is null)
                {
                    return;
                }

                var activeHeld = await db.LedgerHolds
                    .Where(h => h.AccountId == req.AccountId && h.Status == "Active")
                    .SumAsync(h => h.Amount, ct).ConfigureAwait(false);

                var available = account.Balance - activeHeld;
                if (req.Amount <= 0m || available < req.Amount)
                {
                    result = Results.Conflict(new { errorCode = "INSUFFICIENT_AVAILABLE_BALANCE", available });
                    return;
                }

                var hold = new SampleLedgerHoldRecord
                {
                    HoldId = Guid.NewGuid(),
                    AccountId = req.AccountId,
                    Amount = req.Amount,
                    Status = "Active",
                    ExpiresAtUtc = timeProvider.GetUtcNow().AddSeconds(Math.Clamp(req.LeaseSeconds, 10, 3600))
                };
                db.LedgerHolds.Add(hold);
                account.SyncVersion++;
                await db.SaveChangesAsync(ct).ConfigureAwait(false);

                result = Results.Created($"/api/v1/sample/ledger/holds/{hold.HoldId}", new
                {
                    holdId = hold.HoldId,
                    accountId = hold.AccountId,
                    reservedAmount = hold.Amount,
                    availableAfterHold = available - hold.Amount
                });
            }, ct).ConfigureAwait(false);
            return result;
        })
        .AllowAnonymous()
        .WithTags("Ledger");

        app.MapPost("/api/v1/sample/ledger/holds/{holdId:guid}/settle", async (
            Guid holdId,
            SampleSettleHoldRequest req,
            SampleWriteDbContext db,
            StripedAccountWriteGate writeGate,
            CancellationToken ct) =>
        {
            var hold = await db.LedgerHolds.FirstOrDefaultAsync(h => h.HoldId == holdId, ct).ConfigureAwait(false);
            if (hold is null)
            {
                return Results.NotFound(new { errorCode = "HOLD_NOT_FOUND" });
            }

            IResult result = Results.Conflict(new { errorCode = "HOLD_NOT_ACTIVE" });
            await writeGate.ExecuteAsync(hold.AccountId.ToString("D"), async () =>
            {
                if (hold.Status != "Active")
                {
                    return;
                }

                var account = await db.LedgerAccounts.FirstAsync(a => a.AccountId == hold.AccountId, ct).ConfigureAwait(false);
                if (req.ActualAmount < 0m || req.ActualAmount > hold.Amount)
                {
                    result = Results.BadRequest(new { errorCode = "INVALID_SETTLE_AMOUNT", heldAmount = hold.Amount });
                    return;
                }

                account.Balance -= req.ActualAmount;
                account.SyncVersion++;
                hold.Status = "Settled";
                await db.SaveChangesAsync(ct).ConfigureAwait(false);

                result = Results.Ok(new
                {
                    holdId = hold.HoldId,
                    settledAmount = req.ActualAmount,
                    newBalance = account.Balance
                });
            }, ct).ConfigureAwait(false);
            return result;
        })
        .AllowAnonymous()
        .WithTags("Ledger");

        // 4) Payment Webhook Inbox Deduplication
        app.MapPost("/api/v1/sample/webhooks/payments", async (
            SamplePaymentWebhookRequest req,
            WebhookInboxDeduplicator deduplicator) =>
        {
            var claimed = await deduplicator.TryClaimAsync(req.Provider, req.EventId).ConfigureAwait(false);
            return Results.Ok(new
            {
                provider = req.Provider,
                eventId = req.EventId,
                orderId = req.OrderId,
                duplicate = !claimed,
                outcome = claimed ? "processed" : "ignored_duplicate"
            });
        })
        .AllowAnonymous()
        .WithTags("Payments");

        // 5) Mobile IAP Receipt Binding (Single-User Immutable Lock)
        app.MapPost("/api/v1/sample/iap/bind", async (
            SampleIapBindRequest req,
            IapReceiptBindingService bindingService,
            TimeProvider timeProvider,
            CancellationToken ct) =>
        {
            var bound = await bindingService.BindOrVerifyAsync(
                req.Provider,
                req.StoreTransactionKey,
                req.UserId,
                req.ProductId,
                req.IsSubscription,
                timeProvider.GetUtcNow(),
                ct).ConfigureAwait(false);

            return bound.IsSuccess
                ? Results.Ok(bound.Value)
                : Results.Conflict(new { errorCode = bound.Error });
        })
        .AllowAnonymous()
        .WithTags("Payments");

        // 6) Pluggable File Storage + ContentSignatureValidator + BinaryRangeStream download
        app.MapPost("/api/v1/sample/files", async (
            SampleUploadFileRequest req,
            IFileStorage storage,
            CancellationToken ct) =>
        {
            await using var ms = new MemoryStream(Encoding.UTF8.GetBytes(req.Content ?? string.Empty));
            try
            {
                var written = await storage.WriteAsync(
                    req.LogicalKey,
                    ms,
                    new FileWriteMetadata("text/plain; charset=utf-8"),
                    ct).ConfigureAwait(false);
                return Results.Created($"/api/v1/sample/files/{written.LogicalKey}", written);
            }
            catch (InvalidFileSignatureException ex)
            {
                return Results.BadRequest(new { errorCode = "INVALID_FILE_SIGNATURE", detail = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { errorCode = "INVALID_STORAGE_KEY", detail = ex.Message });
            }
        })
        .AllowAnonymous()
        .WithTags("Storage");

        app.MapGet("/api/v1/sample/files/{**key}", async (
            string key,
            long? offset,
            long? length,
            IFileStorage storage,
            CancellationToken ct) =>
        {
            var stream = offset.HasValue || length.HasValue
                ? await storage.OpenReadRangeAsync(key, offset ?? 0, length, ct).ConfigureAwait(false)
                : await storage.OpenReadAsync(key, ct).ConfigureAwait(false);

            return stream is null
                ? Results.NotFound(new { errorCode = "FILE_NOT_FOUND" })
                : Results.Stream(stream, "text/plain; charset=utf-8");
        })
        .WithMetadata(new EndpointRouteCategoryAttribute(EndpointRouteCategory.BinaryRangeStream))
        .AllowAnonymous()
        .WithTags("Storage");

        // 7) Server-Sent Events stream illustrating BoundedSyncWaiter & EndpointRouteCategory.SseStream
        app.MapGet("/api/v1/sample/events", async (
            HttpContext ctx,
            IBoundedSyncWaiter syncWaiter,
            CancellationToken ct) =>
        {
            ctx.Response.ContentType = "text/event-stream";
            _ = syncWaiter;
            await ctx.Response.WriteAsync($"data: {{\"status\":\"connected\",\"service\":\"{SampleTopologyCatalog.WriteServiceName}\"}}\n\n", ct).ConfigureAwait(false);
            await ctx.Response.Body.FlushAsync(ct).ConfigureAwait(false);
        })
        .WithMetadata(new EndpointRouteCategoryAttribute(EndpointRouteCategory.SseStream))
        .AllowAnonymous()
        .WithTags("Streaming");

        return app;
    }
}
