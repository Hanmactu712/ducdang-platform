namespace DucDang.Platform.Hosting.Observability;

/// <summary>
/// Supported structured logging output sink formats for local development and cloud ingestion.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum LogSinkFormat
{
    /// <summary>Human-readable console output template suited for local development.</summary>
    ReadableConsole = 0,

    /// <summary>Cloud-native compact JSON format (<c>RenderedCompactJsonFormatter</c>).</summary>
    CompactJson = 1,

    /// <summary>Rolling structured JSON log file sink suited for local diagnostics or sidecar shippers.</summary>
    RollingFile = 2
}

/// <summary>
/// Logging configuration bound from <c>Observability:Logging</c>.
/// </summary>
/// <remarks>
/// Configuration section: <c>Observability:Logging</c>.
/// Redaction is always active regardless of sink format (Constitution VI.5, VII).
/// </remarks>
public sealed class PlatformLoggingOptions
{
    /// <summary>Configuration section name (<c>Observability:Logging</c>).</summary>
    public const string SectionName = "Observability:Logging";

    /// <summary>Active Serilog output sink format.</summary>
    public LogSinkFormat SinkFormat { get; set; } = LogSinkFormat.ReadableConsole;

    /// <summary>File path template when <see cref="SinkFormat"/> is <see cref="LogSinkFormat.RollingFile"/>.</summary>
    public string RollingFilePath { get; set; } = "logs/platform-.jsonl";

    /// <summary>Number of retained daily rolling log files.</summary>
    public int RetainedFileCountLimit { get; set; } = 7;
}
