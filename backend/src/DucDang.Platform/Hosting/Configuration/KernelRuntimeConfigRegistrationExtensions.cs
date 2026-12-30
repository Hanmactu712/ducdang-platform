using DucDang.Platform.Primitives.Application;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Domain;
using DucDang.Platform.Hosting.Exports;
using DucDang.Platform.Hosting.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// Domain-scoped DI registration extensions for runtime non-secret config overrides,
/// audit writers, and bounded export writers. All keyed registrations are isolated by
/// <c>serviceName</c> so Dual-Mode hosts running multiple domains never collide (BR-053-07).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelRuntimeConfigRegistrationExtensions
{
    /// <summary>Add Kernel Keyed Runtime Config Infrastructure.</summary>
    /// <param name="services">services.</param>
    /// <param name="serviceName">service Name.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="provider">provider.</param>
    /// <param name="validationContextFactory">validation Context Factory.</param>
    /// <param name="registerUnkeyedDefaults">register Unkeyed Defaults.</param>
    /// <returns>Operation result.</returns>
    public static IServiceCollection AddKernelKeyedRuntimeConfigInfrastructure<TCatalog>(
        this IServiceCollection services,
        string serviceName,
        IConfiguration configuration,
        RuntimeConfigOverrideProvider provider,
        Func<IServiceProvider, RuntimeConfigValidationContext>? validationContextFactory = null,
        bool registerUnkeyedDefaults = false)
        where TCatalog : class, IRuntimeConfigCatalog
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(provider);

        services.AddKeyedSingleton(serviceName, provider);
        services.AddKeyedSingleton<IRuntimeConfigCatalog, TCatalog>(serviceName);
        services.AddKeyedSingleton(serviceName, (sp, _) =>
            RuntimeConfigBaselineSnapshot.Capture(
                configuration,
                sp.GetRequiredKeyedService<IRuntimeConfigCatalog>(serviceName)));
        services.AddKeyedSingleton(serviceName, (sp, _) =>
            validationContextFactory is not null
                ? validationContextFactory(sp)
                : new RuntimeConfigValidationContext());

        services.AddKeyedScoped<BoundedAdminExportWriter>(serviceName, (sp, _) =>
        {
            var auditWriter = sp.GetKeyedService<IAdminAuditWriter>(serviceName)
                ?? sp.GetRequiredService<IAdminAuditWriter>();
            var timeProvider = sp.GetService<TimeProvider>() ?? TimeProvider.System;
            return new BoundedAdminExportWriter(auditWriter, timeProvider);
        });

        services.AddKeyedScoped<RuntimeConfigMutationService>(serviceName, (sp, _) =>
        {
            var svc = new RuntimeConfigMutationService(
                sp.GetRequiredKeyedService<IRuntimeConfigCatalog>(serviceName),
                sp.GetKeyedService<IRuntimeConfigOverrideStore>(serviceName)
                    ?? sp.GetRequiredService<IRuntimeConfigOverrideStore>(),
                sp.GetRequiredKeyedService<RuntimeConfigOverrideProvider>(serviceName),
                sp.GetRequiredKeyedService<RuntimeConfigBaselineSnapshot>(serviceName),
                sp.GetKeyedService<IAdminAuditWriter>(serviceName)
                    ?? sp.GetRequiredService<IAdminAuditWriter>(),
                sp.GetKeyedService<IRuntimeConfigInvalidationDispatcher>(serviceName)
                    ?? sp.GetRequiredService<IRuntimeConfigInvalidationDispatcher>(),
                sp.GetService<TimeProvider>() ?? TimeProvider.System,
                sp.GetRequiredService<ILogger<RuntimeConfigMutationService>>(),
                sp.GetService<IHostEnvironment>(),
                sp.GetKeyedService<RuntimeConfigValidationContext>(serviceName)
                    ?? sp.GetService<RuntimeConfigValidationContext>(),
                sp.GetKeyedServices<IRuntimeConfigFieldValidator>(serviceName)
                    .Concat(sp.GetServices<IRuntimeConfigFieldValidator>()),
                sp.GetKeyedServices<IServiceSecretKeyProvider>(serviceName)
                    .Concat(sp.GetServices<IServiceSecretKeyProvider>()),
                sp.GetKeyedServices<IRuntimeConfigReadSyncMessageFactory>(serviceName)
                    .Concat(sp.GetServices<IRuntimeConfigReadSyncMessageFactory>()),
                sp.GetService<IEventBus>());
            var factory = sp.GetService<Func<Guid, string, string, string?, long, DateTimeOffset, string, IIntegrationEvent>>();
            if (factory is not null)
            {
                svc.InvalidationEventFactory = (svcName, scope, sectionOrKey, version, occurredOnUtc, correlationId) =>
                    factory(Guid.NewGuid(), svcName, scope, sectionOrKey, version, occurredOnUtc, correlationId);
            }

            return svc;
        });

        if (registerUnkeyedDefaults)
        {
            // Preserve unkeyed registrations for single-domain hosts without clobbering existing registrations
            services.TryAddSingleton(provider);
            services.TryAddSingleton<IRuntimeConfigCatalog, TCatalog>();
            services.TryAddSingleton(sp =>
                RuntimeConfigBaselineSnapshot.Capture(configuration, sp.GetRequiredService<IRuntimeConfigCatalog>()));
            services.TryAddSingleton(sp =>
                validationContextFactory is not null
                    ? validationContextFactory(sp)
                    : new RuntimeConfigValidationContext());
            services.TryAddScoped<BoundedAdminExportWriter>();
            services.TryAddScoped<RuntimeConfigMutationService>();
        }

        services.AddSingleton<IHostedService>(sp =>
            new KeyedRuntimeConfigStartupHydrator(
                serviceName,
                sp,
                provider,
                configuration,
                sp.GetRequiredService<ILogger<RuntimeConfigStartupHydrator>>()));

        return services;
    }

    /// <summary>Add Kernel Ef Core Runtime Config.</summary>
    /// <param name="services">services.</param>
    /// <param name="serviceName">service Name.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="provider">provider.</param>
    /// <param name="validationContextFactory">validation Context Factory.</param>
    /// <param name="registerUnkeyedDefaults">register Unkeyed Defaults.</param>
    /// <returns>Operation result.</returns>
    public static IServiceCollection AddKernelEfCoreRuntimeConfig<TDbContext, TCatalog>(
        this IServiceCollection services,
        string serviceName,
        IConfiguration configuration,
        RuntimeConfigOverrideProvider provider,
        Func<IServiceProvider, RuntimeConfigValidationContext>? validationContextFactory = null,
        bool registerUnkeyedDefaults = true)
        where TDbContext : DbContext
        where TCatalog : class, IRuntimeConfigCatalog
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(provider);

        services.AddKeyedScoped<IAdminAuditWriter, EfCoreAdminAuditWriter<TDbContext>>(serviceName);
        services.AddKeyedScoped<IRuntimeConfigOverrideStore, EfCoreRuntimeConfigOverrideStore<TDbContext>>(serviceName);

        if (registerUnkeyedDefaults)
        {
            services.TryAddScoped<IAdminAuditWriter, EfCoreAdminAuditWriter<TDbContext>>();
            services.TryAddScoped<IRuntimeConfigOverrideStore, EfCoreRuntimeConfigOverrideStore<TDbContext>>();
        }

        return services.AddKernelKeyedRuntimeConfigInfrastructure<TCatalog>(
            serviceName,
            configuration,
            provider,
            validationContextFactory,
            registerUnkeyedDefaults);
    }

    private sealed class KeyedRuntimeConfigStartupHydrator(
        string serviceName,
        IServiceProvider services,
        RuntimeConfigOverrideProvider provider,
        IConfiguration configuration,
        ILogger<RuntimeConfigStartupHydrator> logger) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancellationToken)
        {
            if (configuration is IConfigurationBuilder cfgBuilder)
            {
                var sources = cfgBuilder.Sources.OfType<RuntimeConfigOverrideSource>().ToArray();
                foreach (var src in sources)
                {
                    if (cfgBuilder.Sources[^1] != src)
                    {
                        cfgBuilder.Sources.Remove(src);
                        cfgBuilder.Sources.Add(src);
                    }
                }
            }

            if (string.Equals(configuration["PLATFORM_CONTRACT_EXPORTER"], "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(configuration["SKIP_RUNTIME_CONFIG_HYDRATION"], "true", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            await using var scope = services.CreateAsyncScope();
            _ = scope.ServiceProvider.GetKeyedService<RuntimeConfigBaselineSnapshot>(serviceName);
            var store = scope.ServiceProvider.GetKeyedService<IRuntimeConfigOverrideStore>(serviceName)
                ?? scope.ServiceProvider.GetService<IRuntimeConfigOverrideStore>();
            if (store is null)
            {
                return;
            }

            var rows = await store.LoadAllAsync(cancellationToken).ConfigureAwait(false);
            var secretProviders = scope.ServiceProvider.GetKeyedServices<IServiceSecretKeyProvider>(serviceName)
                .Concat(scope.ServiceProvider.GetServices<IServiceSecretKeyProvider>());
            provider.ReloadFromOverrides(rows, secretProviders);
            logger.LogInformation(
                "Hydrated {OverrideCount} runtime configuration overrides for domain '{ServiceName}'.",
                rows.Count,
                serviceName);
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
