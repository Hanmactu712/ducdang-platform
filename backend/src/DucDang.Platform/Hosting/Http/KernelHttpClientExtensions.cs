using DucDang.Platform.Hosting.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Http;

/// <summary>
/// Registers typed outbound HTTP clients with correlation propagation and per-client Polly v8 resilience.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelHttpClientExtensions
{
    /// <summary>Add Kernel Http Client.</summary>
    /// <param name="services">services.</param>
    /// <param name="clientName">client Name.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="configureClient">configure Client.</param>
    /// <returns>Operation result.</returns>
    public static IHttpClientBuilder AddKernelHttpClient<TClient, TImplementation>(
        this IServiceCollection services,
        string clientName,
        IConfiguration configuration,
        Action<HttpClient>? configureClient = null)
        where TClient : class
        where TImplementation : class, TClient
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientName);
        ArgumentNullException.ThrowIfNull(configuration);

        RegisterHttpClientInfrastructure(services, clientName, configuration);

        return AttachResilienceHandlers(
            services.AddHttpClient<TClient, TImplementation>(clientName, (sp, httpClient) =>
                ConfigureHttpClient(sp, clientName, httpClient, configureClient)));
    }

    /// <summary>Add Kernel Http Client.</summary>
    /// <param name="services">services.</param>
    /// <param name="clientName">client Name.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="configureClient">configure Client.</param>
    /// <returns>Operation result.</returns>
    public static IHttpClientBuilder AddKernelHttpClient(
        this IServiceCollection services,
        string clientName,
        IConfiguration configuration,
        Action<HttpClient>? configureClient = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientName);
        ArgumentNullException.ThrowIfNull(configuration);

        RegisterHttpClientInfrastructure(services, clientName, configuration);

        return AttachResilienceHandlers(
            services.AddHttpClient(clientName, (sp, httpClient) =>
                ConfigureHttpClient(sp, clientName, httpClient, configureClient)));
    }

    private static void RegisterHttpClientInfrastructure(
        IServiceCollection services,
        string clientName,
        IConfiguration configuration)
    {
        services.AddOptions<KernelHttpClientOptions>(clientName)
            .Bind(configuration.GetSection($"{KernelHttpClientOptions.SectionName}:{clientName}"))
            .ValidateOnStart();

        services.TryAddSingleton<IValidateOptions<KernelHttpClientOptions>>(sp =>
            new KernelHttpClientOptionsValidator(
                sp.GetService<IHostEnvironment>()));

        services.TryAddSingleton<KernelResiliencePipelineRegistry>();
        services.TryAddTransient<KernelCorrelationHttpHandler>();
    }

    private static void ConfigureHttpClient(
        IServiceProvider sp,
        string clientName,
        HttpClient httpClient,
        Action<HttpClient>? configureClient)
    {
        var opts = sp.GetRequiredService<IOptionsMonitor<KernelHttpClientOptions>>().Get(clientName);
        if (!string.IsNullOrWhiteSpace(opts.BaseUrl))
        {
            httpClient.BaseAddress = new Uri(opts.BaseUrl);
        }

        // Let KernelResilienceHttpHandler enforce per-client TimeoutSeconds and emit DownstreamTimeoutException
        httpClient.Timeout = Timeout.InfiniteTimeSpan;
        configureClient?.Invoke(httpClient);
    }

    private static IHttpClientBuilder AttachResilienceHandlers(IHttpClientBuilder builder) =>
        builder
            .AddHttpMessageHandler<KernelCorrelationHttpHandler>()
            .AddHttpMessageHandler(sp =>
            {
                var clientName = builder.Name;
                var optionsMonitor = sp.GetRequiredService<IOptionsMonitor<KernelHttpClientOptions>>();
                var logger = sp.GetService<ILogger<KernelResilienceHttpHandler>>();
                var registry = sp.GetRequiredService<KernelResiliencePipelineRegistry>();
                return new KernelResilienceHttpHandler(clientName, registry, optionsMonitor, logger);
            });
}

internal sealed class KernelResiliencePipelineRegistry : IDisposable
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Polly.ResiliencePipeline<HttpResponseMessage>> _pipelines =
        new(StringComparer.Ordinal);
    private readonly IDisposable? _changeSubscription;

    public KernelResiliencePipelineRegistry(IOptionsMonitor<KernelHttpClientOptions> optionsMonitor)
    {
        _changeSubscription = optionsMonitor.OnChange((updatedOptions, name) =>
        {
            _ = updatedOptions;
            if (string.IsNullOrWhiteSpace(name))
            {
                _pipelines.Clear();
            }
            else
            {
                _pipelines.TryRemove(name, out _);
            }
        });
    }

    public Polly.ResiliencePipeline<HttpResponseMessage> GetOrAdd(
        string clientName,
        KernelHttpClientOptions options,
        ILogger<KernelResilienceHttpHandler>? logger) =>
        _pipelines.GetOrAdd(clientName, _ => KernelResilienceHttpHandler.BuildPipeline(clientName, options, logger));

    public void Dispose() => _changeSubscription?.Dispose();
}
