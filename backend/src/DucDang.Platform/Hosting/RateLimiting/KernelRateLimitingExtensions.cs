using DucDang.Platform.Hosting.Common;
using System.Diagnostics;
using System.Globalization;
using System.Threading.RateLimiting;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Primitives.Common;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Hosting.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.RateLimiting;

/// <summary>
/// Fluent builder for registering custom and chained rate-limit policies alongside config-driven policies.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelRateLimitingBuilder
{
    internal sealed record CustomPolicyMetadata(string? ErrorCodeOverride, string? LegacyCodeAlias, bool ApplyToInternalCallers);

    internal List<(string Name, Func<HttpContext, RateLimitPartition<string>> Partitioner, CustomPolicyMetadata Meta)> SinglePolicies { get; } = [];
    internal List<(string Name, Func<HttpContext, IReadOnlyList<RateLimitPartition<string>>> Partitioner, CustomPolicyMetadata Meta)> ChainedPolicies { get; } = [];
    internal Dictionary<string, CustomPolicyMetadata> PolicyMetadata { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Registers a chained composite rate-limit policy (e.g. Identity User + IP limiters).</summary>
    public KernelRateLimitingBuilder AddChainedPolicy(
        string policyName,
        Func<HttpContext, IReadOnlyList<RateLimitPartition<string>>> partitioner,
        string? errorCodeOverride = null,
        string? legacyCodeAlias = null,
        bool applyToInternalCallers = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        ArgumentNullException.ThrowIfNull(partitioner);

        var meta = new CustomPolicyMetadata(errorCodeOverride, legacyCodeAlias, applyToInternalCallers);
        ChainedPolicies.Add((policyName, partitioner, meta));
        PolicyMetadata[policyName] = meta;
        return this;
    }

    /// <summary>Registers a custom single-partition rate-limit policy (e.g. Ledger <c>{ip}:{provider}</c>).</summary>
    public KernelRateLimitingBuilder AddCustomPartitionPolicy(
        string policyName,
        Func<HttpContext, RateLimitPartition<string>> partitioner,
        string? errorCodeOverride = null,
        string? legacyCodeAlias = null,
        bool applyToInternalCallers = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        ArgumentNullException.ThrowIfNull(partitioner);

        var meta = new CustomPolicyMetadata(errorCodeOverride, legacyCodeAlias, applyToInternalCallers);
        SinglePolicies.Add((policyName, partitioner, meta));
        PolicyMetadata[policyName] = meta;
        return this;
    }
}

/// <summary>
/// Registers Kernel in-process rate limiting with platform defaults, verified internal-route exemption,
/// custom/chained partition policies, and uniform RFC 7807 <c>429</c> responses with <c>Retry-After</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelRateLimitingExtensions
{
    private const string PolicyNameItemKey = "__KernelRateLimitPolicyName";

    /// <summary>Add Kernel Rate Limiting.</summary>
    /// <param name="services">services.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="configure">configure.</param>
    /// <returns>Operation result.</returns>
    public static IServiceCollection AddKernelRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<KernelRateLimitingBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<KernelRateLimitingOptions>()
            .Bind(configuration.GetSection(KernelRateLimitingOptions.SectionName))
            .ValidateOnStart();
        services.TryAddSingleton<IValidateOptions<KernelRateLimitingOptions>, KernelRateLimitingOptionsValidator>();

        var customBuilder = new KernelRateLimitingBuilder();
        configure?.Invoke(customBuilder);

        var initialOptions = new KernelRateLimitingOptions();
        configuration.GetSection(KernelRateLimitingOptions.SectionName).Bind(initialOptions);

        services.TryAddSingleton(sp => new KernelRateLimitGenerationState(
            sp.GetService<IOptionsMonitor<KernelRateLimitingOptions>>()));

        services.AddRateLimiter(limiterOptions =>
        {
            limiterOptions.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            limiterOptions.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                var path = httpContext.Request.Path.Value ?? "/";
                if (path.StartsWith("/health/", StringComparison.OrdinalIgnoreCase))
                {
                    return RateLimitPartition.GetNoLimiter("health");
                }

                var endpoint = httpContext.GetEndpoint();
                var identity = httpContext.RequestServices.GetService<ICurrentIdentity>();

                // If endpoint has an explicit named rate-limit policy, let that policy govern (don't double-count in GlobalLimiter).
                if (endpoint?.Metadata.GetMetadata<EnableRateLimitingAttribute>() is not null)
                {
                    return RateLimitPartition.GetNoLimiter("named-policy-delegated");
                }

                httpContext.Items[PolicyNameItemKey] = "default";
                var partitionKey = ResolvePartitionKey(httpContext, identity);
                var opts = httpContext.RequestServices.GetService<IOptionsMonitor<KernelRateLimitingOptions>>()?.CurrentValue
                    ?? initialOptions;

                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = opts.DefaultPermitLimit,
                    Window = TimeSpan.FromSeconds(opts.DefaultWindowSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });

            foreach (var (policyName, policyOpts) in initialOptions.Policies)
            {
                limiterOptions.AddPolicy(policyName, httpContext =>
                {
                    var liveOpts = httpContext.RequestServices.GetService<IOptionsMonitor<KernelRateLimitingOptions>>()?.CurrentValue;
                    var effectivePolicy = liveOpts is not null && liveOpts.Policies.TryGetValue(policyName, out var updated)
                        ? updated
                        : policyOpts;

                    var identity = httpContext.RequestServices.GetService<ICurrentIdentity>();

                    var generation = httpContext.RequestServices.GetService<KernelRateLimitGenerationState>()?.Generation ?? 0;
                    httpContext.Items[PolicyNameItemKey] = policyName;
                    var policyStamp = $"{effectivePolicy.Algorithm}:{effectivePolicy.PermitLimit}:{effectivePolicy.WindowSeconds}";
                    var key = $"{policyName}:g{generation}:{policyStamp}:{ResolvePartitionKey(httpContext, identity)}";

                    var customStore = httpContext.RequestServices.GetService<IRateLimiterPartitionStore>();
                    if (customStore is not null)
                    {
                        return customStore.GetPartition(policyName, key, effectivePolicy, httpContext);
                    }

                    return CreateConfiguredPartition(key, effectivePolicy);
                });
            }

            foreach (var (name, partitioner, meta) in customBuilder.SinglePolicies)
            {
                limiterOptions.AddPolicy(name, httpContext =>
                {
                    httpContext.Items[PolicyNameItemKey] = name;
                    return partitioner(httpContext);
                });
            }

            foreach (var (name, partitioner, _) in customBuilder.ChainedPolicies)
            {
                limiterOptions.AddPolicy(name, new ChainedKernelRateLimiterPolicy(name, partitioner));
            }

            limiterOptions.OnRejected = async (context, cancellationToken) =>
            {
                var httpContext = context.HttpContext;
                var opts = httpContext.RequestServices.GetService<IOptionsMonitor<KernelRateLimitingOptions>>()?.CurrentValue
                    ?? initialOptions;

                var policyName = httpContext.Items.TryGetValue(PolicyNameItemKey, out var rawPolicy) && rawPolicy is string pName
                    ? pName
                    : "default";

                var (errorCode, legacyAlias) = ResolveErrorCodes(policyName, opts, customBuilder);

                var retrySeconds = Math.Max(1, opts.DefaultWindowSeconds);
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    retrySeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
                }

                httpContext.Response.Headers["Retry-After"] = retrySeconds.ToString(CultureInfo.InvariantCulture);

                var logger = httpContext.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("DucDang.Platform.RateLimiting");
                logger?.LogWarning(
                    "SecurityEvent=RateLimitExceeded Policy={PolicyName} ErrorCode={ErrorCode} CorrelationId={CorrelationId} Path={Path} RetryAfterSeconds={RetryAfterSeconds}",
                    policyName,
                    errorCode,
                    CorrelationContext.CurrentId ?? httpContext.TraceIdentifier,
                    httpContext.Request.Path.Value,
                    retrySeconds);

                PlatformTelemetryMeters.RecordRateLimitRejection(policyName, errorCode);

                await httpContext.WriteProblemDetailsAsync(
                    errorCode: errorCode,
                    detail: "Rate limit exceeded. Please retry later.",
                    statusCode: StatusCodes.Status429TooManyRequests,
                    legacyCodeAlias: legacyAlias,
                    cancellationToken: cancellationToken);
            };
        });

        return services;
    }

    private static (string ErrorCode, string? LegacyAlias) ResolveErrorCodes(
        string policyName,
        KernelRateLimitingOptions opts,
        KernelRateLimitingBuilder customBuilder)
    {
        if (customBuilder.PolicyMetadata.TryGetValue(policyName, out var customMeta))
        {
            return (
                string.IsNullOrWhiteSpace(customMeta.ErrorCodeOverride) ? opts.DefaultErrorCode : customMeta.ErrorCodeOverride,
                customMeta.LegacyCodeAlias ?? opts.LegacyCodeAlias);
        }

        if (opts.Policies.TryGetValue(policyName, out var policyOpts))
        {
            return (
                string.IsNullOrWhiteSpace(policyOpts.ErrorCodeOverride) ? opts.DefaultErrorCode : policyOpts.ErrorCodeOverride,
                policyOpts.LegacyCodeAlias ?? opts.LegacyCodeAlias);
        }

        return (opts.DefaultErrorCode, opts.LegacyCodeAlias);
    }

    /// <summary>Resolve Partition Key.</summary>
    /// <param name="context">context.</param>
    /// <param name="identity">identity.</param>
    /// <returns>Operation result.</returns>
    public static string ResolvePartitionKey(HttpContext context, ICurrentIdentity? identity = null)
    {
        if (identity?.IsAuthenticated == true && identity.UserId is Guid userId && userId != Guid.Empty)
        {
            return $"user:{userId}";
        }

        var principal = context.User;
        var claimVal = principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            ?? principal?.FindFirst("user_id")?.Value
            ?? principal?.FindFirst("sub")?.Value;
        if (!string.IsNullOrWhiteSpace(claimVal))
        {
            return $"user:{claimVal}";
        }

        var ip = context.Connection.RemoteIpAddress?.ToString();
        return string.IsNullOrWhiteSpace(ip) ? "anon:shared" : $"ip:{ip}";
    }

    private static RateLimitPartition<string> CreateConfiguredPartition(string key, KernelRateLimitPolicyOptions opts)
    {
        return opts.Algorithm switch
        {
            KernelRateLimitAlgorithm.SlidingWindow => RateLimitPartition.GetSlidingWindowLimiter(key, _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = opts.PermitLimit,
                Window = TimeSpan.FromSeconds(opts.WindowSeconds),
                SegmentsPerWindow = Math.Max(1, opts.SegmentsPerWindow),
                QueueLimit = opts.QueueLimit,
                AutoReplenishment = true
            }),
            KernelRateLimitAlgorithm.TokenBucket => RateLimitPartition.GetTokenBucketLimiter(key, _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = opts.PermitLimit,
                TokensPerPeriod = Math.Max(1, opts.TokensPerPeriod),
                ReplenishmentPeriod = TimeSpan.FromSeconds(Math.Max(1, opts.ReplenishmentPeriodSeconds)),
                QueueLimit = opts.QueueLimit,
                AutoReplenishment = true
            }),
            KernelRateLimitAlgorithm.Concurrency => RateLimitPartition.GetConcurrencyLimiter(key, _ => new ConcurrencyLimiterOptions
            {
                PermitLimit = opts.PermitLimit,
                QueueLimit = opts.QueueLimit
            }),
            _ => RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = opts.PermitLimit,
                Window = TimeSpan.FromSeconds(opts.WindowSeconds),
                QueueLimit = opts.QueueLimit,
                AutoReplenishment = true
            })
        };
    }

    private sealed class ChainedKernelRateLimiterPolicy(
        string policyName,
        Func<HttpContext, IReadOnlyList<RateLimitPartition<string>>> partitioner) : IRateLimiterPolicy<string>, IDisposable
    {
        private const int MaxCachedStageLimiters = 10_000;
        private static readonly TimeSpan StageLimiterSlidingExpiration = TimeSpan.FromMinutes(30);

        private readonly MemoryCache _stageLimiters = new(new MemoryCacheOptions
        {
            SizeLimit = MaxCachedStageLimiters
        });

        public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected => null;

        public RateLimitPartition<string> GetPartition(HttpContext httpContext)
        {
            httpContext.Items[PolicyNameItemKey] = policyName;
            var partitions = partitioner(httpContext);
            if (partitions.Count == 0)
            {
                return RateLimitPartition.GetNoLimiter("empty-chain");
            }

            if (partitions.Count == 1)
            {
                return partitions[0];
            }

            var stageEntries = new StageLimiterHolder[partitions.Count];
            for (var i = 0; i < partitions.Count; i++)
            {
                var p = partitions[i];
                var stageKey = $"{policyName}:stage{i}:{p.PartitionKey}";
                stageEntries[i] = AcquireLiveStageEntry(stageKey, p);
            }

            var compositeKey = $"{policyName}:{string.Join('|', partitions.Select(p => p.PartitionKey))}";
            return RateLimitPartition.Get(compositeKey, _ => new CompositeChainedRateLimiter(stageEntries));
        }

        private StageLimiterHolder AcquireLiveStageEntry(string stageKey, RateLimitPartition<string> partition)
        {
            for (var attempt = 0; attempt < 3; attempt++)
            {
                var holder = _stageLimiters.GetOrCreate(stageKey, entry =>
                {
                    entry.SetSize(1);
                    entry.SetSlidingExpiration(StageLimiterSlidingExpiration);
                    var created = new StageLimiterHolder(partition.Factory(partition.PartitionKey));
                    entry.RegisterPostEvictionCallback((_, value, _, _) =>
                    {
                        if (value is StageLimiterHolder evicted)
                        {
                            evicted.MarkEvictedAndTryDispose();
                        }
                    });
                    return created;
                })!;

                if (holder.TryAddRef())
                {
                    return holder;
                }

                _stageLimiters.Remove(stageKey);
            }

            // Uncached fallback holder owned directly by the returned CompositeChainedRateLimiter.
            var direct = new StageLimiterHolder(partition.Factory(partition.PartitionKey));
            direct.TryAddRef();
            direct.MarkEvictedAndTryDispose();
            return direct;
        }

        public void Dispose() => _stageLimiters.Dispose();
    }

    private sealed class KernelRateLimitGenerationState : IDisposable
    {
        private readonly IDisposable? _changeSubscription;
        private int _generation;

        public KernelRateLimitGenerationState(IOptionsMonitor<KernelRateLimitingOptions>? monitor)
        {
            _changeSubscription = monitor?.OnChange((_, _) => Interlocked.Increment(ref _generation));
        }

        public int Generation => Volatile.Read(ref _generation);

        public void Dispose() => _changeSubscription?.Dispose();
    }
}

