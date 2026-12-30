using Microsoft.EntityFrameworkCore;

namespace DucDang.Platform.Hosting.Persistence;

/// <summary>
/// Atomically commits pending EF Core <see cref="DbContext"/> changes together with outgoing integration
/// messages via Wolverine's durable <c>IDbContextOutbox</c> when running on a relational provider, falling back to
/// plain <see cref="DbContext.SaveChangesAsync(CancellationToken)"/> plus bus publishing in test stores.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IEfCoreTransactionalOutbox
{
    /// <summary>
    /// Saves <paramref name="dbContext"/> and enqueues/publishes <paramref name="messages"/>.
    /// Returns <see langword="true"/> when an outbox or message bus dispatched the messages.
    /// </summary>
    Task<bool> SaveChangesAndPublishAsync(
        DbContext dbContext,
        IReadOnlyList<object> messages,
        CancellationToken ct = default);
}
