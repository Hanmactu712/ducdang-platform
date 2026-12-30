using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Hosting.Configuration;
using Microsoft.Extensions.Configuration;

using DucDang.Platform.Hosting.Exports;
namespace DucDang.Platform.Read.GraphQL;

/// <summary>
/// Shared GraphQL admin resolver helpers eliminating duplicated window validation, paging,
/// <see cref="TimeProvider"/> resolution, and DTO projection across microservice <c>AdminQueryType</c> schemas.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelAdminQueryHelpers
{
    /// <summary>Resolve Audit Filter.</summary>
    /// <param name="filter">filter.</param>
    /// <param name="timeProvider">time Provider.</param>
    /// <returns>Operation result.</returns>
    public static AdminAuditFilterInput ResolveAuditFilter(
        AdminAuditFilterInput? filter,
        TimeProvider? timeProvider = null)
    {
        var now = (timeProvider ?? TimeProvider.System).GetUtcNow();
        return filter ?? new AdminAuditFilterInput(now.AddDays(-30), now);
    }

    /// <summary>Resolve Activity Filter.</summary>
    /// <param name="filter">filter.</param>
    /// <param name="timeProvider">time Provider.</param>
    /// <returns>Operation result.</returns>
    public static AdminActivityFilterInput ResolveActivityFilter(
        AdminActivityFilterInput? filter,
        TimeProvider? timeProvider = null)
    {
        var now = (timeProvider ?? TimeProvider.System).GetUtcNow();
        return filter ?? new AdminActivityFilterInput(now.AddDays(-30), now);
    }

    /// <summary>Get Config Sections Async.</summary>
    /// <param name="mutationService">mutation Service.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public static async Task<IReadOnlyList<AdminConfigSectionDto>> GetConfigSectionsAsync(
        RuntimeConfigMutationService mutationService,
        IConfiguration configuration,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(mutationService);
        ArgumentNullException.ThrowIfNull(configuration);

        return AdminConfigGraphQlMapper.ToGraphQl(
            await mutationService.GetSectionsAsync(configuration, ct).ConfigureAwait(false));
    }

    /// <summary>Query Audit Logs Async.</summary>
    /// <param name="filter">filter.</param>
    /// <param name="page">page.</param>
    /// <param name="pageSize">page Size.</param>
    /// <param name="queryFunc">query Func.</param>
    /// <param name="timeProvider">time Provider.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public static async Task<AdminAuditPage> QueryAuditLogsAsync(
        AdminAuditFilterInput? filter,
        int page,
        int pageSize,
        Func<AdminAuditFilterInput, int, int, CancellationToken, Task<(IReadOnlyList<AdminAuditEntry> Items, int TotalCount, int Page, int PageSize, bool HasNextPage)>> queryFunc,
        TimeProvider? timeProvider = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(queryFunc);

        var resolved = ResolveAuditFilter(filter, timeProvider);
        AdminObservationQueryHelper.ValidatePagingAndWindow(resolved.FromUtc, resolved.ToUtc, page, pageSize);

        var res = await queryFunc(resolved, page, pageSize, ct).ConfigureAwait(false);
        return new AdminAuditPage(
            res.Items.Select(AdminAuditEntryDto.FromEntity).ToArray(),
            res.TotalCount,
            res.Page,
            res.PageSize,
            res.HasNextPage);
    }

    /// <summary>Query Activity Logs Async.</summary>
    /// <param name="filter">filter.</param>
    /// <param name="page">page.</param>
    /// <param name="pageSize">page Size.</param>
    /// <param name="queryFunc">query Func.</param>
    /// <param name="selector">selector.</param>
    /// <param name="timeProvider">time Provider.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public static async Task<AdminActivityPage> QueryActivityLogsAsync<TRecord>(
        AdminActivityFilterInput? filter,
        int page,
        int pageSize,
        Func<AdminActivityFilterInput, int, int, CancellationToken, Task<(IReadOnlyList<TRecord> Items, int TotalCount, int Page, int PageSize, bool HasNextPage)>> queryFunc,
        Func<TRecord, AdminActivityLogDto> selector,
        TimeProvider? timeProvider = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(queryFunc);
        ArgumentNullException.ThrowIfNull(selector);

        var resolved = ResolveActivityFilter(filter, timeProvider);
        AdminObservationQueryHelper.ValidatePagingAndWindow(resolved.FromUtc, resolved.ToUtc, page, pageSize);

        var res = await queryFunc(resolved, page, pageSize, ct).ConfigureAwait(false);
        return new AdminActivityPage(
            res.Items.Select(selector).ToArray(),
            res.TotalCount,
            res.Page,
            res.PageSize,
            res.HasNextPage);
    }
}
