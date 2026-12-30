using DucDang.Platform.Primitives.Application.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// Synchronous in-memory <c>env://</c> secret source preserving deterministic test-host overrides with zero I/O.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class EnvironmentSecretSource : ISecretSource
{
    /// <inheritdoc />
    public string Name => "env";

    /// <inheritdoc />
    public int Priority => 0;

    /// <inheritdoc />
    public bool TryGetSecret(string secretKey, out string? value)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
        {
            value = null;
            return false;
        }

        value = Environment.GetEnvironmentVariable(secretKey);
        return value is not null;
    }
}

/// <summary>
/// Versioned secret value fetched asynchronously from a cloud secret vault.
/// </summary>
/// <param name="Value">Plaintext secret value kept strictly in memory.</param>
/// <param name="VersionId">Vault secret version identifier supporting rotation.</param>
/// <param name="FetchedAtUtc">UTC timestamp when retrieved.</param>
/// <remarks>
/// Never log or serialize <see cref="Value"/> (Constitution VI.5).
/// </remarks>
public sealed record CloudSecretValue(string Value, string VersionId, DateTimeOffset FetchedAtUtc);

/// <summary>
/// Asynchronous cloud secret vault provider implemented by <c>DucDang.Platform.Secrets.Gcp</c> and <c>DucDang.Platform.Secrets.Aws</c>.
/// </summary>
/// <remarks>
/// Called strictly during async pre-build hydration and background refresh — never synchronously on request paths (Constitution B12).
/// </remarks>
public interface IAsyncSecretVaultSource
{
    /// <summary>Diagnostic provider name.</summary>
    string Name { get; }

    /// <summary>Fetches a secret asynchronously from the backing vault.</summary>
    /// <param name="secretKey">Secret identifier after stripping <c>secret://</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Versioned secret value, or <see langword="null"/> if not found.</returns>
    Task<CloudSecretValue?> FetchSecretAsync(string secretKey, CancellationToken ct = default);
}

/// <summary>
/// Atomically swapped in-memory cache of hydrated cloud <c>secret://</c> values supporting zero-downtime rotation.
/// </summary>
/// <remarks>
/// Thread safety: immutable dictionary snapshots swapped atomically via <see cref="Volatile.Write{T}"/>.
/// </remarks>
public interface ICloudSecretCache : ISecretSource
{
    /// <summary>True when the most recent background refresh failed and last-known-good values remain active.</summary>
    bool IsDegraded { get; }

    /// <summary>Hydrates required secret references asynchronously before host build, failing fast if missing.</summary>
    /// <param name="sources">Registered cloud vault sources.</param>
    /// <param name="secretKeys">Secret identifiers to load.</param>
    /// <param name="required">When <see langword="true"/>, throws if any key cannot be resolved.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Number of secrets hydrated.</returns>
    Task<int> HydrateAsync(
        IReadOnlyList<IAsyncSecretVaultSource> sources,
        IReadOnlyCollection<string> secretKeys,
        bool required,
        CancellationToken ct = default);

    /// <summary>Refreshes cached secrets in the background, retaining last-known-good values on transient outages.</summary>
    /// <param name="sources">Registered cloud vault sources.</param>
    /// <param name="secretKeys">Secret identifiers to refresh.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing after snapshot update.</returns>
    Task RefreshAsync(
        IReadOnlyList<IAsyncSecretVaultSource> sources,
        IReadOnlyCollection<string> secretKeys,
        CancellationToken ct = default);
}

