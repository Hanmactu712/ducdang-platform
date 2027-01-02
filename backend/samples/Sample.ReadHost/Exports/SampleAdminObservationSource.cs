using System.Runtime.CompilerServices;
using DucDang.Platform.Hosting.Exports;
using DucDang.Platform.Primitives.Application.Admin;
using Microsoft.EntityFrameworkCore;
using Sample.ReadHost.Persistence;

namespace Sample.ReadHost.Exports;

/// <summary>
/// Implements <see cref="IKernelAdminObservationSource"/> backed by <see cref="SampleReadDbContext"/>
/// to power <c>GET /api/v1/admin/exports/audit-logs</c> on <c>Sample.ReadHost</c>.
/// </summary>
public sealed class SampleAdminObservationSource(SampleReadDbContext db) : IKernelAdminObservationSource
{
    /// <inheritdoc />
    public async Task<(int MatchedCount, IAsyncEnumerable<AdminAuditEntry> Rows)> PrepareAuditExportAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        string? correlationId,
        string? action,
        CancellationToken ct = default)
    {
        var query = db.AdminAuditEntries.AsNoTracking()
            .Where(e => e.OccurredAtUtc >= fromUtc && e.OccurredAtUtc <= toUtc);

        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            query = query.Where(e => e.CorrelationId == correlationId);
        }

        if (!string.IsNullOrWhiteSpace(action))
        {
            query = query.Where(e => e.Action == action);
        }

        var count = await query.CountAsync(ct).ConfigureAwait(false);
        return (count, StreamAsync(query.OrderByDescending(e => e.OccurredAtUtc), ct));
    }

    private static async IAsyncEnumerable<AdminAuditEntry> StreamAsync(
        IQueryable<AdminAuditEntry> query,
        [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var row in query.AsAsyncEnumerable().WithCancellation(ct).ConfigureAwait(false))
        {
            yield return row;
        }
    }
}
