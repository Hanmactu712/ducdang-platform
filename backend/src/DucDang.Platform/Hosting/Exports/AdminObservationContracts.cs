using DucDang.Platform.Primitives.Application.Admin;

namespace DucDang.Platform.Hosting.Exports;

/// <summary>Filter criteria for querying administrator audit log entries.</summary>
/// <param name="FromUtc">Inclusive start timestamp (UTC).</param>
/// <param name="ToUtc">Inclusive end timestamp (UTC).</param>
/// <param name="ActorAdminId">Optional acting admin user ID filter.</param>
/// <param name="Action">Optional action name filter.</param>
/// <param name="TargetType">Optional target entity type filter.</param>
/// <param name="TargetId">Optional target entity identifier filter.</param>
/// <param name="Outcome">Optional outcome filter.</param>
/// <param name="CorrelationId">Optional correlation identifier filter.</param>
public sealed record AdminAuditFilterInput(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    Guid? ActorAdminId = null,
    string? Action = null,
    string? TargetType = null,
    string? TargetId = null,
    string? Outcome = null,
    string? CorrelationId = null);

/// <summary>Zero-PII administrator audit entry projection DTO.</summary>
/// <param name="AuditId">Unique audit record identifier.</param>
/// <param name="ServiceName">Owning service name.</param>
/// <param name="ActorAdminId">Acting administrator identifier.</param>
/// <param name="Action">Action performed.</param>
/// <param name="TargetType">Target entity type.</param>
/// <param name="TargetId">Target entity identifier.</param>
/// <param name="Reason">Mandatory operator reason.</param>
/// <param name="RedactedDiffSummary">Redacted change summary.</param>
/// <param name="Outcome">Action outcome.</param>
/// <param name="CorrelationId">Request correlation identifier.</param>
/// <param name="OccurredAtUtc">Occurrence timestamp (UTC).</param>
public sealed record AdminAuditEntryDto(
    Guid AuditId,
    string ServiceName,
    Guid ActorAdminId,
    string Action,
    string TargetType,
    string TargetId,
    string Reason,
    string? RedactedDiffSummary,
    string Outcome,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc)
{
    /// <summary>Projects a persisted <see cref="AdminAuditEntry"/> entity into its DTO form.</summary>
    /// <param name="e">Persisted audit entry entity.</param>
    /// <returns>Projected DTO.</returns>
    public static AdminAuditEntryDto FromEntity(AdminAuditEntry e) =>
        new(
            e.Id,
            e.ServiceName,
            e.ActorAdminId,
            e.Action,
            e.TargetType,
            e.TargetId,
            e.Reason,
            e.RedactedDiffSummary,
            e.Outcome,
            e.CorrelationId,
            e.OccurredAtUtc);
}

/// <summary>Paged administrator audit log query result.</summary>
/// <param name="Items">Page entries.</param>
/// <param name="TotalCount">Total matched rows.</param>
/// <param name="Page">Current 1-based page number.</param>
/// <param name="PageSize">Rows per page.</param>
/// <param name="HasNextPage">Whether another page exists.</param>
public sealed record AdminAuditPage(
    IReadOnlyList<AdminAuditEntryDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    bool HasNextPage);

/// <summary>Filter criteria for querying administrator activity log entries.</summary>
/// <param name="FromUtc">Inclusive start timestamp (UTC).</param>
/// <param name="ToUtc">Inclusive end timestamp (UTC).</param>
/// <param name="ActorId">Optional actor identifier filter.</param>
/// <param name="EventType">Optional event type filter.</param>
/// <param name="Status">Optional status filter.</param>
/// <param name="CorrelationId">Optional correlation identifier filter.</param>
public sealed record AdminActivityFilterInput(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    string? ActorId = null,
    string? EventType = null,
    string? Status = null,
    string? CorrelationId = null);

/// <summary>Zero-PII administrator activity log projection DTO.</summary>
/// <param name="EventId">Activity event identifier.</param>
/// <param name="ServiceName">Owning service name.</param>
/// <param name="EventType">Event type classification.</param>
/// <param name="ActorId">Optional actor identifier.</param>
/// <param name="TargetId">Optional target identifier.</param>
/// <param name="Summary">Short summary text.</param>
/// <param name="Status">Processing status.</param>
/// <param name="CorrelationId">Optional correlation identifier.</param>
/// <param name="OccurredAtUtc">Occurrence timestamp (UTC).</param>
/// <param name="CanReplay">Whether the activity supports operator replay.</param>
public sealed record AdminActivityLogDto(
    string EventId,
    string ServiceName,
    string EventType,
    string? ActorId,
    string? TargetId,
    string Summary,
    string Status,
    string? CorrelationId,
    DateTimeOffset OccurredAtUtc,
    bool CanReplay);