internal sealed class StageLimiterHolder(RateLimiter limiter)
{
    private readonly Lock _gate = new();
    private int _refCount;
    private bool _evicted;
    private bool _disposed;

    public RateLimiter Limiter => limiter;

    public bool TryAddRef()
    {
        lock (_gate)
        {
            if (_disposed || _evicted)
            {
                return false;
            }

            _refCount++;
            return true;
        }
    }

    public void ReleaseRef()
    {
        var shouldDispose = false;
        lock (_gate)
        {
            if (_refCount > 0)
            {
                _refCount--;
            }

            if (_evicted && _refCount == 0 && !_disposed)
            {
                _disposed = true;
                shouldDispose = true;
            }
        }

        if (shouldDispose)
        {
            limiter.Dispose();
        }
    }

    public void MarkEvictedAndTryDispose()
    {
        var shouldDispose = false;
        lock (_gate)
        {
            _evicted = true;
            if (_refCount == 0 && !_disposed)
            {
                _disposed = true;
                shouldDispose = true;
            }
        }

        if (shouldDispose)
        {
            limiter.Dispose();
        }
    }
}

internal sealed class CompositeChainedRateLimiter : RateLimiter
{
    private readonly StageLimiterHolder[]? _stageHolders;
    private readonly RateLimiter[] _stageLimiters;
    private long _lastActivityTicks = Stopwatch.GetTimestamp();

