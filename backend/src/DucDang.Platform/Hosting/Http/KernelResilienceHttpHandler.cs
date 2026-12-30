using System.Diagnostics;
using System.Net;
using DucDang.Platform.Hosting.Observability;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;

namespace DucDang.Platform.Hosting.Http;

/// <summary>
/// Outbound <see cref="DelegatingHandler"/> executing per-client Polly v8 idempotency-aware retry,
/// circuit breaker, and attempt timeout (<c>Retry -&gt; CircuitBreaker -&gt; AttemptTimeout</c>),
/// translating Polly faults into <see cref="DownstreamCircuitOpenException"/> and <see cref="DownstreamTimeoutException"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelResilienceHttpHandler : DelegatingHandler
{
    private static readonly ResiliencePropertyKey<bool> s_isRetrySafeKey = new("Platform.IsRetrySafe");

    private readonly string _clientName;
    private readonly ResiliencePipeline<HttpResponseMessage>? _fixedPipeline;
    private readonly KernelResiliencePipelineRegistry? _pipelineRegistry;
    private readonly IOptionsMonitor<KernelHttpClientOptions>? _optionsMonitor;
    private readonly ILogger<KernelResilienceHttpHandler>? _logger;

    /// <summary>Kernel Resilience Http Handler.</summary>
    /// <param name="clientName">client Name.</param>
    /// <param name="options">options.</param>
    /// <param name="logger">logger.</param>
    public KernelResilienceHttpHandler(
        string clientName,
        KernelHttpClientOptions options,
        ILogger<KernelResilienceHttpHandler>? logger = null)
        : this(clientName, BuildPipeline(clientName, options, logger), logger)
    {
    }

    /// <summary>Kernel Resilience Http Handler.</summary>
    /// <param name="clientName">client Name.</param>
    /// <param name="pipeline">pipeline.</param>
    /// <param name="logger">logger.</param>
    public KernelResilienceHttpHandler(
        string clientName,
        ResiliencePipeline<HttpResponseMessage> pipeline,
        ILogger<KernelResilienceHttpHandler>? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientName);
        ArgumentNullException.ThrowIfNull(pipeline);

        _clientName = clientName;
        _fixedPipeline = pipeline;
        _logger = logger;
    }

    internal KernelResilienceHttpHandler(
        string clientName,
        KernelResiliencePipelineRegistry pipelineRegistry,
        IOptionsMonitor<KernelHttpClientOptions> optionsMonitor,
        ILogger<KernelResilienceHttpHandler>? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientName);
        ArgumentNullException.ThrowIfNull(pipelineRegistry);
        ArgumentNullException.ThrowIfNull(optionsMonitor);

        _clientName = clientName;
        _pipelineRegistry = pipelineRegistry;
        _optionsMonitor = optionsMonitor;
        _logger = logger;
    }

    /// <summary>Send Async.</summary>
    /// <param name="request">request.</param>
    /// <param name="cancellationToken">cancellation Token.</param>
    /// <returns>Operation result.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        var context = ResilienceContextPool.Shared.Get(cancellationToken);
        context.Properties.Set(s_isRetrySafeKey, IsRetrySafe(request));

        var pipeline = _fixedPipeline
            ?? _pipelineRegistry!.GetOrAdd(_clientName, _optionsMonitor!.Get(_clientName), _logger);

        try
        {
            var response = await pipeline.ExecuteAsync(
                async ctx => await base.SendAsync(request, ctx.CancellationToken).ConfigureAwait(false),
                context).ConfigureAwait(false);

            PlatformTelemetryMeters.RecordOutboundHttp(_clientName, request.Method.Method, (int)response.StatusCode, sw.Elapsed.TotalMilliseconds);
            return response;
        }
        catch (BrokenCircuitException ex)
        {
            PlatformTelemetryMeters.RecordOutboundHttp(_clientName, request.Method.Method, 503, sw.Elapsed.TotalMilliseconds);
            throw new DownstreamCircuitOpenException(_clientName, ex);
        }
        catch (TimeoutRejectedException ex)
        {
            PlatformTelemetryMeters.RecordOutboundHttp(_clientName, request.Method.Method, 504, sw.Elapsed.TotalMilliseconds);
            throw new DownstreamTimeoutException(_clientName, ex);
        }
        finally
        {
            ResilienceContextPool.Shared.Return(context);
        }
    }

    internal static bool IsRetrySafe(HttpRequestMessage request)
    {
        var method = request.Method;
        if (method == HttpMethod.Get
            || method == HttpMethod.Head
            || method == HttpMethod.Options
            || method == HttpMethod.Put
            || method == HttpMethod.Delete)
        {
            return true;
        }

        if (method == HttpMethod.Post || method == HttpMethod.Patch)
        {
            if (request.Headers.TryGetValues("Idempotency-Key", out var keyValues)
                && keyValues.Any(v => !string.IsNullOrWhiteSpace(v)))
            {
                return true;
            }

            if (request.Options.TryGetValue(KernelHttpResilienceOptions.IdempotentRequestOptionKey, out var isIdempotent)
                && isIdempotent)
            {
                return true;
            }
        }

        return false;
    }

    internal static ResiliencePipeline<HttpResponseMessage> BuildPipeline(
        string clientName,
        KernelHttpClientOptions opts,
        ILogger? logger)
    {
        var builder = new ResiliencePipelineBuilder<HttpResponseMessage>();

        // Authoritative order: Retry -> CircuitBreaker -> AttemptTimeout so attempt timeouts trigger retries & circuit trips.
        if (opts.MaxRetries > 0)
        {
            builder.AddRetry(new RetryStrategyOptions<HttpResponseMessage>
            {
                MaxRetryAttempts = opts.MaxRetries,
                Delay = TimeSpan.FromMilliseconds(opts.InitialBackoffMs),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = args =>
                {
                    if (!args.Context.Properties.TryGetValue(s_isRetrySafeKey, out var retrySafe) || !retrySafe)
                    {
                        return ValueTask.FromResult(false);
                    }

                    if (args.Outcome.Exception is HttpRequestException or TimeoutRejectedException)
                    {
                        return ValueTask.FromResult(true);
                    }

                    return ValueTask.FromResult(IsTransientStatus(args.Outcome.Result?.StatusCode));
                },
                OnRetry = args =>
                {
                    var discardedStatus = args.Outcome.Result?.StatusCode;
                    args.Outcome.Result?.Dispose();

                    logger?.LogWarning(
                        "Retrying outbound HTTP client '{ClientName}' attempt {Attempt} after {DelayMs}ms (Status={Status}).",
                        clientName,
                        args.AttemptNumber + 1,
                        args.RetryDelay.TotalMilliseconds,
                        discardedStatus);
                    return ValueTask.CompletedTask;
                }
            });
        }

        builder.AddCircuitBreaker(new CircuitBreakerStrategyOptions<HttpResponseMessage>
        {
            FailureRatio = opts.CircuitBreakerFailureRatio,
            MinimumThroughput = opts.CircuitBreakerMinimumThroughput,
            SamplingDuration = TimeSpan.FromSeconds(opts.CircuitBreakerSamplingDurationSeconds),
            BreakDuration = TimeSpan.FromSeconds(opts.CircuitBreakerBreakDurationSeconds),
            ShouldHandle = args =>
            {
                if (args.Outcome.Exception is HttpRequestException or TimeoutRejectedException)
                {
                    return ValueTask.FromResult(true);
                }

                return ValueTask.FromResult(IsTransientStatus(args.Outcome.Result?.StatusCode));
            }
        });

        builder.AddTimeout(new TimeoutStrategyOptions
        {
            Timeout = TimeSpan.FromSeconds(opts.TimeoutSeconds)
        });

        return builder.Build();
    }

    private static bool IsTransientStatus(HttpStatusCode? status) =>
        status is HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests
            or >= HttpStatusCode.InternalServerError;
}
