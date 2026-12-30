using DucDang.Platform.Hosting.RateLimiting;

namespace DucDang.Platform.Hosting.Tests.RateLimiting;

/// <summary>
/// Verifies distributed Redis rate limiting degrades fail-safely to local per-replica buckets during Redis outages
/// and enforces strict fail-closed denial when explicitly opted into.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class RedisFailSafeRateLimiterTests
{
    [Fact]
    public async Task RedisOutage_DegradesToLocalPerReplicaLimiter_AndRecovers()
    {
        var failRedis = true;
        var store = new FailSafeDistributedRateLimiterStore(
            distributedCheck: (_, _, _, _) => failRedis
                ? Task.FromException<bool>(new TimeoutException("Redis timed out"))
                : Task.FromResult(true));

        // Fail-safe allows up to permitLimit locally and rejects bursts above it
        (await store.TryAcquireAsync("api", "user-1", permitLimit: 2, TimeSpan.FromMinutes(1))).Should().Be(RateLimitOutcome.AllowedLocalFallback);
        (await store.TryAcquireAsync("api", "user-1", permitLimit: 2, TimeSpan.FromMinutes(1))).Should().Be(RateLimitOutcome.AllowedLocalFallback);
        (await store.TryAcquireAsync("api", "user-1", permitLimit: 2, TimeSpan.FromMinutes(1))).Should().Be(RateLimitOutcome.Rejected);

        // Once Redis recovers, distributed check resumes cleanly
        failRedis = false;
        (await store.TryAcquireAsync("api", "user-1", permitLimit: 2, TimeSpan.FromMinutes(1))).Should().Be(RateLimitOutcome.AllowedDistributed);
    }

    [Fact]
    public async Task StrictPolicy_OnRedisOutage_FailsClosed()
    {
        var store = new FailSafeDistributedRateLimiterStore(
            distributedCheck: (_, _, _, _) => Task.FromException<bool>(new TimeoutException("Redis down")));

        var outcome = await store.TryAcquireAsync(
            "checkout",
            "user-2",
            permitLimit: 5,
            TimeSpan.FromMinutes(1),
            strictFailClosed: true);

        outcome.Should().Be(RateLimitOutcome.DependencyUnavailable);
    }
}
