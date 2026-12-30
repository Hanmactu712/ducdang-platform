using DucDang.Platform.Primitives.Application.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// Holds service-registered secret configuration keys checked by <see cref="KernelSecretFileSourceGuard"/>.
/// </summary>
public sealed class KernelRegisteredSecretKeySet
{
    /// <summary>Keys.</summary>
    public HashSet<string> Keys { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Configuration and secret-resolution extension methods for <see cref="IConfigurationBuilder"/> and <see cref="IServiceCollection"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelConfigurationExtensions
{
    /// <summary>
    /// Adds whole-value <c>env://</c> and <c>secret://</c> resolution on top of existing configuration sources.
    /// </summary>
    public static IConfigurationBuilder AddKernelSecretResolution(
        this IConfigurationBuilder builder,
        IHostEnvironment environment,
        Action<KernelSecretOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(environment);

        var options = new KernelSecretOptions();
        configure?.Invoke(options);

        // Remove any prior KernelSecretConfigurationSource so this instance stays highest-precedence.
        for (var i = builder.Sources.Count - 1; i >= 0; i--)
        {
            if (builder.Sources[i] is KernelSecretConfigurationSource)
            {
                builder.Sources.RemoveAt(i);
            }
        }

        builder.Add(new KernelSecretConfigurationSource(environment, options));
        return builder;
    }

    /// <summary>
    /// Registers <see cref="EnvironmentSecretSource"/> and <see cref="IKernelSecretResolver"/> in DI.
    /// </summary>
    public static IServiceCollection AddKernelSecretResolver(
        this IServiceCollection services,
        Action<KernelSecretOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = new KernelSecretOptions();
        configure?.Invoke(options);

        services.TryAddSingleton(options);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ISecretSource, EnvironmentSecretSource>());
        foreach (var additional in options.AdditionalSources)
        {
            services.AddSingleton<ISecretSource>(additional);
        }

        services.TryAddSingleton<IKernelSecretResolver, KernelSecretResolver>();
        services.TryAddSingleton<KernelRegisteredSecretKeySet>();
        return services;
    }

    /// <summary>
    /// Registers a custom <see cref="ISecretSource"/> extension implementation in DI.
    /// </summary>
    public static IServiceCollection AddKernelSecretSource<TSource>(this IServiceCollection services)
        where TSource : class, ISecretSource
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ISecretSource, TSource>());
        services.TryAddSingleton<IKernelSecretResolver, KernelSecretResolver>();
        return services;
    }

    /// <summary>
    /// Registers additional configuration keys that must never hold literal secret values in JSON files outside Development/test.
    /// </summary>
    public static IServiceCollection RegisterSecretKeys(this IServiceCollection services, params string[] keys)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(keys);

        var existingDescriptor = services.LastOrDefault(d =>
            d.ServiceType == typeof(KernelRegisteredSecretKeySet)
            && d.ImplementationInstance is KernelRegisteredSecretKeySet);
        var holder = existingDescriptor?.ImplementationInstance as KernelRegisteredSecretKeySet
            ?? new KernelRegisteredSecretKeySet();

        foreach (var key in keys)
        {
            if (!string.IsNullOrWhiteSpace(key))
            {
                holder.Keys.Add(key);
            }
        }

        if (existingDescriptor is null)
        {
            services.AddSingleton(holder);
        }

        return services;
    }
}
