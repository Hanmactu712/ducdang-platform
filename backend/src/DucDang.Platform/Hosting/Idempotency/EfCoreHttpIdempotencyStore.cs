using DucDang.Platform.Primitives.Application.Idempotency;
using Microsoft.EntityFrameworkCore;

namespace DucDang.Platform.Hosting.Idempotency;

/// <summary>
/// EF Core implementation of <see cref="IHttpIdempotencyStore"/> enforcing atomic <c>Tx1</c> lease acquisition,
/// <c>Tx2</c> snapshot staging, TTL expiration cleanup, and GDPR user-record erasure.
/// </summary>
/// <typeparam name="TDbContext">Service-owned EF Core <see cref="DbContext"/> mapping <see cref="HttpIdempotencyRecord"/>.</typeparam>
/// <param name="db">Scoped database context.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class EfCoreHttpIdempotencyStore<TDbContext>(TDbContext db) : IHttpIdempotencyStore
    where TDbContext : DbContext
{
    private readonly DbSet<HttpIdempotencyRecord> _set = (db ?? throw new ArgumentNullException(nameof(db))).Set<HttpIdempotencyRecord>();

    /// <inheritdoc />
    public async Task<IdempotencyLeaseResult> TryAcquireLeaseAsync(
        HttpIdempotencyRecord record,
        DateTimeOffset utcNow,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        var existing = await _set.AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.ServiceName == record.ServiceName
                && x.ActorScope == record.ActorScope
                && x.RouteKey == record.RouteKey
                && x.IdempotencyKey == record.IdempotencyKey,
                ct)
            .ConfigureAwait(false);

        if (existing is null)
        {
            _set.Add(record);
            try
            {
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                db.Entry(record).State = EntityState.Detached;
                return new IdempotencyLeaseResult(IdempotencyLeaseOutcome.Acquired, record);
            }
            catch (DbUpdateException)
            {
                db.Entry(record).State = EntityState.Detached;
                existing = await _set.AsNoTracking()
                    .FirstOrDefaultAsync(x =>
                        x.ServiceName == record.ServiceName
                        && x.ActorScope == record.ActorScope
                        && x.RouteKey == record.RouteKey
                        && x.IdempotencyKey == record.IdempotencyKey,
                        ct)
                    .ConfigureAwait(false);
                if (existing is null)
                {
                    throw;
                }
            }
        }

        if (!string.Equals(existing.RequestFingerprintHmac, record.RequestFingerprintHmac, StringComparison.Ordinal))
        {
            return new IdempotencyLeaseResult(IdempotencyLeaseOutcome.PayloadMismatch, existing);
        }

        if (existing.Status is HttpIdempotencyStatus.Completed or HttpIdempotencyStatus.FailedDeterministic)
        {
            return new IdempotencyLeaseResult(IdempotencyLeaseOutcome.Replay, existing);
        }

        if (existing.LeaseExpiresAtUtc <= utcNow)
        {
            var claimed = await _set
                .Where(x =>
                    x.ServiceName == record.ServiceName
                    && x.ActorScope == record.ActorScope
                    && x.RouteKey == record.RouteKey
                    && x.IdempotencyKey == record.IdempotencyKey
                    && x.Status == HttpIdempotencyStatus.InProgress
                    && x.LeaseExpiresAtUtc <= utcNow)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.LeaseExpiresAtUtc, record.LeaseExpiresAtUtc)
                    .SetProperty(x => x.ExpiresAtUtc, record.ExpiresAtUtc),
                    ct)
                .ConfigureAwait(false);

            if (claimed > 0)
            {
                return new IdempotencyLeaseResult(IdempotencyLeaseOutcome.Acquired, record);
            }
        }

        return new IdempotencyLeaseResult(IdempotencyLeaseOutcome.InProgressConflict, existing);
    }

    /// <inheritdoc />
    public Task UpdatePreflightMarkerAsync(HttpIdempotencyRecordKey key, string preflightMarkerJson, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _set
            .Where(x =>
                x.ServiceName == key.ServiceName
                && x.ActorScope == key.ActorScope
                && x.RouteKey == key.RouteKey
                && x.IdempotencyKey == key.IdempotencyKey)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.PreflightMarkerJson, preflightMarkerJson), ct);
    }

    /// <inheritdoc />
    public async Task StageFinalizationInCurrentTransactionAsync(
        HttpIdempotencyRecordKey key,
        HttpIdempotencyStatus status,
        HttpIdempotencyResponseSnapshot snapshot,
        DateTimeOffset expiresAtUtc,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(snapshot);

        var entity = await _set
            .FirstOrDefaultAsync(x =>
                x.ServiceName == key.ServiceName
                && x.ActorScope == key.ActorScope
                && x.RouteKey == key.RouteKey
                && x.IdempotencyKey == key.IdempotencyKey,
                ct)
            .ConfigureAwait(false);

        if (entity is null)
        {
            return;
        }

        entity.Status = status;
        entity.ResponseStatusCode = snapshot.StatusCode;
        entity.ResponseSyncHeadersJson = snapshot.SyncHeadersJson;
        entity.ResponseBodyJson = snapshot.BodyJson;
        entity.ExpiresAtUtc = expiresAtUtc;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task ReleaseLeaseAsync(HttpIdempotencyRecordKey key, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _set
            .Where(x =>
                x.ServiceName == key.ServiceName
                && x.ActorScope == key.ActorScope
                && x.RouteKey == key.RouteKey
                && x.IdempotencyKey == key.IdempotencyKey
                && x.Status == HttpIdempotencyStatus.InProgress)
            .ExecuteDeleteAsync(ct);
    }

    /// <inheritdoc />
    public Task<int> PurgeExpiredAsync(DateTimeOffset utcNow, int batchSize = 500, CancellationToken ct = default) =>
        _set.Where(x => x.ExpiresAtUtc <= utcNow)
            .OrderBy(x => x.ExpiresAtUtc)
            .Take(Math.Clamp(batchSize, 1, 5000))
            .ExecuteDeleteAsync(ct);

    /// <inheritdoc />
    public Task<int> PurgeByUserAsync(Guid userId, CancellationToken ct = default) =>
        userId == Guid.Empty
            ? Task.FromResult(0)
            : _set.Where(x => x.ActorUserId == userId).ExecuteDeleteAsync(ct);
}
