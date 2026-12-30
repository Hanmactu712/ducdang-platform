using DucDang.Platform.Primitives.Application.Admin;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// Registration helpers wiring the runtime non-secret configuration provider, baseline snapshot,
/// startup hydrator, and mutation service into .NET configuration and DI.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class RuntimeConfigServiceExtensions
{
    /// <summary>Add Kernel Runtime Config Overrides.</summary>
    /// <param name="builder">builder.</param>
    /// <param name="provider">provider.</param>
    /// <returns>Operation result.</returns>
    public static IConfigurationBuilder AddKernelRuntimeConfigOverrides(
        this IConfigurationBuilder builder,
        out RuntimeConfigOverrideProvider provider)
    {
        ArgumentNullException.ThrowIfNull(builder);

        provider = new RuntimeConfigOverrideProvider();
        builder.Add(new RuntimeConfigOverrideSource(provider));
        return builder;
    }

    /// <summary>Add Kernel Runtime Config Infrastructure.</summary>
    /// <param name="services">services.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="provider">provider.</param>
    /// <param name="validationContext">validation Context.</param>
    /// <returns>Operation result.</returns>
    public static IServiceCollection AddKernelRuntimeConfigInfrastructure<TCatalog>(
        this IServiceCollection services,
        IConfiguration configuration,
        RuntimeConfigOverrideProvider provider,
        RuntimeConfigValidationContext? validationContext = null)
        where TCatalog : class, IRuntimeConfigCatalog
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(provider);

        services.TryAddSingleton(provider);
        services.TryAddSingleton<IRuntimeConfigCatalog, TCatalog>();
        services.TryAddSingleton(sp =>
            RuntimeConfigBaselineSnapshot.Capture(configuration, sp.GetRequiredService<IRuntimeConfigCatalog>()));
        services.TryAddSingleton(validationContext ?? new RuntimeConfigValidationContext());
        services.TryAddScoped<RuntimeConfigMutationService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, RuntimeConfigStartupHydrator>());
        return services;
    }
}
