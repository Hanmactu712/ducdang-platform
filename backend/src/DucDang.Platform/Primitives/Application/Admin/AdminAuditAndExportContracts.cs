using System.Text.Json;

namespace DucDang.Platform.Primitives.Application.Admin;

/// <summary>
/// Canonical outcome labels for <see cref="AdminAuditEntry"/> records.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class AdminAuditOutcomes
{
    /// <summary>Administrative action completed successfully.</summary>
    public const string Succeeded = "Succeeded";

    /// <summary>Administrative action was deterministically rejected.</summary>
    public const string Rejected = "Rejected";

    /// <summary>Administrative action failed unexpectedly.</summary>
    public const string Failed = "Failed";
}

/// <summary>
/// Append-only pseudonymous audit record retained at least 365 days across relational and document stores.
/// </summary>
/// <remarks>
/// Exempt from <c>readonly record struct</c> ID wrappers under Constitution B2.
/// Never persist raw personal emails, legal names, or phone numbers (Constitution VI.6).
/// </remarks>
public sealed class AdminAuditEntry
{
    /// <summary>Unique audit entry identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>Originating service name.</summary>
    public string ServiceName { get; set; } = string.Empty;

    /// <summary>Pseudonymous acting administrator GUID.</summary>
    public Guid ActorAdminId { get; set; }

    /// <summary>Machine-readable action name.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>Target resource category.</summary>
    public string TargetType { get; set; } = string.Empty;

    /// <summary>Target resource identifier.</summary>
    public string TargetId { get; set; } = string.Empty;

    /// <summary>Mandatory operator justification reason.</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>Optional redacted summary of changed fields.</summary>
    public string? RedactedDiffSummary { get; set; }

    /// <summary>Action outcome label from <see cref="AdminAuditOutcomes"/>.</summary>
    public string Outcome { get; set; } = AdminAuditOutcomes.Succeeded;

    /// <summary>Distributed trace correlation identifier.</summary>
    public string CorrelationId { get; set; } = string.Empty;

    /// <summary>UTC timestamp when the action occurred.</summary>
    public DateTimeOffset OccurredAtUtc { get; set; }

    /// <summary>Optional structured JSON metadata scrubbed on user erasure.</summary>
    public string? MetadataJson { get; set; }
}

