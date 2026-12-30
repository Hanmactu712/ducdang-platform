using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Observability;

/// <summary>
/// Metrics export transport mode for OpenTelemetry meters.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum MetricsExportMode
{
    /// <summary>Push metrics via OTLP to an OpenTelemetry Collector (default).</summary>
    Otlp = 0,

    /// <summary>Disable outbound metrics push (useful in isolated tests).</summary>
    None = 1
}

/// <summary>
/// OpenTelemetry metrics export and opt-in internal Prometheus scrape configuration.
/// </summary>
/// <remarks>
/// Configuration section: <c>Observability:Metrics</c>.
/// Defaults to OTLP push with zero public <c>/metrics</c> GET routes on primary application ports.
/// When <see cref="ExposeInternalScrapeEndpoint"/> is <see langword="true"/>, at least one of
/// <see cref="InternalScrapePort"/> or <see cref="ScrapeAuthorizationPolicy"/> must be configured (fail-fast).
/// </remarks>
public sealed class PlatformMetricsOptions
{
    /// <summary>Configuration section name (<c>Observability:Metrics</c>).</summary>
    public const string SectionName = "Observability:Metrics";

    /// <summary>Outbound metrics export mode (default OTLP push).</summary>
    public MetricsExportMode ExportMode { get; set; } = MetricsExportMode.Otlp;

    /// <summary>Optional explicit OTLP collector endpoint URI.</summary>
    public string? OtlpEndpoint { get; set; }

    /// <summary>Enables opt-in <c>/metrics</c> Prometheus scraping strictly when guarded by port and/or auth policy.</summary>
    public bool ExposeInternalScrapeEndpoint { get; set; }

    /// <summary>Dedicated private-VPC port bound via <c>RequireHost("*:{port}")</c> when scraping is enabled.</summary>
    public int? InternalScrapePort { get; set; }

    /// <summary>Optional named authorization policy applied to <c>/metrics</c> when scraping is enabled.</summary>
    public string? ScrapeAuthorizationPolicy { get; set; }
}

/// <summary>
/// Startup validator guaranteeing opt-in <c>/metrics</c> scraping is never exposed unguarded.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class PlatformMetricsOptionsValidator : IValidateOptions<PlatformMetricsOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, PlatformMetricsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.ExposeInternalScrapeEndpoint)
        {
            return ValidateOptionsResult.Success;
        }

        var hasPort = options.InternalScrapePort.HasValue;
        var hasPolicy = !string.IsNullOrWhiteSpace(options.ScrapeAuthorizationPolicy);

        if (!hasPort && !hasPolicy)
        {
            return ValidateOptionsResult.Fail(
                "Observability:Metrics:ExposeInternalScrapeEndpoint=true requires InternalScrapePort and/or ScrapeAuthorizationPolicy to be configured.");
        }

        if (hasPort && (options.InternalScrapePort!.Value < 1 || options.InternalScrapePort.Value > 65_535))
        {
            return ValidateOptionsResult.Fail(
                "Observability:Metrics:InternalScrapePort must be between 1 and 65535.");
        }

        return ValidateOptionsResult.Success;
    }
}
