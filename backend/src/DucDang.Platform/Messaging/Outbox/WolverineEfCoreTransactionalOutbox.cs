using DucDang.Platform.Hosting.Persistence;
using Microsoft.EntityFrameworkCore;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.RDBMS;
using Wolverine.Runtime;

namespace DucDang.Platform.Messaging.Outbox;

/// <summary>
/// Wolverine <see cref="IDbContextOutbox"/> implementation of <see cref="IEfCoreTransactionalOutbox"/>.
/// Strictly requires PostgreSQL durable transactional outbox (<see cref="IMessageDatabase"/> and <see cref="IDbContextOutbox"/>)
/// and fails closed with no non-atomic fallback if unconfigured.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class WolverineEfCoreTransactionalOutbox(
    IWolverineRuntime runtime,
    IMessageBus bus,
    IDbContextOutbox? outbox = null) : IEfCoreTransactionalOutbox
{
    /// <summary>Save Changes And Publish Async.</summary>
    /// <param name="dbContext">db Context.</param>
    /// <param name="messages">messages.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public async Task<bool> SaveChangesAndPublishAsync(
        DbContext dbContext,
        IReadOnlyList<object> messages,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(messages);
        _ = bus;

        var isPostgres = dbContext.Database.IsRelational()
            && string.Equals(dbContext.Database.ProviderName, "Npgsql.EntityFrameworkCore.PostgreSQL", StringComparison.OrdinalIgnoreCase);

        if (!isPostgres || outbox is null || runtime.Storage is not IMessageDatabase)
        {
            throw new InvalidOperationException(
                "Transactional outbox is not properly configured: PostgreSQL DbContext, Wolverine IDbContextOutbox, and IMessageDatabase persistence are required. Non-atomic fallback is disabled.");
        }

        try
        {
            var targetOutbox = outbox.ActiveContext is not null
                ? new DbContextOutbox(runtime, [])
                : outbox;

            targetOutbox.Enroll(dbContext);
            foreach (var message in messages)
            {
                await targetOutbox.PublishAsync(message).ConfigureAwait(false);
            }

            await targetOutbox.SaveChangesAndFlushMessagesAsync(global::Wolverine.Runtime.MultiFlushMode.AllowMultiples, ct).ConfigureAwait(false);
            return true;
        }
        catch
        {
            dbContext.ChangeTracker.Clear();
            throw;
        }
    }
}
