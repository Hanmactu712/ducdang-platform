using DucDang.Platform.Accounting.Vietnam.Fx;
using DucDang.Platform.Accounting.Vietnam.Options;
using DucDang.Platform.Accounting.Vietnam.Providers;
using DucDang.Platform.Primitives.Application.Admin;
using Microsoft.Extensions.Options;

namespace Sample.WriteHost.Accounting;

/// <summary>
/// Configures <c>DucDang.Platform.Accounting.Vietnam</c> options, runtime config validator,
/// FX rate provider, and sandbox e-invoice provider adapter.
/// </summary>
public static class SampleAccountingExtensions
{
    /// <summary>Registers Vietnam Decree 123/2020 &amp; 70/2025 e-invoicing and FX services.</summary>
    public static IServiceCollection AddSampleVietnamAccounting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<VietnamEInvoiceOptions>()
            .Bind(configuration.GetSection(VietnamEInvoiceOptions.SectionName));

        services.AddSingleton<IRuntimeConfigFieldValidator, VietnamEInvoiceRuntimeConfigValidator>();
        services.AddSingleton<IVietnamEInvoiceProvider, SandboxVietnamEInvoiceAdapter>();

        services.AddSingleton<IFxRateProvider>(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<VietnamEInvoiceOptions>>().Value;
            return new CachedBankTransferFxRateProvider(
                fallbackUsdToVndRate: opts.FallbackUsdToVndRate > 0m ? opts.FallbackUsdToVndRate : 25_500m,
                liveFetcher: (currency, _) => Task.FromResult(currency switch
                {
                    "USD" or "USDT" => 25_450m,
                    _ => 1m
                }));
        });

        return services;
    }
}
