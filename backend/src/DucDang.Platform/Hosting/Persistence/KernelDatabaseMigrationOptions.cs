using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Persistence;

/// <summary>
/// Database startup migration options bound from the <c>"Database"</c> section.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelDatabaseMigrationOptions
{
    /// <summary>Section Name constant.</summary>
    public const string SectionName = "Database";

    /// <summary>
    /// Explicit override for startup migrations; when <c>null</c>, defaults to <c>true</c> in
    /// <c>Development</c> and <c>false</c> in <c>Staging</c>, <c>Production</c>, <c>IntegrationTest</c>, and <c>Testing</c>.
    /// </summary>
    public bool? EnableStartupMigrations { get; set; }

    /// <summary>Maximum bounded retries when acquiring the advisory lock or migrating (<c>1..20</c>, default <c>5</c>).</summary>
    public int MigrationMaxRetries { get; set; } = 5;

    /// <summary>Advisory lock wait timeout in seconds (<c>5..600</c>, default <c>60</c>).</summary>
    public int AdvisoryLockTimeoutSeconds { get; set; } = 60;
}

/// <summary>
/// Startup validator for <see cref="KernelDatabaseMigrationOptions"/>.
/// </summary>
public sealed class KernelDatabaseMigrationOptionsValidator : IValidateOptions<KernelDatabaseMigrationOptions>
{
    /// <summary>Validate.</summary>
    /// <param name="name">name.</param>
    /// <param name="options">options.</param>
    /// <returns>Operation result.</returns>
    public ValidateOptionsResult Validate(string? name, KernelDatabaseMigrationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();

        if (options.MigrationMaxRetries is < 1 or > 20)
        {
            failures.Add("Database:MigrationMaxRetries must be between 1 and 20.");
        }

        if (options.AdvisoryLockTimeoutSeconds is < 5 or > 600)
        {
            failures.Add("Database:AdvisoryLockTimeoutSeconds must be between 5 and 600.");
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
