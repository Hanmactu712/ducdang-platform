namespace DucDang.Platform.Primitives.Application.Configuration;

/// <summary>
/// Extension point resolving external secret references (<c>env://</c>, <c>secret://</c>) without coupling services to vault SDKs.
/// </summary>
/// <remarks>
/// <c>env://</c> resolves synchronously in-memory; cloud <c>secret://</c> sources hydrate asynchronously pre-build and refresh in the background.
/// </remarks>
public interface ISecretSource
{
    /// <summary>Diagnostic source name (never log secret values).</summary>
    string Name { get; }

    /// <summary>Resolution priority; higher values are consulted first (built-in env source uses <c>0</c>).</summary>
    int Priority { get; }

    /// <summary>Attempts to resolve a secret by key from the source's in-memory snapshot.</summary>
    /// <param name="secretKey">Identifier after stripping scheme prefix.</param>
    /// <param name="value">Resolved secret value when found.</param>
    /// <returns><see langword="true"/> if found; otherwise <see langword="false"/>.</returns>
    bool TryGetSecret(string secretKey, out string? value);
}

/// <summary>
/// Startup guard verifying least-privilege runtime PostgreSQL role isolation in non-development environments.
/// </summary>
/// <remarks>
/// Blocks superuser, <c>BYPASSRLS</c>, DDL/CREATE privileges, and cross-schema grants on runtime connections (Constitution X).
/// </remarks>
public interface IDatabasePrivilegeGuard
{
    /// <summary>Inspects role and schema grants and fails fast if runtime privileges exceed <paramref name="expectedSchema"/>.</summary>
    /// <param name="connectionString">Runtime PostgreSQL connection string.</param>
    /// <param name="expectedSchema">Isolated service schema name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing when verification passes.</returns>
    Task VerifyRuntimePrivilegesAsync(string connectionString, string expectedSchema, CancellationToken ct = default);
}

/// <summary>
/// Bounded in-memory background work queue propagating ambient correlation and trace context.
/// </summary>
/// <typeparam name="TItem">Queued work item type.</typeparam>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IKernelBackgroundQueue<in TItem>
{
    /// <summary>Enqueues an item for background execution preserving caller correlation context.</summary>
    /// <param name="item">Work item payload.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>ValueTask completing once queued.</returns>
    ValueTask EnqueueAsync(TItem item, CancellationToken ct = default);
}
