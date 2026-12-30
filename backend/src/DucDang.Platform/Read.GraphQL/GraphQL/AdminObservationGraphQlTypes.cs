using DucDang.Platform.Hosting.Exports;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Common;
using HotChocolate;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace DucDang.Platform.Read.GraphQL;

/// <summary>
/// Shared pagination validation, EF Core audit querying, and canonical CSV/JSONL export columns
/// across all five microservices.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class AdminObservationQueryHelper
{
    /// <summary>Audit Log Columns.</summary>
    public static readonly IReadOnlyList<string> AuditLogColumns = AdminObservationExportColumns.AuditLogColumns;

    /// <summary>Activity Log Columns.</summary>
    public static readonly IReadOnlyList<string> ActivityLogColumns = AdminObservationExportColumns.ActivityLogColumns;

    /// <summary>Audit Csv Selector.</summary>
    public static Func<AdminAuditEntryDto, IReadOnlyList<string?>> AuditCsvSelector => AdminObservationExportColumns.AuditCsvSelector;

    /// <summary>Activity Csv Selector.</summary>
    public static Func<AdminActivityLogDto, IReadOnlyList<string?>> ActivityCsvSelector => AdminObservationExportColumns.ActivityCsvSelector;

    /// <summary>Map Activity Export Async.</summary>
    /// <typeparam name="TSource">Source row type.</typeparam>
    /// <param name="sourceTask">Pending export stream task.</param>
    /// <param name="selector">Projection selector mapping source rows to <see cref="AdminActivityLogDto"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Mapped matched count and asynchronous stream.</returns>
    public static async Task<(int MatchedCount, IAsyncEnumerable<AdminActivityLogDto> Rows)> MapActivityExportAsync<TSource>(
        Task<(int MatchedCount, IAsyncEnumerable<TSource> Rows)> sourceTask,
        Func<TSource, AdminActivityLogDto> selector,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(selector);
        var (matchedCount, rows) = await sourceTask.ConfigureAwait(false);

        async IAsyncEnumerable<AdminActivityLogDto> StreamMapped()
        {
            await foreach (var item in rows.WithCancellation(ct))
            {
                yield return selector(item);
            }
        }

        return (matchedCount, StreamMapped());
    }

    /// <summary>Validate Paging And Window.</summary>
    /// <param name="fromUtc">from Utc.</param>
    /// <param name="toUtc">to Utc.</param>
    /// <param name="page">page.</param>
    /// <param name="pageSize">page Size.</param>
    public static void ValidatePagingAndWindow(DateTimeOffset fromUtc, DateTimeOffset toUtc, int page, int pageSize)
    {
        AdminDashboardWindowHelper.ValidateWindow(fromUtc, toUtc);
        ValidatePaging(page, pageSize);
    }

    /// <summary>Validate Paging.</summary>
    /// <param name="page">page.</param>
    /// <param name="pageSize">page Size.</param>
    /// <param name="maxPageSize">max Page Size.</param>
    public static void ValidatePaging(
        int page,
        int pageSize,
        int maxPageSize = BoundedExportConstants.DefaultMaxPageSize)
    {
        if (page < 1)
        {
            throw new GraphQLException(ErrorBuilder.New()
                .SetMessage("page must be >= 1.")
                .SetCode("INVALID_ARGUMENT")
                .Build());
        }

        if (pageSize < 1 || pageSize > maxPageSize)
        {
            throw new GraphQLException(ErrorBuilder.New()
                .SetMessage($"pageSize must be between 1 and {maxPageSize}.")
                .SetCode(ExportErrorCodes.PageSizeExceeded)
                .Build());
        }
    }

    /// <summary>Validate List Limit.</summary>
    /// <param name="limit">limit.</param>
    /// <param name="offset">offset.</param>
    /// <param name="maxLimit">max Limit.</param>
    public static void ValidateListLimit(
        int limit,
        int offset = 0,
        int maxLimit = BoundedExportConstants.DefaultMaxPageSize)
    {
        if (offset < 0)
        {
            throw new GraphQLException(ErrorBuilder.New()
                .SetMessage("offset must be >= 0.")
                .SetCode("INVALID_ARGUMENT")
                .Build());
        }

        if (limit < 1 || limit > maxLimit)
        {
            throw new GraphQLException(ErrorBuilder.New()
                .SetMessage($"limit must be between 1 and {maxLimit}.")
                .SetCode(ExportErrorCodes.ListLimitExceeded)
                .Build());
        }
    }

    /// <summary>Apply Audit Filters.</summary>
    /// <param name="query">query.</param>
    /// <param name="filter">filter.</param>
    /// <returns>Operation result.</returns>
    public static IQueryable<AdminAuditEntry> ApplyAuditFilters(
        IQueryable<AdminAuditEntry> query,
        AdminAuditFilterInput filter)
    {
        var q = query.Where(a => a.OccurredAtUtc >= filter.FromUtc && a.OccurredAtUtc <= filter.ToUtc);

        if (filter.ActorAdminId.HasValue)
        {
            q = q.Where(a => a.ActorAdminId == filter.ActorAdminId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Action))
        {
            var action = filter.Action.Trim();
            q = q.Where(a => a.Action == action);
        }

        if (!string.IsNullOrWhiteSpace(filter.TargetType))
        {
            var targetType = filter.TargetType.Trim();
            q = q.Where(a => a.TargetType == targetType);
        }

        if (!string.IsNullOrWhiteSpace(filter.TargetId))
        {
            var targetId = filter.TargetId.Trim();
            q = q.Where(a => a.TargetId == targetId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Outcome))
        {
            var outcome = filter.Outcome.Trim();
            q = q.Where(a => a.Outcome == outcome);
        }

        if (!string.IsNullOrWhiteSpace(filter.CorrelationId))
        {
            var corr = filter.CorrelationId.Trim();
            q = q.Where(a => a.CorrelationId == corr);
        }

        return q;
    }

    /// <summary>Query Audit Logs Async.</summary>
    /// <param name="source">source.</param>
    /// <param name="filter">filter.</param>
    /// <param name="page">page.</param>
    /// <param name="pageSize">page Size.</param>
    /// <param name="ct">ct.</param>
    /// <param name="timeProvider">Optional clock provider for default window calculation.</param>
    /// <returns>Operation result.</returns>
    public static async Task<AdminAuditPage> QueryAuditLogsAsync(
        IQueryable<AdminAuditEntry> source,
        AdminAuditFilterInput? filter,
        int page,
        int pageSize,
        CancellationToken ct = default,
        TimeProvider? timeProvider = null)
    {
        var now = (timeProvider ?? TimeProvider.System).GetUtcNow();
        var resolved = filter ?? new AdminAuditFilterInput(now.AddDays(-30), now);
        ValidatePagingAndWindow(resolved.FromUtc, resolved.ToUtc, page, pageSize);

        var filtered = ApplyAuditFilters(source.AsNoTracking(), resolved);
        var total = await filtered.CountAsync(ct).ConfigureAwait(false);
        var rows = await filtered
            .OrderByDescending(a => a.OccurredAtUtc)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        return new AdminAuditPage(
            rows.Select(AdminAuditEntryDto.FromEntity).ToArray(),
            total,
            page,
            pageSize,
            page * pageSize < total);
    }

    /// <summary>Stream Audit Export Async.</summary>
    /// <param name="httpContext">http Context.</param>
    /// <param name="exporter">exporter.</param>
    /// <param name="source">source.</param>
    /// <param name="serviceName">service Name.</param>
    /// <param name="format">format.</param>
    /// <param name="fromUtc">from Utc.</param>
    /// <param name="toUtc">to Utc.</param>
    /// <param name="actorAdminId">actor Admin Id.</param>
    /// <param name="correlationId">correlation Id.</param>
    /// <param name="correlationFilter">correlation Filter.</param>
    /// <param name="actionFilter">action Filter.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public static async Task StreamAuditExportAsync(
        HttpContext httpContext,
        BoundedAdminExportWriter exporter,
        IQueryable<AdminAuditEntry> source,
        string serviceName,
        string format,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        Guid actorAdminId,
        string correlationId,
        string? correlationFilter = null,
        string? actionFilter = null,
        CancellationToken ct = default)
    {
        var filtered = ApplyAuditFilters(
            source.AsNoTracking(),
            new AdminAuditFilterInput(fromUtc, toUtc, CorrelationId: correlationFilter, Action: actionFilter));

        var isWindowValid = toUtc >= fromUtc && (toUtc - fromUtc) <= TimeSpan.FromDays(BoundedExportConstants.DefaultMaxQueryWindowDays);
        var matchedCount = isWindowValid
            ? await filtered
                .Take(BoundedExportConstants.DefaultMaxExportRows + 1)
                .CountAsync(ct)
                .ConfigureAwait(false)
            : 0;

        async IAsyncEnumerable<AdminAuditEntryDto> StreamRows()
        {
            await foreach (var row in filtered
                .OrderByDescending(a => a.OccurredAtUtc)
                .ThenByDescending(a => a.Id)
                .Take(BoundedExportConstants.DefaultMaxExportRows)
                .AsAsyncEnumerable()
                .WithCancellation(ct))
            {
                yield return AdminAuditEntryDto.FromEntity(row);
            }
        }

        await exporter.WriteAsync(
            httpContext,
            new BoundedExportRequest(
                serviceName,
                "audit-logs",
                format,
                fromUtc,
                toUtc,
                actorAdminId,
                correlationId,
                $"corr={correlationFilter ?? "*"};action={actionFilter ?? "*"}"),
            matchedCount,
            StreamRows(),
            AuditLogColumns,
            AuditCsvSelector,
            ct).ConfigureAwait(false);
    }
}
