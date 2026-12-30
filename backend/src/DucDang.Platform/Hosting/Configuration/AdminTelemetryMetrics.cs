using System.Diagnostics;
using System.Diagnostics.Metrics;
using DucDang.Platform.Hosting.Observability;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// OpenTelemetry counters and histograms for administrative security denials,
/// runtime configuration reloads/rejections, and bounded export guardrails.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class AdminTelemetryMetrics
{
    private static readonly Counter<long> s_configReloadsTotal =
        PlatformTelemetryMeters.Meter.CreateCounter<long>(
            "admin.config.reloads.total",
            description: "Total runtime configuration override reloads applied.");

    private static readonly Counter<long> s_configRejectionsTotal =
        PlatformTelemetryMeters.Meter.CreateCounter<long>(
            "admin.config.rejections.total",
            description: "Total rejected runtime configuration probes or validation failures.");

    private static readonly Histogram<double> s_configInvalidationLagMs =
        PlatformTelemetryMeters.Meter.CreateHistogram<double>(
            "admin.config.invalidation.lag.ms",
            unit: "ms",
            description: "Elapsed lag between config invalidation event emission and replica reload.");

    private static readonly Counter<long> s_exportRejectionsTotal =
        PlatformTelemetryMeters.Meter.CreateCounter<long>(
            "admin.exports.rejections.total",
            description: "Total bounded admin export rejections (422 EXPORT_ROW_LIMIT_EXCEEDED, DATE_RANGE_EXCEEDED, or missing reason).");

    /// <summary>Record Config Reload.</summary>
    /// <param name="serviceName">service Name.</param>
    /// <param name="source">source.</param>
    public static void RecordConfigReload(string serviceName, string source)
    {
        s_configReloadsTotal.Add(1, new TagList
        {
            { "service", serviceName },
            { "source", source }
        });
    }

    /// <summary>Record Config Rejection.</summary>
    /// <param name="serviceName">service Name.</param>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="errorCode">error Code.</param>
    public static void RecordConfigRejection(string serviceName, string sectionKey, string errorCode)
    {
        s_configRejectionsTotal.Add(1, new TagList
        {
            { "service", serviceName },
            { "section", sectionKey },
            { "error_code", errorCode }
        });
    }

    /// <summary>Record Invalidation Lag.</summary>
    /// <param name="serviceName">service Name.</param>
    /// <param name="lagMs">lag Ms.</param>
    public static void RecordInvalidationLag(string serviceName, double lagMs)
    {
        s_configInvalidationLagMs.Record(lagMs, new TagList
        {
            { "service", serviceName }
        });
    }

    /// <summary>Record Export Rejection.</summary>
    /// <param name="serviceName">service Name.</param>
    /// <param name="resourceName">resource Name.</param>
    /// <param name="errorCode">error Code.</param>
    public static void RecordExportRejection(string serviceName, string resourceName, string errorCode)
    {
        s_exportRejectionsTotal.Add(1, new TagList
        {
            { "service", serviceName },
            { "resource", resourceName },
            { "error_code", errorCode }
        });
    }
}