/// <summary>
/// Key-value metadata serializer and erasure identifier scrubber for <see cref="AdminAuditEntry.MetadataJson"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class AdminAuditMetadata
{
    private static readonly JsonSerializerOptions s_jsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Serializes non-blank key/value pairs into compact JSON, or <see langword="null"/> if empty.</summary>
    /// <param name="entries">Pairs to include.</param>
    /// <returns>JSON string or <see langword="null"/>.</returns>
    public static string? Serialize(params (string Key, string? Value)[] entries)
    {
        if (entries is null || entries.Length == 0)
        {
            return null;
        }

        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in entries)
        {
            if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(value))
            {
                map[key] = value;
            }
        }

        return map.Count == 0 ? null : JsonSerializer.Serialize(map, s_jsonOptions);
    }

    /// <summary>Replaces occurrences of an erased user's GUID with <paramref name="pseudonym"/> inside JSON metadata.</summary>
    /// <param name="metadataJson">Existing JSON payload.</param>
    /// <param name="userId">Erased user identifier.</param>
    /// <param name="pseudonym">Permanent erasure pseudonym.</param>
    /// <returns>Scrubbed JSON or original input when unchanged.</returns>
    public static string? ScrubIdentifier(string? metadataJson, Guid userId, string pseudonym)
    {
        if (string.IsNullOrWhiteSpace(metadataJson) || userId == Guid.Empty)
        {
            return metadataJson;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(pseudonym);
        var rawD = userId.ToString("D");
        var rawN = userId.ToString("N");
        var trimmedPseudonym = pseudonym.Trim();

        try
        {
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(metadataJson, s_jsonOptions);
            if (dict is null || dict.Count == 0)
            {
                return metadataJson;
            }

            var modified = false;
            foreach (var key in dict.Keys.ToArray())
            {
                var val = dict[key];
                if (string.Equals(val, rawD, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(val, rawN, StringComparison.OrdinalIgnoreCase))
                {
                    dict[key] = trimmedPseudonym;
                    modified = true;
                }
            }

            return modified ? JsonSerializer.Serialize(dict, s_jsonOptions) : metadataJson;
        }
        catch (JsonException)
        {
            return metadataJson
                .Replace(rawD, trimmedPseudonym, StringComparison.OrdinalIgnoreCase)
                .Replace(rawN, trimmedPseudonym, StringComparison.OrdinalIgnoreCase);
        }
    }
}

/// <summary>
/// Append-only writer port for <see cref="AdminAuditEntry"/> records.
/// </summary>
/// <remarks>
/// Required on 100% of admin mutations and privileged admin PII/export reads (Constitution VI.3, B3).
/// </remarks>
public interface IAdminAuditWriter
{
    /// <summary>Persists an immutable audit entry.</summary>
    /// <param name="entry">Audit entry to record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once persisted.</returns>
    Task WriteAsync(AdminAuditEntry entry, CancellationToken ct = default);
}

/// <summary>
/// Authoritative bounds and header constants for audited admin streaming exports and queries.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class BoundedExportConstants
{
    /// <summary>Default maximum rows allowed per streaming export.</summary>
    public const int DefaultMaxExportRows = 50_000;

    /// <summary>Default maximum date window in days.</summary>
    public const int DefaultMaxQueryWindowDays = 90;

    /// <summary>Default maximum page size for admin queries.</summary>
    public const int DefaultMaxPageSize = 100;

    /// <summary>Alias for <see cref="DefaultMaxExportRows"/>.</summary>
    public const int MaxExportRows = DefaultMaxExportRows;

    /// <summary>Alias for <see cref="DefaultMaxQueryWindowDays"/>.</summary>
    public const int MaxWindowDays = DefaultMaxQueryWindowDays;

    /// <summary>Mandatory HTTP header carrying operator export justification.</summary>
    public const string ReasonHeaderName = "X-Admin-Reason";

    /// <summary>Maximum character length permitted for <see cref="ReasonHeaderName"/>.</summary>
    public const int MaxReasonLength = 500;
}

/// <summary>
/// Machine-readable error codes emitted by bounded admin export and query endpoints.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class ExportErrorCodes
{
    /// <summary>Export exceeded maximum row ceiling.</summary>
    public const string RowLimitExceeded = "EXPORT_ROW_LIMIT_EXCEEDED";

    /// <summary>Date range exceeded maximum window ceiling.</summary>
    public const string QueryWindowExceeded = "QUERY_WINDOW_EXCEEDED";

    /// <summary>Alias for <see cref="QueryWindowExceeded"/>.</summary>
    public const string DateRangeExceeded = QueryWindowExceeded;

    /// <summary>Requested page size exceeded maximum limit.</summary>
    public const string PageSizeExceeded = "PAGE_SIZE_EXCEEDED";

    /// <summary>Requested list limit exceeded maximum limit.</summary>
    public const string ListLimitExceeded = "LIST_LIMIT_EXCEEDED";

    /// <summary>Validation error on query/export parameters.</summary>
    public const string ValidationFailed = "VALIDATION_FAILED";
}

/// <summary>
/// Descriptor passed to the bounded streaming admin export writer.
/// </summary>
/// <param name="ServiceName">Owning service identifier.</param>
/// <param name="ResourceName">Export resource name.</param>
/// <param name="Format">Output format (<c>csv</c> or <c>jsonl</c>).</param>
/// <param name="FromUtc">Inclusive start UTC timestamp.</param>
/// <param name="ToUtc">Inclusive end UTC timestamp.</param>
/// <param name="ActorAdminId">Acting administrator GUID.</param>
/// <param name="CorrelationId">Trace correlation identifier.</param>
/// <param name="FilterSummary">Optional safe filter summary.</param>
/// <param name="MaxRowsOverride">Optional per-endpoint row ceiling override.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record BoundedExportRequest(
    string ServiceName,
    string ResourceName,
    string Format,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    Guid ActorAdminId,
    string CorrelationId,
    string? FilterSummary = null,
    int? MaxRowsOverride = null);
