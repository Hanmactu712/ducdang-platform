using DucDang.Platform.Hosting.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Http;

/// <summary>
/// Well-known <see cref="HttpRequestMessage.Options"/> keys for Kernel outbound resilience.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelHttpResilienceOptions
{
    /// <summary>
    /// Marks a read-only <c>POST</c>/<c>PATCH</c> request
    /// as safe for automatic transient retry without an <c>Idempotency-Key</c> header.
    /// </summary>
    public static readonly HttpRequestOptionsKey<bool> IdempotentRequestOptionKey =
        new("Platform.IsIdempotentRequest");
}

/// <summary>
/// Per-client outbound HTTP configuration bound from <c>"HttpClients:&lt;ClientName&gt;"</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelHttpClientOptions
{
    /// <summary>Section Name constant.</summary>
    public const string SectionName = "HttpClients";
    /// <summary>Min Retries constant.</summary>
    public const int MinRetries = 0;
    /// <summary>Max Allowed Retries constant.</summary>
    public const int MaxAllowedRetries = 10;

    /// <summary>Base Url.</summary>
    public string BaseUrl { get; set; } = string.Empty;
    /// <summary>Timeout Seconds.</summary>
    public double TimeoutSeconds { get; set; } = 30;
    /// <summary>Max Retries.</summary>
    public int MaxRetries { get; set; } = 3;
    /// <summary>Initial Backoff Ms.</summary>
    public int InitialBackoffMs { get; set; } = 200;
    /// <summary>Circuit Breaker Failure Ratio.</summary>
    public double CircuitBreakerFailureRatio { get; set; } = 0.5;
    /// <summary>Circuit Breaker Minimum Throughput.</summary>
    public int CircuitBreakerMinimumThroughput { get; set; } = 5;
    /// <summary>Circuit Breaker Sampling Duration Seconds.</summary>
    public int CircuitBreakerSamplingDurationSeconds { get; set; } = 30;
    /// <summary>Circuit Breaker Break Duration Seconds.</summary>
    public int CircuitBreakerBreakDurationSeconds { get; set; } = 30;
}

/// <summary>
/// Startup validator for named <see cref="KernelHttpClientOptions"/> instances.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelHttpClientOptionsValidator(
    IHostEnvironment? environment = null)
    : IValidateOptions<KernelHttpClientOptions>
{
    /// <summary>Validate.</summary>
    /// <param name="name">name.</param>
    /// <param name="options">options.</param>
    /// <returns>Operation result.</returns>
    public ValidateOptionsResult Validate(string? name, KernelHttpClientOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var clientLabel = string.IsNullOrWhiteSpace(name) ? "<default>" : name;
        var failures = new List<string>();

        if (!string.IsNullOrWhiteSpace(options.BaseUrl))
        {
            if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri))
            {
                failures.Add($"HttpClients:{clientLabel}:BaseUrl must be a valid absolute URI.");
            }
            else
            {
                var isDevOrTest = environment is not null && KernelSecretResolver.IsDevelopmentOrTest(environment);
                var isHttps = string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

                if (environment is not null && !isDevOrTest && !isHttps)
                {
                    if (!uri.IsLoopback && !uri.Host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase))
                    {
                        failures.Add(
                            $"HttpClients:{clientLabel}:BaseUrl must use https:// in '{environment.EnvironmentName}'.");
                    }
                }
            }
        }

        if (options.TimeoutSeconds <= 0 || options.TimeoutSeconds > 300)
        {
            failures.Add($"HttpClients:{clientLabel}:TimeoutSeconds must be > 0 and <= 300.");
        }

        if (options.MaxRetries < KernelHttpClientOptions.MinRetries || options.MaxRetries > KernelHttpClientOptions.MaxAllowedRetries)
        {
            failures.Add($"HttpClients:{clientLabel}:MaxRetries must be between {KernelHttpClientOptions.MinRetries} and {KernelHttpClientOptions.MaxAllowedRetries}.");
        }

        if (options.InitialBackoffMs is < 10 or > 30000)
        {
            failures.Add($"HttpClients:{clientLabel}:InitialBackoffMs must be between 10 and 30000.");
        }

        if (options.CircuitBreakerFailureRatio is < 0.05 or > 1.0)
        {
            failures.Add($"HttpClients:{clientLabel}:CircuitBreakerFailureRatio must be between 0.05 and 1.0.");
        }

        if (options.CircuitBreakerMinimumThroughput is < 2 or > 1000)
        {
            failures.Add($"HttpClients:{clientLabel}:CircuitBreakerMinimumThroughput must be between 2 and 1000.");
        }

        if (options.CircuitBreakerSamplingDurationSeconds is < 5 or > 300)
        {
            failures.Add($"HttpClients:{clientLabel}:CircuitBreakerSamplingDurationSeconds must be between 5 and 300.");
        }

        if (options.CircuitBreakerBreakDurationSeconds is < 5 or > 600)
        {
            failures.Add($"HttpClients:{clientLabel}:CircuitBreakerBreakDurationSeconds must be between 5 and 600.");
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
