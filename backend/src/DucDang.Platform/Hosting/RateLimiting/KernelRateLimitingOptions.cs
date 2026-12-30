using DucDang.Platform.Primitives.Common;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.RateLimiting;

/// <summary>
/// Supported in-process rate limiting algorithms.
/// </summary>
public enum KernelRateLimitAlgorithm
{
    /// <summary>Fixed Window.</summary>
    FixedWindow = 0,
    /// <summary>Sliding Window.</summary>
    SlidingWindow = 1,
    /// <summary>Token Bucket.</summary>
    TokenBucket = 2,
    /// <summary>Concurrency.</summary>
    Concurrency = 3
}

/// <summary>
/// Per-policy rate limiting configuration.
/// </summary>
/// <remarks>
/// Bound under <c>RateLimiting:Policies</c> and validated on startup via <see cref="KernelRateLimitingOptionsValidator"/>.
/// </remarks>
public sealed class KernelRateLimitPolicyOptions
{
    /// <summary>Algorithm.</summary>
    public KernelRateLimitAlgorithm Algorithm { get; set; } = KernelRateLimitAlgorithm.FixedWindow;
    /// <summary>Permit Limit.</summary>
    public int PermitLimit { get; set; } = 60;
    /// <summary>Window Seconds.</summary>
    public int WindowSeconds { get; set; } = 60;
    /// <summary>Queue Limit.</summary>
    public int QueueLimit { get; set; }
    /// <summary>Segments Per Window.</summary>
    public int SegmentsPerWindow { get; set; } = 4;
    /// <summary>Tokens Per Period.</summary>
    public int TokensPerPeriod { get; set; } = 10;
    /// <summary>Replenishment Period Seconds.</summary>
    public int ReplenishmentPeriodSeconds { get; set; } = 1;
    /// <summary>Apply To Internal Callers.</summary>
    public bool ApplyToInternalCallers { get; set; }
    /// <summary>Error Code Override.</summary>
    public string? ErrorCodeOverride { get; set; }
    /// <summary>Legacy Code Alias.</summary>
    public string? LegacyCodeAlias { get; set; }
}

/// <summary>
/// Platform rate limiting configuration bound from the <c>"RateLimiting"</c> section.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelRateLimitingOptions
{
    /// <summary>Section Name constant.</summary>
    public const string SectionName = "RateLimiting";

    /// <summary>Default Permit Limit.</summary>
    public int DefaultPermitLimit { get; set; } = 100;
    /// <summary>Default Window Seconds.</summary>
    public int DefaultWindowSeconds { get; set; } = 60;
    /// <summary>Default Error Code.</summary>
    public string DefaultErrorCode { get; set; } = PlatformErrorCodes.RateLimitExceeded;
    /// <summary>Legacy Code Alias.</summary>
    public string? LegacyCodeAlias { get; set; }
    /// <summary>Policies.</summary>
    public Dictionary<string, KernelRateLimitPolicyOptions> Policies { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Startup validator for <see cref="KernelRateLimitingOptions"/>.
/// </summary>
public sealed class KernelRateLimitingOptionsValidator : IValidateOptions<KernelRateLimitingOptions>
{
    /// <summary>Validate.</summary>
    /// <param name="name">name.</param>
    /// <param name="options">options.</param>
    /// <returns>Operation result.</returns>
    public ValidateOptionsResult Validate(string? name, KernelRateLimitingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();

        if (options.DefaultPermitLimit is < 1 or > 100_000)
        {
            failures.Add("RateLimiting:DefaultPermitLimit must be between 1 and 100000.");
        }

        if (options.DefaultWindowSeconds is < 1 or > 3600)
        {
            failures.Add("RateLimiting:DefaultWindowSeconds must be between 1 and 3600.");
        }

        if (string.IsNullOrWhiteSpace(options.DefaultErrorCode))
        {
            failures.Add("RateLimiting:DefaultErrorCode must not be empty.");
        }

        foreach (var (policyName, policy) in options.Policies)
        {
            if (policy.PermitLimit < 1)
            {
                failures.Add($"RateLimiting:Policies:{policyName}:PermitLimit must be >= 1.");
            }

            if (policy.WindowSeconds < 1)
            {
                failures.Add($"RateLimiting:Policies:{policyName}:WindowSeconds must be >= 1.");
            }

            if (policy.QueueLimit < 0)
            {
                failures.Add($"RateLimiting:Policies:{policyName}:QueueLimit must be >= 0.");
            }
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
