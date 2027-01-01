using DucDang.Platform.Payments.Adapters;
using DucDang.Platform.Payments.Engines;
using DucDang.Platform.Payments.Iap;
using DucDang.Platform.Payments.Persistence;

namespace Sample.WriteHost.Payments;

/// <summary>
/// Configures <c>DucDang.Platform.Payments</c> sandbox gateway adapter, webhook deduplicator,
/// striped account write gate, and mobile IAP receipt binding service.
/// </summary>
public static class SamplePaymentsExtensions
{
    /// <summary>Registers payment gateway, webhook dedup, concurrency gate, and IAP services.</summary>
    public static IServiceCollection AddSamplePayments(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IPaymentGatewayAdapter, SandboxPaymentAdapter>();
        services.AddSingleton<WebhookInboxDeduplicator>();
        services.AddSingleton<StripedAccountWriteGate>(_ => new StripedAccountWriteGate(stripeCount: 32));
        services.AddSingleton<IIapReceiptStore, InMemoryIapReceiptStore>();
        services.AddSingleton<IapReceiptBindingService>();

        return services;
    }
}
