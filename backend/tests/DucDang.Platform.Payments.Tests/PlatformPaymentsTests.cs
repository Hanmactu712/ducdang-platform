using DucDang.Platform.Payments.Adapters;
using DucDang.Platform.Payments.Engines;
using DucDang.Platform.Payments.GenericLedger;
using DucDang.Platform.Payments.Iap;
using DucDang.Platform.Payments.Persistence;

namespace DucDang.Platform.Payments.Tests;

/// <summary>
/// Verifies <c>DucDang.Platform.Payments</c> has zero <c>Google.Cloud.PubSub.V1</c> dependency, enforces strongly-typed
/// <c>readonly record struct</c> IDs on <c>GenericLedger*</c> aggregates, supports exact decimal full/partial refunds,
/// immutable IAP receipt binding (<c>409 IAP_ACCOUNT_MISMATCH</c>), early quarantine, and concurrent hold serialization.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class PlatformPaymentsTests
{
    [Fact]
    public void PlatformPayments_HasZeroCloudBrokerSdkReferences()
    {
        var refs = typeof(GenericLedgerAccount).Assembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();
        refs.Should().NotContain(r => r.StartsWith("Google.Cloud.PubSub", StringComparison.OrdinalIgnoreCase));
        refs.Should().NotContain(r => r.StartsWith("AWSSDK.SQS", StringComparison.OrdinalIgnoreCase));
        refs.Should().NotContain(r => r.StartsWith("Marten", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void GenericLedgerAggregates_UseReadonlyRecordStructIds_AndExactDecimalPartialRefunds()
    {
        typeof(GenericLedgerAccountId).IsValueType.Should().BeTrue();
        typeof(GenericPaymentOrderId).IsValueType.Should().BeTrue();
        typeof(GenericRefundId).IsValueType.Should().BeTrue();

        var account = GenericLedgerAccount.Create(GenericLedgerAccountId.New(), Guid.NewGuid(), "USD", 100.00m);
        account.AvailableBalance.Should().Be(100.00m);

        var holdId = account.PlaceHold(35.25m, TimeSpan.FromMinutes(5), DateTimeOffset.UtcNow);
        account.AvailableBalance.Should().Be(64.75m);
        account.HeldBalance.Should().Be(35.25m);

        account.SettleHold(holdId, 30.00m);
        account.Balance.Should().Be(70.00m);
        account.HeldBalance.Should().Be(0m);

        var order = GenericPaymentOrder.Create(GenericPaymentOrderId.New(), account.OwnerUserId, 100.00m, "USD");
        var partial = order.ApplyRefund(25.50m, "ref-1", DateTimeOffset.UtcNow);
        partial.IsSuccess.Should().BeTrue();
        order.RefundedAmount.Should().Be(25.50m);
        order.RemainingRefundableAmount.Should().Be(74.50m);

        var overRefund = order.ApplyRefund(80.00m, "ref-2", DateTimeOffset.UtcNow);
        overRefund.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task IapReceiptBinding_BlocksCrossAccountClaim_WithIapAccountMismatch()
    {
        var store = new InMemoryIapReceiptStore();
        var service = new IapReceiptBindingService(store);
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();

        var first = await service.BindOrVerifyAsync(IapProvider.AppleAppStore, "orig-tx-1", userA, "com.app.pro", isSubscription: true, DateTimeOffset.UtcNow);
        first.IsSuccess.Should().BeTrue();

        var replaySameUser = await service.BindOrVerifyAsync(IapProvider.AppleAppStore, "orig-tx-1", userA, "com.app.pro", isSubscription: true, DateTimeOffset.UtcNow);
        replaySameUser.IsSuccess.Should().BeTrue();

        var crossAccount = await service.BindOrVerifyAsync(IapProvider.AppleAppStore, "orig-tx-1", userB, "com.app.pro", isSubscription: true, DateTimeOffset.UtcNow);
        crossAccount.IsFailure.Should().BeTrue();
        crossAccount.Error.Should().Be("IAP_ACCOUNT_MISMATCH");

        // Early unmapped notification quarantined
        await service.QuarantineEarlyNotificationAsync(IapProvider.GooglePlay, "tok-early", "{}", DateTimeOffset.UtcNow, TimeSpan.FromDays(7));
        (await store.GetPendingQuarantinedAsync(IapProvider.GooglePlay, "tok-early")).Should().ContainSingle();
    }

    [Fact]
    public async Task SandboxAdapter_SupportsPartialRefund_AndWebhookDeduplicatorBlocksReplays()
    {
        var adapter = new SandboxPaymentAdapter();
        var refund = await adapter.InitiateRefundAsync(new PaymentRefundRequest("ord-1", "gw-tx-1", 12.50m, "USD", "partial"));
        refund.Succeeded.Should().BeTrue();
        refund.RefundedAmount.Should().Be(12.50m);

        var inbox = new WebhookInboxDeduplicator();
        (await inbox.TryClaimAsync("sandbox", "evt-1")).Should().BeTrue();
        (await inbox.TryClaimAsync("sandbox", "evt-1")).Should().BeFalse();

        // Striped account write gate serializes concurrent mutations per key
        var gate = new StripedAccountWriteGate(stripeCount: 16);
        var active = 0;
        var maxConcurrent = 0;
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => gate.ExecuteAsync("acct-1", async () =>
        {
            var cur = Interlocked.Increment(ref active);
            maxConcurrent = Math.Max(maxConcurrent, cur);
            await Task.Delay(5);
            Interlocked.Decrement(ref active);
        })));
        maxConcurrent.Should().Be(1);
    }
}
