using System.Collections.Concurrent;
using DucDang.Platform.Hosting.Observability;

namespace DucDang.Platform.Hosting.RateLimiting;

/// <summary>
/// Decision emitted by <see cref="FailSafeDistributedRateLimiterStore"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum RateLimitOutcome
{
    /// <summary>Permitted by the shared distributed store.</summary>
    AllowedDistributed = 1,

    /// <summary>Permitted by fail-safe local per-replica fallback while distributed store is unavailable.</summary>
    AllowedLocalFallback = 2,

    /// <summary>Quota exceeded (HTTP 429).</summary>
    Rejected = 3,

    /// <summary>Strict fail-closed policy denied request because distributed store is unavailable (HTTP 503).</summary>
    DependencyUnavailable = 4
}

/// <summary>
/// Distributed rate-limiter partition store that degrades fail-safely to local per-replica fixed-window buckets
/// on Redis timeout/outage (never permitting unlimited bursts) with optional per-policy strict fail-closed override.
/// </summary>
/// <remarks>
/// Thread safety: concurrent dictionary + synchronized per-bucket counter updates safe for singleton lifetime.
/// </remarks>
public sealed class FailSafeDistributedRateLimiterStore
{
    private sealed class WindowBucket
    {
        public readonly object Gate = new();
        public DateTimeOffset WindowStartUtc;
        public int Count;
    }

    private readonly Func<string, string, int, TimeSpan, Task<bool>> _distributedCheck;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, WindowBucket> _localBuckets = new(StringComparer.Ordinal);

    /// <summary>Initializes the fail-safe store with a distributed check delegate and optional clock.</summary>
    /// <param name="distributedCheck">Async delegate checking the shared Redis counter.</param>
    /// <param name="timeProvider">Optional clock provider (defaults to <see cref="TimeProvider.System"/>).</param>
    public FailSafeDistributedRateLimiterStore(
        Func<string, string, int, TimeSpan, Task<bool>> distributedCheck,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(distributedCheck);
        _distributedCheck = distributedCheck;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Evaluates a rate-limit permit request against the distributed store with fail-safe local fallback.</summary>
    /// <param name="policyName">Logical policy name.</param>
    /// <param name="partitionKey">Scoped caller or IP partition key.</param>
    /// <param name="permitLimit">Maximum allowed requests per window.</param>
    /// <param name="window">Window duration.</param>
    /// <param name="strictFailClosed">When <see langword="true"/>, returns <see cref="RateLimitOutcome.DependencyUnavailable"/> during outages.</param>
    /// <returns>Rate-limit evaluation outcome.</returns>
    public async Task<RateLimitOutcome> TryAcquireAsync(
        string policyName,
        string partitionKey,
        int permitLimit,
        TimeSpan window,
        bool strictFailClosed = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        ArgumentException.ThrowIfNullOrWhiteSpace(partitionKey);

        try
        {
            var allowed = await _distributedCheck(policyName, partitionKey, permitLimit, window).ConfigureAwait(false);
            if (!allowed)
            {
                PlatformTelemetryMeters.RecordRateLimitRejection(policyName, "platform.rate_limit_exceeded");
                return RateLimitOutcome.Rejected;
            }

            return RateLimitOutcome.AllowedDistributed;
        }
        catch (Exception)
        {
            PlatformTelemetryMeters.RecordRateLimitDegraded(policyName);
            if (strictFailClosed)
            {
                return RateLimitOutcome.DependencyUnavailable;
            }

            var bucketKey = $"{policyName}:{partitionKey}";
            var bucket = _localBuckets.GetOrAdd(bucketKey, _ => new WindowBucket
            {
                WindowStartUtc = _timeProvider.GetUtcNow(),
                Count = 0
            });

            var now = _timeProvider.GetUtcNow();
            lock (bucket.Gate)
            {
                if (now - bucket.WindowStartUtc >= window)
                {
                    bucket.WindowStartUtc = now;
                    bucket.Count = 0;
                }

                if (bucket.Count >= permitLimit)
                {
                    PlatformTelemetryMeters.RecordRateLimitRejection(policyName, "platform.rate_limit_exceeded");
                    return RateLimitOutcome.Rejected;
                }

                bucket.Count++;
                return RateLimitOutcome.AllowedLocalFallback;
            }
        }
    }
}