/// <summary>Paged administrator activity log query result.</summary>
/// <param name="Items">Page entries.</param>
/// <param name="TotalCount">Total matched rows.</param>
/// <param name="Page">Current 1-based page number.</param>
/// <param name="PageSize">Rows per page.</param>
/// <param name="HasNextPage">Whether another page exists.</param>
public sealed record AdminActivityPage(
    IReadOnlyList<AdminActivityLogDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    bool HasNextPage);

/// <summary>
/// Unified bounded export and query source implemented by microservice admin observation services
/// for platform-mounted audit/activity export endpoints.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IKernelAdminObservationSource
{
    /// <summary>Prepares a bounded stream of audit log entries matching the supplied filter window.</summary>
    /// <param name="fromUtc">Inclusive start timestamp (UTC).</param>
    /// <param name="toUtc">Inclusive end timestamp (UTC).</param>
    /// <param name="correlationId">Optional correlation identifier filter.</param>
    /// <param name="action">Optional action name filter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Matched count and asynchronous row stream.</returns>
    Task<(int MatchedCount, IAsyncEnumerable<AdminAuditEntry> Rows)> PrepareAuditExportAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        string? correlationId,
        string? action,
        CancellationToken ct = default);

    /// <summary>Prepares a bounded stream of activity log entries matching the supplied filter window.</summary>
    /// <param name="fromUtc">Inclusive start timestamp (UTC).</param>
    /// <param name="toUtc">Inclusive end timestamp (UTC).</param>
    /// <param name="userId">Optional user identifier filter.</param>
    /// <param name="correlationId">Optional correlation identifier filter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Matched count and asynchronous row stream.</returns>
    Task<(int MatchedCount, IAsyncEnumerable<AdminActivityLogDto> Rows)> PrepareActivityExportAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        Guid? userId,
        string? correlationId,
        CancellationToken ct = default) =>
        Task.FromResult<(int, IAsyncEnumerable<AdminActivityLogDto>)>((0, EmptyActivityAsyncEnumerable()));

    private static async IAsyncEnumerable<AdminActivityLogDto> EmptyActivityAsyncEnumerable()
    {
        await Task.CompletedTask;
        yield break;
    }
}

/// <summary>
/// Canonical Zero-PII CSV/JSONL column schemas and row selectors shared by admin observation exports.
/// </summary>
public static class AdminObservationExportColumns
{
    /// <summary>Canonical column names for admin audit log exports.</summary>
    public static readonly IReadOnlyList<string> AuditLogColumns =
    [
        "auditId", "serviceName", "actorAdminId", "action", "targetType",
        "targetId", "reason", "redactedDiffSummary", "outcome", "correlationId", "occurredAtUtc"
    ];

    /// <summary>Canonical column names for admin activity log exports.</summary>
    public static readonly IReadOnlyList<string> ActivityLogColumns =
    [
        "eventId", "serviceName", "eventType", "actorId", "targetId",
        "summary", "status", "correlationId", "occurredAtUtc", "canReplay"
    ];

    /// <summary>CSV row selector for <see cref="AdminAuditEntryDto"/>.</summary>
    public static Func<AdminAuditEntryDto, IReadOnlyList<string?>> AuditCsvSelector => a =>
    [
        a.AuditId.ToString("D"),
        a.ServiceName,
        a.ActorAdminId.ToString("D"),
        a.Action,
        a.TargetType,
        a.TargetId,
        a.Reason,
        a.RedactedDiffSummary,
        a.Outcome,
        a.CorrelationId,
        a.OccurredAtUtc.ToString("O")
    ];

    /// <summary>CSV row selector for <see cref="AdminActivityLogDto"/>.</summary>
    public static Func<AdminActivityLogDto, IReadOnlyList<string?>> ActivityCsvSelector => e =>
    [
        e.EventId,
        e.ServiceName,
        e.EventType,
        e.ActorId,
        e.TargetId,
        e.Summary,
        e.Status,
        e.CorrelationId,
        e.OccurredAtUtc.ToString("O"),
        e.CanReplay ? "true" : "false"
    ];
}
