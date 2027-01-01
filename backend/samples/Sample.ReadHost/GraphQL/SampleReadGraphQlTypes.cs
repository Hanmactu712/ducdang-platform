using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Exports;
using DucDang.Platform.Read.GraphQL;
using HotChocolate;
using HotChocolate.Data;
using HotChocolate.Types;
using Microsoft.EntityFrameworkCore;
using Sample.Contracts;
using Sample.ReadHost.Persistence;

namespace Sample.ReadHost.GraphQL;

/// <summary>
/// Read-only consumer GraphQL query type exposing cursor-paged, filterable, sortable projections.
/// </summary>
public sealed class SampleReadQuery
{
    /// <summary>Returns the reference sample host identifier.</summary>
    public string SampleService() => SampleTopologyCatalog.ReadServiceName;

    /// <summary>Returns cursor-paged sample order projections.</summary>
    [UsePaging(IncludeTotalCount = true, DefaultPageSize = 10, MaxPageSize = 50)]
    [UseFiltering]
    [UseSorting]
    public IQueryable<SampleOrderProjection> Orders([Service] SampleReadDbContext db) =>
        db.Orders.AsNoTracking().OrderByDescending(o => o.OrderNumber);

    /// <summary>Looks up a single order projection by ID.</summary>
    public Task<SampleOrderProjection?> OrderById(Guid orderId, [Service] SampleReadDbContext db, CancellationToken ct) =>
        db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.OrderId == orderId, ct);

    /// <summary>Returns cursor-paged Vietnam e-invoice projections.</summary>
    [UsePaging(IncludeTotalCount = true, DefaultPageSize = 10, MaxPageSize = 50)]
    [UseFiltering]
    [UseSorting]
    public IQueryable<SampleInvoiceProjection> Invoices([Service] SampleReadDbContext db) =>
        db.Invoices.AsNoTracking().OrderByDescending(i => i.IssuedAtUtc);

    /// <summary>Looks up a single e-invoice projection by deterministic transaction UUID.</summary>
    public Task<SampleInvoiceProjection?> InvoiceByTransactionUuid(
        string transactionUuid,
        [Service] SampleReadDbContext db,
        CancellationToken ct) =>
        db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.TransactionUuid == transactionUuid, ct);
}

/// <summary>
/// Isolated read-only admin GraphQL query schema mounted at <c>/graphql/admin</c>.
/// Demonstrates <see cref="KernelAdminQueryHelpers"/> and <see cref="AdminServiceInfoDto"/>.
/// </summary>
public sealed class SampleReadAdminQuery
{
    /// <summary>Returns service name and admin schema version metadata.</summary>
    public AdminServiceInfoDto ServiceInfo() =>
        new(SampleTopologyCatalog.ReadServiceName, KernelGraphQlExtensions.AdminSchemaVersion);

    /// <summary>Returns manageable runtime configuration sections for <c>sample-read</c>.</summary>
    public Task<IReadOnlyList<AdminConfigSectionDto>> ConfigSections(
        [Service] RuntimeConfigMutationService mutationService,
        [Service] IConfiguration configuration,
        CancellationToken ct) =>
        KernelAdminQueryHelpers.GetConfigSectionsAsync(mutationService, configuration, ct);

    /// <summary>Queries bounded administrator audit logs.</summary>
    public Task<AdminAuditPage> AuditLogs(
        AdminAuditFilterInput? filter,
        int page,
        int pageSize,
        [Service] SampleReadDbContext db,
        [Service] TimeProvider timeProvider,
        CancellationToken ct) =>
        KernelAdminQueryHelpers.QueryAuditLogsAsync(
            filter,
            page <= 0 ? 1 : page,
            pageSize <= 0 ? 20 : pageSize,
            async (resolved, p, ps, token) =>
            {
                var query = db.AdminAuditEntries.AsNoTracking()
                    .Where(e => e.OccurredAtUtc >= resolved.FromUtc && e.OccurredAtUtc <= resolved.ToUtc);

                if (!string.IsNullOrWhiteSpace(resolved.Action))
                {
                    query = query.Where(e => e.Action == resolved.Action);
                }

                if (!string.IsNullOrWhiteSpace(resolved.CorrelationId))
                {
                    query = query.Where(e => e.CorrelationId == resolved.CorrelationId);
                }

                var total = await query.CountAsync(token).ConfigureAwait(false);
                var items = await query
                    .OrderByDescending(e => e.OccurredAtUtc)
                    .Skip((p - 1) * ps)
                    .Take(ps)
                    .ToListAsync(token)
                    .ConfigureAwait(false);

                return (items, total, p, ps, p * ps < total);
            },
            timeProvider,
            ct);
}

/// <summary>
/// Live GraphQL subscription type demonstrating real-time order projection updates
/// (backed by in-memory pub/sub locally, or Redis subscriptions in Docker Compose).
/// </summary>
public sealed class SampleReadSubscription
{
    /// <summary>Streams updated <see cref="SampleOrderProjection"/> payloads as write events arrive.</summary>
    [Subscribe]
    [Topic(nameof(OnOrderUpdated))]
    public SampleOrderProjection OnOrderUpdated([EventMessage] SampleOrderProjection order) => order;
}
