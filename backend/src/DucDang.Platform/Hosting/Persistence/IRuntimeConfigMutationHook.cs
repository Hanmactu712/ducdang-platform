using DucDang.Platform.Primitives.Application.Admin;
using Microsoft.EntityFrameworkCore;

namespace DucDang.Platform.Hosting.Persistence;

/// <summary>
/// Per-service transactional hook invoked inside <see cref="EfCoreRuntimeConfigOverrideStore{TDbContext}"/>
/// before committing runtime configuration updates or resets, enabling atomic domain audit writes
/// (e.g., <c>SafetyAuditEvent</c> with <c>Stage = PolicyChange</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IRuntimeConfigMutationHook
{
    /// <summary>
    /// Executes additional persistence work inside the same <paramref name="db"/> transaction.
    /// </summary>
    Task OnMutatingAsync(RuntimeConfigMutationContext ctx, DbContext db, CancellationToken ct);

    /// <summary>
    /// Invoked only after the database transaction has committed successfully.
    /// </summary>
    Task OnCommittedAsync(RuntimeConfigMutationContext ctx, CancellationToken ct) => Task.CompletedTask;
}
