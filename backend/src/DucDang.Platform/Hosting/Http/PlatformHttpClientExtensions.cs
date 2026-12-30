using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using DucDang.Platform.Hosting.Observability;
using Polly;
using Polly.Retry;
using Polly.Timeout;

namespace DucDang.Platform.Hosting.Http;

/// <summary>
/// Per-client outbound HTTP resilience options bound from <c>HttpClients:{ClientName}</c>.
/// </summary>
/// <remarks>
/// Configuration section: <c>HttpClients:{ClientName}</c>.
/// Retries apply strictly to idempotent HTTP methods (<c>GET</c>, <c>HEAD</c>, <c>OPTIONS</c>, <c>PUT</c>, <c>DELETE</c>).
/// </remarks>
public sealed class PlatformHttpClientOptions
{
    /// <summary>Configuration section prefix (<c>HttpClients</c>).</summary>
    public const string SectionName = "HttpClients";

    /// <summary>Optional base URI for the third-party HTTP endpoint.</summary>
    public string? BaseUrl { get; set; }

    /// <summary>Per-attempt timeout in seconds (default 15s).</summary>
    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>Maximum retry attempts for transient faults on idempotent methods (default 2).</summary>
    public int MaxRetries { get; set; } = 2;

    /// <summary>Base exponential backoff delay in milliseconds (default 200 ms).</summary>
    public int BaseDelayMs { get; set; } = 200;
}

/// <summary>
/// Registers typed outbound third-party HTTP clients with correlation propagation and Polly v8 resilience.
/// </summary>
/// <remarks>
/// Outbound HTTP is permitted strictly for external third-party integrations; inter-service HTTP calls are forbidden (Constitution VI.2, B7).
/// </remarks>
public static class PlatformHttpClientExtensions
{
    private static readonly HashSet<HttpMethod> s_idempotentMethods =
    [
        HttpMethod.Get, HttpMethod.Head, HttpMethod.Options, HttpMethod.Put, HttpMethod.Delete
    ];

    /// <summary>Registers a named resilient HTTP client using Polly v8 per-call timeout and idempotent retries.</summary>
    /// <param name="services">Service collection.</param>
    /// <param name="clientName">Logical client name.</param>
    /// <param name="configuration">Application configuration root.</param>
    /// <param name="configureClient">Optional <see cref="HttpClient"/> customization delegate.</param>
    /// <returns>The <see cref="IHttpClientBuilder"/> for further configuration.</returns>
    public static IHttpClientBuilder AddPlatformHttpClient(
        this IServiceCollection services,
        string clientName,
        IConfiguration configuration,
        Action<HttpClient>? configureClient = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientName);
        ArgumentNullException.ThrowIfNull(configuration);

        var opts = new PlatformHttpClientOptions();
        configuration.GetSection($"{PlatformHttpClientOptions.SectionName}:{clientName}").Bind(opts);
        services.AddOptions<PlatformHttpClientOptions>(clientName)
            .Bind(configuration.GetSection($"{PlatformHttpClientOptions.SectionName}:{clientName}"));

        return services.AddHttpClient(clientName, client =>
        {
            if (!string.IsNullOrWhiteSpace(opts.BaseUrl))
            {
                client.BaseAddress = new Uri(opts.BaseUrl);
            }

            client.Timeout = Timeout.InfiniteTimeSpan;
            configureClient?.Invoke(client);
        }).AddHttpMessageHandler(() => new PlatformResilienceDelegatingHandler(clientName, opts));
    }

    /// <summary>Creates a standalone resilient <see cref="HttpMessageInvoker"/> for deterministic handler testing.</summary>
    /// <param name="clientName">Logical client name.</param>
    /// <param name="options">Resilience policy options.</param>
    /// <param name="innerHandler">Inner message handler.</param>
    /// <returns>Configured <see cref="HttpMessageInvoker"/>.</returns>
    public static HttpMessageInvoker CreateResilientInvoker(
        string clientName,
        PlatformHttpClientOptions options,
        HttpMessageHandler innerHandler)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(innerHandler);
        var delegating = new PlatformResilienceDelegatingHandler(clientName, options)
        {
            InnerHandler = innerHandler
        };
        return new HttpMessageInvoker(delegating);
    }

    private sealed class PlatformResilienceDelegatingHandler : DelegatingHandler
    {
        private readonly string _clientName;
        private readonly ResiliencePipeline<HttpResponseMessage> _retryPipeline;
        private readonly ResiliencePipeline<HttpResponseMessage> _timeoutOnlyPipeline;

        public PlatformResilienceDelegatingHandler(string clientName, PlatformHttpClientOptions options)
        {
            _clientName = clientName;
            var timeout = TimeSpan.FromSeconds(Math.Max(1, options.TimeoutSeconds));
            _timeoutOnlyPipeline = new ResiliencePipelineBuilder<HttpResponseMessage>()
                .AddTimeout(timeout)
                .Build();

            var retryBuilder = new ResiliencePipelineBuilder<HttpResponseMessage>();
            if (options.MaxRetries > 0)
            {
                retryBuilder.AddRetry(new RetryStrategyOptions<HttpResponseMessage>
                {
                    MaxRetryAttempts = options.MaxRetries,
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true,
                    Delay = TimeSpan.FromMilliseconds(Math.Max(1, options.BaseDelayMs)),
                    ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                        .Handle<HttpRequestException>()
                        .Handle<TimeoutRejectedException>()
                        .HandleResult(r => r.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests or >= HttpStatusCode.InternalServerError)
                });
            }

            retryBuilder.AddTimeout(timeout);
            _retryPipeline = retryBuilder.Build();
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var correlationId = CorrelationContext.CurrentId;
            if (!string.IsNullOrWhiteSpace(correlationId) && !request.Headers.Contains(CorrelationContext.HeaderName))
            {
                request.Headers.TryAddWithoutValidation(CorrelationContext.HeaderName, correlationId);
            }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var pipeline = s_idempotentMethods.Contains(request.Method) ? _retryPipeline : _timeoutOnlyPipeline;
            var response = await pipeline.ExecuteAsync(
                async ct => await base.SendAsync(request, ct).ConfigureAwait(false),
                cancellationToken).ConfigureAwait(false);
            sw.Stop();
            PlatformTelemetryMeters.RecordOutboundHttp(_clientName, request.Method.Method, (int)response.StatusCode, sw.Elapsed.TotalMilliseconds);
            return response;
        }
    }
}
