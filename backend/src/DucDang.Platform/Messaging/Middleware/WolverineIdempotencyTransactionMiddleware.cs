using DucDang.Platform.Primitives.Application.Idempotency;

namespace DucDang.Platform.Messaging.Middleware;

/// <summary>
/// Wolverine Step-5 transaction middleware finalizing two-phase HTTP <c>Idempotency-Key</c> response snapshots
/// inside the command's active outbox/domain transaction (<c>Tx2</c>, <c>RPO = 0</c>).
/// </summary>
/// <remarks>
/// Executes inside <c>Constitution B5</c> Step 5 (<c>AutoApplyTransactions</c>) so domain mutations,
/// outbound integration events, and cached idempotency snapshots commit atomically.
/// </remarks>
public static class WolverineIdempotencyTransactionMiddleware
{
    /// <summary>Stages the canonical <c>Tx2</c> response snapshot when an active <c>Tx1</c> lease is present.</summary>
    /// <param name="executionContext">Scoped per-request idempotency execution context.</param>
    /// <param name="store">Store-agnostic persistence port.</param>
    /// <param name="handlerResult">Return value produced by the Wolverine command handler.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once staged inside the active transaction.</returns>
    public static async Task FinalizeAsync(
        IHttpIdempotencyExecutionContext executionContext,
        IHttpIdempotencyStore store,
        object? handlerResult,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(executionContext);
        ArgumentNullException.ThrowIfNull(store);

        if (executionContext.ActiveKey is not { } key || executionContext.IsFinalizedInTransaction)
        {
            return;
        }

        var snapshot = executionContext.FormatSnapshot(handlerResult);
        var status = snapshot.StatusCode >= 400
            ? HttpIdempotencyStatus.FailedDeterministic
            : HttpIdempotencyStatus.Completed;

        await store.StageFinalizationInCurrentTransactionAsync(
            key,
            status,
            snapshot,
            executionContext.ExpiresAtUtc,
            ct).ConfigureAwait(false);
        executionContext.MarkFinalizedInTransaction();
    }
}