    public CompositeChainedRateLimiter(RateLimiter[] stageLimiters)
    {
        ArgumentNullException.ThrowIfNull(stageLimiters);
        _stageLimiters = stageLimiters;
    }

    internal CompositeChainedRateLimiter(StageLimiterHolder[] stageHolders)
    {
        ArgumentNullException.ThrowIfNull(stageHolders);
        _stageHolders = stageHolders;
        _stageLimiters = stageHolders.Select(static h => h.Limiter).ToArray();
    }

    public override TimeSpan? IdleDuration
    {
        get
        {
            TimeSpan? minStageIdle = null;
            foreach (var limiter in _stageLimiters)
            {
                try
                {
                    var stageIdle = limiter.IdleDuration;
                    if (stageIdle.HasValue && (!minStageIdle.HasValue || stageIdle.Value < minStageIdle.Value))
                    {
                        minStageIdle = stageIdle.Value;
                    }
                }
                catch (ObjectDisposedException)
                {
                    // Stage limiter disposed externally; treat as idle.
                }
            }

            return minStageIdle ?? Stopwatch.GetElapsedTime(Volatile.Read(ref _lastActivityTicks));
        }
    }

    public override RateLimiterStatistics? GetStatistics() => null;

    protected override RateLimitLease AttemptAcquireCore(int permitCount)
    {
        Volatile.Write(ref _lastActivityTicks, Stopwatch.GetTimestamp());
        var acquired = new List<RateLimitLease>(_stageLimiters.Length);
        foreach (var limiter in _stageLimiters)
        {
            RateLimitLease lease;
            try
            {
                lease = limiter.AttemptAcquire(permitCount);
            }
            catch (ObjectDisposedException)
            {
                continue;
            }

            if (!lease.IsAcquired)
            {
                foreach (var prev in acquired)
                {
                    prev.Dispose();
                }

                return lease;
            }

            acquired.Add(lease);
        }

        return new CompositeRateLimitLease(acquired);
    }

