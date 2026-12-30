using System.Data;
using DucDang.Platform.Hosting.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Persistence;

/// <summary>
/// Controls environment-gated startup schema migrations across EF Core, Marten, and Wolverine,
/// acquiring a per-schema PostgreSQL advisory lock when startup migrations run.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelDatabaseMigrationRunner
{
    /// <summary>
    /// Determines whether automatic schema migrations / DDL should run on host startup.
    /// Always returns <c>false</c> outside <c>Development</c>, <c>IntegrationTest</c>, and <c>Testing</c>
    /// (i.e. never in <c>Staging</c> or <c>Production</c>), and requires configured
    /// <c>Database:MigrationConnectionString</c> when enabled in Dev/Test environments.
    /// </summary>
    public static bool ShouldRunStartupMigrations(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        if (!KernelSecretResolver.IsDevelopmentOrTest(environment))
        {
            return false;
        }

        var skipLegacy = configuration["SKIP_STARTUP_MIGRATIONS"];
        if (string.Equals(skipLegacy, "true", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var migrationConnString = configuration[$"{KernelDatabaseMigrationOptions.SectionName}:MigrationConnectionString"];
        if (string.IsNullOrWhiteSpace(migrationConnString))
        {
            return false;
        }

        var explicitSetting = configuration[$"{KernelDatabaseMigrationOptions.SectionName}:{nameof(KernelDatabaseMigrationOptions.EnableStartupMigrations)}"];
        if (bool.TryParse(explicitSetting, out var enabled))
        {
            return enabled;
        }

        return environment.IsDevelopment();
    }

    /// <summary>
    /// Runs EF Core migrations for <typeparamref name="TDbContext"/> when <see cref="ShouldRunStartupMigrations"/>
    /// returns <c>true</c>, guarding execution with a PostgreSQL session advisory lock and bounded retries.
    /// </summary>
    public static async Task MigrateEfCoreWithAdvisoryLockAsync<TDbContext>(
        IServiceProvider services,
        IConfiguration configuration,
        IHostEnvironment environment,
        string schemaName,
        CancellationToken ct = default)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentException.ThrowIfNullOrWhiteSpace(schemaName);

        if (!ShouldRunStartupMigrations(configuration, environment))
        {
            return;
        }

        var opts = services.GetService<IOptions<KernelDatabaseMigrationOptions>>()?.Value
            ?? new KernelDatabaseMigrationOptions();
        var logger = services.GetService<ILoggerFactory>()?.CreateLogger("DucDang.Platform.Migrations");

        var lockKey = $"platform_migrate_{schemaName}";
        var maxAttempts = Math.Clamp(opts.MigrationMaxRetries, 1, 20);

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                await using var scope = services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<TDbContext>();

                if (!db.Database.IsRelational())
                {
                    await db.Database.EnsureCreatedAsync(ct).ConfigureAwait(false);
                    return;
                }

                var migrationConnectionString = configuration[$"{KernelDatabaseMigrationOptions.SectionName}:MigrationConnectionString"];
                if (string.IsNullOrWhiteSpace(migrationConnectionString))
                {
                    throw new InvalidOperationException(
                        "Database:MigrationConnectionString must be configured when startup migrations execute against a relational database.");
                }

                db.Database.SetConnectionString(migrationConnectionString);
                var conn = db.Database.GetDbConnection();
                var shouldClose = conn.State != ConnectionState.Open;
                if (shouldClose)
                {
                    await conn.OpenAsync(ct).ConfigureAwait(false);
                }

                var lockAcquired = false;
                try
                {
                    lockAcquired = await TryAcquireAdvisoryLockAsync(
                        conn,
                        lockKey,
                        TimeSpan.FromSeconds(Math.Clamp(opts.AdvisoryLockTimeoutSeconds, 5, 600)),
                        ct).ConfigureAwait(false);

                    if (!lockAcquired)
                    {
                        throw new TimeoutException($"Could not acquire PostgreSQL advisory lock '{lockKey}'.");
                    }

                    logger?.LogInformation("Running EF Core startup migrations for schema '{Schema}' ({DbContext}).", schemaName, typeof(TDbContext).Name);
                    await db.Database.MigrateAsync(ct).ConfigureAwait(false);
                    logger?.LogInformation("Completed EF Core startup migrations for schema '{Schema}'.", schemaName);
                    return;
                }
                finally
                {
                    if (lockAcquired)
                    {
                        await ReleaseAdvisoryLockSafeAsync(conn, lockKey).ConfigureAwait(false);
                    }

                    if (shouldClose && conn.State == ConnectionState.Open)
                    {
                        await conn.CloseAsync().ConfigureAwait(false);
                    }
                }
            }
            catch (Exception ex) when (attempt < maxAttempts && !ct.IsCancellationRequested)
            {
                var delay = TimeSpan.FromSeconds(Math.Min(30, Math.Pow(2, attempt - 1)));
                logger?.LogWarning(
                    ex,
                    "Migration attempt {Attempt}/{MaxAttempts} for schema '{Schema}' failed; retrying in {DelaySeconds}s.",
                    attempt,
                    maxAttempts,
                    schemaName,
                    delay.TotalSeconds);
                await Task.Delay(delay, ct).ConfigureAwait(false);
            }
        }
    }

    private static async Task<bool> TryAcquireAdvisoryLockAsync(
        System.Data.Common.DbConnection connection,
        string lockKey,
        TimeSpan timeout,
        CancellationToken ct)
    {
        var timeProvider = TimeProvider.System;
        var deadline = timeProvider.GetUtcNow() + timeout;
        while (timeProvider.GetUtcNow() <= deadline)
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT pg_try_advisory_lock(hashtext(@lockKey));";
            var param = cmd.CreateParameter();
            param.ParameterName = "@lockKey";
            param.Value = lockKey;
            cmd.Parameters.Add(param);

            var result = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
            if (result is true)
            {
                return true;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), ct).ConfigureAwait(false);
        }

        return false;
    }

    private static async Task ReleaseAdvisoryLockSafeAsync(
        System.Data.Common.DbConnection connection,
        string lockKey)
    {
        try
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT pg_advisory_unlock(hashtext(@lockKey));";
            var param = cmd.CreateParameter();
            param.ParameterName = "@lockKey";
            param.Value = lockKey;
            cmd.Parameters.Add(param);
            await cmd.ExecuteScalarAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
            // Session close releases advisory locks automatically if unlock fails.
        }
    }
}
