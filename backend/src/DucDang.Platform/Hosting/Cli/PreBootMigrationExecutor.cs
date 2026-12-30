using DucDang.Platform.Primitives.Application.Cli;
using Npgsql;

namespace DucDang.Platform.Hosting.Cli;

/// <summary>
/// Executes Stage-1 pre-deployment database migrations in fixed phase order under a per-schema PostgreSQL advisory lock.
/// </summary>
/// <remarks>
/// Order: (1) Schema &amp; extensions, (2) Application relational/event store, (3) Messaging store, (4) Verification.
/// Requires only <c>Database:MigrationConnectionString</c> and exits <c>0</c> on success or non-zero on failure.
/// </remarks>
public sealed class PreBootMigrationExecutor
{
    private readonly IReadOnlyList<IMigrationStep> _steps;
    private readonly Func<string, string, Func<CancellationToken, Task>, CancellationToken, Task>? _advisoryLockRunner;

    /// <summary>Initializes the executor with registered migration steps and optional advisory-lock wrapper.</summary>
    /// <param name="steps">Discrete migration steps executed sorted by <see cref="IMigrationStep.Order"/>.</param>
    /// <param name="advisoryLockRunner">Optional custom lock wrapper (defaults to PostgreSQL session advisory lock).</param>
    public PreBootMigrationExecutor(
        IEnumerable<IMigrationStep> steps,
        Func<string, string, Func<CancellationToken, Task>, CancellationToken, Task>? advisoryLockRunner = null)
    {
        ArgumentNullException.ThrowIfNull(steps);
        _steps = steps.OrderBy(static s => (int)s.Order).ThenBy(static s => s.Name, StringComparer.Ordinal).ToList();
        _advisoryLockRunner = advisoryLockRunner;
    }

    /// <summary>Executes all registered migration steps serially inside a per-schema advisory lock.</summary>
    /// <param name="migrationConnectionString">Privileged DDL-capable PostgreSQL connection string.</param>
    /// <param name="schemaName">Target isolated PostgreSQL schema.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>0</c> when all steps succeed; <c>1</c> when connection string/schema invalid or a step fails.</returns>
    public async Task<int> ExecuteAsync(
        string? migrationConnectionString,
        string schemaName,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(migrationConnectionString) || string.IsNullOrWhiteSpace(schemaName))
        {
            return 1;
        }

        async Task RunStepsAsync(CancellationToken token)
        {
            foreach (var step in _steps)
            {
                await step.ExecuteAsync(migrationConnectionString, schemaName, token).ConfigureAwait(false);
            }
        }

        if (_advisoryLockRunner is not null)
        {
            await _advisoryLockRunner(migrationConnectionString, schemaName, RunStepsAsync, ct).ConfigureAwait(false);
            return 0;
        }

        var lockKey = ComputeStableAdvisoryLockKey($"platform_migrate_{schemaName}");
        await using var conn = new NpgsqlConnection(migrationConnectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);

        await using (var lockCmd = conn.CreateCommand())
        {
            lockCmd.CommandText = "SELECT pg_advisory_lock(@key)";
            lockCmd.Parameters.AddWithValue("key", lockKey);
            await lockCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        try
        {
            await RunStepsAsync(ct).ConfigureAwait(false);
            return 0;
        }
        finally
        {
            await using var unlockCmd = conn.CreateCommand();
            unlockCmd.CommandText = "SELECT pg_advisory_unlock(@key)";
            unlockCmd.Parameters.AddWithValue("key", lockKey);
            await unlockCmd.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    private static long ComputeStableAdvisoryLockKey(string value)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value));
        return BitConverter.ToInt64(bytes, 0);
    }
}
