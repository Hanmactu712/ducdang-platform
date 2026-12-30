namespace DucDang.Platform.Primitives.Application.Cli;

/// <summary>
/// Execution stage for commands registered in the platform host's two-stage CLI registry.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum HostCliCommandStage
{
    /// <summary>Stage 1: runs before HTTP binding, runtime privilege checks, workers, or broker listeners start.</summary>
    PreBoot = 1,

    /// <summary>Stage 2: runs after the DI container is built without binding HTTP listeners.</summary>
    HostInitialized = 2
}

/// <summary>
/// Contract for a named CLI verb registered in <c>HostCliCommandRegistry</c>.
/// </summary>
/// <remarks>
/// Allows a single immutable digest-pinned container image to serve both runtime HTTP/workers and one-shot migration jobs.
/// </remarks>
public interface IHostCliCommand
{
    /// <summary>Execution stage determining whether DI host initialization runs before this command.</summary>
    HostCliCommandStage Stage { get; }

    /// <summary>Command verbs/flags triggering this handler (case-insensitive, e.g. <c>--migrate-only</c>, <c>migrate</c>).</summary>
    IReadOnlyList<string> Verbs { get; }

    /// <summary>Executes the CLI command and returns a process exit code (<c>0</c> = success).</summary>
    /// <param name="args">Full command-line arguments passed to the host process.</param>
    /// <param name="serviceProvider">Built host service provider for Stage 2; <see langword="null"/> during Stage 1.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Process exit code.</returns>
    Task<int> ExecuteAsync(string[] args, IServiceProvider? serviceProvider, CancellationToken ct = default);
}

/// <summary>
/// Ordered execution phase within pre-deployment <c>--migrate-only</c> execution.
/// </summary>
/// <remarks>
/// Steps execute in ascending numeric order inside a per-schema PostgreSQL session advisory lock.
/// </remarks>
public enum MigrationStepOrder
{
    /// <summary>Step 1: ensure target PostgreSQL schema and required extensions exist.</summary>
    SchemaAndExtensions = 10,

    /// <summary>Step 2: apply EF Core relational migrations and/or Marten event-store schema updates.</summary>
    ApplicationStore = 20,

    /// <summary>Step 3: apply durable messaging inbox/outbox schema migrations.</summary>
    MessagingStore = 30,

    /// <summary>Step 4: verify post-migration schema readiness and required tables.</summary>
    Verification = 40
}

/// <summary>
/// Single discrete step executed by <c>PreBootMigrationExecutor</c> under <c>Database:MigrationConnectionString</c>.
/// </summary>
/// <remarks>
/// Concurrency: serialized across replicas using a PostgreSQL session advisory lock keyed by schema name.
/// </remarks>
public interface IMigrationStep
{
    /// <summary>Human-readable step identifier for structured migration logs.</summary>
    string Name { get; }

    /// <summary>Execution phase ordering (ascending).</summary>
    MigrationStepOrder Order { get; }

    /// <summary>Executes the migration step against the privileged migration connection string.</summary>
    /// <param name="migrationConnectionString">DDL-capable PostgreSQL connection string.</param>
    /// <param name="schemaName">Target isolated database schema name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing when the step finishes.</returns>
    Task ExecuteAsync(string migrationConnectionString, string schemaName, CancellationToken ct = default);
}