    protected override async ValueTask<RateLimitLease> AcquireAsyncCore(int permitCount, CancellationToken cancellationToken)
    {
        Volatile.Write(ref _lastActivityTicks, Stopwatch.GetTimestamp());
        var acquired = new List<RateLimitLease>(_stageLimiters.Length);
        foreach (var limiter in _stageLimiters)
        {
            RateLimitLease lease;
            try
            {
                lease = await limiter.AcquireAsync(permitCount, cancellationToken).ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                continue;
            }

            if (!lease.IsAcquired)
            {
                foreach (var prev in acquired)
                {
                    prev.Dispose();
                }

                return lease;
            }

            acquired.Add(lease);
        }

        return new CompositeRateLimitLease(acquired);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _stageHolders is not null)
        {
            foreach (var holder in _stageHolders)
            {
                holder.ReleaseRef();
            }
        }

        base.Dispose(disposing);
    }

    private sealed class CompositeRateLimitLease(List<RateLimitLease> leases) : RateLimitLease
    {
        public override bool IsAcquired => true;

        public override IEnumerable<string> MetadataNames =>
            leases.SelectMany(l => l.MetadataNames).Distinct();

        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            foreach (var lease in leases)
            {
                if (lease.TryGetMetadata(metadataName, out metadata))
                {
                    return true;
                }
            }

            metadata = null;
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (!disposing)
            {
                return;
            }

            foreach (var lease in leases)
            {
                lease.Dispose();
            }
        }
    }
}
