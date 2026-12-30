using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Hosting;

/// <summary>
/// Capability classification governing startup route governance for a platform host.
/// </summary>
/// <remarks>
/// Write-only hosts forbid GraphQL and unapproved read routes; read-only hosts forbid write/webhook/SSE routes and GraphQL mutations (Constitution B3).
/// </remarks>
public enum HostRole
{
    /// <summary>Write, command, webhook, SSE, and binary stream host.</summary>
    WriteOnly = 0,

    /// <summary>Read-only GraphQL query, subscription, and bounded admin export host.</summary>
    ReadOnly = 1,

    /// <summary>Combined host permitted for standalone single-process applications.</summary>
    Combined = 2
}

/// <summary>
/// Core host configuration bound from the <c>Platform</c> configuration section.
/// </summary>
/// <remarks>
/// Configuration section: <c>Platform</c>.
/// Validated at startup via <see cref="PlatformHostOptionsValidator"/> without leaking connection strings or secrets.
/// </remarks>
public sealed partial class PlatformHostOptions
{
    /// <summary>Configuration section path (<c>Platform</c>).</summary>
    public const string SectionName = "Platform";

    /// <summary>Minimum graceful shutdown drain timeout in seconds.</summary>
    public const int MinShutdownDrainTimeoutSeconds = 1;

    /// <summary>Maximum graceful shutdown drain timeout in seconds.</summary>
    public const int MaxShutdownDrainTimeoutSeconds = 300;

    /// <summary>Minimum configurable request body-size cap in bytes.</summary>
    public const long MinRequestBodyBytes = 1024;

    /// <summary>Maximum configurable request body-size cap in bytes (100 MB).</summary>
    public const long MaxRequestBodyBytes = 104_857_600;

    /// <summary>Default global request body-size cap in bytes (1 MB).</summary>
    public const long DefaultMaxRequestBodyBytesLimit = 1_048_576;

    [GeneratedRegex(@"^[a-z][a-z0-9\-]{1,48}$", RegexOptions.Compiled, matchTimeoutMilliseconds: 50)]
    private static partial Regex ServiceNamePattern();

    /// <summary>Short kebab-case service identifier used in logs, traces, metrics, and idempotency scoping.</summary>
    public string ServiceName { get; set; } = string.Empty;

    /// <summary>Isolated PostgreSQL schema name for this host when persistence is enabled.</summary>
    public string? DatabaseSchema { get; set; }

    /// <summary>Graceful shutdown drain timeout in seconds (default <c>30</c>).</summary>
    public int ShutdownDrainTimeoutSeconds { get; set; } = 30;

    /// <summary>Global default maximum HTTP request body size in bytes (default 1 MB).</summary>
    public long DefaultMaxRequestBodyBytes { get; set; } = DefaultMaxRequestBodyBytesLimit;

    /// <summary>Per-route request body-size limit overrides keyed by route prefix.</summary>
    public Dictionary<string, long> RouteBodySizeLimits { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns <see langword="true"/> when <paramref name="serviceName"/> obeys kebab-case naming rules.</summary>
    /// <param name="serviceName">Candidate service name.</param>
    /// <returns>Validity flag.</returns>
    public static bool IsValidServiceName(string? serviceName) =>
        !string.IsNullOrWhiteSpace(serviceName) && ServiceNamePattern().IsMatch(serviceName);
}

/// <summary>
/// Startup validator enforcing <see cref="PlatformHostOptions"/> invariants and conditional Redis requirements.
/// </summary>
/// <remarks>
/// Fails fast without echoing secrets when Staging/Production enables distributed live features without Redis.
/// </remarks>
public sealed class PlatformHostOptionsValidator : IValidateOptions<PlatformHostOptions>
{
    private readonly PlatformHostProfile _profile;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;

    /// <summary>Initializes the validator with host profile, configuration, and environment.</summary>
    /// <param name="profile">Declarative host profile.</param>
    /// <param name="configuration">Application configuration root.</param>
    /// <param name="environment">Hosting environment.</param>
    public PlatformHostOptionsValidator(
        PlatformHostProfile profile,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);
        _profile = profile;
        _configuration = configuration;
        _environment = environment;
    }

    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, PlatformHostOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();

        if (!PlatformHostOptions.IsValidServiceName(options.ServiceName))
        {
            failures.Add("Platform:ServiceName must match ^[a-z][a-z0-9\\-]{1,48}$.");
        }

        if (options.ShutdownDrainTimeoutSeconds < PlatformHostOptions.MinShutdownDrainTimeoutSeconds
            || options.ShutdownDrainTimeoutSeconds > PlatformHostOptions.MaxShutdownDrainTimeoutSeconds)
        {
            failures.Add($"Platform:ShutdownDrainTimeoutSeconds must be between {PlatformHostOptions.MinShutdownDrainTimeoutSeconds} and {PlatformHostOptions.MaxShutdownDrainTimeoutSeconds}.");
        }

        if (options.DefaultMaxRequestBodyBytes < PlatformHostOptions.MinRequestBodyBytes
            || options.DefaultMaxRequestBodyBytes > PlatformHostOptions.MaxRequestBodyBytes)
        {
            failures.Add($"Platform:DefaultMaxRequestBodyBytes must be between {PlatformHostOptions.MinRequestBodyBytes} and {PlatformHostOptions.MaxRequestBodyBytes}.");
        }

        foreach (var (route, limit) in options.RouteBodySizeLimits)
        {
            if (string.IsNullOrWhiteSpace(route))
            {
                failures.Add("Platform:RouteBodySizeLimits contains an empty route key.");
                continue;
            }

            if (limit < PlatformHostOptions.MinRequestBodyBytes || limit > PlatformHostOptions.MaxRequestBodyBytes)
            {
                failures.Add($"Platform:RouteBodySizeLimits['{route}'] must be between {PlatformHostOptions.MinRequestBodyBytes} and {PlatformHostOptions.MaxRequestBodyBytes}.");
            }
        }

        var requiresRedis = _profile.EnableGraphQlSubscriptions
            || _profile.EnableDistributedRateLimiting
            || _profile.EnableCloudBrokerLiveRuntimeOverrides;

        if (requiresRedis && (_environment.IsStaging() || _environment.IsProduction()))
        {
            var redisConnection = _configuration.GetConnectionString("Redis")
                ?? _configuration["Redis:ConnectionString"];
            if (string.IsNullOrWhiteSpace(redisConnection))
            {
                failures.Add("Redis connection string (ConnectionStrings:Redis or Redis:ConnectionString) is required in Staging/Production when live GraphQL subscriptions, distributed rate limiting, or cloud-broker live runtime overrides are enabled.");
            }
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
