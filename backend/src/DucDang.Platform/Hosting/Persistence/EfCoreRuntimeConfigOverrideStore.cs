using DucDang.Platform.Primitives.Application.Admin;
using Microsoft.EntityFrameworkCore;

namespace DucDang.Platform.Hosting.Persistence;

/// <summary>
/// Shared Entity Framework Core implementation of <see cref="IRuntimeConfigOverrideStore"/>
/// operating on the service-isolated <c>service_config_overrides</c> and
/// <c>service_config_section_states</c> tables with monotonic section version checks.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class EfCoreRuntimeConfigOverrideStore<TDbContext>(
    TDbContext db,
    IEfCoreTransactionalOutbox? transactionalOutbox = null,
    IEnumerable<IRuntimeConfigMutationHook>? hooks = null) : IRuntimeConfigOverrideStore, IBatchRuntimeConfigSectionStateReader
    where TDbContext : DbContext
{
    private readonly IReadOnlyList<IRuntimeConfigMutationHook> _hooks = hooks?.ToArray() ?? [];

    /// <summary>Handles Atomic Audit And Outbox.</summary>
    public bool HandlesAtomicAuditAndOutbox => transactionalOutbox is not null;
    /// <summary>Load All Async.</summary>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public async Task<IReadOnlyList<ServiceConfigOverride>> LoadAllAsync(CancellationToken ct = default)
    {
        if (db.Database.IsRelational() && string.IsNullOrWhiteSpace(db.Database.GetConnectionString()))
        {
            return Array.Empty<ServiceConfigOverride>();
        }

        return await db.Set<ServiceConfigOverride>()
            .AsNoTracking()
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    /// <summary>Get Section State Async.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public async Task<ServiceConfigSectionState?> GetSectionStateAsync(string sectionKey, CancellationToken ct = default) =>
        await db.Set<ServiceConfigSectionState>()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SectionKey == sectionKey, ct)
            .ConfigureAwait(false);

    /// <summary>Load All Section States Async.</summary>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public async Task<IReadOnlyDictionary<string, ServiceConfigSectionState>> LoadAllSectionStatesAsync(CancellationToken ct = default)
    {
        var states = await db.Set<ServiceConfigSectionState>()
            .AsNoTracking()
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return states.ToDictionary(s => s.SectionKey, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Upsert Async.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="serializedValues">serialized Values.</param>
    /// <param name="adminId">admin Id.</param>
    /// <param name="nowUtc">now Utc.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public Task<ServiceConfigSectionState> UpsertAsync(
        string sectionKey,
        long expectedVersion,
        IReadOnlyDictionary<string, string> serializedValues,
        Guid adminId,
        DateTimeOffset nowUtc,
        CancellationToken ct = default) =>
        UpsertCoreAsync(sectionKey, expectedVersion, serializedValues, null, null, adminId, nowUtc, null, ct);

    /// <summary>Upsert Async.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="serializedValues">serialized Values.</param>
    /// <param name="adminId">admin Id.</param>
    /// <param name="nowUtc">now Utc.</param>
    /// <param name="metadata">metadata.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public Task<ServiceConfigSectionState> UpsertAsync(
        string sectionKey,
        long expectedVersion,
        IReadOnlyDictionary<string, string> serializedValues,
        Guid adminId,
        DateTimeOffset nowUtc,
        RuntimeConfigMutationMetadata? metadata,
        CancellationToken ct = default) =>
        UpsertCoreAsync(sectionKey, expectedVersion, serializedValues, null, null, adminId, nowUtc, metadata, ct);

    /// <summary>Upsert Atomic Async.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="serializedValues">serialized Values.</param>
    /// <param name="auditEntry">audit Entry.</param>
    /// <param name="outboxMessagesFactory">outbox Messages Factory.</param>
    /// <param name="adminId">admin Id.</param>
    /// <param name="nowUtc">now Utc.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public Task<ServiceConfigSectionState> UpsertAtomicAsync(
        string sectionKey,
        long expectedVersion,
        IReadOnlyDictionary<string, string> serializedValues,
        AdminAuditEntry auditEntry,
        Func<long, IReadOnlyList<object>> outboxMessagesFactory,
        Guid adminId,
        DateTimeOffset nowUtc,
        CancellationToken ct = default) =>
        UpsertCoreAsync(sectionKey, expectedVersion, serializedValues, auditEntry, outboxMessagesFactory, adminId, nowUtc, null, ct);

    /// <summary>Upsert Atomic Async.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="serializedValues">serialized Values.</param>
    /// <param name="auditEntry">audit Entry.</param>
    /// <param name="outboxMessagesFactory">outbox Messages Factory.</param>
    /// <param name="adminId">admin Id.</param>
    /// <param name="nowUtc">now Utc.</param>
    /// <param name="metadata">metadata.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public Task<ServiceConfigSectionState> UpsertAtomicAsync(
        string sectionKey,
        long expectedVersion,
        IReadOnlyDictionary<string, string> serializedValues,
        AdminAuditEntry auditEntry,
        Func<long, IReadOnlyList<object>> outboxMessagesFactory,
        Guid adminId,
        DateTimeOffset nowUtc,
        RuntimeConfigMutationMetadata? metadata,
        CancellationToken ct = default) =>
        UpsertCoreAsync(sectionKey, expectedVersion, serializedValues, auditEntry, outboxMessagesFactory, adminId, nowUtc, metadata, ct);

    /// <summary>Reset Field Async.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="fieldKey">field Key.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="adminId">admin Id.</param>
    /// <param name="nowUtc">now Utc.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public Task<ServiceConfigSectionState> ResetFieldAsync(
        string sectionKey,
        string fieldKey,
        long expectedVersion,
        Guid adminId,
        DateTimeOffset nowUtc,
        CancellationToken ct = default) =>
        ResetFieldCoreAsync(sectionKey, fieldKey, expectedVersion, null, null, adminId, nowUtc, null, ct);

    /// <summary>Reset Field Async.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="fieldKey">field Key.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="adminId">admin Id.</param>
    /// <param name="nowUtc">now Utc.</param>
    /// <param name="metadata">metadata.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public Task<ServiceConfigSectionState> ResetFieldAsync(
        string sectionKey,
        string fieldKey,
        long expectedVersion,
        Guid adminId,
        DateTimeOffset nowUtc,
        RuntimeConfigMutationMetadata? metadata,
        CancellationToken ct = default) =>
        ResetFieldCoreAsync(sectionKey, fieldKey, expectedVersion, null, null, adminId, nowUtc, metadata, ct);

    /// <summary>Reset Field Atomic Async.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="fieldKey">field Key.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="auditEntry">audit Entry.</param>
    /// <param name="outboxMessagesFactory">outbox Messages Factory.</param>
    /// <param name="adminId">admin Id.</param>
    /// <param name="nowUtc">now Utc.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public Task<ServiceConfigSectionState> ResetFieldAtomicAsync(
        string sectionKey,
        string fieldKey,
        long expectedVersion,
        AdminAuditEntry auditEntry,
        Func<long, IReadOnlyList<object>> outboxMessagesFactory,
        Guid adminId,
        DateTimeOffset nowUtc,
        CancellationToken ct = default) =>
        ResetFieldCoreAsync(sectionKey, fieldKey, expectedVersion, auditEntry, outboxMessagesFactory, adminId, nowUtc, null, ct);

    /// <summary>Reset Field Atomic Async.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="fieldKey">field Key.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="auditEntry">audit Entry.</param>
    /// <param name="outboxMessagesFactory">outbox Messages Factory.</param>
    /// <param name="adminId">admin Id.</param>
    /// <param name="nowUtc">now Utc.</param>
    /// <param name="metadata">metadata.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public Task<ServiceConfigSectionState> ResetFieldAtomicAsync(
        string sectionKey,
        string fieldKey,
        long expectedVersion,
        AdminAuditEntry auditEntry,
        Func<long, IReadOnlyList<object>> outboxMessagesFactory,
        Guid adminId,
        DateTimeOffset nowUtc,
        RuntimeConfigMutationMetadata? metadata,
        CancellationToken ct = default) =>
        ResetFieldCoreAsync(sectionKey, fieldKey, expectedVersion, auditEntry, outboxMessagesFactory, adminId, nowUtc, metadata, ct);

    /// <summary>Reset Section Async.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="adminId">admin Id.</param>
    /// <param name="nowUtc">now Utc.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public Task<ServiceConfigSectionState> ResetSectionAsync(
        string sectionKey,
        long expectedVersion,
        Guid adminId,
        DateTimeOffset nowUtc,
        CancellationToken ct = default) =>
        ResetSectionCoreAsync(sectionKey, expectedVersion, null, null, adminId, nowUtc, null, null, ct);

    /// <summary>Reset Section Async.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="adminId">admin Id.</param>
    /// <param name="nowUtc">now Utc.</param>
    /// <param name="excludedFieldKeys">excluded Field Keys.</param>
    /// <param name="metadata">metadata.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public Task<ServiceConfigSectionState> ResetSectionAsync(
        string sectionKey,
        long expectedVersion,
        Guid adminId,
        DateTimeOffset nowUtc,
        IReadOnlySet<string>? excludedFieldKeys,
        RuntimeConfigMutationMetadata? metadata = null,
        CancellationToken ct = default) =>
        ResetSectionCoreAsync(sectionKey, expectedVersion, null, null, adminId, nowUtc, excludedFieldKeys, metadata, ct);

    /// <summary>Reset Section Atomic Async.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="auditEntry">audit Entry.</param>
    /// <param name="outboxMessagesFactory">outbox Messages Factory.</param>
    /// <param name="adminId">admin Id.</param>
    /// <param name="nowUtc">now Utc.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public Task<ServiceConfigSectionState> ResetSectionAtomicAsync(
        string sectionKey,
        long expectedVersion,
        AdminAuditEntry auditEntry,
        Func<long, IReadOnlyList<object>> outboxMessagesFactory,
        Guid adminId,
        DateTimeOffset nowUtc,
        CancellationToken ct = default) =>
        ResetSectionCoreAsync(sectionKey, expectedVersion, auditEntry, outboxMessagesFactory, adminId, nowUtc, null, null, ct);

    /// <summary>Reset Section Atomic Async.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="auditEntry">audit Entry.</param>
    /// <param name="outboxMessagesFactory">outbox Messages Factory.</param>
    /// <param name="adminId">admin Id.</param>
    /// <param name="nowUtc">now Utc.</param>
    /// <param name="excludedFieldKeys">excluded Field Keys.</param>
    /// <param name="metadata">metadata.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public Task<ServiceConfigSectionState> ResetSectionAtomicAsync(
        string sectionKey,
        long expectedVersion,
        AdminAuditEntry auditEntry,
        Func<long, IReadOnlyList<object>> outboxMessagesFactory,
        Guid adminId,
        DateTimeOffset nowUtc,
        IReadOnlySet<string>? excludedFieldKeys,
        RuntimeConfigMutationMetadata? metadata = null,
        CancellationToken ct = default) =>
        ResetSectionCoreAsync(sectionKey, expectedVersion, auditEntry, outboxMessagesFactory, adminId, nowUtc, excludedFieldKeys, metadata, ct);

    private async Task<ServiceConfigSectionState> UpsertCoreAsync(
        string sectionKey,
        long expectedVersion,
        IReadOnlyDictionary<string, string> serializedValues,
        AdminAuditEntry? auditEntry,
        Func<long, IReadOnlyList<object>>? outboxMessagesFactory,
        Guid adminId,
        DateTimeOffset nowUtc,
        RuntimeConfigMutationMetadata? metadata,
        CancellationToken ct)
    {
        var state = await BumpSectionVersionAsync(sectionKey, expectedVersion, adminId, nowUtc, ct)
            .ConfigureAwait(false);

        var existingOverrides = await db.Set<ServiceConfigOverride>()
            .Where(o => o.SectionKey == sectionKey)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        foreach (var (fieldKey, serializedValue) in serializedValues)
        {
            var match = existingOverrides.FirstOrDefault(o =>
                string.Equals(o.FieldKey, fieldKey, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                db.Set<ServiceConfigOverride>().Add(new ServiceConfigOverride
                {
                    Id = Guid.NewGuid(),
                    SectionKey = sectionKey,
                    FieldKey = fieldKey,
                    SerializedValue = serializedValue,
                    UpdatedAtUtc = nowUtc,
                    UpdatedByAdminId = adminId
                });
            }
            else
            {
                match.FieldKey = fieldKey;
                match.SerializedValue = serializedValue;
                match.UpdatedAtUtc = nowUtc;
                match.UpdatedByAdminId = adminId;
            }
        }

        var ctx = BuildMutationContext(sectionKey, fieldKey: null, operation: "Update", adminId, nowUtc, state.Version, auditEntry, metadata);
        await CommitWithAuditAndOutboxAsync(sectionKey, expectedVersion, state.Version, auditEntry, outboxMessagesFactory, ctx, ct)
            .ConfigureAwait(false);
        return state;
    }

    private async Task<ServiceConfigSectionState> ResetFieldCoreAsync(
        string sectionKey,
        string fieldKey,
        long expectedVersion,
        AdminAuditEntry? auditEntry,
        Func<long, IReadOnlyList<object>>? outboxMessagesFactory,
        Guid adminId,
        DateTimeOffset nowUtc,
        RuntimeConfigMutationMetadata? metadata,
        CancellationToken ct)
    {
        var state = await BumpSectionVersionAsync(sectionKey, expectedVersion, adminId, nowUtc, ct)
            .ConfigureAwait(false);

        var sectionOverrides = await db.Set<ServiceConfigOverride>()
            .Where(o => o.SectionKey == sectionKey)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        var match = sectionOverrides.FirstOrDefault(o =>
            string.Equals(o.FieldKey, fieldKey, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            db.Set<ServiceConfigOverride>().Remove(match);
        }

        var ctx = BuildMutationContext(sectionKey, fieldKey, operation: "FieldReset", adminId, nowUtc, state.Version, auditEntry, metadata);
        await CommitWithAuditAndOutboxAsync(sectionKey, expectedVersion, state.Version, auditEntry, outboxMessagesFactory, ctx, ct)
            .ConfigureAwait(false);
        return state;
    }

    private async Task<ServiceConfigSectionState> ResetSectionCoreAsync(
        string sectionKey,
        long expectedVersion,
        AdminAuditEntry? auditEntry,
        Func<long, IReadOnlyList<object>>? outboxMessagesFactory,
        Guid adminId,
        DateTimeOffset nowUtc,
        IReadOnlySet<string>? excludedFieldKeys,
        RuntimeConfigMutationMetadata? metadata,
        CancellationToken ct)
    {
        var state = await BumpSectionVersionAsync(sectionKey, expectedVersion, adminId, nowUtc, ct)
            .ConfigureAwait(false);

        var sectionOverrides = await db.Set<ServiceConfigOverride>()
            .Where(o => o.SectionKey == sectionKey)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        var toRemove = excludedFieldKeys is { Count: > 0 }
            ? sectionOverrides.Where(o => !excludedFieldKeys.Any(ex => string.Equals(ex, o.FieldKey, StringComparison.OrdinalIgnoreCase))).ToList()
            : sectionOverrides;

        if (toRemove.Count > 0)
        {
            db.Set<ServiceConfigOverride>().RemoveRange(toRemove);
        }

        var ctx = BuildMutationContext(sectionKey, fieldKey: null, operation: "SectionReset", adminId, nowUtc, state.Version, auditEntry, metadata);
        await CommitWithAuditAndOutboxAsync(sectionKey, expectedVersion, state.Version, auditEntry, outboxMessagesFactory, ctx, ct)
            .ConfigureAwait(false);
        return state;
    }

    private async Task<ServiceConfigSectionState> BumpSectionVersionAsync(
        string sectionKey,
        long expectedVersion,
        Guid adminId,
        DateTimeOffset nowUtc,
        CancellationToken ct)
    {
        var state = await db.Set<ServiceConfigSectionState>()
            .FirstOrDefaultAsync(s => s.SectionKey == sectionKey, ct)
            .ConfigureAwait(false);

        var currentVersion = state?.Version ?? 0L;
        if (currentVersion != expectedVersion)
        {
            throw new RuntimeConfigConcurrencyException(sectionKey, expectedVersion, currentVersion);
        }

        if (state is null)
        {
            state = new ServiceConfigSectionState
            {
                SectionKey = sectionKey,
                Version = 1L,
                UpdatedAtUtc = nowUtc,
                UpdatedByAdminId = adminId
            };
            db.Set<ServiceConfigSectionState>().Add(state);
        }
        else
        {
            state.Version = currentVersion + 1L;
            state.UpdatedAtUtc = nowUtc;
            state.UpdatedByAdminId = adminId;
        }

        return state;
    }

    private static RuntimeConfigMutationContext BuildMutationContext(
        string sectionKey,
        string? fieldKey,
        string operation,
        Guid adminId,
        DateTimeOffset nowUtc,
        long newVersion,
        AdminAuditEntry? auditEntry,
        RuntimeConfigMutationMetadata? metadata) =>
        new(
            ServiceName: metadata?.ServiceName ?? auditEntry?.ServiceName ?? string.Empty,
            SectionKey: sectionKey,
            FieldKey: fieldKey,
            Operation: operation,
            AdminId: adminId,
            Reason: metadata?.Reason ?? auditEntry?.Reason ?? string.Empty,
            CorrelationId: metadata?.CorrelationId ?? auditEntry?.CorrelationId ?? string.Empty,
            NewVersion: newVersion,
            OccurredAtUtc: nowUtc);

    private async Task CommitWithAuditAndOutboxAsync(
        string sectionKey,
        long expectedVersion,
        long newVersion,
        AdminAuditEntry? auditEntry,
        Func<long, IReadOnlyList<object>>? outboxMessagesFactory,
        RuntimeConfigMutationContext mutationContext,
        CancellationToken ct)
    {
        if (auditEntry is not null)
        {
            await db.Set<AdminAuditEntry>().AddAsync(auditEntry, ct).ConfigureAwait(false);
        }

        var messages = outboxMessagesFactory?.Invoke(newVersion) ?? Array.Empty<object>();
        var useExplicitTx = db.Database.IsRelational()
            && db.Database.CurrentTransaction is null
            && (_hooks.Count > 0 || transactionalOutbox is null);

        await using var tx = useExplicitTx && transactionalOutbox is null
            ? await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false)
            : null;

        try
        {
            foreach (var hook in _hooks)
            {
                await hook.OnMutatingAsync(mutationContext, db, ct).ConfigureAwait(false);
            }

            if (transactionalOutbox is not null && messages.Count > 0)
            {
                await transactionalOutbox.SaveChangesAndPublishAsync(db, messages, ct).ConfigureAwait(false);
            }
            else
            {
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
            }

            if (tx is not null)
            {
                await tx.CommitAsync(ct).ConfigureAwait(false);
            }

            foreach (var hook in _hooks)
            {
                await hook.OnCommittedAsync(mutationContext, ct).ConfigureAwait(false);
            }
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            if (tx is not null)
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
            }

            db.ChangeTracker.Clear();
            var latest = await db.Set<ServiceConfigSectionState>()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SectionKey == sectionKey, ct)
                .ConfigureAwait(false);
            throw new RuntimeConfigConcurrencyException(sectionKey, expectedVersion, latest?.Version ?? expectedVersion);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null)
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
            }

            var latest = await db.Set<ServiceConfigSectionState>()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SectionKey == sectionKey, ct)
                .ConfigureAwait(false);
            throw new RuntimeConfigConcurrencyException(sectionKey, expectedVersion, latest?.Version ?? expectedVersion);
        }
        catch
        {
            if (tx is not null)
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
            }

            db.ChangeTracker.Clear();
            throw;
        }
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        if (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            return true;
        }

        // SQLite error code 19 (SQLITE_CONSTRAINT / UNIQUE constraint failed)
        var inner = ex.InnerException;
        if (inner is not null)
        {
            var prop = inner.GetType().GetProperty("SqliteErrorCode");
            if (prop?.GetValue(inner) is 19)
            {
                return true;
            }

            if (inner.Message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase)
                || inner.Message.Contains("23505", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