/// <summary>
/// Default thread-safe <see cref="ICloudSecretCache"/> preserving last-known-good values during vault outages.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class CloudSecretCache : ICloudSecretCache
{
    private Dictionary<string, CloudSecretValue> _snapshot = new(StringComparer.Ordinal);
    private int _isDegraded;

    /// <inheritdoc />
    public string Name => "secret-cache";

    /// <inheritdoc />
    public int Priority => 10;

    /// <inheritdoc />
    public bool IsDegraded => Volatile.Read(ref _isDegraded) == 1;

    /// <summary>Optional callback invoked after any secret snapshot value or version changes.</summary>
    public Action? OnSnapshotUpdated { get; set; }

    /// <inheritdoc />
    public bool TryGetSecret(string secretKey, out string? value)
    {
        var current = Volatile.Read(ref _snapshot);
        if (current.TryGetValue(secretKey, out var entry))
        {
            value = entry.Value;
            return true;
        }

        value = null;
        return false;
    }

    /// <inheritdoc />
    public async Task<int> HydrateAsync(
        IReadOnlyList<IAsyncSecretVaultSource> sources,
        IReadOnlyCollection<string> secretKeys,
        bool required,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(secretKeys);

        var next = new Dictionary<string, CloudSecretValue>(StringComparer.Ordinal);
        foreach (var key in secretKeys)
        {
            CloudSecretValue? resolved = null;
            foreach (var source in sources)
            {
                resolved = await source.FetchSecretAsync(key, ct).ConfigureAwait(false);
                if (resolved is not null)
                {
                    break;
                }
            }

            if (resolved is null)
            {
                if (required)
                {
                    throw new InvalidOperationException($"Required cloud secret '{key}' could not be hydrated from any registered vault source.");
                }

                continue;
            }

            next[key] = resolved;
        }

        Volatile.Write(ref _snapshot, next);
        Volatile.Write(ref _isDegraded, 0);
        OnSnapshotUpdated?.Invoke();
        return next.Count;
    }

    /// <inheritdoc />
    public async Task RefreshAsync(
        IReadOnlyList<IAsyncSecretVaultSource> sources,
        IReadOnlyCollection<string> secretKeys,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(secretKeys);

        var current = Volatile.Read(ref _snapshot);
        var next = new Dictionary<string, CloudSecretValue>(current, StringComparer.Ordinal);
        var hadError = false;
        var changed = false;

        foreach (var key in secretKeys)
        {
            CloudSecretValue? fetched = null;
            foreach (var source in sources)
            {
                try
                {
                    fetched = await source.FetchSecretAsync(key, ct).ConfigureAwait(false);
                    if (fetched is not null)
                    {
                        break;
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                    hadError = true;
                }
            }

            if (fetched is not null)
            {
                if (!next.TryGetValue(key, out var existing) || !string.Equals(existing.VersionId, fetched.VersionId, StringComparison.Ordinal))
                {
                    changed = true;
                }

                next[key] = fetched;
            }
        }

        Volatile.Write(ref _snapshot, next);
        Volatile.Write(ref _isDegraded, hadError ? 1 : 0);
        if (changed)
        {
            OnSnapshotUpdated?.Invoke();
        }
    }
}

/// <summary>
/// Periodic background worker refreshing hydrated cloud secrets (default every 5 minutes) with zero request-path calls.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class SecretRefreshBackgroundService : BackgroundService
{
    private readonly ICloudSecretCache _cache;
    private readonly IReadOnlyList<IAsyncSecretVaultSource> _sources;
    private readonly IReadOnlyCollection<string> _secretKeys;
    private readonly TimeSpan _interval;
    private readonly ILogger<SecretRefreshBackgroundService> _logger;

    /// <summary>Initializes the refresh worker.</summary>
    /// <param name="cache">In-memory secret cache.</param>
    /// <param name="sources">Registered vault sources.</param>
    /// <param name="secretKeys">Keys to refresh periodically.</param>
    /// <param name="interval">Refresh cadence (default 5 minutes).</param>
    /// <param name="logger">Structured logger.</param>
    public SecretRefreshBackgroundService(
        ICloudSecretCache cache,
        IReadOnlyList<IAsyncSecretVaultSource> sources,
        IReadOnlyCollection<string> secretKeys,
        TimeSpan interval,
        ILogger<SecretRefreshBackgroundService> logger)
    {
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(secretKeys);
        ArgumentNullException.ThrowIfNull(logger);
        _cache = cache;
        _sources = sources;
        _secretKeys = secretKeys;
        _interval = interval <= TimeSpan.Zero ? TimeSpan.FromMinutes(5) : interval;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            await _cache.RefreshAsync(_sources, _secretKeys, stoppingToken).ConfigureAwait(false);
            if (_cache.IsDegraded)
            {
                _logger.LogWarning("Cloud secret refresh degraded; retaining last-known-good secret values.");
            }
        }
    }
}
