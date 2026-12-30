using DucDang.Platform.Primitives.Application.Admin;
using Microsoft.EntityFrameworkCore;

namespace DucDang.Platform.Hosting.Persistence;

/// <summary>
/// Generic EF Core implementation of <see cref="IAdminAuditWriter"/> that persists append-only
/// <see cref="AdminAuditEntry"/> records using immediate <c>SaveChangesAsync</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class EfCoreAdminAuditWriter<TDbContext>(TDbContext context) : IAdminAuditWriter
    where TDbContext : DbContext
{
    /// <summary>Write Async.</summary>
    /// <param name="entry">entry.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public async Task WriteAsync(AdminAuditEntry entry, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await context.Set<AdminAuditEntry>().AddAsync(entry, ct).ConfigureAwait(false);
        await context.SaveChangesAsync(ct).ConfigureAwait(false);
    }
}
