using DucDang.Platform.Primitives.Application.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// Configuration source layered on top of <see cref="IConfigurationBuilder"/> to resolve whole-value
/// <c>env://</c> and <c>secret://</c> entries before <c>IOptions&lt;T&gt;</c> binding and <c>ValidateOnStart()</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelSecretConfigurationSource : IConfigurationSource
{
    private readonly IHostEnvironment _environment;
    private readonly KernelSecretOptions _options;

    /// <summary>Kernel Secret Configuration Source.</summary>
    /// <param name="environment">environment.</param>
    /// <param name="options">options.</param>
    public KernelSecretConfigurationSource(IHostEnvironment environment, KernelSecretOptions options)
    {
        _environment = environment;
        _options = options;
    }

    /// <summary>Build.</summary>
    /// <param name="builder">builder.</param>
    /// <returns>Operation result.</returns>
    public IConfigurationProvider Build(IConfigurationBuilder builder)
    {
        var underlyingSources = builder.Sources
            .Where(s => s is not KernelSecretConfigurationSource)
            .ToArray();

        var sources = new List<ISecretSource> { new EnvironmentSecretSource() };
        sources.AddRange(_options.AdditionalSources);

        var resolver = new KernelSecretResolver(sources, _environment, _options);
        return new KernelSecretConfigurationProvider(underlyingSources, resolver);
    }
}

/// <summary>
/// Resolves whole-value secret references from lower-precedence configuration providers.
/// Only keys whose winning value is an <c>env://</c> or <c>secret://</c> reference are materialized here,
/// preserving underlying <c>JsonConfigurationProvider</c> instances for startup guard inspection.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelSecretConfigurationProvider : ConfigurationProvider
{
    private readonly IReadOnlyList<IConfigurationSource> _underlyingSources;
    private readonly KernelSecretResolver _resolver;

    /// <summary>Kernel Secret Configuration Provider.</summary>
    /// <param name="underlyingSources">underlying Sources.</param>
    /// <param name="resolver">resolver.</param>
    public KernelSecretConfigurationProvider(
        IReadOnlyList<IConfigurationSource> underlyingSources,
        KernelSecretResolver resolver)
    {
        _underlyingSources = underlyingSources;
        _resolver = resolver;
    }

    /// <summary>Load.</summary>
    public override void Load()
    {
        var data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        if (_underlyingSources.Count == 0)
        {
            Data = data;
            return;
        }

        var innerBuilder = new ConfigurationBuilder();
        foreach (var source in _underlyingSources)
        {
            innerBuilder.Add(source);
        }

        using var innerRoot = innerBuilder.Build() as IConfigurationRoot as IDisposable;
        var root = (IConfigurationRoot)innerRoot!;

        foreach (var kvp in root.AsEnumerable())
        {
            if (kvp.Value is null
                || kvp.Key.EndsWith("SecretRef", StringComparison.OrdinalIgnoreCase)
                || !KernelSecretResolver.IsSecretReference(kvp.Value))
            {
                continue;
            }

            data[kvp.Key] = _resolver.Resolve(kvp.Value, kvp.Key);
        }

        Data = data;
    }
}
