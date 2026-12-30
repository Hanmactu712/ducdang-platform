using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;

namespace DucDang.Platform.Hosting.RateLimiting;

/// <summary>
/// Extension point for supplying a distributed or custom <see cref="RateLimitPartition{TKey}"/> store
/// (e.g. Redis-backed rate limiting in future features) without modifying service endpoints.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IRateLimiterPartitionStore
{
    /// <summary>Creates a <see cref="RateLimitPartition{TKey}"/> for the given policy and HTTP context.</summary>
    RateLimitPartition<string> GetPartition(string policyName, string partitionKey, KernelRateLimitPolicyOptions policyOptions, HttpContext context);
}
